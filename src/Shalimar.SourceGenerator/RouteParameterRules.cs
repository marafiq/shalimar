namespace Shalimar.SourceGenerator;

/// <summary>Single catalog of admitted parameter kinds and emitted client/server types.</summary>
internal sealed class RouteParameterRule
{
    internal string CSharpType { get; }
    internal string TypeScriptType { get; }
    internal string ClientInvalidCondition { get; }
    internal RouteParameterRule(string csharpType, string typeScriptType, string clientInvalidCondition)
    { CSharpType = csharpType; TypeScriptType = typeScriptType; ClientInvalidCondition = clientInvalidCondition; }
}

internal static class RouteParameterRules
{
    private static readonly Dictionary<string, RouteParameterRule> Rules = new(StringComparer.Ordinal)
    {
        ["int"] = new("int", "number", "typeof value !== 'number' || !Number.isInteger(value) || value < -2147483648 || value > 2147483647"),
        ["long"] = new("long", "bigint", "typeof value !== 'bigint' || value < -9223372036854775808n || value > 9223372036854775807n"),
        ["bool"] = new("bool", "boolean", "typeof value !== 'boolean'"),
        ["guid"] = new("global::System.Guid", "string", "typeof value !== 'string' || value.length !== 36 || !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)"),
        ["double"] = new("double", "number", "typeof value !== 'number' || !Number.isFinite(value)"),
        ["float"] = new("float", "number", "typeof value !== 'number' || !Number.isFinite(value) || !Number.isFinite(Math.fround(value))"),
        ["decimal"] = new("decimal", "string", "typeof value !== 'string' || !/^-?(?:0|[1-9][0-9]*)(?:\\.[0-9]+)?$/.test(value) || /\\s/.test(value)"),
        ["alpha"] = new("string", "string", "typeof value !== 'string' || value.length === 0 || /[^a-z]/i.test(value)"),
        [""] = new("string", "string", "typeof value !== 'string' || value.length === 0"),
    };
    internal static string SupportedNames { get; } = string.Join(", ", Rules.Keys.Where(k => k.Length != 0).OrderBy(k => k, StringComparer.Ordinal));
    internal static bool IsSupported(string kind) => Rules.ContainsKey(kind);
    internal static RouteParameterRule Get(string kind) => Rules[kind];
}
