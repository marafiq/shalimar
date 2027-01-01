using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shalimar.SourceGenerator;

/// <summary>Resolves endpoint contracts from symbols and their receiver expressions. Never invents a route.</summary>
internal static class RouteContractCompiler
{
    private static readonly DiagnosticDescriptor InvalidContract = new(
        "SHALIMAR101", "Route contract cannot be generated", "{0}", "Shalimar.Contracts",
        DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static bool TryCompile(GeneratorSyntaxContext context, Action<Diagnostic> report, out ComponentContract? contract)
    {
        contract = null;
        if (context.Node is not InvocationExpressionSyntax invocation) return false;
        var method = context.SemanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        if (method?.ContainingType.ToDisplayString() != "Shalimar.RouteBuilderExtensions" ||
            method.Name != "AsComponent" || method.TypeArguments.Length != 1) return false;

        var resolver = new Resolver(context.SemanticModel);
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
            var parsed = Parse(route.Path);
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

    private sealed class Resolver
    {
        private readonly SemanticModel _model;
        private readonly HashSet<ISymbol> _visiting = new(SymbolEqualityComparer.Default);
        internal Resolver(SemanticModel model) => _model = model;

        internal EndpointInfo Endpoint(ExpressionSyntax expression)
        {
            expression = Unwrap(expression);
            if (expression is IdentifierNameSyntax identifier)
                return ResolveLocal(identifier, Endpoint, isGroup: false);
            if (expression is not InvocationExpressionSyntax invocation || invocation.Expression is not MemberAccessExpressionSyntax member)
                throw new ContractException("Use a directly resolvable MapGet(...).AsComponent<T>() endpoint; the endpoint receiver cannot be resolved statically.");
            var method = _model.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
            if (method is null) throw new ContractException("The endpoint method could not be resolved. Fix C# compilation errors before generating contracts.");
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

        private string Prefix(ExpressionSyntax expression)
        {
            expression = Unwrap(expression);
            var type = _model.GetTypeInfo(expression).Type;
            if (type?.ToDisplayString() == "Microsoft.AspNetCore.Builder.WebApplication") return "";
            if (expression is IdentifierNameSyntax identifier) return ResolveLocal(identifier, Prefix, isGroup: true);
            if (expression is InvocationExpressionSyntax invocation && invocation.Expression is MemberAccessExpressionSyntax member)
            {
                var method = _model.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
                if (method != null && IsAspNet(method) && method.Name == "MapGroup")
                {
                    var prefix = ConstantArgument(invocation, method, "prefix");
                    if (prefix.Length != 0 && !prefix.StartsWith("/", StringComparison.Ordinal))
                        throw new ContractException("Route group prefixes must be empty or start with '/'.");
                    return Join(Prefix(member.Expression), prefix);
                }
                if (method != null && IsAspNet(method) && (method.Name.StartsWith("With", StringComparison.Ordinal) || method.Name.StartsWith("Require", StringComparison.Ordinal) || method.Name == "AllowAnonymous"))
                    return Prefix(member.Expression);
            }
            throw new ContractException("The route group prefix cannot be resolved. Declare groups from WebApplication with constant MapGroup prefixes and non-reassigned local variables.");
        }

        private T ResolveLocal<T>(IdentifierNameSyntax identifier, Func<ExpressionSyntax, T> resolve, bool isGroup)
        {
            var symbol = _model.GetSymbolInfo(identifier).Symbol;
            if (symbol is not ILocalSymbol local || local.DeclaringSyntaxReferences.Length != 1 || !_visiting.Add(symbol))
                throw new ContractException($"Cannot resolve route receiver '{identifier}'. Use a non-reassigned local with a directly resolvable initializer.");
            try
            {
                var syntax = local.DeclaringSyntaxReferences[0].GetSyntax();
                if (syntax is not VariableDeclaratorSyntax declaration || declaration.Initializer == null || syntax.SyntaxTree != _model.SyntaxTree)
                    throw new ContractException($"Route receiver '{identifier}' has no resolvable local initializer.");
                foreach (var use in _model.SyntaxTree.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>())
                {
                    if (!SymbolEqualityComparer.Default.Equals(_model.GetSymbolInfo(use).Symbol, symbol)) continue;
                    if (use.Ancestors().OfType<AssignmentExpressionSyntax>().Any(assignment => assignment.Left.Span.Contains(use.Span)) ||
                        use.Parent is ArgumentSyntax argument && !argument.RefKindKeyword.IsKind(SyntaxKind.None))
                        throw new ContractException($"Route receiver '{identifier}' is reassigned or passed by reference; its contract is ambiguous.");
                    if (use.Parent is MemberAccessExpressionSyntax access && access.Expression == use && access.Parent is InvocationExpressionSyntax call)
                    {
                        var called = _model.GetSymbolInfo(call).Symbol as IMethodSymbol;
                        if (isGroup && called != null && IsAspNet(called) && (called.Name == "MapGet" || called.Name == "MapGroup")) continue;
                        if (!isGroup)
                        {
                            // Endpoint conventions are understood only when they are in the same chain as the marker.
                            var outer = call;
                            while (outer.Parent is MemberAccessExpressionSyntax nextAccess && nextAccess.Expression == outer && nextAccess.Parent is InvocationExpressionSyntax nextCall) outer = nextCall;
                            if (outer.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().Any(candidate =>
                                _model.GetSymbolInfo(candidate).Symbol is IMethodSymbol candidateMethod && candidateMethod.Name == "AsComponent" &&
                                candidateMethod.ContainingType.ToDisplayString() == "Shalimar.RouteBuilderExtensions")) continue;
                        }
                    }
                    throw new ContractException($"Route receiver '{identifier}' escapes its declaration chain or has detached conventions. Keep endpoint metadata in the AsComponent chain and group conventions in the MapGroup initializer.");
                }
                return resolve(declaration.Initializer.Value);
            }
            finally { _visiting.Remove(symbol); }
        }

        private string ConstantArgument(InvocationExpressionSyntax invocation, IMethodSymbol method, string parameter)
        {
            var parameterIndex = -1;
            for (var i = 0; i < method.Parameters.Length; i++) if (method.Parameters[i].Name == parameter) parameterIndex = i;
            // Roslyn may return either a reduced or an unreduced extension symbol.
            if (method.IsExtensionMethod && method.ReducedFrom == null && method.Parameters.Length > invocation.ArgumentList.Arguments.Count && parameterIndex > 0)
                parameterIndex--;
            ArgumentSyntax? argument = invocation.ArgumentList.Arguments.FirstOrDefault(a => a.NameColon?.Name.Identifier.ValueText == parameter);
            if (argument == null && parameterIndex >= 0 && parameterIndex < invocation.ArgumentList.Arguments.Count)
                argument = invocation.ArgumentList.Arguments[parameterIndex];
            var value = argument == null ? default : _model.GetConstantValue(argument.Expression);
            if (!value.HasValue || value.Value is not string text)
                throw new ContractException($"The '{parameter}' argument must be a compile-time constant string. Runtime route values cannot produce a trustworthy client contract.");
            return text;
        }
        private static bool IsAspNet(IMethodSymbol method) => method.ContainingNamespace.ToDisplayString() == "Microsoft.AspNetCore.Builder" && method.ContainingAssembly.Name.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal);
        private static ExpressionSyntax Unwrap(ExpressionSyntax expression) => expression is ParenthesizedExpressionSyntax p ? Unwrap(p.Expression) : expression;
    }

    private static string Join(string prefix, string path) => prefix.Length == 0 ? path : path.Length == 0 || path == "/" ? prefix.TrimEnd('/') + path : prefix.TrimEnd('/') + "/" + path.TrimStart('/');

    private static ParsedRoute Parse(string path)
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
        switch (constraint)
        {
            case "": case "int": case "long": case "bool": case "guid": case "double": case "float": case "decimal": case "alpha": return constraint;
            default: throw new ContractException($"Route constraint '{constraint}' has no verified client contract. Supported constraints: int, long, bool, guid, double, float, decimal, alpha; custom or composite constraints require explicit support.");
        }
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

    // JSON escapes form a shared subset of C# and JavaScript string literals.
    internal static string Quote(string value)
    {
        var result = new StringBuilder("\"");
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c == '"' || c == '\\') result.Append('\\').Append(c);
            else if (c < 0x20 || c == '\u2028' || c == '\u2029' || char.IsSurrogate(c) || c == '/' && i > 0 && value[i - 1] == '*')
                result.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else result.Append(c);
        }
        return result.Append('"').ToString();
    }

