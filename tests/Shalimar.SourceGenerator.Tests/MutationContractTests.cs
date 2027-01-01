using System.Text.Json;
using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public sealed class MutationContractTests
{
    internal static string Source(string declarations, string? endpoint = null) => GeneratorTestHarness.Source(declarations + "\n" + Probe,
        endpoint ?? "app.MapMutation<Request, Success, Failure>(\"save\", \"/items/{id:int}\", (input, http, token) => System.Threading.Tasks.ValueTask.FromResult(MutationResult<Success, Failure>.Success(new Success(true))));");
    private const string Probe = """
        public record Success(bool Saved);
        public record Failure(string Message);
        public static class InputProbe {
            public static string Validate(string json) {
                var attribute = (MutationCatalogAttribute)Attribute.GetCustomAttribute(typeof(InputProbe).Assembly, typeof(MutationCatalogAttribute))!;
                var contract = ((IMutationCatalog)Activator.CreateInstance(attribute.CatalogType)!).Contracts[0];
                using var document = JsonDocument.Parse(json);
                var errors = contract.Input.Validate(document.RootElement);
                if (errors.Count != 0) return JsonSerializer.Serialize(errors);
                try {
                    var input = JsonSerializer.Deserialize(json, contract.RequestType, ShalimarMutationProtocol.InputJsonOptions);
                    return input == null ? "null" : "ok";
                } catch (JsonException) { return "serializer-rejected"; }
            }
        }
        """;

    [Fact]
    public async Task RichRecursiveInputsGenerateExecutableSchemaAndStrictTypeScript()
    {
        var result = GeneratorTestHarness.Run(Source("""
            public sealed record Request(string Name, List<string> Tags, Dictionary<string, Box<Node?>> Nodes, State State, Animal Animal, byte[] Bytes, Guid Id);
            public sealed record Box<T>(T Value);
            public sealed record Node(string Value, Node? Next = null);
            [JsonConverter(typeof(JsonStringEnumConverter<State>))] public enum State { Draft, Published }
            [JsonPolymorphic(TypeDiscriminatorPropertyName="kind")]
            [JsonDerivedType(typeof(Cat), "cat")] public abstract record Animal;
            public sealed record Cat(string Name, List<string> Toys) : Animal;
            """));
        result.AssertSuccess();
        Assert.Equal(6, result.Generated.Count);
        Assert.Contains("MutationCatalog.g.cs", result.Generated.Keys);
        var json = """{"name":"Ada","tags":["one"],"nodes":{"head":{"value":{"value":"node","next":null}}},"state":"Draft","animal":{"name":"cat","toys":["ball"],"kind":"cat"},"bytes":"AQID","id":"00000000-0000-0000-0000-000000000000"}""";
        Assert.Equal("ok", GeneratorTestHarness.ExecuteJson(result, "InputProbe", "Validate", json));
        await GeneratorTestHarness.CheckTypeScript(result.TypeScript["shalimar-types.g.ts"] + "\n" +
            result.TypeScript["shalimar-paths.g.ts"].Replace("import type { MutationContracts } from './shalimar-types.g';", "") + $$"""
            const request: MutationContracts['save']['input'] = {{json}};
            const path: string = mutationPaths.save({id: 42});
            // @ts-expect-error nested nonnullable elements must not accept null
            const invalid: MutationContracts['save']['input'] = {...request,tags:[null]};
            // @ts-expect-error required constructor member must be present
            const absent: MutationContracts['save']['input'] = {tags:[]};
            """);
    }

    [Theory]
    [InlineData("{\"tags\":[null],\"map\":{},\"box\":{\"value\":\"x\"}}", "/tags/0", "type")]
    [InlineData("{\"tags\":[],\"map\":{\"a/b~c\":null},\"box\":{\"value\":\"x\"}}", "/map/a~1b~0c", "type")]
    [InlineData("{\"tags\":[],\"map\":{},\"box\":{\"value\":null}}", "/box/value", "type")]
    [InlineData("{\"tags\":[],\"map\":{},\"box\":{\"value\":\"x\"},\"unknown\":1}", "/unknown", "unknown")]
    [InlineData("{\"tags\":[],\"map\":{},\"box\":{\"value\":\"x\",\"value\":\"y\"}}", "/box/value", "duplicate")]
    [InlineData("{\"tags\":[],\"map\":{}}", "/box", "required")]
    public void SchemaClosesNestedGenericNullabilityAndRejectsAmbiguousObjects(string json, string pointer, string code)
    {
        var result = GeneratorTestHarness.Run(Source("public record Request(List<string> Tags, Dictionary<string,string> Map, Box<string> Box); public record Box<T>(T Value);"));
        result.AssertSuccess();
        var output = GeneratorTestHarness.ExecuteJson(result, "InputProbe", "Validate", json);
        var errors = JsonSerializer.Deserialize<Shalimar.MutationValidationError[]>(output)!;
        Assert.Contains(errors, e => e.Path == pointer && e.Code == code);
    }

    [Fact]
    public async Task ConstructorBindingUsesClrNamesAndPreservesPresenceVersusNullability()
    {
        var result = GeneratorTestHarness.Run(Source("""
            public sealed class Request {
                [JsonPropertyName("display_name")] public string Name { get; }
                public string? Note { get; }
                public string Default { get; set; } = "default";
                public required string Required { get; init; }
                [JsonRequired] public string? RequiredNullable { get; set; }
                [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Optional { get; set; }
                public string Computed => Name;
                [JsonConstructor] public Request(string name, string? note = null) { Name=name; Note=note; }
            }
            """));
        result.AssertSuccess();
        Assert.Equal("ok", GeneratorTestHarness.ExecuteJson(result, "InputProbe", "Validate", """{"display_name":"Ada","required":"present","requiredNullable":null}"""));
        await GeneratorTestHarness.CheckTypeScript(result.TypeScript["shalimar-types.g.ts"] + """
            const valid: MutationContracts['save']['input'] = {display_name:'Ada',required:'present',requiredNullable:null,optional:null};
            // @ts-expect-error nonnullable member may be omitted, but not explicitly null
            const invalid: MutationContracts['save']['input'] = {...valid,default:null};
            // @ts-expect-error computed getters are not input fields
            const computed: MutationContracts['save']['input'] = {...valid,computed:'x'};
            """);
    }

    [Theory]
    [InlineData("{\"read\":\"42\",\"write\":42,\"named\":\"NaN\",\"onWrite\":\"yes\"}", "ok")]
    [InlineData("{\"read\":42,\"write\":\"42\"}", "type")]
    [InlineData("{\"onRead\":\"ignored\"}", "unknown")]
    public void InputNumberFlagsAndIgnoreConditionsAreDirectional(string json, string expected)
    {
        var result = GeneratorTestHarness.Run(Source("""
            public class Request {
                [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] public int Read {get;set;}
                [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public int Write {get;set;}
                [JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)] public double Named {get;set;}
                [JsonIgnore(Condition=JsonIgnoreCondition.WhenWriting)] public string OnWrite {get;set;} = "";
                [JsonIgnore(Condition=JsonIgnoreCondition.WhenReading)] public string OnRead {get;set;} = "";
            }
            """));
        result.AssertSuccess();
        var output = GeneratorTestHarness.ExecuteJson(result, "InputProbe", "Validate", json);
        if (expected == "ok") Assert.Equal(expected, output);
        else Assert.Contains(JsonSerializer.Deserialize<Shalimar.MutationValidationError[]>(output)!, e => e.Code == expected);
    }

    [Theory]
    [InlineData("public record Request(string Name);", "{\"name\":null}")]
    [InlineData("public record Request(string Name);", "{}")]
    [InlineData("public record Request(List<string> Names);", "{\"names\":[null]}")]
    public void InvalidInputsNeverReachDeserialization(string declarations, string json)
    {
        var result = GeneratorTestHarness.Run(Source(declarations));
        result.AssertSuccess();
        Assert.StartsWith("[", GeneratorTestHarness.ExecuteJson(result, "InputProbe", "Validate", json));
    }

    [Fact]
    public void TaggedCollectionsAndCompatibleDictionariesRetainTheirWireShape()
    {
        var result = GeneratorTestHarness.Run(Source("""
            public record Request(Items Items, Labels Labels);
            [JsonDerivedType(typeof(SpecialItems), "items")] public class Items : List<string>;
            public sealed class SpecialItems : Items;
            [JsonDerivedType(typeof(SpecialLabels), "labels")] public abstract class Labels : Dictionary<string,string>;
            public sealed class SpecialLabels : Labels;
            """));
        result.AssertSuccess();
        Assert.Equal("ok", GeneratorTestHarness.ExecuteJson(result, "InputProbe", "Validate", """{"items":{"$values":["one"],"$type":"items"},"labels":{"title":"ok","$type":"labels"}}"""));
    }

    [Theory]
    [InlineData("public record Request(Bad Value); [JsonDerivedType(typeof(Derived), \"tag\")] public class Bad:Dictionary<string,int>; public sealed class Derived:Bad;")]
    [InlineData("public class Request { public string Name {get;} public Request(string other) {Name=other;} }")]
    [InlineData("[JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)] public class Request { public List<string> Names {get;}=[]; }")]
    [InlineData("public class Request { [JsonExtensionData] public Dictionary<string,JsonElement> Extra {get;set;}=[]; }")]
    [InlineData("[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)] public class Request { public string Name {get;set;}=\"\"; }")]
    [InlineData("public class Request { public Request(string x){} public Request(int x){} }")]
    [InlineData("public class Request { [JsonRequired] public string Name => \"computed\"; }")]
    public void UnsupportedInputSemanticsSuppressEveryArtifact(string declarations)
    {
        GeneratorTestHarness.Run(Source(declarations)).AssertRejected();
    }

    [Fact]
    public void GroupedMutationBuildersAreSeparateFromPageRoutesAndUseSemanticIdentity()
    {
        var result = GeneratorTestHarness.Run(Source("public record Request(string Name); public record RootProps(string Name);", """
            var group = app.MapGroup("/api/{tenant}");
            group.MapMutation<Request,Success,Failure>("save", "/items/{id:int}", (input,http,token) => System.Threading.Tasks.ValueTask.FromResult(MutationResult<Success,Failure>.Success(new Success(true)))).RequireAuthorization();
            app.MapGet("/", () => "ok").AsComponent<RootProps>();
            """));
        result.AssertSuccess();
        Assert.DoesNotContain("items", result.TypeScript["shalimar-routes.g.ts"]);
        Assert.Contains("\"tenant\": string", result.TypeScript["shalimar-types.g.ts"]);
        Assert.Contains("/api/{tenant}/items/{id:int}", result.Generated["MutationCatalog.g.cs"].Replace("\\u002f", "/"));
    }

    [Theory]
    [InlineData("app.MapMutation<Request,Success,Failure>(\"save\", \"/x\", Handle).WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    [InlineData("var group = app.MapGroup(\"/api\").WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"})); group.MapMutation<Request,Success,Failure>(\"save\", \"/x\", Handle);")]
    [InlineData("var route = \"/x\"; app.MapMutation<Request,Success,Failure>(\"save\", route, Handle);")]
    [InlineData("app.MapMutation<Request,Success,Failure>(\"save\", \"/x\", Handle); app.MapMutation<Request,Success,Failure>(\"save\", \"/y\", Handle);")]
    [InlineData("app.MapMutation<Request,Success,Failure>(\"one\", \"/x/{id}\", Handle); app.MapMutation<Request,Success,Failure>(\"two\", \"/x/{name}\", Handle);")]
    [InlineData("app.MapMutation<Request,Success,Failure>(\"save\", \"/x\", Handle).WithOrder(1);")]
    [InlineData("var group = app.MapGroup(\"/api\"); group.MapMutation<Request,Success,Failure>(\"save\", \"/x\", Handle); group = app.MapGroup(\"/other\");")]
    public void InvalidMutationDeclarationsFailAtomically(string endpoint)
    {
        endpoint += " System.Threading.Tasks.ValueTask<MutationResult<Success,Failure>> Handle(Request input,HttpContext http,System.Threading.CancellationToken token) => System.Threading.Tasks.ValueTask.FromResult(MutationResult<Success,Failure>.Success(new Success(true)));";
        GeneratorTestHarness.Run(Source("public record Request(string Name);", endpoint)).AssertRejected();
    }
    [Fact]
    public void OmittedNonrequiredSettersRetainClrDefaultsAndAreNotPostConstructionValidated()
    {
        var result = GeneratorTestHarness.Run(Source("""
            public class Request { public string Name {get;set;} = null!; }
            public static class DefaultProbe {
                public static string Read() => JsonSerializer.Deserialize<Request>("{}",ShalimarMutationProtocol.InputJsonOptions)!.Name == null ? "default-null" : "unexpected";
            }
            """));
        result.AssertSuccess();
        Assert.Equal("ok", GeneratorTestHarness.ExecuteJson(result, "InputProbe", "Validate", "{}"));
        Assert.Equal("default-null", GeneratorTestHarness.ExecuteJson(result, "DefaultProbe", "Read"));
    }

    [Theory]
    [InlineData("public class Request { public string Name {get;} public Request(string? name) {Name=name!;} }", "ok")]
    [InlineData("public class Request { public string? Name {get;} public Request(string name) {Name=name;} }", "type")]
    public void ConstructorNullabilityControlsConstructorBoundInputs(string declarations, string expected)
    {
        var result = GeneratorTestHarness.Run(Source(declarations));
        result.AssertSuccess();
        var output = GeneratorTestHarness.ExecuteJson(result,"InputProbe","Validate","{\"name\":null}");
        if (expected == "ok") Assert.Equal("ok", output);
        else Assert.Contains(JsonSerializer.Deserialize<Shalimar.MutationValidationError[]>(output)!, e => e.Code == expected);
    }

    [Fact]
    public void NullableObjectErrorsKeepTheirNestedJsonPointers()
    {
        var result = GeneratorTestHarness.Run(Source("public record Request(Box? Box); public record Box(string One, string Two);"));
        result.AssertSuccess();
        var errors = JsonSerializer.Deserialize<Shalimar.MutationValidationError[]>(GeneratorTestHarness.ExecuteJson(result,"InputProbe","Validate","{\"box\":{\"one\":null,\"two\":null}}"))!;
        Assert.Contains(errors,e => e.Path == "/box/one");
        Assert.Contains(errors,e => e.Path == "/box/two");
    }

    [Fact]
    public void DerivedConverterAttributesAndSetterNullabilityOverridesFailClosed()
    {
        GeneratorTestHarness.Run(Source("""
            [Custom] public record Request(string Name);
            public sealed class CustomAttribute : JsonConverterAttribute {
                public override JsonConverter? CreateConverter(Type type) => null;
            }
            """)).AssertRejected();
        GeneratorTestHarness.Run(Source("""
            public class Request { [System.Diagnostics.CodeAnalysis.DisallowNull] public string? Name {get;set;} }
            """)).AssertRejected();
    }

    [Fact]
    public void ConcreteTaggedDictionaryBaseCannotSilentlyAcceptUnknownDiscriminators()
    {
        GeneratorTestHarness.Run(Source("""
            public record Request(Labels Labels);
            [JsonDerivedType(typeof(Special), "special")] public class Labels:Dictionary<string,string>;
            public sealed class Special:Labels;
            """)).AssertRejected();
    }

    [Fact]
    public void RecursiveLateDiscriminatorsSelectOneBranchBeforeDescending()
    {
        var result = GeneratorTestHarness.Run(Source("""
            public record Request(Node Node);
            [JsonDerivedType(typeof(Left), "left")][JsonDerivedType(typeof(Right), "right")]
            public abstract record Node;
            public record Left(Node? Next) : Node;
            public record Right(Node? Next) : Node;
            public static class RecursionProbe {
                public static string Validate() {
                    var json = "null";
                    for(var i=0;i<24;i++) json="{\"next\":"+json+",\"$type\":\"right\"}";
                    using var document=JsonDocument.Parse("{\"node\":"+json+"}");
                    var catalog = ((IMutationCatalog)Activator.CreateInstance(((MutationCatalogAttribute)Attribute.GetCustomAttribute(typeof(RecursionProbe).Assembly, typeof(MutationCatalogAttribute))!).CatalogType)!);
                    using var cancel = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(2));
                    return catalog.Contracts[0].Input.Validate(document.RootElement,cancel.Token).Count.ToString();
                }
            }
            """));
        result.AssertSuccess();
        Assert.Equal("0",GeneratorTestHarness.ExecuteJson(result,"RecursionProbe","Validate"));
        var errors=JsonSerializer.Deserialize<Shalimar.MutationValidationError[]>(GeneratorTestHarness.ExecuteJson(result,"InputProbe","Validate","{\"node\":{\"$type\":\"unknown\"}}"))!;
        Assert.Contains(errors,e=>e.Path=="/node/$type" && e.Code=="discriminator");
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("0")]
    [InlineData("Draft, Published")]
    public void StringEnumInputsHonorTheReadConvertersAcceptedSpellings(string value)
    {
        var result = GeneratorTestHarness.Run(Source("""
            public record Request(State State);
            [JsonConverter(typeof(JsonStringEnumConverter<State>))] public enum State {Draft,Published}
            """));
        result.AssertSuccess();
        Assert.Equal("ok",GeneratorTestHarness.ExecuteJson(result,"InputProbe","Validate",JsonSerializer.Serialize(new {state=value})));
    }

    [Theory]
    [InlineData("Box<Hidden>")]
    [InlineData("Hidden[]")]
    public void InaccessibleTypesNestedInsideCatalogRootsFailAtomically(string request)
    {
        var source=Source("""
            public record Request(string Name);
            public record Box<T>(T Value);
            public static class Registration {
                private record Hidden(string Name);
                public static void Map(WebApplication app) {
                    app.MapMutation<REQUEST,Success,Failure>("hidden","/hidden",(input,http,token)=>System.Threading.Tasks.ValueTask.FromResult(MutationResult<Success,Failure>.Success(new Success(true))));
                }
            }
            """.Replace("REQUEST",request), "");
        GeneratorTestHarness.Run(source).AssertRejected();
    }

    [Fact]
    public void FileLocalCatalogTypesFailAtomically()
    {
        GeneratorTestHarness.Run(Source("file record Request(string Name);")).AssertRejected();
    }

}
