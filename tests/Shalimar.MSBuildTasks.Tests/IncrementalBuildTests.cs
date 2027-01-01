using System.Diagnostics;
using System.Reflection;
using Xunit;

namespace Shalimar.MSBuildTasks.Tests;

public class IncrementalBuildTests
{
    [Fact]
    public async Task RealBuildsRejectStaleOutputAndRecoverWithoutCleaning()
    {
        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (repository != null && !File.Exists(Path.Combine(repository.FullName, "Shalimar.slnx"))) repository = repository.Parent;
        Assert.NotNull(repository);
        var root = repository.FullName;
        var configuration = typeof(IncrementalBuildTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var fixture = Path.Combine(root, "tests", "TestResults", "incremental-contracts", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixture);
        var success = false;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(fixture, "Directory.Build.props"), "<Project />");
            await File.WriteAllTextAsync(Path.Combine(fixture, "Probe.csproj"), $$"""
                <Project Sdk="Microsoft.NET.Sdk.Web">
                <PropertyGroup><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles><ShalimarTasksAssembly>{{typeof(Shalimar.MSBuildTasks.ExtractTypeScript).Assembly.Location}}</ShalimarTasksAssembly></PropertyGroup>
                <ItemGroup><Reference Include="Shalimar.Runtime"><HintPath>{{root}}/src/Shalimar.Runtime/bin/{{configuration}}/net10.0/Shalimar.Runtime.dll</HintPath></Reference><Analyzer Include="{{root}}/src/Shalimar.SourceGenerator/bin/{{configuration}}/netstandard2.0/Shalimar.SourceGenerator.dll" Condition="'$(DisableShalimar)' != 'true'" /></ItemGroup>
                <Import Project="{{root}}/src/Shalimar.MSBuildTasks/build/Shalimar.MSBuildTasks.targets" />
                </Project>
                """);
            async Task Write(string path, string type = "string") => await File.WriteAllTextAsync(Path.Combine(fixture, "Program.cs"),
                "using Shalimar; var app = WebApplication.CreateBuilder(args).Build(); app.MapGet(\"" + path + "\", () => \"ok\").AsComponent<HomeProps>(); app.Run(); public record HomeProps(" + type + " Message);");
            var helper = Path.Combine(fixture, "Generated", "shalimar-paths.g.ts");
            var marker = Path.Combine(fixture, "obj", "Debug", "net10.0", "shalimar-contracts.complete");
            await Write("/old");
            await Run("initial", true, "build", "--ignore-failed-sources");
            Assert.Contains("/old", await File.ReadAllTextAsync(helper));
            var initialTime = File.GetLastWriteTimeUtc(marker);
            var helperTime = File.GetLastWriteTimeUtc(helper);
            var assemblyPath = Path.Combine(fixture, "obj", "Debug", "net10.0", "Probe.dll");
            var assemblyTime = File.GetLastWriteTimeUtc(assemblyPath);
            await Run("noop", true, "build", "--no-restore");
            Assert.Equal(initialTime, File.GetLastWriteTimeUtc(marker));
            Assert.Equal(helperTime, File.GetLastWriteTimeUtc(helper));
            Assert.Equal(assemblyTime, File.GetLastWriteTimeUtc(assemblyPath));
            File.SetLastWriteTimeUtc(Path.Combine(fixture, "Program.cs"), DateTime.UtcNow);
            await Run("timestamp-touch", true, "build", "--no-restore");
            var touchedAssemblyTime = File.GetLastWriteTimeUtc(assemblyPath);
            var touchedMarkerTime = File.GetLastWriteTimeUtc(marker);
            Assert.True(touchedAssemblyTime > assemblyTime);
            Assert.True(touchedMarkerTime >= touchedAssemblyTime);
            Assert.Equal(helperTime, File.GetLastWriteTimeUtc(helper));
            for (var noOp = 1; noOp <= 2; noOp++)
            {
                await Run("after-touch-noop" + noOp, true, "build", "--no-restore");
                Assert.Equal(touchedAssemblyTime, File.GetLastWriteTimeUtc(assemblyPath));
                Assert.Equal(touchedMarkerTime, File.GetLastWriteTimeUtc(marker));
                Assert.Equal(helperTime, File.GetLastWriteTimeUtc(helper));
            }
            await Run("explicit-valid", true, "msbuild", "-t:ShalimarExtractTypeScript");
            Directory.Delete(Path.Combine(fixture, "obj", "Debug", "net10.0", "generated", "Shalimar.SourceGenerator"), true);
            await Run("missing-output", true, "build", "--no-restore");
            Assert.Contains("/old", await File.ReadAllTextAsync(helper));
            await Write("/without-generator");
            await Run("generator-disabled", false, "build", "--no-restore", "-p:DisableShalimar=true");
            await Write("/current");
            await Run("disabled", false, "build", "--no-restore", "-p:EmitCompilerGeneratedFiles=false");
            await Run("recovered", true, "build", "--no-restore");
            Assert.Contains("/current", await File.ReadAllTextAsync(helper));
            await Write("/invalid", "object");
            await Run("invalid", false, "build", "--no-restore");
            Directory.Delete(Path.Combine(fixture, "Generated"), true);
            await Run("explicit-invalid", false, "msbuild", "-t:ShalimarExtractTypeScript");
            Assert.False(File.Exists(helper));
            await Write("/repaired");
            await Run("repaired", true, "build", "--no-restore");
            Assert.Contains("/repaired", await File.ReadAllTextAsync(helper));
            await Run("rebuild", true, "build", "--no-restore", "-t:Rebuild");
            Assert.Contains("/repaired", await File.ReadAllTextAsync(helper));
            success = true;

            async Task Run(string name, bool expected, params string[] args)
            {
                var start = new ProcessStartInfo("dotnet") { WorkingDirectory = fixture, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var argument in args) start.ArgumentList.Add(argument);
                using var process = Process.Start(start)!;
                var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
                try { await process.WaitForExitAsync(timeout.Token); } catch { process.Kill(true); throw; }
                var output = await stdout + "\n" + await stderr;
                await File.WriteAllTextAsync(Path.Combine(fixture, name + ".log"), output);
                Assert.True((process.ExitCode == 0) == expected, name + "\n" + output + "\nFixture retained: " + fixture);
            }
        }
        finally { if (success) Directory.Delete(fixture, true); }
    }
}
