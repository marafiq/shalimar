using System.Globalization;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shalimar.SourceGenerator;

internal sealed class MutationContractModel(string name, ComponentContract route, ITypeSymbol request, ITypeSymbol success, ITypeSymbol error)
{
    internal string Name { get; } = name;
    internal ComponentContract Route { get; } = route;
    internal ITypeSymbol Request { get; } = request;
    internal ITypeSymbol Success { get; } = success;
    internal ITypeSymbol Error { get; } = error;
    internal WireType InputSchema { get; set; } = WireType.Never;
}

internal static partial class RouteContractCompiler
{
    internal static ExpressionSyntax OutwardParentheses(ExpressionSyntax expression)
    {
        while (expression.Parent is ParenthesizedExpressionSyntax parent) expression = parent;
        return expression;
    }

    private static bool IsDiscardedVoidBody(ExpressionSyntax expression, SemanticModel model, CancellationToken token) =>
        expression.Parent is ArrowExpressionClauseSyntax arrow && (arrow.Parent switch
        {
            MethodDeclarationSyntax method => model.GetDeclaredSymbol(method, token) is IMethodSymbol { ReturnsVoid: true },
            LocalFunctionStatementSyntax method => model.GetDeclaredSymbol(method, token) is IMethodSymbol { ReturnsVoid: true },
            _ => false
        });

    private static bool CatalogTypeAccessible(ITypeSymbol type, Compilation compilation, HashSet<ITypeSymbol> visited, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!visited.Add(type)) return true;
        if (type is IArrayTypeSymbol array) return CatalogTypeAccessible(array.ElementType, compilation, visited, token);
        if (type is not INamedTypeSymbol named) return false;
        if (named.IsFileLocal || !compilation.IsSymbolAccessibleWithin(named, compilation.Assembly)) return false;
        if (named.ContainingType != null && !CatalogTypeAccessible(named.ContainingType, compilation, visited, token)) return false;
        return named.TypeArguments.All(argument => CatalogTypeAccessible(argument, compilation, visited, token));
    }

    internal static bool TryCompileMutation(SemanticModel model, InvocationExpressionSyntax invocation, Resolver resolver,
        Action<Diagnostic> report, out MutationContractModel? contract, CancellationToken token)
    {
        contract = null;
        var method = model.GetSymbolInfo(invocation, token).Symbol as IMethodSymbol;
        if (method?.ContainingType.ToDisplayString() != "Shalimar.MutationExtensions" || method.Name != "MapMutation" || method.TypeArguments.Length != 3) return false;
        try
        {
            if (invocation.Ancestors().Any(n => n is IfStatementSyntax or SwitchStatementSyntax or SwitchExpressionArmSyntax or ConditionalExpressionSyntax or ForStatementSyntax or ForEachStatementSyntax or ForEachVariableStatementSyntax or WhileStatementSyntax or DoStatementSyntax))
                throw new ContractException("Mutation registrations must be unconditional static declarations; enforce access through authorization policies.");
            if (invocation.Expression is not MemberAccessExpressionSyntax access)
                throw new ContractException("Use endpointBuilder.MapMutation<Request,Success,Error>(constantName, constantPath, handler).");
            var operation = resolver.ConstantArgument(invocation, method, "operationName");
            if (string.IsNullOrWhiteSpace(operation) || operation.Any(char.IsControl)) throw new ContractException("Mutation operation names must be nonempty and contain no control characters.");
            var path = resolver.ConstantArgument(invocation, method, "pattern");
            if (!path.StartsWith("/", StringComparison.Ordinal)) throw new ContractException("Mutation route patterns must start with '/'.");
            path = Join(resolver.MutationPrefix(access.Expression), path);
            resolver.RejectMutationMetadata(access.Expression);
            ExpressionSyntax outer = OutwardParentheses(invocation);
            while (outer.Parent is MemberAccessExpressionSyntax chained && chained.Expression == outer && chained.Parent is InvocationExpressionSyntax next)
            {
                var convention = model.GetSymbolInfo(next, token).Symbol as IMethodSymbol;
                if (convention == null || !Resolver.IsMutationConvention(convention)) throw new ContractException("Mutation endpoint conventions must be supported ASP.NET metadata in the registration chain.");
                if (convention.Name == "WithMetadata") throw new ContractException("Arbitrary WithMetadata can change mutation HTTP methods or binding policy; use supported named ASP.NET conventions.");
                if (convention.Name == "WithOrder") throw new ContractException("Explicit WithOrder is not supported on mutation endpoints.");
                outer = OutwardParentheses(next);
            }
            if (outer.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declaration } && model.GetDeclaredSymbol(declaration, token) is ILocalSymbol local)
            {
                // A retained endpoint builder can gain detached conventions after the marker.
                if (model.SyntaxTree.GetRoot(token).DescendantNodes().OfType<IdentifierNameSyntax>().Any(n => n.Identifier.ValueText == local.Name && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n, token).Symbol, local)))
                    throw new ContractException("Keep mutation endpoint conventions in its MapMutation chain; retained endpoint builders cannot escape.");
            }
            else if (outer.Parent is not ExpressionStatementSyntax && !IsDiscardedVoidBody(outer, model, token))
                throw new ContractException("Mutation registration results cannot escape through casts, arguments, returns, fields, properties, or assignments. Keep supported conventions in a standalone registration chain.");
            foreach (var type in method.TypeArguments)
            {
                if (type.TypeKind == TypeKind.TypeParameter || type is INamedTypeSymbol { IsUnboundGenericType: true }) throw new ContractException("Mutation types must be closed concrete contracts.");
                if (!CatalogTypeAccessible(type, model.Compilation, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default), token))
                    throw new ContractException("Mutation root types, containing types, generic arguments and array elements must be accessible to the generated assembly catalog; private, protected-only and file-local types are not supported.");
            }
            var parsed = Parse(path, token);
            contract = new MutationContractModel(operation, new ComponentContract(method.TypeArguments[0], invocation.GetLocation(), path, parsed.ClientPath, "", parsed.Segments, parsed.Parameters), method.TypeArguments[0], method.TypeArguments[1], method.TypeArguments[2]);
            return true;
        }
        catch (ContractException ex)
        {
            report(Diagnostic.Create(InvalidContract, invocation.GetLocation(), ex.Message));
            return false;
        }
    }
}

