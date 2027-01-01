using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Shalimar;
using Shalimar.Crm;

var checks = 0;
void Check(bool condition, string label) { if (!condition) throw new Exception(label); checks++; Console.WriteLine("PASS " + label); }
void JsonReject(Action action, string label) { try { action(); } catch (JsonException) { Check(true, label); return; } throw new Exception("Accepted: " + label); }
var options = ShalimarMutationProtocol.InputJsonOptions;
var edge = new Edge(Extreme.Min, Extreme.Max, [Extreme.Ω, Extreme.@class], Raw.B, new() { [Extreme.Max] = Extreme.Min });
var json = JsonSerializer.Serialize(edge, options);
var copy = JsonSerializer.Deserialize<Edge>(json, options)!;
Check(copy.Value == Extreme.Min && copy.Optional == Extreme.Max && copy.Direct == Raw.B && copy.Values.SequenceEqual(edge.Values) && copy.Map[Extreme.Max] == Extreme.Min, "ulong extremes, Unicode, keyword, nullable property converter, dictionary round trip");
JsonReject(() => JsonSerializer.Deserialize<Edge>(json.Replace("\"B\"", "1"), options), "property converter rejects numeric token");
JsonReject(() => JsonSerializer.Serialize(edge with { Value = (Extreme)99 }, options), "unsigned undefined enum output rejects");
Check(JsonSerializer.Deserialize<Edge>(JsonSerializer.Serialize(edge with { Direct = null }, options), options)!.Direct == null, "property nullable converter null round trip");
var attribute = Assembly.GetExecutingAssembly().GetCustomAttribute<MutationCatalogAttribute>()!;
var catalog = (IMutationCatalog)Activator.CreateInstance(attribute.CatalogType)!;
var edgeContract = catalog.Contracts.Single(c => c.OperationName == "saveEdge");
using (var doc = JsonDocument.Parse(json)) Check(edgeContract.Input.Validate(doc.RootElement).Count == 0, "generated enum schema accepts actual strict serializer output");
using (var doc = JsonDocument.Parse(json.Replace("\"Min\"", "0"))) Check(edgeContract.Input.Validate(doc.RootElement).Count > 0, "generated schema rejects numbers for strict enum values");
var contactContract = catalog.Contracts.Single(c => c.OperationName == "saveContact");
var contact = SeedData.CreateSnapshot().Contacts[0];
foreach(var name in new[] { "name", "role", "notes", "tags", "ownerId", "companyId", "status" }) {
 var node = JsonNode.Parse(JsonSerializer.Serialize(contact, options))!.AsObject();
 node.Remove(name);
 using var doc = JsonDocument.Parse(node.ToJsonString());
 Check(contactContract.Input.Validate(doc.RootElement).Any(e => e.Path == "/" + name), "required constructor field cannot be omitted: " + name);
}
foreach(var name in new[] { "name", "role", "notes", "tags", "ownerId", "status" }) {
 var node = JsonNode.Parse(JsonSerializer.Serialize(contact, options))!; node[name] = null;
 using var doc = JsonDocument.Parse(node.ToJsonString());
 Check(contactContract.Input.Validate(doc.RootElement).Any(e => e.Path == "/" + name), "non-null field rejects null: " + name);
}
foreach(var tags in new[] { "[null]", "[\"ok\",null]" }) {
 var node = JsonNode.Parse(JsonSerializer.Serialize(contact, options))!; node["tags"] = JsonNode.Parse(tags);
 using var doc = JsonDocument.Parse(node.ToJsonString()); Check(contactContract.Input.Validate(doc.RootElement).Count > 0, "non-null collection elements reject " + tags);
}
using(var doc = JsonDocument.Parse(JsonSerializer.Serialize(contact with { CompanyId = null }, options))) Check(contactContract.Input.Validate(doc.RootElement).Count == 0, "nullable relationship permits explicit null");
var validator = new ParentValidator();
var errors = await validator.ValidateAsync(new(new(""), [new("")]), new DefaultHttpContext(), default);
Check(errors.Any(e=>e.Path=="/child/display~1name~0") && errors.Any(e=>e.Path=="/children/0/display~1name~0"), "nested child and collection FluentValidation paths match JSON names");
Check(errors.Count == 2 && errors.All(e => e.Code == "NotEmptyValidator"), "FluentValidation codes and failures preserved");
var asyncErrors=await new AsyncValidator().ValidateAsync(new("bad"), new DefaultHttpContext(), default);
Check(asyncErrors.Single().Path == "/name", "async library rules are awaited");
using(var cts = new CancellationTokenSource()) { cts.Cancel(); try { await new AsyncValidator().ValidateAsync(new("bad"),new DefaultHttpContext(),cts.Token); throw new Exception("Cancellation lost"); } catch(OperationCanceledException) { Check(true,"async cancellation propagates"); } }
try { await new OverrideValidator().ValidateAsync(new(""), new DefaultHttpContext(), default); Console.WriteLine("BOUNDARY OverridePropertyName supported"); }
catch(InvalidOperationException ex) { Console.WriteLine("BOUNDARY OverridePropertyName unsupported: " + ex.Message); }
Console.WriteLine($"Completed {checks} independent assertions.");

[JsonConverter(typeof(ShalimarEnumConverter<Extreme>))]
public enum Extreme : ulong { Min=0, Max=ulong.MaxValue, Ω=1, @class=2 }
public enum Raw { A, B }
public record Edge(Extreme Value, Extreme? Optional, Extreme[] Values, [property:JsonConverter(typeof(ShalimarEnumConverter<Raw>))] Raw? Direct, Dictionary<Extreme,Extreme> Map);
public record Child([property:JsonPropertyName("display/name~")] string Name);
public record Parent(Child Child, Child[] Children);
public sealed class ChildValidator : AbstractValidator<Child> { public ChildValidator() { RuleFor(x=>x.Name).NotEmpty(); } }
public sealed class ParentValidator : CrmValidator<Parent> { public ParentValidator() { RuleFor(x=>x.Child).SetValidator(new ChildValidator()); RuleForEach(x=>x.Children).SetValidator(new ChildValidator()); } }
public record Simple(string Name);
public sealed class AsyncValidator : CrmValidator<Simple> { public AsyncValidator() { RuleFor(x=>x.Name).MustAsync(async (name, token) => { await Task.Yield(); token.ThrowIfCancellationRequested(); return name == "ok"; }); } }
public sealed class OverrideValidator : CrmValidator<Simple> { public OverrideValidator() { RuleFor(x=>x.Name).NotEmpty().OverridePropertyName("customName"); } }
public static class Registration {
 public static void Map(WebApplication app) {
 app.MapMutation<Contact,Contact,CrmError>("saveContact","/contact",(input,http,token)=>ValueTask.FromResult(MutationResult<Contact,CrmError>.Success(input)));
 app.MapMutation<Edge,Edge,CrmError>("saveEdge","/edge",(input,http,token)=>ValueTask.FromResult(MutationResult<Edge,CrmError>.Success(input)));
 }
}
