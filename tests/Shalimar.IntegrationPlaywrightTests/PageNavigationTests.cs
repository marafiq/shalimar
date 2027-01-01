using Microsoft.Playwright;
using Xunit;

namespace Shalimar.IntegrationPlaywrightTests;

[Collection("Integration")]
[Trait("Category", "Integration")]
public class PageNavigationTests(IntegrationAppFixture fixture)
{
    private const string Media = "application/vnd.shalimar.page.v1+json";
    private static bool IsPage(IRequest request) => request.Headers.TryGetValue("accept", out var accept) && accept.Contains(Media, StringComparison.Ordinal);

    [Fact]
    public async Task DeepLinkBootstrapQueryHistoryAndContextAreConsistent()
    {
        await Check(nameof(DeepLinkBootstrapQueryHistoryAndContextAreConsistent), async page =>
        {
            var requests = new List<string>();
            page.Request += (_, request) => { if (IsPage(request)) requests.Add(request.Url); };
            await page.GotoAsync(fixture.BaseUrl + "/examples/one?q=first");
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Example one");
            await Assertions.Expect(page.GetByTestId("query")).ToHaveTextAsync("first");
            Assert.Empty(requests);
            await page.GetByText("Next example", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Example two");
            await Assertions.Expect(page.GetByTestId("query")).ToHaveTextAsync("next");
            await Assertions.Expect(page.GetByTestId("context-path")).ToHaveTextAsync("/examples/two");
            await Assertions.Expect(page).ToHaveTitleAsync("Example two");
            Assert.Single(requests);
            await page.GoBackAsync();
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Example one");
            await Assertions.Expect(page.GetByTestId("query")).ToHaveTextAsync("first");
            Assert.Equal(2, requests.Count);
            await page.GoForwardAsync();
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Example two");
            Assert.Equal(3, requests.Count);
        });
    }

    [Fact]
    public async Task SlowObsoleteNavigationCannotReplaceNewPage()
    {
        await Check(nameof(SlowObsoleteNavigationCannotReplaceNewPage), async page =>
        {
            await page.AddInitScriptAsync("""
                window.__settledPageFetches = [];
                const originalFetch = window.fetch.bind(window);
                window.fetch = async (...args) => {
                    const isPage = new Headers(args[1]?.headers).get('Accept')?.includes('application/vnd.shalimar.page.v1+json');
                    try { return await originalFetch(...args); }
                    finally { if (isPage) window.__settledPageFetches.push(String(args[0])); }
                };
                """);
            var documents = new List<string>();
            page.Request += (_, request) => {
                if (request.IsNavigationRequest && request.Frame == page.MainFrame) documents.Add(request.Url);
            };
            var intercepted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await page.RouteAsync("**/examples/two**", async route =>
            {
                if (!IsPage(route.Request)) { await route.ContinueAsync(); return; }
                intercepted.TrySetResult();
                await release.Task;
                try { await route.FulfillAsync(new() { Status = 409, ContentType = Media, Body = "{\"protocol\":1,\"kind\":\"reload\"}" }); }
                catch (PlaywrightException) { /* Browser may already have canceled the obsolete request. */ }
                finally { finished.TrySetResult(); }
            });
            await page.GotoAsync(fixture.BaseUrl + "/examples/one");
            await page.GetByText("Next example", new() { Exact = true }).ClickAsync();
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await page.GetByText("Home", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("h1")).ToContainTextAsync("Welcome");
            release.TrySetResult();
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await page.WaitForFunctionAsync("window.__settledPageFetches.some(url => url.includes('/examples/two'))");
            Assert.Single(documents);
            await Assertions.Expect(page.GetByTestId("context-path")).ToHaveTextAsync("/");
            await Assertions.Expect(page).ToHaveTitleAsync("Shalimar App");
            await Assertions.Expect(page).ToHaveURLAsync(fixture.BaseUrl + "/");
        });
    }

    [Theory]
    [InlineData(302)]
    [InlineData(409)]
    public async Task RedirectOrVersionMismatchReloadsRequestedDocument(int status)
    {
        await Check(nameof(RedirectOrVersionMismatchReloadsRequestedDocument) + status, async page =>
        {
            var documents = new List<string>();
            page.Request += (_, request) => { if (request.IsNavigationRequest && request.Frame == page.MainFrame) documents.Add(request.Url); };
            await page.RouteAsync("**/examples/two**", async route =>
            {
                if (!IsPage(route.Request)) { await route.ContinueAsync(); return; }
                await route.FulfillAsync(new() {
                    Status = status, ContentType = Media,
                    Headers = status == 302 ? new Dictionary<string, string> { ["Location"] = "/should-not-fetch-follow" } : null,
                    Body = status == 409 ? "{\"protocol\":1,\"kind\":\"reload\"}" : ""
                });
            });
            await page.GotoAsync(fixture.BaseUrl + "/examples/one");
            await page.GetByText("Next example", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Example two");
            Assert.Equal(2, documents.Count);
            Assert.Contains("/examples/two", documents[1]);
            Assert.DoesNotContain(documents, url => url.Contains("should-not-fetch-follow", StringComparison.Ordinal));
        });
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(500)]
    public async Task ServerFailureShowsErrorInsteadOfBootProps(int status)
    {
        await Check(nameof(ServerFailureShowsErrorInsteadOfBootProps) + status, async page =>
        {
            await page.RouteAsync("**/examples/two**", async route =>
            {
                if (IsPage(route.Request)) await route.FulfillAsync(new() { Status = status, ContentType = Media, Body = "{}" });
                else await route.ContinueAsync();
            });
            await page.GotoAsync(fixture.BaseUrl + "/examples/one");
            await page.GetByText("Next example", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Unable to load page");
            await Assertions.Expect(page.Locator("h1")).ToHaveCountAsync(0);
        });
    }

    private async Task Check(string name, Func<IPage, Task> test)
    {
        var (context, page, diagnostics) = await fixture.NewPageAsync(name);
        try { await test(page); }
        catch (Exception error) { await diagnostics.CaptureFailureAsync(page, error); throw; }
        finally { await diagnostics.FlushAsync(); await context.DisposeAsync(); }
    }
}
