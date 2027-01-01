using System.Globalization;
using System.Text;
using System.Threading;

namespace Shalimar.SourceGenerator;

// Emission consumes resolved contracts and performs no semantic-model queries.
internal static partial class RouteContractCompiler
{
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

    internal static string EmitTypeScriptHelper(ComponentContract contract, string memberName, CancellationToken cancellationToken = default, string? parameterType = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (contract.Parameters.Length == 0) return "[" + Quote(memberName) + "]: (" + (parameterType == null ? "" : "params: " + parameterType) + ") => " + Quote(contract.Path) + " as const,";
        var sb = new StringBuilder();
        var optionalParameters = contract.Parameters.All(p => p.Optional);
        sb.Append("[").Append(Quote(memberName));
        if (parameterType != null) sb.Append("]: (params: ").Append(parameterType).AppendLine("): string => {");
        else
        {
            sb.Append(optionalParameters ? "]: (params?: { " : "]: (params: { ");
            foreach (var p in contract.Parameters) sb.Append(Quote(p.Name)).Append(p.Optional ? "?: " : ": ").Append(p.TypeScriptType).Append("; ");
            sb.AppendLine("}): string => {");
        }
        sb.AppendLine("    const segments: string[] = [];");
        foreach (var segment in contract.Segments)
        {
            cancellationToken.ThrowIfCancellationRequested();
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
        var condition = p.Rule.ClientInvalidCondition;
        return "if (" + condition + ") throw new TypeError(" + Quote("Invalid route parameter '" + p.Name + "' (" + (p.Kind.Length == 0 ? "string" : p.Kind) + ").") + ");";
    }

    internal static string EmitCSharpHelper(ComponentContract contract, string memberName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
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
            cancellationToken.ThrowIfCancellationRequested();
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

}
