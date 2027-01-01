using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

internal sealed class Measurements
{
    internal List<Observation> Observations { get; } = [];
    internal async Task Record(string name, int bodyBytes, int sample, int operations, Func<ValueTask<long>> action)
    {
        var allocated = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        long written = 0;
        for (var operation = 0; operation < operations; operation++) written += await action();
        var ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var allocation = GC.GetTotalAllocatedBytes(true) - allocated;
        Observations.Add(new(name, bodyBytes, sample, operations, ms, allocation, written));
    }
    internal void Print(string mode, int samples, int operations, IEnumerable<object> validation)
    {
        var summary = Observations.GroupBy(x => (x.Name, x.BodyBytes)).Select(g => new
        {
            name = g.Key.Name, bodyBytes = g.Key.BodyBytes, samples = g.Count(),
            microsecondsPerOperation = Stats(g.Select(x => x.Milliseconds * 1000 / x.Operations)),
            allocatedBytesPerOperation = Stats(g.Select(x => (double)x.AllocatedBytes / x.Operations)),
            outputBytesPerOperation = Stats(g.Select(x => (double)x.OutputBytes / x.Operations))
        });
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            mode, samples, operations, utc = DateTimeOffset.UtcNow,
            environment = new
            {
                framework = RuntimeInformation.FrameworkDescription, os = RuntimeInformation.OSDescription,
                architecture = RuntimeInformation.ProcessArchitecture.ToString(), processors = Environment.ProcessorCount,
                serverGc = System.Runtime.GCSettings.IsServerGC,
                cpu = Read("/proc/cpuinfo")?.Split('\n').FirstOrDefault(line => line.StartsWith("model name", StringComparison.Ordinal)),
                cpuQuota = Read("/sys/fs/cgroup/cpu.max"), memoryLimit = Read("/sys/fs/cgroup/memory.max"),
                runtimeAssemblySha256 = Digest(typeof(Shalimar.ShalimarProtocol).Assembly.Location),
                benchmarkAssemblySha256 = Digest(typeof(Measurements).Assembly.Location),
                tieredCompilation = Environment.GetEnvironmentVariable("DOTNET_TieredCompilation"),
                tieredPgo = Environment.GetEnvironmentVariable("DOTNET_TieredPGO")
            }, validation, summary, observations = Observations
        }, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
    private static object Stats(IEnumerable<double> input)
    {
        var values = input.Order().ToArray(); var middle = values.Length / 2;
        return new { median = values.Length % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2, min = values[0], max = values[^1] };
    }
    private static string Digest(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    private static string? Read(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : null;
}
internal sealed record Observation(string Name, int BodyBytes, int Sample, int Operations, double Milliseconds, long AllocatedBytes, long OutputBytes);
