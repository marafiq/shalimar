using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shalimar;
using Xunit;

namespace Shalimar.Crm.Tests;

public class CrmHttpContractTests
{
    [Theory]
    [InlineData("enum-name", 422)]
    [InlineData("enum-number", 422)]
    [InlineData("date", 422)]
    [InlineData("guid", 422)]
    [InlineData("owner", 422)]
    public async Task ActualMutationPipelineRejectsMalformedTypedValuesBeforeHandler(string scenario, int status)
    {
        var calls = 0;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            ApplicationName = typeof(CrmHttpContractTests).Assembly.GetName().Name
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddShalimar<CrmContext>(options => { options.AssetVersion = "crm-tests"; options.ContextFactory = (_, _) => new("Test", true); });
        builder.Services.AddScoped<IMutationValidator<Contact>, ContactValidator>();
        await using var app = builder.Build();
        app.UseShalimar();
        app.MapShalimarMutationTokenEndpoint();
        app.MapMutation<Contact, Contact, CrmError>("saveContact", "/demo/contacts", (request, _, token) =>
        {
            token.ThrowIfCancellationRequested(); Interlocked.Increment(ref calls);
            return ValueTask.FromResult(MutationResult<Contact, CrmError>.Success(CrmNormalization.Normalize(request)));
        });
        await app.StartAsync();
        try
        {
            using var client = new HttpClient(new HttpClientHandler()) { BaseAddress = new Uri(app.Urls.Single()) };
            using var tokenResponse = await client.GetAsync(ShalimarMutationProtocol.TokenPath);
            tokenResponse.EnsureSuccessStatusCode();
            using var tokenBody = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync());
            var json = JsonNode.Parse(JsonSerializer.Serialize(SeedData.CreateSnapshot().Contacts[0], ShalimarMutationProtocol.InputJsonOptions))!;
            switch (scenario)
            {
                case "enum-name": json["status"] = "NotAStatus"; break;
                case "enum-number": json["status"] = 2; break;
                case "date": json["lastContact"] = "2026-02-30"; break;
                case "guid": json["id"] = "not-a-guid"; break;
                case "owner": json["ownerId"] = Guid.Empty.ToString(); break;
            }
            using var message = new HttpRequestMessage(HttpMethod.Post, "/demo/contacts") { Content = new StringContent(json.ToJsonString(), Encoding.UTF8, ShalimarMutationProtocol.MediaType) };
            message.Headers.Add("Accept", ShalimarMutationProtocol.MediaType);
            message.Headers.Add(ShalimarProtocol.VersionHeader, "crm-tests");
            message.Headers.Add(ShalimarMutationProtocol.AntiforgeryHeader, tokenBody.RootElement.GetProperty("token").GetString());
            using var response = await client.SendAsync(message);
            Assert.Equal(status, (int)response.StatusCode);
            Assert.Equal(0, calls);
            Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
            using var envelope = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("validation", envelope.RootElement.GetProperty("kind").GetString());
            var expectedPath = scenario switch
            {
                "date" => "/lastContact",
                "guid" => "/id",
                "owner" => "/ownerId",
                _ => "/status"
            };
            Assert.Contains(envelope.RootElement.GetProperty("errors").EnumerateArray(),
                error => error.GetProperty("path").GetString() == expectedPath);
        }
        finally { await app.StopAsync(); }
    }
}
