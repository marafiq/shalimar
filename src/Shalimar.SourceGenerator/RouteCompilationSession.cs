using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shalimar.SourceGenerator;

/// <summary>Per-compilation analysis cache; never retained in static state or shared across compilations.</summary>
internal sealed class RouteCompilationSession
{
    private readonly Compilation _compilation;
    private readonly CancellationToken _token;
    private readonly Dictionary<SyntaxTree, (SemanticModel Model, RouteContractCompiler.Resolver Resolver)> _resolvers = new();
    internal RouteCompilationSession(Compilation compilation, CancellationToken cancellationToken = default)
    { _compilation = compilation; _token = cancellationToken; }

    internal bool TryCompile(InvocationExpressionSyntax invocation, Action<Diagnostic> report, out ComponentContract? contract)
    {
        _token.ThrowIfCancellationRequested();
        if (!_resolvers.TryGetValue(invocation.SyntaxTree, out var entry))
        {
            var model = _compilation.GetSemanticModel(invocation.SyntaxTree);
            entry = (model, new RouteContractCompiler.Resolver(model, _token));
            _resolvers.Add(invocation.SyntaxTree, entry);
        }
        return RouteContractCompiler.TryCompile(entry.Model, invocation, entry.Resolver, report, out contract, _token);
    }
}