    internal static string EmitTypeScriptHelper(ComponentContract contract, string memberName)
    {
        if (contract.Parameters.Length == 0) return "[" + Quote(memberName) + "]: () => " + Quote(contract.Path) + " as const,";
        var sb = new StringBuilder();
        var optionalParameters = contract.Parameters.All(p => p.Optional);
        sb.Append("[").Append(Quote(memberName)).Append(optionalParameters ? "]: (params?: { " : "]: (params: { ");
        foreach (var p in contract.Parameters) sb.Append(Quote(p.Name)).Append(p.Optional ? "?: " : ": ").Append(p.TypeScriptType).Append("; ");
        sb.AppendLine("}): string => {");
        sb.AppendLine("    const segments: string[] = [];");
        foreach (var segment in contract.Segments)
        {
            if (segment.Parameter == null) { sb.Append("    segments.push(").Append(Quote(segment.Literal!)).AppendLine(");"); continue; }
            var p = segment.Parameter;
            var access = "params[" + Quote(p.Name) + "]";
            sb.Append("    if (params !== undefined && Object.prototype.hasOwnProperty.call(params, ").Append(Quote(p.Name)).Append(") && ").Append(access).AppendLine(" !== undefined) {");
            sb.Append("      const value = ").Append(access).AppendLine(";");
            sb.Append("      ").AppendLine(TypeScriptValidation(p));
            if (p.Kind == "decimal")
            {
                sb.AppendLine("      const [whole, rawFraction = ''] = value.replace(/^-/, '').split('.');");
                sb.AppendLine("      const fraction = rawFraction.replace(/0+$/, '');");
                sb.AppendLine("      if (fraction.length > 28 || BigInt(whole + fraction) > 79228162514264337593543950335n) throw new RangeError('Decimal route parameter exceeds .NET decimal precision or range.');");
            }
            if (p.TypeScriptType == "string")
                {
                sb.AppendLine("      if (value.split('/').some(v => v === '.' || v === '..')) throw new TypeError('Dot segments are not valid route parameter values.');");
                sb.AppendLine("      if (/[\\u0000-\\u001f\\u007f-\\u009f]/.test(value)) throw new TypeError('Control characters are not valid route parameter values.');");
                }
            if (p.CatchAll == 2)
                sb.AppendLine("      if (value.startsWith('/')) throw new TypeError('Catch-all values must not start with a slash.');");
            sb.Append("      segments.push(");
            if (p.CatchAll == 2) sb.Append("String(value).split('/').map(v => encodeURIComponent(v).replace(/[!'()*]/g, c => '%' + c.charCodeAt(0).toString(16).toUpperCase())).join('/')");
            else sb.Append("encodeURIComponent(String(value)).replace(/[!'()*]/g, c => '%' + c.charCodeAt(0).toString(16).toUpperCase())");
            sb.AppendLine(");");
            sb.AppendLine("    }");
            if (!p.Optional) sb.Append("    else { throw new TypeError(").Append(Quote("Missing route parameter '" + p.Name + "'.")).AppendLine("); }");
        }
        sb.AppendLine("    return '/' + segments.join('/')" + (contract.Path.EndsWith("/", StringComparison.Ordinal) ? " + (segments.length > 0 ? '/' : '')" : "") + ";");
        sb.Append("  },");
        return sb.ToString();
    }

