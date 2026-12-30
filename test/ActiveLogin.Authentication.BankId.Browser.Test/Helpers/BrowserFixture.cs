using ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

using Microsoft.Playwright;

using Xunit;

[assembly: AssemblyFixture(typeof(BrowserFixture))]

namespace ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

/// <summary>
/// One browser process for all tests. Each test opens its own context, which has its own cookies and storage.
/// </summary>
public sealed class BrowserFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public IBrowser Browser => _browser ?? throw new InvalidOperationException("The browser has not been started.");

    public async ValueTask InitializeAsync()
    {
        // The page asks for the status every other second, so a result takes some seconds even on a fast machine.
        Assertions.SetDefaultExpectTimeout(20_000);

        // Does nothing if the version that Playwright needs is already there.
        var exitCode = Microsoft.Playwright.Program.Main(["install", "--only-shell", "--no-progress", "chromium"]);
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"Could not install the browser. Playwright returned {exitCode}.");
        }

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();

        UseOwnTempFolder();
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser != null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
    }

    /// <summary>
    /// The sample saves files to sign in the folder for temporary files and leaves them there.
    /// </summary>
    private static void UseOwnTempFolder()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "temp");
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Directory.CreateDirectory(folder);
        Environment.SetEnvironmentVariable(OperatingSystem.IsWindows() ? "TMP" : "TMPDIR", folder);
    }
}
