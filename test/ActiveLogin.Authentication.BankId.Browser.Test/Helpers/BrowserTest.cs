using System.Collections.Concurrent;

using Microsoft.Playwright;

using Xunit;

namespace ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

/// <summary>
/// Opens the sample in a clean browser context. If a test fails, it saves a trace with screenshots and network calls.
/// Open it with: pwsh playwright.ps1 show-trace (file)
/// </summary>
public abstract class BrowserTest(BrowserFixture fixture) : IAsyncLifetime
{
    private readonly ConcurrentQueue<string> _pageErrors = new();
    private IBrowserContext? _context;
    private IPage? _page;
    private SampleApp? _app;

    private protected IPage Page => _page ?? throw new InvalidOperationException("Call StartAsync first.");

    private protected string AppUrl => _app?.Url ?? throw new InvalidOperationException("Call StartAsync first.");

    // The page of the library. It has no roles or labels for these, so the documented CSS classes are used.
    private protected ILocator StatusInfo => Page.Locator(".activelogin-bankid-ui--status-info");
    private protected ILocator StatusMessage => Page.Locator(".activelogin-bankid-ui--status-message");
    private protected ILocator Spinner => Page.Locator(".activelogin-bankid-ui--status-spinner");
    private protected ILocator QrCode => Page.Locator(".activelogin-bankid-ui--qr-code-image");
    private protected ILocator CancelButton => Page.Locator(".activelogin-bankid-ui--cancel-button");

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    private protected async Task<ScriptedBankId> StartAsync(OrderScript[] scripts, string locale = "en-US")
    {
        var bankId = new ScriptedBankId(scripts);
        _app = new SampleApp(bankId);

        _context = await fixture.Browser.NewContextAsync(new() { BaseURL = _app.Url, Locale = locale });
        _context.SetDefaultTimeout(15_000);
        await _context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true });

        // The sample loads its style sheet from a CDN. Tests must not depend on the network.
        await _context.RouteAsync(url => new Uri(url).Host != "localhost", route => route.AbortAsync());

        _page = await _context.NewPageAsync();
        _page.PageError += (_, error) => _pageErrors.Enqueue(error);
        return bankId;
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);

        if (_context != null)
        {
            var failed = TestContext.Current.TestState?.Result == TestResult.Failed || !_pageErrors.IsEmpty;
            await _context.Tracing.StopAsync(failed ? new() { Path = GetTracePath() } : null);
            await _context.CloseAsync();
        }

        if (_app != null)
        {
            await _app.DisposeAsync();
        }

        Assert.Empty(_pageErrors);
    }

    private static string GetTracePath()
    {
        var name = TestContext.Current.Test?.UniqueID ?? Guid.NewGuid().ToString("N");
        return Path.Combine(AppContext.BaseDirectory, "traces", $"{TestContext.Current.TestMethod?.MethodName}-{name[..8]}.zip");
    }
}
