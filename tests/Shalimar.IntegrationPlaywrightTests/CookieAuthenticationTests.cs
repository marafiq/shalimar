using Microsoft.Playwright;
using Xunit;

namespace Shalimar.IntegrationPlaywrightTests;

[Collection("Integration")]
[Trait("Category", "Integration")]
public sealed class CookieAuthenticationTests(IntegrationAppFixture fixture)
{
    [Theory]
    [InlineData("q=1.0", "1.0")]
    [InlineData("q=123456789012345678901", "123456789012345678901")]
    [InlineData("q=a&q=b", "a,b")]
    public async Task DeepLinkPreservesServerQueryAndConsumesBootstrap(string query, string expected)
    {
        await using var host = await CookiePageHost.StartAsync();
        var (context, page, diagnostics) = await fixture.NewPageAsync(nameof(DeepLinkPreservesServerQueryAndConsumesBootstrap) + expected);
        try
        {
            await using var login = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-in/Ada");
            Assert.True(login.Ok);
            await page.GotoAsync(host.BaseUrl + "/examples/one?" + query);
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Example one");
            await Assertions.Expect(page.GetByTestId("query")).ToHaveTextAsync("Ada|" + expected);
            await Assertions.Expect(page.GetByTestId("environment")).ToHaveTextAsync("Ada");
            Assert.DoesNotContain(host.Requests, request => request.Page);
        }
        catch (Exception error) { await diagnostics.CaptureFailureAsync(page, error); throw; }
        finally { await diagnostics.FlushAsync(); await context.DisposeAsync(); }
    }

    [Fact]
    public async Task RealCookieChallengeHandsOffToDocumentThenCommitsFreshIdentity()
    {
        await using var host = await CookiePageHost.StartAsync();
        var (context, page, diagnostics) = await fixture.NewPageAsync(nameof(RealCookieChallengeHandsOffToDocumentThenCommitsFreshIdentity));
        var documents = new List<string>(); var errors = new List<string>();
        page.Request += (_, request) => { if (request.IsNavigationRequest && request.Frame == page.MainFrame) documents.Add(new Uri(request.Url).AbsolutePath); };
        page.PageError += (_, error) => errors.Add(error);
        try
        {
            await page.GotoAsync(host.BaseUrl + "/");
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Welcome anonymous");
            await page.GetByText("Open example", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Sign in");
            Assert.Equal(new[] { "/", "/examples/one", "/login" }, documents);
            Assert.Single(host.Requests, r => r.Page);
            Assert.DoesNotContain(host.Requests, r => r.Page && r.Path == "/login");
            Assert.Equal(0, await page.Locator("#__SHALIMAR_PAGE__").CountAsync());
            await page.GetByRole(AriaRole.Button, new() { Name = "Sign in as Ada" }).ClickAsync();
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Example one");
            await Assertions.Expect(page.GetByTestId("environment")).ToHaveTextAsync("Ada");
            await Assertions.Expect(page.GetByTestId("query")).ToHaveTextAsync("Ada|");
            Assert.Single(host.Requests, r => r.Page); // New document consumed its own bootstrap.
            await page.GetByText("Next example", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("query")).ToHaveTextAsync("Ada|next");
            await Assertions.Expect(page.GetByTestId("context-path")).ToHaveTextAsync("/examples/two");
            await Assertions.Expect(page.GetByTestId("environment")).ToHaveTextAsync("Ada");
            Assert.Equal(2, host.Requests.Count(r => r.Page));
            await using var logout = await context.APIRequest.PostAsync(host.BaseUrl + "/test-sign-out");
            Assert.Equal(204, logout.Status);
            await page.GetByText("Home", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Welcome anonymous");
            await page.GetByText("Open example", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Sign in");
            await page.GetByRole(AriaRole.Button, new() { Name = "Sign in as Grace" }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("environment")).ToHaveTextAsync("Grace");
            await Assertions.Expect(page.GetByTestId("query")).ToHaveTextAsync("Grace|");
            await page.GetByText("Next example", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("query")).ToHaveTextAsync("Grace|next");
            await Assertions.Expect(page.GetByTestId("environment")).ToHaveTextAsync("Grace");
            Assert.Contains(host.Requests, r => r.Page && r.Path == "/examples/two" && r.User == "Ada");
            Assert.Contains(host.Requests, r => r.Page && r.Path == "/examples/two" && r.User == "Grace");
            Assert.DoesNotContain(host.Requests, r => r.Page && r.Path == "/login");
            Assert.Empty(errors);
        }
        catch (Exception error) { await diagnostics.CaptureFailureAsync(page, error); throw; }
        finally { await diagnostics.FlushAsync(); await context.DisposeAsync(); }
    }
}
