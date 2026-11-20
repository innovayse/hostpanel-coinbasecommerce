using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Application;

/// <summary>
/// Cancelling a payment: an open checkout is deactivated, one that takes no payment any more is already cancelled, one
/// that is being paid or was paid is never touched, and a refusal is read again before it is believed.
/// </summary>
public sealed class CoinbaseCommerceCancelTests
{
    /// <summary>
    /// The gateway as the host sees it, with the cancel capability.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The gateway through the cancel contract.</returns>
    private static IPaymentCancelPlugin Canceller(GatewayHarness harness)
    {
        return harness.Gateway;
    }

    /// <summary>
    /// Counts the requests made to the deactivation path.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The number of deactivation calls.</returns>
    private static int Deactivations(GatewayHarness harness)
    {
        return harness.Handler.Requests.Count(request => request.Path == CoinbaseCommerceSamples.DeactivatePath());
    }

    /// <summary>
    /// An open checkout is read and then deactivated with an empty POST under a signed token, and the cancellation is
    /// reported with the checkout id as its reference.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPayment_OpenCheckout_IsDeactivated()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("ACTIVE"));
        harness.Handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.DeactivatePath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("DEACTIVATED"));

        var result = await Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, result.GatewayReference);
        Assert.Equal(new[] { HttpMethod.Get, HttpMethod.Post }, harness.Handler.Requests.Select(r => r.Method));
        var post = harness.Handler.Requests[1];
        Assert.Equal(string.Empty, post.Body);
        Assert.StartsWith("Bearer ", post.Headers["Authorization"], StringComparison.Ordinal);
        Assert.False(post.Headers.ContainsKey("X-Idempotency-Key"));
        Assert.Empty(harness.Logger.Warnings);
    }

    /// <summary>
    /// A checkout that takes no payment any more is already cancelled, and nothing is deactivated.
    /// </summary>
    /// <param name="word">The status word of the checkout.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("DEACTIVATED")]
    [InlineData("EXPIRED")]
    [InlineData("FAILED")]
    public async Task CancelPayment_CheckoutThatTakesNoPayment_IsAlreadyCancelled(string word)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(word));

        var result = await Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
        Assert.Null(result.GatewayReference);
        Assert.Equal(0, Deactivations(harness));
    }

    /// <summary>
    /// A checkout that is being paid, was paid or has a status nobody knows is not cancellable and is never touched.
    /// </summary>
    /// <param name="word">The status word of the checkout.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("PROCESSING")]
    [InlineData("COMPLETED")]
    [InlineData("REFUNDED")]
    [InlineData("PARTIALLY_REFUNDED")]
    [InlineData("SOMETHING_NEW")]
    public async Task CancelPayment_CheckoutThatIsBeingPaidOrWasPaid_IsNotCancellable(string word)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(word));

        var result = await Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        Assert.Null(result.GatewayReference);
        Assert.Equal(0, Deactivations(harness));
    }

    /// <summary>
    /// A checkout Coinbase knows in neither environment cannot be paid, so it is already cancelled.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPayment_CheckoutUnknownEverywhere_IsAlreadyCancelled()
    {
        var harness = new GatewayHarness();
        foreach (var sandbox in new[] { true, false })
        {
            harness.Handler.Reply(
                HttpMethod.Get,
                CoinbaseCommerceSamples.CheckoutPath(sandbox: sandbox),
                HttpStatusCode.NotFound,
                CoinbaseCommerceSamples.Error("not_found"));
        }

        var result = await Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
        Assert.Equal(0, Deactivations(harness));
    }

    /// <summary>
    /// A checkout unknown here but known in the other environment is a setup mistake the administrator must see.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPayment_CheckoutOfTheOtherEnvironment_IsRaisedAsAModeMismatch()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.NotFound,
            CoinbaseCommerceSamples.Error("not_found"));
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(sandbox: false),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceRefusalKind.ModeMismatch, ex.Kind);
        Assert.Equal(0, Deactivations(harness));
    }

    /// <summary>
    /// A refused deactivation is read again: a checkout that began to be paid meanwhile is not cancellable, and one
    /// that was deactivated meanwhile is already cancelled.
    /// </summary>
    /// <param name="later">The status word the checkout has when it is read again.</param>
    /// <param name="expected">The outcome.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("PROCESSING", PaymentCancelOutcome.NotCancellable)]
    [InlineData("COMPLETED", PaymentCancelOutcome.NotCancellable)]
    [InlineData("DEACTIVATED", PaymentCancelOutcome.AlreadyCancelled)]
    [InlineData("EXPIRED", PaymentCancelOutcome.AlreadyCancelled)]
    public async Task CancelPayment_RefusedDeactivation_IsReadAgain(string later, PaymentCancelOutcome expected)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, CoinbaseCommerceSamples.CheckoutPath(), HttpStatusCode.OK, CoinbaseCommerceSamples.Checkout("ACTIVE"));
        harness.Handler.Reply(
            HttpMethod.Get, CoinbaseCommerceSamples.CheckoutPath(), HttpStatusCode.OK, CoinbaseCommerceSamples.Checkout(later));
        harness.Handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.DeactivatePath(),
            HttpStatusCode.BadRequest,
            CoinbaseCommerceSamples.Error());

        var result = await Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(expected, result.Outcome);
        Assert.Null(result.GatewayReference);
        Assert.Equal(1, Deactivations(harness));
    }

    /// <summary>
    /// A refusal for another reason, which leaves the checkout open, is a refusal of the plugin: the checkout is not
    /// reported as cancelled.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPayment_RefusedDeactivationOfAnOpenCheckout_IsRefused()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("ACTIVE"));
        harness.Handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.DeactivatePath(),
            HttpStatusCode.Forbidden,
            CoinbaseCommerceSamples.Error());

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceRefusalKind.NotCancelled, ex.Kind);
        Assert.DoesNotContain(CoinbaseCommerceSamples.LeakMarker, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A deactivation that is answered with a checkout that is still open is a refusal of the plugin.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPayment_AnswerThatLeavesTheCheckoutOpen_IsRefused()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("ACTIVE"));
        harness.Handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.DeactivatePath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceRefusalKind.NotCancelled, ex.Kind);
    }

    /// <summary>
    /// A deactivation answered with a status nobody knows is not cancellable, and a warning says why.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPayment_AnswerWithAnUnknownStatus_IsNotCancellableWithAWarning()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("ACTIVE"));
        harness.Handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.DeactivatePath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("SOMETHING_NEW"));

        var result = await Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        var warning = Assert.Single(harness.Logger.Warnings);
        Assert.Contains(CoinbaseCommerceSamples.CheckoutId, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer for another checkout than the one asked about is never believed, on the read or after the call.
    /// </summary>
    /// <param name="onTheRead"><see langword="true"/> when the read is the one answered for another checkout.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelPayment_AnswerForAnotherCheckout_IsRefused(bool onTheRead)
    {
        var harness = new GatewayHarness();
        var other = new string('b', 24);
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("ACTIVE", id: onTheRead ? other : CoinbaseCommerceSamples.CheckoutId));
        harness.Handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.DeactivatePath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("DEACTIVATED", id: other));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceRefusalKind.AnswerForAnotherResource, ex.Kind);
    }

    /// <summary>
    /// A fault of Coinbase while deactivating is raised, so the host asks again, and is not read as an outcome.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPayment_ServerFault_IsRaised()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("ACTIVE"));
        harness.Handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.DeactivatePath(),
            HttpStatusCode.InternalServerError,
            CoinbaseCommerceSamples.Error());

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => Canceller(harness).CancelPaymentAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.ServerError, ex.Kind);
    }

    /// <summary>
    /// An id that is not a checkout id Coinbase writes is refused before any call, so it can never reach a path.
    /// </summary>
    /// <param name="id">The id the host names.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("../checkouts")]
    [InlineData("ABCDEF")]
    public async Task CancelPayment_IdOfAnotherShape_IsRefusedBeforeAnyCall(string id)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => Canceller(harness).CancelPaymentAsync(id, default));

        Assert.Empty(harness.Handler.Requests);
    }
}
