using Xunit;
namespace Shalimar.SourceGenerator.Tests;

public sealed class StrictEnumContractTests
{
    private const string Mutation = "app.MapMutation<Request,Success,Failure>(\"save\",\"/save\",(input,http,token)=>System.Threading.Tasks.ValueTask.FromResult(MutationResult<Success,Failure>.Success(new Success(true))));";

    [Fact]
    public async Task FiniteInputAndOutputContractsMatchRuntimeAcrossNullableMembersAndCollections()
    {
        var result = GeneratorTestHarness.Run(MutationContractTests.Source("""
            [JsonConverter(typeof(ShalimarEnumConverter<State>))] public enum State { Ready, Done }
            public enum Raw { Ready, Done }
            public record Box<T>(T Value);
            public record Request(State State, State? Optional, List<State?> Items,
                Dictionary<State,string> Keys, Dictionary<string,State> Values, Box<State?> Box,
                [property:JsonConverter(typeof(ShalimarEnumConverter<Raw>))] Raw? Direct);
            public record RootProps(Request Request);
            public static class Samples {
                public static string Input() => JsonSerializer.Serialize(new Request(State.Ready,null,
                    new(){State.Done,null},new(){[State.Ready]="one"},new(){["one"]=State.Done},new(State.Ready),Raw.Done),
                    ShalimarMutationProtocol.InputJsonOptions);
                public static string Output() => JsonSerializer.Serialize(new RootProps(JsonSerializer.Deserialize<Request>(Input(),ShalimarMutationProtocol.InputJsonOptions)!), ShalimarMutationProtocol.InputJsonOptions);
            }
            """, Mutation + "app.MapGet(\"/\",()=>\"ok\").AsComponent<RootProps>();"));
        result.AssertSuccess();
        var input = GeneratorTestHarness.ExecuteJson(result,"Samples","Input");
        Assert.Equal("ok", GeneratorTestHarness.ExecuteJson(result,"InputProbe","Validate",input));
        var output = GeneratorTestHarness.ExecuteJson(result,"Samples","Output");
        await GeneratorTestHarness.CheckTypeScript(result.TypeScript["shalimar-types.g.ts"] + $$"""
            const input: MutationContracts['save']['input'] = {{input}};
            const output: ComponentProps['rootProps'] = {{output}};
            // @ts-expect-error strict input cannot accept numeric fallback
            const numeric: MutationContracts['save']['input']['state'] = 0;
            // @ts-expect-error strict output cannot accept unknown strings
            const arbitrary: ComponentProps['rootProps']['request']['state'] = 'Missing';
            // @ts-expect-error casing is exact
            const lower: MutationContracts['save']['input']['state'] = 'ready';
            // @ts-expect-error nullable property converter retains finite literals
            const direct: MutationContracts['save']['input']['direct'] = 1;
            // @ts-expect-error collection elements retain finite literals
            const item: MutationContracts['save']['input']['items'][number] = 'Ready, Done';
            // @ts-expect-error dictionary values retain finite literals
            const map: ComponentProps['rootProps']['request']['values'][string] = 'anything';
            """);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("\"0\"")]
    [InlineData("\"ready\"")]
    [InlineData("\" Ready\"")]
    [InlineData("\"Ready, Done\"")]
    [InlineData("\"Unknown\"")]
    public void GeneratedSchemaRejectsNoncanonicalValuesBeforeConversion(string value)
    {
        var result=GeneratorTestHarness.Run(MutationContractTests.Source("[JsonConverter(typeof(ShalimarEnumConverter<State>))] public enum State { Ready, Done } public record Request(State State);"));
        result.AssertSuccess();
        Assert.StartsWith("[",GeneratorTestHarness.ExecuteJson(result,"InputProbe","Validate","{\"state\":"+value+"}"));
    }

    [Theory]
    [InlineData("[Flags] public enum State { One=1, Two=2 }")]
    [InlineData("public enum State { One=1, Alias=1 }")]
    [InlineData("public enum State { }")]
    [InlineData("public enum State { [JsonStringEnumMemberName(\"One\")] One }")]
    [InlineData("public enum State { [JsonStringEnumMemberName(\"\")] One }")]
    [InlineData("public enum State { [JsonStringEnumMemberName(\"same\")] One, [JsonStringEnumMemberName(\"same\")] Two }")]
    public void InvalidDefinitionsSuppressEveryArtifactInBothDirectionsAndDictionaryKeys(string declaration)
    {
        var enumSource="[JsonConverter(typeof(ShalimarEnumConverter<State>))] "+declaration;
        GeneratorTestHarness.Run(MutationContractTests.Source(enumSource+" public record Request(State State);")).AssertRejected();
        GeneratorTestHarness.Run(GeneratorTestHarness.Source(enumSource+" public record RootProps(State State);")).AssertRejected();
        GeneratorTestHarness.Run(MutationContractTests.Source(enumSource+" public record Request(Dictionary<State,string> Values);")).AssertRejected();
    }

    [Theory]
    [InlineData("ShalimarEnumConverter<Other>")]
    [InlineData("ShalimarEnumConverter<>")]
    public void WrongOrOpenConverterTypeFailsClosed(string converter)
    {
        GeneratorTestHarness.Run(MutationContractTests.Source("public enum State { One } public enum Other { One } public record Request([property:JsonConverter(typeof("+converter+"))] State Value);")).AssertRejected();
    }

    [Fact]
    public void SourceAssemblyLookalikeCannotAcquireTheFrameworkContract()
    {
        var result=GeneratorTestHarness.Run(MutationContractTests.Source("""
            namespace Shalimar { public sealed class ShalimarEnumConverter<T> : JsonConverter<T> where T:struct,Enum {
                public override T Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)=>default;
                public override void Write(Utf8JsonWriter writer,T value,JsonSerializerOptions options)=>writer.WriteNumberValue(1);
            } }
            [JsonConverter(typeof(Shalimar.ShalimarEnumConverter<State>))] public enum State { One }
            public record Request(State Value);
            """));
        result.AssertRejected();
    }
}
