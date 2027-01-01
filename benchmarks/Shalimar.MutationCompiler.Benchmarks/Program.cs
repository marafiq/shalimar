using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Shalimar.SourceGenerator;

if (args.Length < 2 || !int.TryParse(args[0], out var count) || count < 1 ||
    args[1] is not ("flat" or "grouped"))
{
    Console.Error.WriteLine("Usage: <mutations> <flat|grouped> [samples=15] [cold|warm|validate]");
    return 1;
}
var samples = args.Length > 2 ? int.Parse(args[2]) : 15;
if (samples < 1) throw new ArgumentOutOfRangeException(nameof(samples));
var validateOnly = args.ElementAtOrDefault(3) == "validate";
var cold = validateOnly || (args.Length > 3 && args[3] == "cold");
var grouped = args[1] == "grouped";
var measurements = new List<Measurement>();
var parse = new CSharpParseOptions(LanguageVersion.CSharp12);
var sources = Fixture.Create(count, grouped);
var references = Measure("metadata_references", 0, () =>
    ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
        .Append(typeof(Shalimar.RouteBuilderExtensions).Assembly.Location)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Select(path => MetadataReference.CreateFromFile(path)).ToImmutableArray<MetadataReference>());
var compilation = Measure("parse_and_create_compilation", 0, () => CSharpCompilation.Create("Bench",
    sources.Select((source, i) => CSharpSyntaxTree.ParseText(source, parse, $"input{i}.cs")), references,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
        nullableContextOptions: NullableContextOptions.Enable, optimizationLevel: OptimizationLevel.Release)));
Measure("initial_binding_and_diagnostics", 0, () => Validate(compilation));
var retained = Measure("first_generator_prebound", 0, () => Run(Driver(), compilation));
var generated = retained.GetRunResult();
Measure("validate_generated_csharp", 0, () => Validate(compilation.AddSyntaxTrees(generated.GeneratedTrees)));

if (!cold)
{
    for (var i = 0; i < 3; i++) Run(Driver(), compilation);
    for (var i = 0; i < samples; i++) Measure("fresh_driver_prebound_warm", i, () => Run(Driver(), compilation));
    for (var i = 0; i < 20; i++) retained = Measure("retained_noop", i, () => Run(retained, compilation));
    foreach (var edit in new[] { "unrelated_edit", "request_dto_edit", "response_dto_edit", "route_edit" })
    {
        var current = compilation;
        var driver = Run(Driver(), current);
        for (var i = 0; i < samples + 2; i++)
        {
            var index = edit == "unrelated_edit" ? sources.Count - 1 : edit == "request_dto_edit" ? sources.Count - 3 : edit == "response_dto_edit" ? sources.Count - 2 : 0;
            var source = edit switch
            {
                "unrelated_edit" => sources[index].Replace("=> 1", $"=> {i + 2}"),
                "request_dto_edit" => sources[index].Replace("Request0(int Id", $"Request0(int Id{i}"),
                "response_dto_edit" => sources[index].Replace("Success0(int Count", $"Success0(int Count{i}"),
                _ => sources[index].Replace("/feature0/", $"/feature0edit{i}/")
            };
            var oldTree = current.SyntaxTrees.ElementAt(index);
            // Retain unchanged trees and the preceding driver. Replacement parsing is
            // excluded; generator-demanded semantic binding is included.
            current = current.ReplaceSyntaxTree(oldTree, oldTree.WithChangedText(SourceText.From(source)));
            driver = i < 2 ? Run(driver, current) : Measure(edit, i - 2, () => Run(driver, current));
        }
        Validate(current.AddSyntaxTrees(driver.GetRunResult().GeneratedTrees));
    }
}

Console.WriteLine(JsonSerializer.Serialize(new
{
    count, grouped, cold, validateOnly, samples,
    runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
    processors = Environment.ProcessorCount,
    environment = new
    {
        os = RuntimeInformation.OSDescription, architecture = RuntimeInformation.ProcessArchitecture.ToString(),
        serverGc = System.Runtime.GCSettings.IsServerGC,
        cpu = Read("/proc/cpuinfo")?.Split('\n').FirstOrDefault(line => line.StartsWith("model name", StringComparison.Ordinal)),
        cpuQuota = Read("/sys/fs/cgroup/cpu.max"), memoryLimit = Read("/sys/fs/cgroup/memory.max"),
        generatorAssemblySha256 = Digest(typeof(ShalimarGenerator).Assembly.Location),
        runtimeAssemblySha256 = Digest(typeof(Shalimar.RouteBuilderExtensions).Assembly.Location),
        benchmarkAssemblySha256 = Digest(typeof(Fixture).Assembly.Location)
    },
    referenceCount = references.Length,
    sourceFiles = sources.Count,
    sourceChars = sources.Sum(source => source.Length),
    generatedChars = generated.Results.SelectMany(result => result.GeneratedSources)
        .ToDictionary(source => source.HintName, source => source.SourceText.Length),
    measurements
}, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
return 0;

T Measure<T>(string name, int sample, Func<T> action)
{
    if (validateOnly) return action();
    var allocated = GC.GetTotalAllocatedBytes(precise: true);
    var watch = Stopwatch.StartNew();
    var value = action();
    watch.Stop();
    measurements.Add(new Measurement(name, sample, watch.Elapsed.TotalMilliseconds,
        GC.GetTotalAllocatedBytes(precise: true) - allocated));
    return value;
}
static string? Read(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : null;
static string Digest(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
GeneratorDriver Driver() => CSharpGeneratorDriver.Create([new ShalimarGenerator().AsSourceGenerator()], parseOptions: parse);
static GeneratorDriver Run(GeneratorDriver driver, CSharpCompilation input)
{
    var result = driver.RunGenerators(input);
    var run = result.GetRunResult();
    var errors = run.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
    if (errors.Length != 0 || run.Results.Any(generator => generator.Exception != null))
        throw new InvalidOperationException(string.Join("\n", errors.Select(error => error.ToString())));
    if (run.GeneratedTrees.Length != 6 || !run.Results.SelectMany(x => x.GeneratedSources).Any(x => x.HintName == "MutationCatalog.g.cs")) throw new InvalidOperationException("Expected shared artifacts and MutationCatalog.g.cs.");
    return result;
}
static bool Validate(Compilation input)
{
    var errors = input.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
    if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.Select(error => error.ToString())));
    return true;
}
internal sealed record Measurement(string Name, int Sample, double Ms, long AllocatedBytes);