internal static class MutationContractEmitter
{
    internal static string Params(MutationContractModel contract) => contract.Route.Parameters.Length == 0
        ? "Record<string, never>"
        : "{ " + string.Join(" ", contract.Route.Parameters.Select(p => TypeContractCompiler.Quote(p.Name) + (p.Optional ? "?: " : ": ") + p.TypeScriptType + ";")) + " }";

    internal static string Path(MutationContractModel contract, CancellationToken token) =>
        RouteContractCompiler.EmitTypeScriptHelper(contract.Route, contract.Name, token,
            "MutationContracts[" + TypeContractCompiler.Quote(contract.Name) + "][\"params\"]");

    internal static string Catalog(IReadOnlyList<MutationContractModel> contracts, TypeContractCompiler inputs, CancellationToken token)
    {
        var result = new StringBuilder("// <auto-generated/>\n#nullable enable\n[assembly: global::Shalimar.MutationCatalogAttribute(typeof(global::Shalimar.Generated.GeneratedMutationCatalog))]\nnamespace Shalimar.Generated;\npublic sealed class GeneratedMutationCatalog : global::Shalimar.IMutationCatalog\n{\n");
        result.AppendLine("private static readonly global::System.Collections.Generic.IReadOnlyDictionary<string, global::Shalimar.MutationSchemaNode> Definitions = global::Shalimar.MutationInputSchema.FreezeDefinitions(new global::System.Collections.Generic.Dictionary<string, global::Shalimar.MutationSchemaNode>(global::System.StringComparer.Ordinal) {");
        foreach (var declaration in inputs.Declarations.Values)
        {
            token.ThrowIfCancellationRequested();
            result.Append('[').Append(TypeContractCompiler.Quote(declaration.Name)).Append("] = ").Append(Node(declaration.Type, token)).AppendLine(",");
        }
        result.AppendLine("});\npublic global::System.Collections.Generic.IReadOnlyList<global::Shalimar.MutationContract> Contracts { get; } = global::System.Array.AsReadOnly(new global::Shalimar.MutationContract[] {");
        foreach (var contract in contracts)
        {
            token.ThrowIfCancellationRequested();
            result.Append("new(").Append(TypeContractCompiler.Quote(contract.Name)).Append(", ").Append(TypeContractCompiler.Quote(contract.Route.Path));
            foreach (var type in new[] { contract.Request, contract.Success, contract.Error })
                result.Append(", typeof(").Append(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).Append(')');
            result.Append(", new global::Shalimar.MutationInputSchema(").Append(Node(contract.InputSchema, token)).AppendLine(", Definitions)),");
        }
        return result.AppendLine("});\n}").ToString();
    }

    private static string Node(WireType type, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const string prefix = "new global::Shalimar.MutationSchemaNode(global::Shalimar.MutationSchemaKind.";
        string Children(IEnumerable<WireType> children) => "new global::Shalimar.MutationSchemaNode[] { " + string.Join(", ", children.Select(c => Node(c, token))) + " }";
        switch (type)
        {
            case WireAtom atom: return prefix + (atom.Spelling == "never" ? "Never" : char.ToUpperInvariant(atom.Spelling[0]) + atom.Spelling.Substring(1)) + ")";
            case WireReference reference: return reference.Name == "ShalimarInputJsonValue" ? prefix + "Any)" : prefix + "Reference, text: " + TypeContractCompiler.Quote(reference.Name) + ")";
            case WireLiteral literal: return prefix + (literal.Value is string ? "StringLiteral" : "NumberLiteral") + ", text: " + TypeContractCompiler.Quote(Convert.ToString(literal.Value, CultureInfo.InvariantCulture)!) + ")";
            case WireArray array: return prefix + "Array, children: " + Children(new[] { array.Element }) + ")";
            case WireMap map: return prefix + "Map, children: " + Children(new[] { map.Value }) + ")";
            case WireTaggedUnion tagged: return prefix + "TaggedUnion, text: " + TypeContractCompiler.Quote(tagged.Discriminator) + ", children: " + Children(tagged.Values) + ")";
            case WireUnion union: return prefix + "Union, children: " + Children(union.Values) + ")";
            case WireObject body:
                return prefix + (body.IndexValue == null ? "Object" : "Map, children: " + Children(new[] { body.IndexValue })) +
                    ", properties: new global::Shalimar.MutationSchemaProperty[] { " + string.Join(", ", body.Properties.Select(p => "new global::Shalimar.MutationSchemaProperty(" + TypeContractCompiler.Quote(p.Name) + ", " + Node(p.Type, token) + ", " + (p.Optional ? "true" : "false") + ")")) + " })";
            default: throw new InvalidOperationException("Input schemas cannot contain unsupported wire intersections.");
        }
    }
}
