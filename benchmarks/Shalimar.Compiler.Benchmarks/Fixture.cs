// Same route/DTO graph as the independent e33ef83 baseline review.
internal static class Fixture
{
    internal static List<string> Create(int count, bool grouped)
    {
        const string imports = "using System; using System.Collections.Generic; using Microsoft.AspNetCore.Builder; using Shalimar; ";
        string Endpoint(int i, string receiver) =>
            $"{receiver}.MapGet(\"/feature{i}/{{id:int}}\", () => \"ok\").AsComponent<Props{i}>();";
        var sources = grouped
            ? new List<string>
            {
                imports + "public static class Endpoints { public static void Map(WebApplication app) { var group = app.MapGroup(\"/api\"); " +
                string.Join(" ", Enumerable.Range(0, count).Select(i => Endpoint(i, "group"))) + " } }"
            }
            : Enumerable.Range(0, count).Select(i => imports +
                $"public static class Endpoint{i} {{ public static void Map(WebApplication app) {{ {Endpoint(i, "app")} }} }}").ToList();
        sources.Add("using System; using System.Collections.Generic; public record Address(string Street, string? Zip); " +
            "public record Tree(string Name, List<Tree> Children); public record Page<T>(List<T> Items, int Total);\n" +
            string.Join("\n", Enumerable.Range(0, count).Select(i =>
                $"public record Props{i}(int Id, string Name, Page<Item{i}> Data, Address Address, Tree? Tree, Dictionary<string, decimal> Totals); " +
                $"public record Item{i}(Guid Id, string Label, DateTimeOffset Created, Address Address, List<string?> Tags);")));
        sources.Add("public class Unrelated { public int Value => 1; }");
        return sources;
    }
}
