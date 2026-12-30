using ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

using Microsoft.Playwright;

using static Microsoft.Playwright.Assertions;

namespace ActiveLogin.Authentication.BankId.Browser.Test;

public class Sign_Tests(BrowserFixture fixture) : Flow_Tests(fixture)
{
    // The sample saves the file by name in the folder for temporary files, so tests must not share a name.
    private readonly string _fileName = $"activelogin-browser-test-{Guid.NewGuid():N}.txt";

    private protected override string OrderKind => "Sign";

    private protected override async Task ChooseDeviceAsync(string device)
    {
        await Page.GotoAsync("/Sign");
        await Page.Locator("input[type=file]").SetInputFilesAsync(new FilePayload
        {
            Name = _fileName,
            MimeType = "text/plain",
            Buffer = "Text to sign"u8.ToArray()
        });
        await Page.GetByRole(AriaRole.Button, new() { Name = device, Exact = true }).ClickAsync();
    }

    private protected override async Task ExpectResultAsync()
    {
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Sign Complete" })).ToBeVisibleAsync();
        await Expect(Page.GetByText(_fileName)).ToBeVisibleAsync();
        await Expect(Page.GetByText(SimulatedName)).ToBeVisibleAsync();
        await Expect(Page.GetByText(SimulatedPersonalIdentityNumber)).ToBeVisibleAsync();
    }

    private protected override async Task ExpectNoResultAsync()
    {
        await Expect(Page.GetByText("Sign Complete")).ToHaveCountAsync(0);
    }
}
