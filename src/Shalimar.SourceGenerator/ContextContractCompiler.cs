using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shalimar.SourceGenerator;

/// <summary>Connects the configured request context to the same JSON wire graph as page props.</summary>
internal sealed class ContextContractCompiler(Func<SyntaxTree, SemanticModel> getSemanticModel, Action<Diagnostic> report, CancellationToken token)
{
    private static readonly DiagnosticDescriptor ConflictingContext = new(
        "SHALIMAR104", "Ambiguous application context", "{0}", "Shalimar", DiagnosticSeverity.Error, true);
    private ITypeSymbol? _context;
    private Location _location = Location.None;

    internal void Observe(InvocationExpressionSyntax invocation)
    {
        token.ThrowIfCancellationRequested();
        // A syntax-name guard avoids binding component invocations twice.
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => null
        };
        if (name != "AddShalimar") return;
        var model = getSemanticModel(invocation.SyntaxTree);
        if (model.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol method ||
            method.ContainingType.ToDisplayString() != "Shalimar.ShalimarExtensions" ||
            method.Name != "AddShalimar" || method.TypeArguments.Length != 1) return;
        var type = method.TypeArguments[0];
        if (_context != null && !SymbolEqualityComparer.Default.Equals(_context, type))
        {
            report(Diagnostic.Create(ConflictingContext, invocation.GetLocation(),
                "An application must declare one Shalimar context type. Multiple AddShalimar<TContext> types cannot share one generated ApplicationContext contract."));
            return;
        }
        _context = type;
        _location = invocation.GetLocation();
    }

    internal string EmitAlias(TypeContractCompiler types)
    {
        token.ThrowIfCancellationRequested();
        if (_context is null) return "export type ApplicationContext = never;\n";
        types.TryCompile(_context, _location, out var name);
        return "export type ApplicationContext = " + name + ";\n";
    }
}
