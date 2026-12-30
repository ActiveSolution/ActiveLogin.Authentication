using ActiveLogin.Authentication.BankId.Api.Models;
using ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

using Microsoft.Playwright;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace ActiveLogin.Authentication.BankId.Browser.Test;

/// <summary>
/// How the page behaves while the user waits. The browser code is the same for all flows, so login is enough here.
/// </summary>
public class BankIdPage_Tests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Fact]
    public async Task Qr_Code_Should_Keep_Changing()
    {
        // Arrange
        await StartAsync([OrderScript.StaysPending()]);
        await LoginWithQrCodeAsync();
        await Expect(QrCode).ToBeVisibleAsync();

        // Act
        var images = new HashSet<string>();
        for (var i = 0; i < 3; i++)
        {
            var image = await QrCode.GetAttributeAsync("src");
            Assert.StartsWith("data:image/png;base64,", image);
            Assert.True(images.Add(image!), "An earlier QR code was shown again.");
            await Expect(QrCode).Not.ToHaveAttributeAsync("src", image!);
        }

        // Assert
        Assert.Equal(3, images.Count);
    }

    [Fact]
    public async Task Qr_Code_That_Expires_Should_Start_A_New_Order()
    {
        // Arrange
        var bankId = await StartAsync([
            OrderScript.Fails(CollectHintCode.StartFailed),
            OrderScript.Completes(CollectHintCode.OutstandingTransaction)]);

        // Act
        await LoginWithQrCodeAsync();

        // Assert
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Welcome GivenName!" })).ToBeVisibleAsync();
        Assert.Equal(["Auth", "Auth"], bankId.StartedOrders);
    }

    [Fact]
    public async Task Message_Should_Follow_What_The_User_Does()
    {
        // Arrange
        await StartAsync([OrderScript.Completes(CollectHintCode.OutstandingTransaction, CollectHintCode.UserSign)]);

        // Act
        await LoginWithQrCodeAsync();

        // Assert
        await Expect(StatusMessage).ToHaveTextAsync("Start your BankID app.");
        await Expect(StatusMessage).ToHaveTextAsync("Enter your security code in the BankID app and select Identify or Sign.");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Welcome GivenName!" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Swedish_Browser_Should_Get_Swedish_Texts()
    {
        // Arrange
        await StartAsync([OrderScript.StaysPending()], locale: "sv-SE");

        // Act
        await LoginWithQrCodeAsync();

        // Assert
        await Expect(StatusMessage).ToHaveTextAsync("Starta BankID-appen");
        await Expect(CancelButton).ToHaveTextAsync("Avbryt");
    }

    private async Task LoginWithQrCodeAsync()
    {
        await Page.GotoAsync("/");
        await Page.GetByRole(AriaRole.Link, new() { Name = "BankID with QR Code" }).ClickAsync();
    }
}