    private static string TypeScriptValidation(RouteParameter p)
    {
        var condition = p.Kind switch
        {
            "int" => "typeof value !== 'number' || !Number.isInteger(value) || value < -2147483648 || value > 2147483647",
            "long" => "typeof value !== 'bigint' || value < -9223372036854775808n || value > 9223372036854775807n",
            "bool" => "typeof value !== 'boolean'",
            "guid" => "typeof value !== 'string' || value.length !== 36 || !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)",
            "double" => "typeof value !== 'number' || !Number.isFinite(value)",
            "float" => "typeof value !== 'number' || !Number.isFinite(value) || !Number.isFinite(Math.fround(value))",
            "decimal" => "typeof value !== 'string' || !/^-?(?:0|[1-9][0-9]*)(?:\\.[0-9]+)?$/.test(value) || /\\s/.test(value)",
            "alpha" => "typeof value !== 'string' || value.length === 0 || /[^a-z]/i.test(value)",
            _ => "typeof value !== 'string' || value.length === 0"
        };
        return "if (" + condition + ") throw new TypeError(" + Quote("Invalid route parameter '" + p.Name + "' (" + (p.Kind.Length == 0 ? "string" : p.Kind) + ").") + ");";
    }

    internal static string EmitCSharpHelper(ComponentContract contract, string memberName)
    {
        if (contract.Parameters.Length == 0) return "public static string @" + memberName + " => " + Quote(contract.Path) + ";";
        var sb = new StringBuilder();
        var segmentsName = "__shalimarSegments";
        while (contract.Parameters.Any(p => p.Name == segmentsName)) segmentsName += "_";
        var lambdaName = "__shalimarPart";
        while (contract.Parameters.Any(p => p.Name == lambdaName)) lambdaName += "_";
        sb.Append("public static string @").Append(memberName).Append('(');
        sb.Append(string.Join(", ", contract.Parameters.Select(p => p.CSharpType + (p.Optional ? "?" : "") + " @" + p.Name + (p.Optional ? " = null" : ""))));
        sb.AppendLine(") {");
        sb.Append("    var ").Append(segmentsName).AppendLine(" = new global::System.Collections.Generic.List<string>();");
        foreach (var segment in contract.Segments)
        {
            if (segment.Parameter == null) { sb.Append("    ").Append(segmentsName).Append(".Add(").Append(Quote(segment.Literal!)).AppendLine(");"); continue; }
            var p = segment.Parameter;
            var value = "@" + p.Name;
            if (p.Optional) sb.Append("    if (").Append(value).AppendLine(" != null) {");
            if (p.CSharpType == "string")
                sb.Append("    if (global::System.String.IsNullOrEmpty(").Append(value).Append(")) throw new global::System.ArgumentException(\"Route parameter cannot be empty.\", ").Append(Quote(p.Name)).AppendLine(");");
            if (p.CSharpType == "string")
            {
                sb.Append("    if (global::System.Array.Exists(").Append(value).Append("!.ToCharArray(), global::System.Char.IsControl)) throw new global::System.ArgumentException(\"Control characters are not valid route parameter values.\", ").Append(Quote(p.Name)).AppendLine(");");
                sb.Append("    new global::System.Text.UnicodeEncoding(false, false, true).GetByteCount(").Append(value).AppendLine("!);");
                sb.Append("    if (global::System.Array.Exists(").Append(value).Append("!.Split('/'), ").Append(lambdaName).Append(" => ").Append(lambdaName).Append(" == \".\" || ").Append(lambdaName).Append(" == \"..\")) throw new global::System.ArgumentException(\"Dot segments are not valid route parameter values.\", ").Append(Quote(p.Name)).AppendLine(");");
                if (p.Kind == "alpha")
                    sb.Append("    if (!global::System.Text.RegularExpressions.Regex.IsMatch(").Append(value).Append("!, \"\\\\A[a-zA-Z]+\\\\z\", global::System.Text.RegularExpressions.RegexOptions.CultureInvariant)) throw new global::System.ArgumentException(\"Route parameter must contain only ASCII letters.\", ").Append(Quote(p.Name)).AppendLine(");");
            }
            if (p.Kind == "float" || p.Kind == "double")
            {
                var floatingValue = value + (p.Optional ? ".Value" : "");
                sb.Append("    if (").Append(p.Kind).Append(".IsNaN(").Append(floatingValue).Append(") || ").Append(p.Kind).Append(".IsInfinity(").Append(floatingValue).Append(")) throw new global::System.ArgumentException(\"Route parameter must be finite.\", ").Append(Quote(p.Name)).AppendLine(");");
            }
            if (p.CatchAll == 2)
                sb.Append("    if (").Append(value).Append("!.StartsWith(\"/\", global::System.StringComparison.Ordinal)) throw new global::System.ArgumentException(\"Catch-all values must not start with a slash.\", ").Append(Quote(p.Name)).AppendLine(");");
            var converted = "global::System.Convert.ToString(" + value + ", global::System.Globalization.CultureInfo.InvariantCulture)!";
            if (p.Kind == "bool") converted += ".ToLowerInvariant()";
            if (p.CatchAll == 2)
                sb.Append("    ").Append(segmentsName).Append(".Add(global::System.String.Join(\"/\", global::System.Array.ConvertAll(").Append(value).Append("!.Split('/'), global::System.Uri.EscapeDataString)));").AppendLine();
            else sb.Append("    ").Append(segmentsName).Append(".Add(global::System.Uri.EscapeDataString(").Append(converted).AppendLine("));");
            if (p.Optional) sb.AppendLine("    }");
        }
        sb.AppendLine("    return \"/\" + global::System.String.Join(\"/\", " + segmentsName + ")" + (contract.Path.EndsWith("/", StringComparison.Ordinal) ? " + (" + segmentsName + ".Count > 0 ? \"/\" : \"\")" : "") + ";");
        sb.Append('}'); return sb.ToString();
    }

    private sealed class ContractException : Exception { internal ContractException(string message) : base(message) { } }
    private sealed class EndpointInfo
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
    internal string TypeScriptType => Kind switch { "int" or "double" or "float" => "number", "long" => "bigint", "bool" => "boolean", _ => "string" };
    internal string CSharpType => Kind switch { "int" => "int", "long" => "long", "bool" => "bool", "guid" => "global::System.Guid", "double" => "double", "float" => "float", "decimal" => "decimal", _ => "string" };
    internal RouteParameter(string name, string kind, bool optional, string? defaultValue, int catchAll) { Name = name; Kind = kind; Optional = optional; Default = defaultValue; CatchAll = catchAll; }
}
