internal static class Fixture
{
    internal static List<string> Create(int count, bool grouped)
    {
        const string imports = "using System; using System.Collections.Generic; using System.Threading.Tasks; using Microsoft.AspNetCore.Builder; using Shalimar; ";
        string Endpoint(int i, string receiver) =>
            $"{receiver}.MapMutation<Request{i}, Success{i}, Error{i}>(\"mutation{i}\", \"/feature{i}/{{id:int}}\", (request,http,cancellation) => ValueTask.FromResult(MutationResult<Success{i},Error{i}>.Success(new Success{i}(1,\"ok\"))));";
        var sources = grouped
            ? new List<string> { imports + "public static class Endpoints { public static void Map(WebApplication app) { var group = app.MapGroup(\"/api\"); " +
                string.Join(" ", Enumerable.Range(0, count).Select(i => Endpoint(i, "group"))) + " } }" }
            : Enumerable.Range(0, count).Select(i => imports + $"public static class Endpoint{i} {{ public static void Map(WebApplication app) {{ {Endpoint(i, "app")} }} }}").ToList();
        sources.Add("using System; using System.Collections.Generic; public record Address(string Street, string? Zip); public record Page<T>(List<T> Items, int Total);\n" +
            string.Join("\n", Enumerable.Range(0, count).Select(i =>
                $"public record Request{i}(int Id, string Name, Page<Item{i}> Data, Address Address, List<string> Tags); " +
                $"public record Item{i}(Guid Id, string Label, decimal Amount, Address Address);")));
        sources.Add(string.Join("\n", Enumerable.Range(0, count).Select(i =>
            $"public record Success{i}(int Count, string Receipt); public record Error{i}(string Code);")));
        sources.Add("public class Unrelated { public int Value => 1; }");
        return sources;
    }
}
