using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ActiveLogin.Authentication.BankId.Api.Models;
using Xunit;

namespace ActiveLogin.Authentication.BankId.Api.Test;

public class BankIdSimulatedAppApiClient_Tests
{
    private readonly BankIdSimulatedAppApiClient _bankIdAppClient;

    public BankIdSimulatedAppApiClient_Tests()
    {
        _bankIdAppClient = new BankIdSimulatedAppApiClient
        {
            Delay = TimeSpan.Zero
        };
    }

    [Fact]
    public async Task AuthAsync_MultipleAuthAtTheSameTime__ShouldThrow()
    {
        // Arange

        // Act
        await _bankIdAppClient.AuthAsync(new AuthRequest("1.1.1.1"));

        // Assert
        await Assert.ThrowsAsync<BankIdApiException>(() => _bankIdAppClient.AuthAsync(new AuthRequest("1.1.1.2")));
    }

    [Fact]
    public async Task AuthAsync_OneAuthAtTheTime__ShouldBeAllowed()
    {
        // Arange

        // Act
        var firstAuthResponse = await _bankIdAppClient.AuthAsync(new AuthRequest("1.1.1.1"));
        CollectResponse firstCollectResponse;
        do
        {
            firstCollectResponse = await _bankIdAppClient.CollectAsync(new CollectRequest(firstAuthResponse.OrderRef));
        } while (firstCollectResponse.GetCollectStatus() != CollectStatus.Complete);

        var secondAuthResponse = await _bankIdAppClient.AuthAsync(new AuthRequest("1.1.1.2"));
        CollectResponse secondCollectResponse;
        do
        {
            secondCollectResponse = await _bankIdAppClient.CollectAsync(new CollectRequest(secondAuthResponse.OrderRef));
        } while (secondCollectResponse.GetCollectStatus() != CollectStatus.Complete);

        // Assert
    }

    [Fact]
    public async Task PhoneAuthAsync_MultiplePhoneAuthAtTheSameTime__ShouldThrow()
    {
        // Arange
        var personalNumber = "201801012392";

        // Act
        await _bankIdAppClient.PhoneAuthAsync(new PhoneAuthRequest(personalNumber, CallInitiator.User));

        // Assert
        await Assert.ThrowsAsync<BankIdApiException>(() => _bankIdAppClient.PhoneAuthAsync(new PhoneAuthRequest(personalNumber, CallInitiator.User)));
    }

    [Fact]
    public async Task PhoneAuthAsync_OneAuthAtTheTime__ShouldBeAllowed()
    {
        // Arange

        // Act
        var firstAuthResponse = await _bankIdAppClient.PhoneAuthAsync(new PhoneAuthRequest("201801012392", CallInitiator.User));
        CollectResponse firstCollectResponse;
        do
        {
            firstCollectResponse = await _bankIdAppClient.CollectAsync(new CollectRequest(firstAuthResponse.OrderRef));
        } while (firstCollectResponse.GetCollectStatus() != CollectStatus.Complete);

        var secondAuthResponse = await _bankIdAppClient.PhoneAuthAsync(new PhoneAuthRequest("201801012392", CallInitiator.User));
        CollectResponse secondCollectResponse;
        do
        {
            secondCollectResponse = await _bankIdAppClient.CollectAsync(new CollectRequest(secondAuthResponse.OrderRef));
        } while (secondCollectResponse.GetCollectStatus() != CollectStatus.Complete);

        // Assert
    }

    [Fact]
    public async Task AuthAsync_PhoneAuthAsync_MultipleDifferentAuthAtTheSameTime__ShouldThrow()
    {
        // Arange

        // Act
        await _bankIdAppClient.AuthAsync(new AuthRequest("1.1.1.1"));

        // Assert
        await Assert.ThrowsAsync<BankIdApiException>(() => _bankIdAppClient.PhoneAuthAsync(new PhoneAuthRequest("199908072391", CallInitiator.User)));
    }

