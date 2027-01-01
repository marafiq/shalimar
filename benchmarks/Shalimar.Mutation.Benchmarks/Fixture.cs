using System.Text.Json;

internal static class Fixture
{
    internal static readonly JsonSerializerOptions Json = CreateOptions();
    internal static readonly MutationAccepted Accepted = new(1, 12.50m, "benchmark-receipt");
    internal static Payload Create(int bytes)
    {
        var line = new MutationLine("sku-123", 2, 12.50m,
            new MutationAddress("12 Market Street", "Example City", "12345"), ["fragile", "tracked"]);
        var input = new MutationRequest(new MutationHeader("order-123", "buyer@example.test"), [], "");
        var baseBytes = JsonSerializer.SerializeToUtf8Bytes(input, Json).Length;
        var lineBytes = JsonSerializer.SerializeToUtf8Bytes(line, Json).Length;
        var count = Math.Max(1, (bytes - baseBytes + 1) / (lineBytes + 1));
        input = input with { Lines = Enumerable.Repeat(line, count).ToArray() };
        var remaining = bytes - JsonSerializer.SerializeToUtf8Bytes(input, Json).Length;
        if (remaining < 0) throw new ArgumentOutOfRangeException(nameof(bytes));
        input = input with { Note = new string('x', remaining) };
        var body = JsonSerializer.SerializeToUtf8Bytes(input, Json);
        if (body.Length != bytes) throw new InvalidOperationException("Incorrect fixture byte count.");
        using var document = JsonDocument.Parse(body);
        return new Payload(body, count, CountNodes(document.RootElement), remaining);
    }
    private static int CountNodes(JsonElement node) => 1 + (node.ValueKind switch
    {
        JsonValueKind.Object => node.EnumerateObject().Sum(property => CountNodes(property.Value)),
        JsonValueKind.Array => node.EnumerateArray().Sum(CountNodes),
        _ => 0
    });
    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
internal sealed record Payload(byte[] Body, int Lines, int JsonNodes, int PaddingBytes);
public sealed record MutationHeader(string OrderId, string Email);
public sealed record MutationAddress(string Street, string City, string PostalCode);
public sealed record MutationLine(string Sku, int Quantity, decimal Price, MutationAddress Address, string[] Tags);
public sealed record MutationRequest(MutationHeader Header, MutationLine[] Lines, string Note);
public sealed record MutationAccepted(int Count, decimal Total, string Receipt);
public sealed record MutationRejected(string Code, string Message);
public sealed record MutationBenchContext(string Environment);
