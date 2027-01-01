using Microsoft.Build.Framework;
using Shalimar.MSBuildTasks;
using Xunit;

namespace Shalimar.MSBuildTasks.Tests;

public sealed class ExtractionPublicationTests : IDisposable
{
    private readonly string root = Path.Combine(AppContext.BaseDirectory, "extraction-tests", Guid.NewGuid().ToString("N"));
    private static readonly string[] Names = ["shalimar-types.g.ts", "shalimar-paths.g.ts", "shalimar-routes.g.ts", "shalimar-route-defs.g.ts"];

    [Fact]
    public void PublishesCompleteSetAndReplacesRemovedDeclarations()
    {
        WriteArtifacts("export interface Old {}");
        Assert.True(Task().Execute());
        WriteArtifacts("export interface New {}");
        Assert.True(Task().Execute());
        Assert.All(Names, name => Assert.Equal("export interface New {}", File.ReadAllText(Path.Combine(root, "out", name))));
    }

    [Fact]
    public void RejectsIncompleteSetWithoutPublishingAnyFile()
    {
        WriteArtifacts("new data");
        File.Delete(Path.Combine(GeneratorDirectory, Names[0] + ".cs"));
        Assert.False(Task().Execute());
        Assert.Empty(Directory.GetFiles(Path.Combine(root, "out")));
    }

    [Theory]
    [InlineData("../escape.g.ts")]
    [InlineData("..\\escape.g.ts")]
    [InlineData("shalimar-types.g.ts")]
    public void RejectsTraversalAndDuplicateArtifacts(string name)
    {
        WriteArtifacts("valid");
        File.WriteAllText(Path.Combine(GeneratorDirectory, "extra.cs"), Block(name, "unexpected"));
        Assert.False(Task().Execute());
        Assert.Empty(Directory.GetFiles(Path.Combine(root, "out")));
    }

    [Fact]
    public void DoesNotHarvestOtherGeneratorsOrOldBuildTrees()
    {
        Directory.CreateDirectory(Path.Combine(root, "obj", "other"));
        File.WriteAllText(Path.Combine(root, "obj", "other", "ShalimarTypes.g.cs"), Block(Names[0], "stale"));
        Assert.False(Task().Execute());
        Assert.Empty(Directory.GetFiles(Path.Combine(root, "out")));
    }

    private string GeneratorDirectory => Path.Combine(root, "obj", "generated", "Shalimar.SourceGenerator", "Shalimar.SourceGenerator.ShalimarGenerator");
    private void WriteArtifacts(string content)
    {
        Directory.CreateDirectory(GeneratorDirectory);
        foreach (var name in Names) File.WriteAllText(Path.Combine(GeneratorDirectory, name + ".cs"), Block(name, content));
    }
    private static string Block(string name, string content) => $"/*\nSHALIMAR_TS: {name}\n{content}\nEND_SHALIMAR_TS\n*/";
    private ExtractTypeScript Task() => new() { IntermediateDirectory = Path.Combine(root, "obj"), OutputDirectory = Path.Combine(root, "out"), BuildEngine = new Engine(), Fingerprint = "fixture", CompletionFile = Path.Combine(root, "complete"), CompilationSucceeded = true };
    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }
    private sealed class Engine : IBuildEngine
    {
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => "test";
        public void LogErrorEvent(BuildErrorEventArgs e) { }
        public void LogWarningEvent(BuildWarningEventArgs e) { }
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public bool BuildProjectFile(string projectFileName, string[] targetNames, System.Collections.IDictionary globalProperties, System.Collections.IDictionary targetOutputs) => throw new NotSupportedException();
    }
}
