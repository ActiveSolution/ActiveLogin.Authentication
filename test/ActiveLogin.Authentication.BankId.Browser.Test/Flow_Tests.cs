using ActiveLogin.Authentication.BankId.Api.Models;
using ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

using Microsoft.Playwright;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace ActiveLogin.Authentication.BankId.Browser.Test;

/// <summary>
/// What must work in the same way for login, signing and payment.
/// </summary>
public abstract class Flow_Tests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private protected const string SameDevice = "BankID";
    private protected const string OtherDevice = "BankID with QR Code";

    private protected const string SimulatedName = "GivenName Surname";
    private protected const string SimulatedPersonalIdentityNumber = "199908072391";

    /// <summary>
    /// The kind of order that BankID should receive.
    /// </summary>
    private protected abstract string OrderKind { get; }

    /// <summary>
    /// Goes to the start page of the flow and chooses a device.
    /// </summary>
    private protected abstract Task ChooseDeviceAsync(string device);

    /// <summary>
    /// Checks that the sample got the result.
    /// </summary>
    private protected abstract Task ExpectResultAsync();

    /// <summary>
    /// Checks that the sample did not get a result.
    /// </summary>
    private protected abstract Task ExpectNoResultAsync();

    [Fact]
    public async Task Other_Device_Should_Show_Qr_Code_And_Then_Result()
    {
        // Arrange
        var bankId = await StartAsync([OrderScript.Completes(CollectHintCode.OutstandingTransaction)]);

        // Act
        await ChooseDeviceAsync(OtherDevice);

        // Assert
        await Expect(QrCode).ToBeVisibleAsync();
        await ExpectResultAsync();
        Assert.Equal([OrderKind], bankId.StartedOrders);
        Assert.Empty(bankId.CancelledOrders);
    }

    [Fact]
    public async Task Same_Device_Should_Show_Progress_Without_Qr_Code_And_Then_Result()
    {
        // Arrange
        var bankId = await StartAsync([OrderScript.Completes(CollectHintCode.OutstandingTransaction)]);

        // Act
        await ChooseDeviceAsync(SameDevice);

        // Assert
        await Expect(StatusMessage).ToHaveTextAsync("Trying to start your BankID app.");
        await Expect(QrCode).ToBeHiddenAsync();
        await ExpectResultAsync();
        Assert.Equal([OrderKind], bankId.StartedOrders);
    }

    [Fact]
    public async Task Cancel_Should_Cancel_Order_And_Leave_Page()
    {
        // Arrange
        var bankId = await StartAsync([OrderScript.StaysPending()]);
        await ChooseDeviceAsync(OtherDevice);
        await Expect(QrCode).ToBeVisibleAsync();

        // Act
        await CancelButton.ClickAsync();

        // Assert
        await ExpectStartPageAsync();
        await ExpectNoResultAsync();
        Assert.Single(bankId.StartedOrders);
        Assert.Single(bankId.CancelledOrders);
    }

    [Fact]
    public async Task Failed_Order_Should_Show_Message_And_Stop()
    {
        // Arrange
        var bankId = await StartAsync([OrderScript.Fails(CollectHintCode.UserCancel)]);

        // Act
        await ChooseDeviceAsync(OtherDevice);

        // Assert
        await ExpectErrorAsync("The action was cancelled.");
        Assert.Single(bankId.StartedOrders);

        await CancelButton.ClickAsync();
        await ExpectStartPageAsync();
        await ExpectNoResultAsync();
    }

    [Fact]
    public async Task Order_That_Cannot_Start_Should_Show_Message()
    {
        // Arrange
        var bankId = await StartAsync([OrderScript.CannotStart(ErrorCode.Maintenance)]);

        // Act
        await ChooseDeviceAsync(OtherDevice);

        // Assert
        await ExpectErrorAsync("Something went wrong. Please try again");
        Assert.Empty(bankId.StartedOrders);

        await CancelButton.ClickAsync();
        await ExpectStartPageAsync();
        await ExpectNoResultAsync();
    }

    private async Task ExpectErrorAsync(string message)
    {
        await Expect(StatusMessage).ToHaveTextAsync(message);
        await Expect(StatusInfo).ToContainClassAsync("activelogin-bankid-ui--status-info--error");
        await Expect(Spinner).ToBeHiddenAsync();
        await Expect(QrCode).ToBeHiddenAsync();
    }

    /// <summary>
    /// The user is sent to the start page. The sample shows its login page there, since the user is not logged in.
    /// </summary>
    private async Task ExpectStartPageAsync()
    {
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Active Login" })).ToBeVisibleAsync();
        await Expect(StatusMessage).ToHaveCountAsync(0);
    }
}
