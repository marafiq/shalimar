using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shalimar;

/// <summary>
/// A finite JSON enum contract using exact declared CLR names. Numeric tokens,
/// case variants, flags, aliases, custom JSON names and unnamed values are rejected.
/// The contract compiler recognizes this converter in both wire directions.
/// </summary>
public sealed class ShalimarEnumConverter<TEnum> : JsonConverter<TEnum> where TEnum : struct, Enum
{
    private static readonly Lazy<EnumNames> Names = new(CreateNames);
    public ShalimarEnumConverter() => _ = Names.Value;

    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && Names.Value.FromJson.TryGetValue(reader.GetString()!, out var value)) return value;
        throw new JsonException($"Expected a declared {typeof(TEnum).Name} name.");
    }
    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        if (!Names.Value.ToJson.TryGetValue(value, out var name)) throw new JsonException($"Undefined {typeof(TEnum).Name} value.");
        writer.WriteStringValue(name);
    }
    public override TEnum ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (Names.Value.FromJson.TryGetValue(reader.GetString()!, out var value)) return value;
        throw new JsonException($"Expected a declared {typeof(TEnum).Name} property name.");
    }
    public override void WriteAsPropertyName(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        if (!Names.Value.ToJson.TryGetValue(value, out var name)) throw new JsonException($"Undefined {typeof(TEnum).Name} property value.");
        writer.WritePropertyName(name);
    }
    private static EnumNames CreateNames()
    {
        if (typeof(TEnum).IsDefined(typeof(FlagsAttribute), inherit: false)) throw new InvalidOperationException("Shalimar enum contracts cannot use Flags.");
        var fromJson = new Dictionary<string, TEnum>(StringComparer.Ordinal);
        var toJson = new Dictionary<TEnum, string>();
        foreach (var field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.IsDefined(typeof(JsonStringEnumMemberNameAttribute), inherit: false)) throw new InvalidOperationException("Shalimar enum contracts use declared CLR names; custom JSON names are not supported.");
            var value = (TEnum)field.GetValue(null)!;
            if (!fromJson.TryAdd(field.Name, value) || !toJson.TryAdd(value, field.Name)) throw new InvalidOperationException("Shalimar enum contracts require unique declared values.");
        }
        if (fromJson.Count == 0) throw new InvalidOperationException("Shalimar enum contracts require at least one declared value.");
        return new(fromJson.ToFrozenDictionary(StringComparer.Ordinal), toJson.ToFrozenDictionary());
    }
    private sealed record EnumNames(FrozenDictionary<string, TEnum> FromJson, FrozenDictionary<TEnum, string> ToJson);
}
