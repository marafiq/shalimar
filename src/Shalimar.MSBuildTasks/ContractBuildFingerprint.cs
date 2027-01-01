using Microsoft.Build.Framework;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Shalimar.MSBuildTasks;

/// <summary>Identifies the compiler inputs of a successful contract publication.</summary>
public sealed class ContractBuildFingerprint : Microsoft.Build.Utilities.Task
{
    public ITaskItem[] Inputs { get; set; } = Array.Empty<ITaskItem>();
    public string Settings { get; set; } = "";
    [Required] public string CompletionFile { get; set; } = "";
    [Output] public string Fingerprint { get; set; } = "";
    [Output] public bool RequiresCompilation { get; set; }
    public override bool Execute()
    {
        try
        {
            using var hash = SHA256.Create();
            var description = new StringBuilder(Settings).Append('\n');
            foreach (var path in Inputs.Select(i => i.GetMetadata("FullPath")).Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal))
            {
                description.Append(path).Append('\n');
                if (!File.Exists(path)) { description.Append("missing\n"); continue; }
                using var stream = File.OpenRead(path);
                description.Append(Convert.ToBase64String(hash.ComputeHash(stream))).Append('\n');
            }
            Fingerprint = Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(description.ToString())));
            RequiresCompilation = !File.Exists(CompletionFile) || File.ReadAllText(CompletionFile) != Fingerprint;
            return true;
        }
        catch (Exception exception) { Log.LogError("Shalimar: Cannot identify current compilation inputs: {0}", exception.Message); return false; }
    }
}
