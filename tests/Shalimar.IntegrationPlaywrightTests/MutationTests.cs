using System.Text.Json;
using Microsoft.Playwright;
using Xunit;

namespace Shalimar.IntegrationPlaywrightTests;

[Collection("Integration")]
[Trait("Category", "Integration")]
public sealed class MutationTests(IntegrationAppFixture fixture)
{
    [Fact]
    public async Task PackagedClientUsesGeneratedRichContractsAndServerBusinessValidation()
    {
        var (context, page, diagnostics) = await fixture.NewPageAsync(nameof(PackagedClientUsesGeneratedRichContractsAndServerBusinessValidation));
        try
        {
            await page.GotoAsync(fixture.BaseUrl + "/examples/one");
            await page.GetByRole(AriaRole.Button, new() { Name = "Calculate quote" }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("quote-result")).ToHaveTextAsync("Ada: 2 items, total 9.00");
            await page.GetByLabel("Quantity").FillAsync("0");
            await page.GetByRole(AriaRole.Button, new() { Name = "Calculate quote" }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("quote-result")).ToHaveTextAsync("Quantity must be between 1 and 100.");
        }
        catch (Exception error) { await diagnostics.CaptureFailureAsync(page, error); throw; }
        finally { await diagnostics.FlushAsync(); await context.DisposeAsync(); }
    }

    [Fact]
    public async Task AuthenticatedWritesUseCurrentIdentityWithoutDocumentNavigation()
    {
        await using var host = await CookiePageHost.StartAsync();
        var (context, page, diagnostics) = await fixture.NewPageAsync(nameof(AuthenticatedWritesUseCurrentIdentityWithoutDocumentNavigation));
        var documents = 0;
        page.Request += (_, request) => { if (request.IsNavigationRequest && request.Frame == page.MainFrame) documents++; };
        try
        {
            await using var login = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-in/Ada");
            await page.GotoAsync(host.BaseUrl + "/examples/one");
            await page.GetByRole(AriaRole.Button, new() { Name = "Calculate quote" }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("quote-result")).ToHaveTextAsync("Ada: 2 items, total 9.00");
            Assert.Equal(new[] { "Ada" }, host.MutationUsers);
            await using var changedIdentity = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-in/Grace");
            await page.GetByLabel("Customer name").FillAsync("Grace");
            await page.GetByRole(AriaRole.Button, new() { Name = "Calculate quote" }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("quote-result")).ToHaveTextAsync("Grace: 2 items, total 9.00");
            Assert.Equal(new[] { "Ada", "Grace" }, host.MutationUsers);
            Assert.Equal(1, documents);
        }
        catch (Exception error) { await diagnostics.CaptureFailureAsync(page, error); throw; }
        finally { await diagnostics.FlushAsync(); await context.DisposeAsync(); }
    }

    [Fact]
    public async Task LosingAuthenticationDoesNotReplayOrNavigateTheWrite()
    {
        await using var host = await CookiePageHost.StartAsync();
        var (context, page, diagnostics) = await fixture.NewPageAsync(nameof(LosingAuthenticationDoesNotReplayOrNavigateTheWrite));
        try
        {
            await using var login = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-in/Ada");
            await page.GotoAsync(host.BaseUrl + "/examples/one");
            await using var logout = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-out");
            await page.GetByRole(AriaRole.Button, new() { Name = "Calculate quote" }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("quote-result")).ToHaveTextAsync("The result is unknown. No automatic retry was attempted.");
            Assert.Empty(host.MutationUsers);
            Assert.Equal(host.BaseUrl + "/examples/one", page.Url);
            Assert.Single(host.Requests, request => request.Path == "/quotes/demo");
        }
        catch (Exception error) { await diagnostics.CaptureFailureAsync(page, error); throw; }
        finally { await diagnostics.FlushAsync(); await context.DisposeAsync(); }
    }

    [Fact]
    public async Task ConnectionLossAfterCommitIsUnknownAndNeverReplayed()
    {
        await using var host = await CookiePageHost.StartAsync();
        var (context, page, diagnostics) = await fixture.NewPageAsync(nameof(ConnectionLossAfterCommitIsUnknownAndNeverReplayed));
        try
        {
            await using var login = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-in/Ada");
            await page.GotoAsync(host.BaseUrl + "/examples/one");
            await page.RouteAsync("**/quotes/demo", async route =>
            {
                await using var committed = await route.FetchAsync();
                Assert.Equal(200, committed.Status);
                await route.AbortAsync("connectionclosed");
            });
            await page.GetByRole(AriaRole.Button, new() { Name = "Calculate quote" }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("quote-result")).ToHaveTextAsync("The result is unknown. No automatic retry was attempted.");
            Assert.Single(host.MutationUsers);
            Assert.Single(host.Requests, request => request.Path == "/quotes/demo");
            Assert.Equal(host.BaseUrl + "/examples/one", page.Url);
        }
        catch (Exception error) { await diagnostics.CaptureFailureAsync(page, error); throw; }
        finally { await diagnostics.FlushAsync(); await context.DisposeAsync(); }
    }

    [Fact]
    public async Task CrossIdentityTokenAndNestedNullAreRejectedBeforeWrite()
    {
        await using var host = await CookiePageHost.StartAsync();
        var (context, page, diagnostics) = await fixture.NewPageAsync(nameof(CrossIdentityTokenAndNestedNullAreRejectedBeforeWrite));
        try
        {
            await using var login = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-in/Ada");
            await page.GotoAsync(host.BaseUrl + "/examples/one");
            var stale = await page.EvaluateAsync<JsonElement>("async () => (await fetch('/_shalimar/mutation-token')).json()");
            await using var changedIdentity = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-in/Grace");
            var crossIdentity = await PostAsync(page, stale, false);
            Assert.Equal(400, crossIdentity.GetProperty("status").GetInt32());
            Assert.Empty(host.MutationUsers);
            var fresh = await page.EvaluateAsync<JsonElement>("async () => (await fetch('/_shalimar/mutation-token')).json()");
            var nestedNull = await PostAsync(page, fresh, true);
            Assert.Equal(422, nestedNull.GetProperty("status").GetInt32());
            Assert.Contains("/lines/0", nestedNull.GetProperty("body").GetRawText(), StringComparison.Ordinal);
            Assert.Empty(host.MutationUsers);
        }
        catch (Exception error) { await diagnostics.CaptureFailureAsync(page, error); throw; }
        finally { await diagnostics.FlushAsync(); await context.DisposeAsync(); }
    }

    private static Task<JsonElement> PostAsync(IPage page, JsonElement token, bool nestedNull) => page.EvaluateAsync<JsonElement>("""
        async ({token, version, nestedNull}) => {
            const response = await fetch('/quotes/demo', {method: 'POST', headers: {
                'Accept': 'application/vnd.shalimar.mutation.v1+json', 'Content-Type': 'application/vnd.shalimar.mutation.v1+json',
                'X-Shalimar-CSRF': token, 'X-Shalimar-Version': version
            }, body: JSON.stringify({customer: {name: 'Grace', email: null}, lines: nestedNull ? [null] : [{product: 'notebook', quantity: 2}], notes: {}})});
            return {status: response.status, body: await response.json()};
        }
        """, new { token = token.GetProperty("token").GetString(), version = token.GetProperty("assetVersion").GetString(), nestedNull });
}
