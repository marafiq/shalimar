using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Collections.Immutable;
using System.Text;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Shalimar.SourceGenerator;

/// <summary>Compiles server contracts atomically into C# and TypeScript artifacts.</summary>
[Generator]
public sealed class ShalimarGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor Conflict = new(
        "SHALIMAR102", "Ambiguous component contract", "{0}", "Shalimar",
        DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Weak keys bound this cache to live Roslyn trees. No symbol/compilation cache
        // survives outside the incremental pipeline that owns its inputs.
        var shapes = new ConditionalWeakTable<SyntaxTree, ContractInput.TreeShape>();
        var input = context.CompilationProvider
            .Select((compilation, token) => ContractInput.Create(compilation, shapes, token))
            .WithComparer(ContractInput.Comparer.Instance)
            .WithTrackingName("ContractInputs");
        var result = input.Select(static (value, token) => Compile(value.Compilation, token))
            .WithTrackingName("ContractCompilation");
        context.RegisterSourceOutput(result, static (output, value) =>
        {
            foreach (var file in value.Files)
            {
                output.CancellationToken.ThrowIfCancellationRequested();
                output.AddSource(file.Key, SourceText.From(file.Value, Encoding.UTF8));
            }
        });
        // Successful artifacts need no locations. Failed contracts must report against
        // current trees, even when an irrelevant edit only moves a diagnostic's span.
        context.RegisterSourceOutput(result.Combine(context.CompilationProvider), static (output, value) =>
        {
            var current = value.Left;
            if (current.Diagnostics.Any(d => d.AdditionalLocations.Prepend(d.Location)
                .Any(location => location.SourceTree is { } tree && !value.Right.ContainsSyntaxTree(tree))))
                current = Compile(value.Right, output.CancellationToken);
            foreach (var diagnostic in current.Diagnostics)
            {
                output.CancellationToken.ThrowIfCancellationRequested();
                output.ReportDiagnostic(diagnostic);
            }
        });
    }

    private static ContractCompilation Compile(Compilation compilation, CancellationToken token)
    {
        var diagnostics = new List<Diagnostic>();
        var failed = false;
        void Report(Diagnostic diagnostic)
        {
            diagnostics.Add(diagnostic);
            failed |= diagnostic.Severity == DiagnosticSeverity.Error;
        }
        var session = new RouteCompilationSession(compilation, token);
        var contracts = new List<ComponentContract>();
        var mutations = new List<MutationContractModel>();
        var contexts = new ContextContractCompiler(session.GetSemanticModel, Report, token);
        foreach (var tree in compilation.SyntaxTrees)
        foreach (var node in tree.GetRoot(token).DescendantNodes())
        {
            token.ThrowIfCancellationRequested();
            if (!ContractInput.IsMarker(node)) continue;
            var invocation = (InvocationExpressionSyntax)node;
            if (session.TryCompile(invocation, Report, out var contract) && contract != null)
                contracts.Add(contract);
            if (session.TryCompileMutation(invocation, Report, out var mutation) && mutation != null)
                mutations.Add(mutation);
            contexts.Observe(invocation);
        }
        contracts = contracts.OrderBy(c => c.Path, StringComparer.Ordinal)
            .ThenBy(c => c.PropsType.ToDisplayString(), StringComparer.Ordinal).ToList();
        var routeIndex = new RouteConflictIndex();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var types = new TypeContractCompiler(Report, token);
        var propsMap = new StringBuilder("export interface ComponentProps {\n");
        foreach (var contract in contracts)
        {
            token.ThrowIfCancellationRequested();
            foreach (var previous in routeIndex.AddAndFindConflicts(contract, token))
                Report(Diagnostic.Create(Conflict, contract.Location,
                    $"Component routes '{previous.Path}' and '{contract.Path}' have overlapping client path languages. Their server constraints and routing precedence cannot be faithfully represented. Use disjoint component routes."));
            var helperName = char.ToLowerInvariant(contract.PropsType.Name[0]) + contract.PropsType.Name.Substring(1);
            if (contract.PropsType.Name is "Routes" or "Equals" or "ReferenceEquals" or "GetHashCode" or "GetType" or "ToString" or "MemberwiseClone" or "Finalize")
                Report(Diagnostic.Create(Conflict, contract.Location,
                    $"Props name '{contract.PropsType.Name}' conflicts with the generated Routes API. Use a distinct props name."));
            if (!names.Add(helperName))
                Report(Diagnostic.Create(Conflict, contract.Location,
                    $"Component name '{contract.PropsType.Name}' is shared by multiple endpoints. Use distinct component props names."));
            if (!types.TryCompile(contract.PropsType, contract.Location, out var typeName))
                failed = true;
            propsMap.Append("    ").Append(Quote(char.ToLowerInvariant(contract.PropsType.Name[0]) + contract.PropsType.Name.Substring(1)))
                .Append(": ").Append(typeName).AppendLine(";");
        }
        propsMap.AppendLine("}");
        var contextAlias = contexts.EmitAlias(types);
        mutations = mutations.OrderBy(m => m.Name, StringComparer.Ordinal).ToList();
        var inputTypes = new TypeContractCompiler(Report, token, input: true);
        var mutationNames = new HashSet<string>(StringComparer.Ordinal);
        var mutationRoutes = new RouteConflictIndex();
        var mutationMap = new StringBuilder("export interface MutationContracts {\n");
        foreach (var mutation in mutations)
        {
            token.ThrowIfCancellationRequested();
            if (!mutationNames.Add(mutation.Name))
                Report(Diagnostic.Create(Conflict, mutation.Route.Location, "Mutation operation names must be unique: '" + mutation.Name + "'."));
            foreach (var previous in mutationRoutes.AddAndFindConflicts(mutation.Route, token))
                Report(Diagnostic.Create(Conflict, mutation.Route.Location, "Mutation POST routes overlap: '" + previous.Path + "' and '" + mutation.Route.Path + "'."));
            inputTypes.TryCompile(mutation.Request, mutation.Route.Location, out var inputName);
            mutation.InputSchema = inputTypes.ResolveInput(mutation.Request, mutation.Route.Location);
            types.TryCompile(mutation.Success, mutation.Route.Location, out var successName);
            types.TryCompile(mutation.Error, mutation.Route.Location, out var errorName);
            mutationMap.Append("    ").Append(Quote(mutation.Name)).Append(": { input: ").Append(inputName)
                .Append("; success: ").Append(successName).Append("; error: ").Append(errorName)
                .Append("; params: ").Append(MutationContractEmitter.Params(mutation)).AppendLine(" }; ");
        }
        mutationMap.AppendLine("}");
        // Never publish a partially valid contract. A diagnostic blocks every artifact.
        if (failed) return new ContractCompilation(diagnostics.ToImmutableArray(), ImmutableArray<KeyValuePair<string, string>>.Empty);
        var files = ImmutableArray.CreateBuilder<KeyValuePair<string, string>>();

        var csharp = new StringBuilder("// <auto-generated/>\n#nullable enable\nnamespace Shalimar.Generated;\n\npublic static class Routes\n{\n");
        var helpers = new StringBuilder("export const paths = {\n");
        var definitions = new StringBuilder("export const routeDefs = {\n");
        var routes = new StringBuilder("import { rootRoute, index, route } from '@tanstack/virtual-file-routes'\n\nexport const routes = rootRoute('Client/root.tsx', [\n");
        foreach (var contract in contracts)
        {
            token.ThrowIfCancellationRequested();
            var name = contract.PropsType.Name;
            var clientName = char.ToLowerInvariant(name[0]) + name.Substring(1);
            csharp.AppendLine(RouteContractCompiler.EmitCSharpHelper(contract, name, token));
            helpers.AppendLine(RouteContractCompiler.EmitTypeScriptHelper(contract, clientName, token));
            definitions.Append("    [").Append(Quote(clientName)).Append("]: ").Append(Quote(contract.Path)).AppendLine(",");
            routes.Append("    ");
            if (contract.ClientPath == "/") routes.Append("index(").Append(Quote(contract.JsxFile));
            else routes.Append("route(").Append(Quote(contract.ClientPath.TrimStart('/'))).Append(", ").Append(Quote(contract.JsxFile));
            routes.AppendLine("),");
        }
        csharp.AppendLine("}");
        helpers.AppendLine("} as const;");
        if (mutations.Count != 0)
        {
            helpers.Insert(0, "import type { MutationContracts } from './shalimar-types.g';\n");
            helpers.AppendLine("\nexport const mutationPaths = {");
            foreach (var mutation in mutations) helpers.AppendLine(MutationContractEmitter.Path(mutation, token));
            helpers.AppendLine("} as const;");
            files.Add(new KeyValuePair<string, string>("MutationCatalog.g.cs", MutationContractEmitter.Catalog(mutations, inputTypes, token)));
        }
        definitions.AppendLine("} as const;");
        routes.AppendLine("])");
        files.Add(new KeyValuePair<string, string>("Routes.g.cs", csharp.ToString()));
        AddTypeScript(files, "ShalimarTypes", "shalimar-types.g.ts", types.EmitTypeScript() + "\n" + propsMap + "\n" + contextAlias + (mutations.Count == 0 ? "" : "\n" + inputTypes.EmitTypeScript() + "\n" + mutationMap));
        AddTypeScript(files, "ShalimarPaths", "shalimar-paths.g.ts", helpers.ToString());
        AddTypeScript(files, "ShalimarRouteDefs", "shalimar-route-defs.g.ts", definitions.ToString());
        AddTypeScript(files, "ShalimarRoutes", "shalimar-routes.g.ts", routes.ToString());
        return new ContractCompilation(diagnostics.ToImmutableArray(), files.ToImmutable());
    }

    private static string Quote(string value) => TypeContractCompiler.Quote(value);

    private static void AddTypeScript(ImmutableArray<KeyValuePair<string, string>>.Builder files, string hint, string fileName, string content)
    {
        // A route or JSON property may contain a comment terminator. Escaping the slash
        // preserves its JS string value without closing the transport's C# block comment.
        content = content.Replace("*/", "*\\u002f");
        var source = "// <auto-generated/>\n/*\nSHALIMAR_TS: " + fileName +
            "\n// Generated by Shalimar - DO NOT EDIT\n" + content + "\nEND_SHALIMAR_TS\n*/\n";
        files.Add(new KeyValuePair<string, string>(hint + ".g.cs", source));
    }

    private sealed class ContractCompilation(ImmutableArray<Diagnostic> diagnostics,
        ImmutableArray<KeyValuePair<string, string>> files)
    {
        internal ImmutableArray<Diagnostic> Diagnostics { get; } = diagnostics;
        internal ImmutableArray<KeyValuePair<string, string>> Files { get; } = files;
    }
}
