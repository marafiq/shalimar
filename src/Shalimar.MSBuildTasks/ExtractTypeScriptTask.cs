using Microsoft.Build.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shalimar.MSBuildTasks;

/// <summary>
/// MSBuild task to extract TypeScript from source generator output.
/// The source generator embeds TypeScript in C# files within
/// /* SHALIMAR_TS: filename */ ... /* END_SHALIMAR_TS */ blocks.
/// </summary>
public class ExtractTypeScript : MSBuildTask
{
    private static readonly Regex TsBlockRegex = new Regex(
        @"/\*\s*\nSHALIMAR_TS:\s*(?<filename>[^\s\n]+)\s*\n(?<content>.*?)\nEND_SHALIMAR_TS\s*\n\*/",
        RegexOptions.Singleline | RegexOptions.Compiled);

    [Required]
    public string OutputDirectory { get; set; } = "";

    [Required]
    public string IntermediateDirectory { get; set; } = "";

    public string GeneratorDirectory { get; set; } = "";
    public string CompletionFile { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public bool CompilationSucceeded { get; set; }
    public string IntermediateAssemblyPath { get; set; } = "";

    public override bool Execute()
    {
        try
        {
            // Ensure output directory exists
            if (!Directory.Exists(OutputDirectory))
            {
                Directory.CreateDirectory(OutputDirectory);
                Log.LogMessage(MessageImportance.Normal, "Shalimar: Created directory {0}", OutputDirectory);
            }

            if (string.IsNullOrEmpty(Fingerprint) || string.IsNullOrEmpty(CompletionFile) ||
                (!CompilationSucceeded && (!File.Exists(CompletionFile) || File.ReadAllText(CompletionFile) != Fingerprint)))
            {
                Log.LogError("Shalimar: No successful compilation matches the current contract inputs. Build the project before extracting contracts.");
                return false;
            }

            // Read only this generator's output. Broad recursive fallback scans can
            // accidentally publish artifacts from another target framework or build.
            var generatorOutputDir = string.IsNullOrEmpty(GeneratorDirectory) ? Path.Combine(IntermediateDirectory, "generated",
                "Shalimar.SourceGenerator", "Shalimar.SourceGenerator.ShalimarGenerator") : GeneratorDirectory;
            if (!Directory.Exists(generatorOutputDir))
            {
                Log.LogError("Shalimar: Contract generator output is missing at {0}. Enable EmitCompilerGeneratedFiles and compile before extraction.", generatorOutputDir);
                return false;
            }

            var artifacts = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var csFile in Directory.GetFiles(generatorOutputDir, "*.cs"))
            {
                foreach (var block in ParseTypeScriptBlocks(File.ReadAllText(csFile)))
                {
                    if (Path.GetFileName(block.FileName) != block.FileName ||
                        block.FileName.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
                        !block.FileName.StartsWith("shalimar-", StringComparison.Ordinal) ||
                        !block.FileName.EndsWith(".g.ts", StringComparison.Ordinal))
                    {
                        Log.LogError("Shalimar: Invalid generated artifact filename: {0}", block.FileName);
                        return false;
                    }
                    if (artifacts.ContainsKey(block.FileName))
                    {
                        Log.LogError("Shalimar: Duplicate generated artifact: {0}", block.FileName);
                        return false;
                    }
                    artifacts.Add(block.FileName, block.Content);
                }
            }
            var required = new[] { "shalimar-types.g.ts", "shalimar-paths.g.ts",
                "shalimar-routes.g.ts", "shalimar-route-defs.g.ts" };
            foreach (var file in required)
            {
                if (!artifacts.ContainsKey(file))
                {
                    Log.LogError("Shalimar: Incomplete contract output; missing {0}. No TypeScript was published.", file);
                    return false;
                }
            }
            foreach (var artifact in artifacts)
            {
                var targetPath = Path.Combine(OutputDirectory, artifact.Key);
                if (!File.Exists(targetPath) || File.ReadAllText(targetPath) != artifact.Value)
                    File.WriteAllText(targetPath, artifact.Value);
            }
            if (!File.Exists(CompletionFile) || File.ReadAllText(CompletionFile) != Fingerprint)
                File.WriteAllText(CompletionFile, Fingerprint);
            // A timestamp-only input change can run CoreCompile without changing the
            // content fingerprint. Advance its custom output to that completed compile
            // so MSBuild can skip the next build, while preserving unchanged TS files.
            if (CompilationSucceeded && File.Exists(IntermediateAssemblyPath))
            {
                var assemblyTime = File.GetLastWriteTimeUtc(IntermediateAssemblyPath);
                if (assemblyTime > File.GetLastWriteTimeUtc(CompletionFile))
                    File.SetLastWriteTimeUtc(CompletionFile, assemblyTime);
            }
            Log.LogMessage(MessageImportance.Normal, "Shalimar: Published {0} validated contract artifacts", artifacts.Count);

            return true;
        }
        catch (System.Exception ex)
        {
            Log.LogError("Shalimar: Failed to extract TypeScript: {0}", ex.Message);
            return false;
        }
    }

    internal static IReadOnlyList<(string FileName, string Content)> ParseTypeScriptBlocks(string csContent)
    {
        if (string.IsNullOrEmpty(csContent))
            return Array.Empty<(string, string)>();

        // Normalize CRLF to LF to keep the regex simple and deterministic.
        var normalized = csContent.Replace("\r\n", "\n");

        var matches = TsBlockRegex.Matches(normalized);
        if (matches.Count == 0)
            return Array.Empty<(string, string)>();

        var blocks = new List<(string FileName, string Content)>(matches.Count);
        foreach (Match match in matches)
        {
            var filename = match.Groups["filename"].Value;
            var tsContent = match.Groups["content"].Value.Trim();

            if (!string.IsNullOrWhiteSpace(filename))
                blocks.Add((filename, tsContent));
        }

        return blocks;
    }
}
