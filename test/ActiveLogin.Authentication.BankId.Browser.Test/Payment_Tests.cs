using ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

using Microsoft.Playwright;

using static Microsoft.Playwright.Assertions;

namespace ActiveLogin.Authentication.BankId.Browser.Test;

public class Payment_Tests(BrowserFixture fixture) : Flow_Tests(fixture)
{
    private protected override string OrderKind => "Payment";

    private protected override async Task ChooseDeviceAsync(string device)
    {
        await Page.GotoAsync("/Payment");
        await Page.GetByRole(AriaRole.Button, new() { Name = device, Exact = true }).ClickAsync();
    }

    private protected override async Task ExpectResultAsync()
    {
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Payment Complete" })).ToBeVisibleAsync();
        await Expect(Page.GetByText("Demo Merchant Name")).ToBeVisibleAsync();
        await Expect(Page.GetByText("100,00")).ToBeVisibleAsync();
        await Expect(Page.GetByText(SimulatedName)).ToBeVisibleAsync();
        await Expect(Page.GetByText(SimulatedPersonalIdentityNumber)).ToBeVisibleAsync();
    }

    private protected override async Task ExpectNoResultAsync()
    {
        await Expect(Page.GetByText("Payment Complete")).ToHaveCountAsync(0);
    }
}
