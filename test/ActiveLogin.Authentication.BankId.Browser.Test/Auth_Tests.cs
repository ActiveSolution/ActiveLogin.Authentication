using ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

using Microsoft.Playwright;

using static Microsoft.Playwright.Assertions;

namespace ActiveLogin.Authentication.BankId.Browser.Test;

public class Auth_Tests(BrowserFixture fixture) : Flow_Tests(fixture)
{
    private protected override string OrderKind => "Auth";

    private ILocator Logout => Page.GetByRole(AriaRole.Button, new() { Name = "Logout" });

    private protected override async Task ChooseDeviceAsync(string device)
    {
        await Page.GotoAsync("/");
        await Page.GetByRole(AriaRole.Link, new() { Name = device, Exact = true }).ClickAsync();
    }

    private protected override async Task ExpectResultAsync()
    {
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Welcome GivenName!" })).ToBeVisibleAsync();
        await Expect(Page.GetByText(SimulatedPersonalIdentityNumber).First).ToBeVisibleAsync();
        await Expect(Logout).ToBeVisibleAsync();
    }

    private protected override async Task ExpectNoResultAsync()
    {
        await Page.GotoAsync("/");
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = OtherDevice })).ToBeVisibleAsync();
        await Expect(Logout).ToHaveCountAsync(0);
    }
}