    [Fact]
    public async Task AuthAsync_PhoneAuthAsync_OneAuthAtTheTime__ShouldBeAllowed()
    {
        // Arange

        // Act
        var firstAuthResponse = await _bankIdAppClient.AuthAsync(new AuthRequest("1.1.1.1"));
        CollectResponse firstCollectResponse;
        do
        {
            firstCollectResponse = await _bankIdAppClient.CollectAsync(new CollectRequest(firstAuthResponse.OrderRef));
        } while (firstCollectResponse.GetCollectStatus() != CollectStatus.Complete);

        var secondAuthResponse = await _bankIdAppClient.PhoneAuthAsync(new PhoneAuthRequest("199908072391", CallInitiator.User));
        CollectResponse secondCollectResponse;
        do
        {
            secondCollectResponse = await _bankIdAppClient.CollectAsync(new CollectRequest(secondAuthResponse.OrderRef));
        } while (secondCollectResponse.GetCollectStatus() != CollectStatus.Complete);

        // Assert
    }

    [Fact]
    public async Task CollectAsync_WithDefaultValuesInConstructor__ShouldReturnPersonInfo()
    {
        // Arange
        var bankIdClient = new BankIdSimulatedAppApiClient("gn", "sn", "n", "201801012392")
        {
            Delay = TimeSpan.Zero
        };

        // Act
        var authResponse = await bankIdClient.AuthAsync(new AuthRequest("1.1.1.1"));
        CollectResponse collectResponse;
        do
        {
            collectResponse = await bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef));
        } while (collectResponse.GetCollectStatus() != CollectStatus.Complete);

        // Assert
        Assert.Equal("gn", collectResponse.CompletionData.User.GivenName);
        Assert.Equal("sn", collectResponse.CompletionData.User.Surname);
        Assert.Equal("n", collectResponse.CompletionData.User.Name);
        Assert.Equal("201801012392", collectResponse.CompletionData.User.PersonalIdentityNumber);
    }

    [Fact]
    public async Task CollectAsync_WithSpecifiedEndUserIp_InAuthRequest__ShouldReturnPersonInfo_WithEndUserIp_AndPin()
    {
        // Arange
        var bankIdClient = new BankIdSimulatedAppApiClient("x", "x", "x", "201801012392")
        {
            Delay = TimeSpan.Zero
        };

        // Act
        var authResponse = await bankIdClient.AuthAsync(new AuthRequest("2.2.2.2"));
        CollectResponse collectResponse;
        do
        {
            collectResponse = await bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef));
        } while (collectResponse.GetCollectStatus() != CollectStatus.Complete);

        // Assert
        Assert.Equal("2.2.2.2", collectResponse.CompletionData.Device.IpAddress);
        Assert.Equal("201801012392", collectResponse.CompletionData.User.PersonalIdentityNumber);
    }

    [Fact]
    public async Task CancelAsync_CancelsTheCollectFlow()
    {
        // Arange
        var statuses = new List<BankIdSimulatedAppApiClient.CollectState>
        {
            new BankIdSimulatedAppApiClient.CollectState(CollectStatus.Pending, CollectHintCode.OutstandingTransaction),
            new BankIdSimulatedAppApiClient.CollectState(CollectStatus.Pending, CollectHintCode.Started),
            new BankIdSimulatedAppApiClient.CollectState(CollectStatus.Complete, CollectHintCode.UserSign)
        };
        var bankIdClient = new BankIdSimulatedAppApiClient(statuses)
        {
            Delay = TimeSpan.Zero
        };

        // Act
        var authResponse = await bankIdClient.AuthAsync(new AuthRequest("1.1.1.1"));
        await bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef));
        await bankIdClient.CancelAsync(new CancelRequest(authResponse.OrderRef));

        // Assert
        await Assert.ThrowsAsync<BankIdApiException>(() => bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef)));
    }

    [Theory]
    [InlineData("auth", CollectHintCode.UserCancel)]
    [InlineData("sign", CollectHintCode.UserCancel)]
    [InlineData("payment", CollectHintCode.UserCancel)]
    [InlineData("phoneAuth", CollectHintCode.UserCancel)]
    [InlineData("phoneSign", CollectHintCode.UserCancel)]
    [InlineData("auth", CollectHintCode.StartFailed)]
    [InlineData("sign", CollectHintCode.StartFailed)]
    [InlineData("payment", CollectHintCode.StartFailed)]
    [InlineData("phoneAuth", CollectHintCode.StartFailed)]
    [InlineData("phoneSign", CollectHintCode.StartFailed)]
    public async Task CollectAsync_FailedOrder__AllowsNewOrder(string orderType, CollectHintCode hintCode)
    {
        var client = new BankIdSimulatedAppApiClient(new List<BankIdSimulatedAppApiClient.CollectState>
        {
            new(CollectStatus.Failed, hintCode)
        }) { Delay = TimeSpan.Zero };
        var first = await client.AuthAsync(new AuthRequest("192.0.2.1"));

        var failed = await client.CollectAsync(new CollectRequest(first.OrderRef));

        Assert.Equal(CollectStatus.Failed, failed.GetCollectStatus());
        Assert.Equal(hintCode, failed.GetCollectHintCode());
        Assert.Null(failed.CompletionData);
        var exception = await Assert.ThrowsAsync<BankIdApiException>(() => client.CollectAsync(new CollectRequest(first.OrderRef)));
        Assert.Equal(ErrorCode.NotFound, exception.ErrorCode);

        var nextOrderRef = orderType switch
        {
            "auth" => (await client.AuthAsync(new AuthRequest("192.0.2.1"))).OrderRef,
            "sign" => (await client.SignAsync(new SignRequest("192.0.2.1", "test"))).OrderRef,
            "payment" => (await client.PaymentAsync(new PaymentRequest("192.0.2.1", new UserVisibleTransaction("npa", new Recipient("merchant"))))).OrderRef,
            "phoneAuth" => (await client.PhoneAuthAsync(new PhoneAuthRequest("199908072391", CallInitiator.User))).OrderRef,
            "phoneSign" => (await client.PhoneSignAsync(new PhoneSignRequest("199908072391", CallInitiator.User, "test"))).OrderRef,
            _ => throw new ArgumentOutOfRangeException(nameof(orderType))
        };
        Assert.False(string.IsNullOrEmpty(nextOrderRef));
        Assert.NotEqual(first.OrderRef, nextOrderRef);
    }

    [Fact]
    public async Task AuthAsync_AfterPendingThenUserCancel__AllowsImmediateRetry()
    {
        var client = new BankIdSimulatedAppApiClient(new List<BankIdSimulatedAppApiClient.CollectState>
        {
            new(CollectStatus.Pending, CollectHintCode.OutstandingTransaction),
            new(CollectStatus.Failed, CollectHintCode.UserCancel)
        }) { Delay = TimeSpan.Zero };
        var first = await client.AuthAsync(new AuthRequest("192.0.2.1"));

        var pending = await client.CollectAsync(new CollectRequest(first.OrderRef));
        var failed = await client.CollectAsync(new CollectRequest(first.OrderRef));
        var second = await client.AuthAsync(new AuthRequest("192.0.2.1"));

        Assert.Equal(CollectStatus.Pending, pending.GetCollectStatus());
        Assert.Equal(CollectHintCode.OutstandingTransaction, pending.GetCollectHintCode());
        Assert.Equal(CollectStatus.Failed, failed.GetCollectStatus());
        Assert.Equal(CollectHintCode.UserCancel, failed.GetCollectHintCode());
        Assert.False(string.IsNullOrEmpty(second.OrderRef));
        Assert.NotEqual(first.OrderRef, second.OrderRef);
    }

    [Fact]
    public async Task AuthAsync_WhileOrderIsPending__CancelsOrderAndThrows()
    {
        var first = await _bankIdAppClient.AuthAsync(new AuthRequest("192.0.2.1"));
        var pending = await _bankIdAppClient.CollectAsync(new CollectRequest(first.OrderRef));

        var exception = await Assert.ThrowsAsync<BankIdApiException>(() => _bankIdAppClient.AuthAsync(new AuthRequest("192.0.2.1")));
        var collectException = await Assert.ThrowsAsync<BankIdApiException>(() => _bankIdAppClient.CollectAsync(new CollectRequest(first.OrderRef)));

        Assert.Equal(CollectStatus.Pending, pending.GetCollectStatus());
        Assert.Equal(ErrorCode.AlreadyInProgress, exception.ErrorCode);
        Assert.Equal(ErrorCode.NotFound, collectException.ErrorCode);
    }

    [Fact]
    public async Task CollectAsync_AfterComplete__ThrowsNotFound()
    {
        var client = new BankIdSimulatedAppApiClient(BankIdSimulatedAppApiClient.FastCollectStates)
        {
            Delay = TimeSpan.Zero
        };
        var order = await client.AuthAsync(new AuthRequest("192.0.2.1"));
        await client.CollectAsync(new CollectRequest(order.OrderRef));
        var complete = await client.CollectAsync(new CollectRequest(order.OrderRef));

        var exception = await Assert.ThrowsAsync<BankIdApiException>(() => client.CollectAsync(new CollectRequest(order.OrderRef)));

        Assert.Equal(CollectStatus.Complete, complete.GetCollectStatus());
        Assert.Equal(ErrorCode.NotFound, exception.ErrorCode);
    }

    [Fact]
    public async Task CollectAsync_WithCustomCollectStates__ShouldReturnConfiguredStates()
    {
        // Arange
        var states = new List<BankIdSimulatedAppApiClient.CollectState>
        {
            new(CollectStatus.Pending, CollectHintCode.NoClient),
            new(CollectStatus.Complete, CollectHintCode.UserSign)
        };
        var bankIdClient = new BankIdSimulatedAppApiClient(states)
        {
            Delay = TimeSpan.Zero
        };

        // Act
        var authResponse = await bankIdClient.AuthAsync(new AuthRequest("1.1.1.1"));
        var firstCollectResponse = await bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef));
        var secondCollectResponse = await bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef));

        // Assert
        Assert.Equal(CollectStatus.Pending, firstCollectResponse.GetCollectStatus());
        Assert.Equal(CollectHintCode.NoClient, firstCollectResponse.GetCollectHintCode());
        Assert.Equal(CollectStatus.Complete, secondCollectResponse.GetCollectStatus());
        Assert.Equal(CollectHintCode.UserSign, secondCollectResponse.GetCollectHintCode());
    }

    [Fact]
    public async Task CollectAsync_WithFastCollectStates__ShouldCompleteAfterOnePendingState()
    {
        // Arange
        var bankIdClient = new BankIdSimulatedAppApiClient(BankIdSimulatedAppApiClient.FastCollectStates)
        {
            Delay = TimeSpan.Zero
        };

        // Act
        var authResponse = await bankIdClient.AuthAsync(new AuthRequest("1.1.1.1"));
        var firstCollectResponse = await bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef));
        var secondCollectResponse = await bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef));

        // Assert
        Assert.Equal(CollectStatus.Pending, firstCollectResponse.GetCollectStatus());
        Assert.Equal(CollectStatus.Complete, secondCollectResponse.GetCollectStatus());
    }

    [Fact]
    public async Task CollectAsync_WithCustomCollectStates__ShouldNotBeAffectedByChangesToOriginalList()
    {
        // Arange
        var states = new List<BankIdSimulatedAppApiClient.CollectState>
        {
            new(CollectStatus.Pending, CollectHintCode.NoClient),
            new(CollectStatus.Complete, CollectHintCode.UserSign)
        };
        var bankIdClient = new BankIdSimulatedAppApiClient(states)
        {
            Delay = TimeSpan.Zero
        };
        states.Clear();

        // Act
        var authResponse = await bankIdClient.AuthAsync(new AuthRequest("1.1.1.1"));
        var collectResponse = await bankIdClient.CollectAsync(new CollectRequest(authResponse.OrderRef));

        // Assert
        Assert.Equal(CollectStatus.Pending, collectResponse.GetCollectStatus());
        Assert.Equal(CollectHintCode.NoClient, collectResponse.GetCollectHintCode());
    }

    [Fact]
    public void Constructor_WithNullCollectStates__ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new BankIdSimulatedAppApiClient(null!));
    }

    [Fact]
    public void Constructor_WithEmptyCollectStates__ShouldThrowArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new BankIdSimulatedAppApiClient(new List<BankIdSimulatedAppApiClient.CollectState>()));
    }
}
