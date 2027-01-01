using System.Threading;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shalimar.SourceGenerator;

/// <summary>Resolves endpoint contracts from symbols and their receiver expressions. Never invents a route.</summary>
internal static partial class RouteContractCompiler
{
    private static readonly DiagnosticDescriptor InvalidContract = new(
        "SHALIMAR101", "Route contract cannot be generated", "{0}", "Shalimar.Contracts",
        DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static bool TryCompile(GeneratorSyntaxContext context, Action<Diagnostic> report, out ComponentContract? contract, CancellationToken cancellationToken = default)
    {
        var session = new RouteCompilationSession(context.SemanticModel.Compilation, cancellationToken);
        return session.TryCompile((InvocationExpressionSyntax)context.Node, report, out contract);
    }

    internal static bool TryCompile(SemanticModel model, InvocationExpressionSyntax invocation, Resolver resolver,
        Action<Diagnostic> report, out ComponentContract? contract, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        contract = null;
        var method = model.GetSymbolInfo(invocation, cancellationToken).Symbol as IMethodSymbol;
        if (method?.ContainingType.ToDisplayString() != "Shalimar.RouteBuilderExtensions" ||
            method.Name != "AsComponent" || method.TypeArguments.Length != 1) return false;

        try
        {
            if (invocation.Ancestors().Any(n => n is IfStatementSyntax || n is SwitchStatementSyntax ||
                    n is SwitchExpressionArmSyntax || n is ConditionalExpressionSyntax || n is ForStatementSyntax ||
                    n is ForEachStatementSyntax || n is ForEachVariableStatementSyntax || n is WhileStatementSyntax || n is DoStatementSyntax))
                throw new ContractException("Component routes cannot be registered conditionally or inside loops. Declare a static endpoint contract and enforce access through ASP.NET authorization policies.");
            // Include metadata chained after AsComponent, as well as metadata before it.
            InvocationExpressionSyntax outer = invocation;
            while (outer.Parent is MemberAccessExpressionSyntax access && access.Expression == outer &&
                   access.Parent is InvocationExpressionSyntax next)
                outer = next;
            var route = resolver.Endpoint(outer);
            var parsed = Parse(route.Path, cancellationToken);
            var props = method.TypeArguments[0];
            var feature = props.Name.EndsWith("Props", StringComparison.Ordinal) ? props.Name.Substring(0, props.Name.Length - 5) : props.Name;
            var jsx = route.Jsx ?? "Features/" + feature + "/route.tsx";
            if (jsx.Length == 0 || jsx.StartsWith("/", StringComparison.Ordinal) || jsx.Contains("\\") || jsx.Split('/').Any(s => s == "..") || !jsx.EndsWith(".tsx", StringComparison.Ordinal))
                throw new ContractException("Component file must be a project-relative .tsx path without '..' segments.");
            contract = new ComponentContract(props, invocation.GetLocation(), route.Path, parsed.ClientPath, jsx, parsed.Segments, parsed.Parameters);
            return true;
        }
        catch (ContractException ex)
        {
            report(Diagnostic.Create(InvalidContract, invocation.GetLocation(), ex.Message));
            return false;
        }
    }

    internal sealed class Resolver
    {
        private readonly SemanticModel _model;
        private readonly HashSet<ISymbol> _visiting = new(SymbolEqualityComparer.Default);
        private readonly CancellationToken _token;
        private Dictionary<string, List<IdentifierNameSyntax>>? _uses;
        private readonly Dictionary<string, Dictionary<ISymbol, List<IdentifierNameSyntax>>> _boundUses = new(StringComparer.Ordinal);
        private readonly Dictionary<ISymbol, object> _groups = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<ISymbol, object> _mutationGroups = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<ISymbol, object> _endpoints = new(SymbolEqualityComparer.Default);
        internal Resolver(SemanticModel model, CancellationToken token) { _model = model; _token = token; }

        private IEnumerable<IdentifierNameSyntax> Uses(ILocalSymbol local)
        {
            if (_uses == null)
            {
                var uses = new Dictionary<string, List<IdentifierNameSyntax>>(StringComparer.Ordinal);
                foreach (var node in _model.SyntaxTree.GetRoot(_token).DescendantNodes())
                {
                    _token.ThrowIfCancellationRequested();
                    if (node is not IdentifierNameSyntax identifier) continue;
                    var key = identifier.Identifier.ValueText;
                    if (!uses.TryGetValue(key, out var entries)) uses.Add(key, entries = new List<IdentifierNameSyntax>());
                    entries.Add(identifier);
                }
                _uses = uses;
            }
            if (!_boundUses.TryGetValue(local.Name, out var bound))
            {
                bound = new Dictionary<ISymbol, List<IdentifierNameSyntax>>(SymbolEqualityComparer.Default);
                if (_uses.TryGetValue(local.Name, out var occurrences))
                    foreach (var occurrence in occurrences)
                    {
                        _token.ThrowIfCancellationRequested();
                        if (_model.GetSymbolInfo(occurrence, _token).Symbol is not ILocalSymbol symbol) continue;
                        if (!bound.TryGetValue(symbol, out var entries)) bound.Add(symbol, entries = new List<IdentifierNameSyntax>());
                        entries.Add(occurrence);
                    }
                _boundUses.Add(local.Name, bound);
            }
            return bound.TryGetValue(local, out var result) ? result : Enumerable.Empty<IdentifierNameSyntax>();
        }

        internal EndpointInfo Endpoint(ExpressionSyntax expression)
        {
            _token.ThrowIfCancellationRequested();
            expression = Unwrap(expression);
            if (expression is IdentifierNameSyntax identifier)
                return ResolveLocal(identifier, Endpoint, isGroup: false);
            if (expression is not InvocationExpressionSyntax invocation || invocation.Expression is not MemberAccessExpressionSyntax member)
                throw new ContractException("Use a directly resolvable MapGet(...).AsComponent<T>() endpoint; the endpoint receiver cannot be resolved statically.");
            var method = _model.GetSymbolInfo(invocation, _token).Symbol as IMethodSymbol;
            if (method is null) throw new ContractException("The endpoint method could not be resolved. Fix C# compilation errors before generating contracts.");
            RejectExplicitOrder(method);
            if (IsAspNet(method) && method.Name.StartsWith("Map", StringComparison.Ordinal) && method.Name != "MapGroup")
            {
                if (method.Name != "MapGet") throw new ContractException("Component routes must use MapGet. Use a separate endpoint for mutations.");
                var path = ConstantArgument(invocation, method, "pattern");
                if (!path.StartsWith("/", StringComparison.Ordinal)) throw new ContractException("Component route patterns must start with '/'.");
                var prefix = Prefix(member.Expression);
                return new EndpointInfo(Join(prefix, path), null);
            }
            if (method.ContainingType.ToDisplayString() == "Shalimar.RouteBuilderExtensions")
            {
                var endpoint = Endpoint(member.Expression);
                if (method.Name == "WithJsxFile")
                {
                    if (endpoint.Jsx != null) throw new ContractException("A component route must have only one WithJsxFile declaration.");
                    return new EndpointInfo(endpoint.Path, ConstantArgument(invocation, method, "path"));
                }
                if (method.Name == "AsComponent") return endpoint;
            }
            if (IsAspNet(method) && method.Name.StartsWith("With", StringComparison.Ordinal) ||
                IsAspNet(method) &&
                (method.Name == "RequireAuthorization" || method.Name == "AllowAnonymous" || method.Name == "RequireCors" || method.Name == "RequireRateLimiting" || method.Name == "DisableRateLimiting"))
                return Endpoint(member.Expression);
            throw new ContractException($"Cannot prove the route through '{method.ToDisplayString()}'. Keep component endpoint declarations directly traceable to MapGet.");
        }

        internal void RejectMutationMetadata(ExpressionSyntax expression)
        {
            _token.ThrowIfCancellationRequested();
            expression = Unwrap(expression);
            if (expression is InvocationExpressionSyntax invocation && invocation.Expression is MemberAccessExpressionSyntax member)
            {
                var method = _model.GetSymbolInfo(invocation, _token).Symbol as IMethodSymbol;
                if (method?.Name == "WithMetadata") throw new ContractException("Arbitrary WithMetadata can change mutation HTTP methods or binding policy; use supported named ASP.NET conventions.");
                RejectMutationMetadata(member.Expression);
            }
            else if (expression is IdentifierNameSyntax identifier && _model.GetSymbolInfo(identifier, _token).Symbol is ILocalSymbol local &&
                local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(_token) is VariableDeclaratorSyntax { Initializer: { } initializer })
            {
                // Prefix has already verified this local graph is non-cyclic and cannot escape.
                if (_model.GetTypeInfo(identifier, _token).Type?.ToDisplayString() != "Microsoft.AspNetCore.Builder.WebApplication")
                    RejectMutationMetadata(initializer.Value);
            }
        }

        internal string Prefix(ExpressionSyntax expression) => Prefix(expression, mutation: false);
        internal string MutationPrefix(ExpressionSyntax expression) => Prefix(expression, mutation: true);

        private string Prefix(ExpressionSyntax expression, bool mutation)
        {
            _token.ThrowIfCancellationRequested();
            expression = Unwrap(expression);
            var type = _model.GetTypeInfo(expression, _token).Type;
            if (type?.ToDisplayString() == "Microsoft.AspNetCore.Builder.WebApplication") return "";
            if (expression is IdentifierNameSyntax identifier) return ResolveLocal(identifier, receiver => Prefix(receiver, mutation), isGroup: true, mutationGroup: mutation);
            if (expression is InvocationExpressionSyntax invocation && invocation.Expression is MemberAccessExpressionSyntax member)
            {
                var method = _model.GetSymbolInfo(invocation, _token).Symbol as IMethodSymbol;
                RejectExplicitOrder(method);
                if (method != null && IsAspNet(method) && method.Name == "MapGroup")
                {
                    var prefix = ConstantArgument(invocation, method, "prefix");
                    if (prefix.Length != 0 && !prefix.StartsWith("/", StringComparison.Ordinal))
                        throw new ContractException("Route group prefixes must be empty or start with '/'.");
                    return Join(Prefix(member.Expression, mutation), prefix);
                }
                if (method != null && (IsAspNet(method) && (method.Name.StartsWith("With", StringComparison.Ordinal) || method.Name.StartsWith("Require", StringComparison.Ordinal) || method.Name == "AllowAnonymous") || mutation && IsAdditionalMutationConvention(method)))
                    return Prefix(member.Expression, mutation);
            }
            throw new ContractException("The route group prefix cannot be resolved. Declare groups from WebApplication with constant MapGroup prefixes and non-reassigned local variables.");
        }

        private T ResolveLocal<T>(IdentifierNameSyntax identifier, Func<ExpressionSyntax, T> resolve, bool isGroup, bool mutationGroup = false)
        {
            _token.ThrowIfCancellationRequested();
            var symbol = _model.GetSymbolInfo(identifier, _token).Symbol;
            var cache = isGroup ? mutationGroup ? _mutationGroups : _groups : _endpoints;
            if (symbol != null && cache.TryGetValue(symbol, out var cached))
            {
                if (cached is ContractException error) throw error;
                return (T)cached;
            }
            if (symbol is not ILocalSymbol local || local.DeclaringSyntaxReferences.Length != 1 || !_visiting.Add(symbol))
                throw new ContractException($"Cannot resolve route receiver '{identifier}'. Use a non-reassigned local with a directly resolvable initializer.");
            try
            {
                var syntax = local.DeclaringSyntaxReferences[0].GetSyntax(_token);
                if (syntax is not VariableDeclaratorSyntax declaration || declaration.Initializer == null || syntax.SyntaxTree != _model.SyntaxTree)
                    throw new ContractException($"Route receiver '{identifier}' has no resolvable local initializer.");
                foreach (var use in Uses(local))
                {
                    _token.ThrowIfCancellationRequested();
                    if (use.Ancestors().OfType<AssignmentExpressionSyntax>().Any(assignment => assignment.Left.Span.Contains(use.Span)) ||
                        use.Parent is ArgumentSyntax argument && !argument.RefKindKeyword.IsKind(SyntaxKind.None))
                        throw new ContractException($"Route receiver '{identifier}' is reassigned or passed by reference; its contract is ambiguous.");
                    if (use.Parent is MemberAccessExpressionSyntax access && access.Expression == use && access.Parent is InvocationExpressionSyntax call)
                    {
                        var called = _model.GetSymbolInfo(call, _token).Symbol as IMethodSymbol;
                        if (isGroup && called != null && (IsAspNet(called) && (called.Name == "MapGet" || called.Name == "MapGroup") || called.Name == "MapMutation" && called.ContainingType.ToDisplayString() == "Shalimar.MutationExtensions")) continue;
                        if (mutationGroup && called != null && IsAdditionalMutationConvention(called))
                        {
                            var conventionCall = call;
                            while (true)
                            {
                                var convention = _model.GetSymbolInfo(conventionCall, _token).Symbol as IMethodSymbol;
                                var mutationRegistration = convention?.Name == "MapMutation" && convention.ContainingType.ToDisplayString() == "Shalimar.MutationExtensions";
                                if (convention == null || !IsMutationConvention(convention) && !mutationRegistration || convention.Name is "WithMetadata" or "WithOrder")
                                    throw new ContractException("Detached mutation group filters and cache conventions cannot chain arbitrary metadata or unknown extensions.");
                                var conventionResult = OutwardParentheses(conventionCall);
                                if (conventionResult.Parent is not MemberAccessExpressionSyntax nextAccess || nextAccess.Expression != conventionResult || nextAccess.Parent is not InvocationExpressionSyntax nextCall) break;
                                conventionCall = nextCall;
                            }
                            if (OutwardParentheses(conventionCall).Parent is not ExpressionStatementSyntax)
                                throw new ContractException("Detached mutation group conventions must not return or alias the retained builder.");
                            continue;
                        }
                        if (!isGroup)
                        {
                            // Endpoint conventions are understood only when they are in the same chain as the marker.
                            var outer = call;
                            while (outer.Parent is MemberAccessExpressionSyntax nextAccess && nextAccess.Expression == outer && nextAccess.Parent is InvocationExpressionSyntax nextCall) outer = nextCall;
                            if (outer.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().Any(candidate =>
                                _model.GetSymbolInfo(candidate, _token).Symbol is IMethodSymbol candidateMethod && candidateMethod.Name == "AsComponent" &&
                                candidateMethod.ContainingType.ToDisplayString() == "Shalimar.RouteBuilderExtensions")) continue;
                        }
                    }
                    throw new ContractException($"Route receiver '{identifier}' escapes its declaration chain or has detached conventions. Keep endpoint metadata in the AsComponent chain and group conventions in the MapGroup initializer.");
                }
                var result = resolve(declaration.Initializer.Value);
                cache[symbol] = result!;
                return result;
            }
            catch (ContractException error) { cache[symbol] = error; throw; }
            finally { _visiting.Remove(symbol); }
        }

        internal string ConstantArgument(InvocationExpressionSyntax invocation, IMethodSymbol method, string parameter)
        {
            var parameterIndex = -1;
            for (var i = 0; i < method.Parameters.Length; i++) if (method.Parameters[i].Name == parameter) parameterIndex = i;
            // Roslyn may return either a reduced or an unreduced extension symbol.
            if (method.IsExtensionMethod && method.ReducedFrom == null && method.Parameters.Length > invocation.ArgumentList.Arguments.Count && parameterIndex > 0)
                parameterIndex--;
            ArgumentSyntax? argument = invocation.ArgumentList.Arguments.FirstOrDefault(a => a.NameColon?.Name.Identifier.ValueText == parameter);
            if (argument == null && parameterIndex >= 0 && parameterIndex < invocation.ArgumentList.Arguments.Count)
                argument = invocation.ArgumentList.Arguments[parameterIndex];
            var value = argument == null ? default : _model.GetConstantValue(argument.Expression, _token);
            if (!value.HasValue || value.Value is not string text)
                throw new ContractException($"The '{parameter}' argument must be a compile-time constant string. Runtime route values cannot produce a trustworthy client contract.");
            return text;
        }
        internal static bool IsMutationConvention(IMethodSymbol method) => IsAspNetConvention(method) || IsAdditionalMutationConvention(method);

        private static bool IsAdditionalMutationConvention(IMethodSymbol method) =>
            method.ContainingAssembly.Name == "Microsoft.AspNetCore.Routing" &&
            method.ContainingType.ToDisplayString() == "Microsoft.AspNetCore.Http.EndpointFilterExtensions" &&
            method.Name is "AddEndpointFilter" or "AddEndpointFilterFactory" ||
            method.ContainingAssembly.Name == "Microsoft.AspNetCore.OutputCaching" &&
            method.ContainingType.ToDisplayString() == "Microsoft.Extensions.DependencyInjection.OutputCacheConventionBuilderExtensions" &&
            method.Name == "CacheOutput";

        internal static bool IsAspNetConvention(IMethodSymbol method) => IsAspNet(method) && (method.Name.StartsWith("With", StringComparison.Ordinal) || method.Name.StartsWith("Require", StringComparison.Ordinal) || method.Name is "AllowAnonymous" or "DisableRateLimiting");

        private static void RejectExplicitOrder(IMethodSymbol? method)
        {
            if (method != null && IsAspNet(method) && method.Name == "WithOrder")
                throw new ContractException("Explicit WithOrder is not supported for component endpoints or groups: ASP.NET endpoint order cannot be represented by the client router. Remove WithOrder and use the verified default route precedence.");
        }

        private static bool IsAspNet(IMethodSymbol method) => method.ContainingNamespace.ToDisplayString() == "Microsoft.AspNetCore.Builder" && method.ContainingAssembly.Name.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal);
        private static ExpressionSyntax Unwrap(ExpressionSyntax expression) => expression is ParenthesizedExpressionSyntax p ? Unwrap(p.Expression) : expression;
    }

