using ActiveLogin.Authentication.BankId.Api.Models;

using CollectState = ActiveLogin.Authentication.BankId.Api.BankIdSimulatedAppApiClient.CollectState;

namespace ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

/// <summary>
/// What BankID answers for one order.
/// </summary>
internal sealed class OrderScript
{
    private OrderScript(ErrorCode? startError, List<CollectState> states)
    {
        StartError = startError;
        States = states;
    }

    public ErrorCode? StartError { get; }

    public List<CollectState> States { get; }

    /// <summary>
    /// The user opens the app and approves, passing through the given pending states first.
    /// </summary>
    public static OrderScript Completes(params CollectHintCode[] pending) =>
        new(null, [.. pending.Select(Pending), new(CollectStatus.Complete, CollectHintCode.UserSign)]);

    /// <summary>
    /// The user never does anything.
    /// </summary>
    public static OrderScript StaysPending() => new(null, [Pending(CollectHintCode.OutstandingTransaction)]);

    /// <summary>
    /// The order is created but fails when its status is read.
    /// </summary>
    public static OrderScript Fails(CollectHintCode hintCode) => new(null, [new(CollectStatus.Failed, hintCode)]);

    /// <summary>
    /// BankID refuses to create the order.
    /// </summary>
    public static OrderScript CannotStart(ErrorCode errorCode) => new(errorCode, [Pending(CollectHintCode.OutstandingTransaction)]);

    private static CollectState Pending(CollectHintCode hintCode) => new(CollectStatus.Pending, hintCode);
}
