using System.Collections.Concurrent;

using ActiveLogin.Authentication.BankId.Api;
using ActiveLogin.Authentication.BankId.Api.Models;

namespace ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

/// <summary>
/// Simulated BankID that follows a script and remembers what it was asked to do. The simulated client in the library
/// is used for each order, but on its own it cannot fail in a predictable way.
/// </summary>
/// <param name="scripts">One script per order. The last one is repeated if more orders are started.</param>
internal sealed class ScriptedBankId(params OrderScript[] scripts) : IBankIdAppApiClient
{
    private readonly ConcurrentDictionary<string, IBankIdAppApiClient> _orders = new();
    private readonly ConcurrentQueue<string> _startedOrders = new();
    private readonly ConcurrentQueue<string> _cancelledOrders = new();
    private int _startAttempts;

    /// <summary>
    /// The kind of each order that was started: Auth, Sign or Payment.
    /// </summary>
    public IReadOnlyCollection<string> StartedOrders => _startedOrders;

    public IReadOnlyCollection<string> CancelledOrders => _cancelledOrders;

    public Task<AuthResponse> AuthAsync(AuthRequest request) =>
        StartAsync("Auth", x => x.AuthAsync(request), x => x.OrderRef);

    public Task<SignResponse> SignAsync(SignRequest request) =>
        StartAsync("Sign", x => x.SignAsync(request), x => x.OrderRef);

    public Task<PaymentResponse> PaymentAsync(PaymentRequest request) =>
        StartAsync("Payment", x => x.PaymentAsync(request), x => x.OrderRef);

    public Task<CollectResponse> CollectAsync(CollectRequest request) =>
        _orders[request.OrderRef].CollectAsync(request);

    public Task<CancelResponse> CancelAsync(CancelRequest request)
    {
        _cancelledOrders.Enqueue(request.OrderRef);
        return _orders[request.OrderRef].CancelAsync(request);
    }

    public Task<PhoneAuthResponse> PhoneAuthAsync(PhoneAuthRequest request) => throw new NotSupportedException();

    public Task<PhoneSignResponse> PhoneSignAsync(PhoneSignRequest request) => throw new NotSupportedException();

    private async Task<T> StartAsync<T>(string kind, Func<IBankIdAppApiClient, Task<T>> start, Func<T, string> getOrderRef)
    {
        var attempt = Interlocked.Increment(ref _startAttempts);
        var script = scripts[Math.Min(attempt, scripts.Length) - 1];
        IBankIdAppApiClient client = new BankIdSimulatedAppApiClient(script.States) { Delay = TimeSpan.Zero };
        if (script.StartError is { } error)
        {
            client = new BankIdErrorSimulatedApiClientDecorator(client, errorRate: 1, new() { [error] = "Simulated error" });
        }

        var response = await start(client);
        _orders[getOrderRef(response)] = client;
        _startedOrders.Enqueue(kind);
        return response;
    }
}