    private static string Join(string prefix, string path) => prefix.Length == 0 ? path : path.Length == 0 || path == "/" ? prefix.TrimEnd('/') + path : prefix.TrimEnd('/') + "/" + path.TrimStart('/');

    private static ParsedRoute Parse(string path, CancellationToken cancellationToken)
    {
        if (path.Length == 0 || path[0] != '/' || path.Contains("//") || path.Any(char.IsControl) || path.IndexOfAny(new[] { '#', '\\', '\r', '\n' }) >= 0)
            throw new ContractException("Route patterns must be absolute paths without empty segments, fragments, or backslashes.");
        var segments = ImmutableArray.CreateBuilder<RouteSegment>();
        var parameters = ImmutableArray.CreateBuilder<RouteParameter>();
        var client = new List<string>();
        var parts = path.Trim('/').Split('/');
        if (path == "/") return new ParsedRoute("/", segments.ToImmutable(), parameters.ToImmutable());
        for (var i = 0; i < parts.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var part = parts[i];
            if (!part.Contains("{") && !part.Contains("}"))
            {
                if (part.IndexOfAny(new[] { '?', '$', '%', ' ' }) >= 0 || part == "." || part == "..")
                    throw new ContractException($"Route segment '{part}' cannot be represented faithfully in the client router.");
                segments.Add(new RouteSegment(part, null)); client.Add(part); continue;
            }
            if (!part.StartsWith("{", StringComparison.Ordinal) || !part.EndsWith("}", StringComparison.Ordinal) || part.Count(c => c == '{') != 1 || part.Count(c => c == '}') != 1)
                throw new ContractException($"Complex route segment '{part}' is not supported. Use whole-segment parameters.");
            var body = part.Substring(1, part.Length - 2);
            var catchAll = body.StartsWith("**", StringComparison.Ordinal) ? 2 : body.StartsWith("*", StringComparison.Ordinal) ? 1 : 0;
            body = body.Substring(catchAll);
            var optional = body.EndsWith("?", StringComparison.Ordinal);
            if (optional) body = body.Substring(0, body.Length - 1);
            string? defaultValue = null;
            var equal = body.IndexOf('=');
            if (equal >= 0 && optional) throw new ContractException("A route parameter cannot combine a default and an optional marker.");
            if (equal >= 0) { defaultValue = body.Substring(equal + 1); body = body.Substring(0, equal); optional = true; }
            var colon = body.IndexOf(':');
            var name = colon < 0 ? body : body.Substring(0, colon);
            var constraint = colon < 0 ? "" : body.Substring(colon + 1);
            if (!SyntaxFacts.IsValidIdentifier(name) || name.StartsWith("@", StringComparison.Ordinal))
                throw new ContractException($"Route parameter '{name}' must be a valid non-keyword identifier for generated contracts.");
            if (parameters.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new ContractException($"Route parameter '{name}' is declared more than once.");
            if ((optional || catchAll != 0) && i != parts.Length - 1)
                throw new ContractException($"Optional, defaulted, and catch-all parameters must be the last route segment: '{name}'.");
            if (catchAll != 0 && (constraint.Length != 0 || defaultValue != null || optional))
                throw new ContractException($"Catch-all parameter '{name}' cannot also have a constraint, optional marker, or default.");
            var kind = ConstraintKind(constraint);
            if (defaultValue != null) ValidateDefault(defaultValue, kind);
            var parameter = new RouteParameter(name, kind, optional || catchAll != 0, defaultValue, catchAll);
            parameters.Add(parameter); segments.Add(new RouteSegment(null, parameter));
            client.Add(catchAll != 0 ? "$" : optional ? "{-$" + name + "}" : "$" + name);
        }
        return new ParsedRoute("/" + string.Join("/", client), segments.ToImmutable(), parameters.ToImmutable());
    }

    private static string ConstraintKind(string constraint)
    {
        if (RouteParameterRules.IsSupported(constraint)) return constraint;
        throw new ContractException($"Route constraint '{constraint}' has no verified client contract. Supported constraints: {RouteParameterRules.SupportedNames}; custom or composite constraints require explicit support.");
    }

    private static void ValidateDefault(string value, string kind)
    {
        var valid = kind switch
        {
            "int" => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            "long" => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            "bool" => bool.TryParse(value, out _),
            "guid" => Guid.TryParse(value, out _),
            "decimal" => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
            "double" or "float" => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && !double.IsInfinity(number) && !double.IsNaN(number),
            "alpha" => value.Length > 0 && value.All(c => c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z'),
            _ => value.Length > 0
        };
        if (!valid) throw new ContractException($"Default value '{value}' does not satisfy the '{kind}' route constraint.");
    }

    private sealed class ContractException : Exception { internal ContractException(string message) : base(message) { } }
    internal sealed class EndpointInfo
    {
        internal string Path { get; }
        internal string? Jsx { get; }
        internal EndpointInfo(string path, string? jsx) { Path = path; Jsx = jsx; }
    }
    private sealed class ParsedRoute
    {
        internal string ClientPath { get; }
        internal ImmutableArray<RouteSegment> Segments { get; }
        internal ImmutableArray<RouteParameter> Parameters { get; }
        internal ParsedRoute(string clientPath, ImmutableArray<RouteSegment> segments, ImmutableArray<RouteParameter> parameters) { ClientPath = clientPath; Segments = segments; Parameters = parameters; }
    }
}

internal sealed class ComponentContract
{
    internal ITypeSymbol PropsType { get; }
    internal Location Location { get; }
    internal string Path { get; }
    internal string ClientPath { get; }
    internal string JsxFile { get; }
    internal ImmutableArray<RouteSegment> Segments { get; }
    internal ImmutableArray<RouteParameter> Parameters { get; }
    internal ComponentContract(ITypeSymbol propsType, Location location, string path, string clientPath, string jsxFile, ImmutableArray<RouteSegment> segments, ImmutableArray<RouteParameter> parameters)
    { PropsType = propsType; Location = location; Path = path; ClientPath = clientPath; JsxFile = jsxFile; Segments = segments; Parameters = parameters; }
}

internal sealed class RouteSegment
{
    internal string? Literal { get; }
    internal RouteParameter? Parameter { get; }
    internal RouteSegment(string? literal, RouteParameter? parameter) { Literal = literal; Parameter = parameter; }
}

internal sealed class RouteParameter
{
    internal string Name { get; }
    internal string Kind { get; }
    internal bool Optional { get; }
    internal string? Default { get; }
    internal int CatchAll { get; }
    internal RouteParameterRule Rule => RouteParameterRules.Get(Kind);
    internal string TypeScriptType => Rule.TypeScriptType;
    internal string CSharpType => Rule.CSharpType;
    internal RouteParameter(string name, string kind, bool optional, string? defaultValue, int catchAll) { Name = name; Kind = kind; Optional = optional; Default = defaultValue; CatchAll = catchAll; }
}
