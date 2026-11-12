using System.Net;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Infrastructure;

/// <summary>
/// The message of a failed call: one sentence per kind, and a refusal of a kind that does not exist.
/// </summary>
public sealed class CoinbaseCommerceApiExceptionTests
{
    /// <summary>
    /// Every kind is worded in its own way, with the status only where there is one to show.
    /// </summary>
    /// <param name="kind">The name of the kind.</param>
    /// <param name="expected">The message it must have.</param>
    [Theory]
    [InlineData(nameof(CoinbaseCommerceFailureKind.Timeout), "Coinbase Commerce refund checkout failed: timed out.")]
    [InlineData(
        nameof(CoinbaseCommerceFailureKind.Transport),
        "Coinbase Commerce refund checkout failed: could not be reached.")]
    [InlineData(
        nameof(CoinbaseCommerceFailureKind.Unreadable),
        "Coinbase Commerce refund checkout failed: the answer was not readable.")]
    [InlineData(
        nameof(CoinbaseCommerceFailureKind.TooLarge),
        "Coinbase Commerce refund checkout failed: the answer was too large.")]
    [InlineData(
        nameof(CoinbaseCommerceFailureKind.RedirectedAway),
        "Coinbase Commerce refund checkout failed: the answer came from another address.")]
    [InlineData(nameof(CoinbaseCommerceFailureKind.NotFound), "Coinbase Commerce refund checkout failed: HTTP 422.")]
    [InlineData(nameof(CoinbaseCommerceFailureKind.Refused), "Coinbase Commerce refund checkout failed: HTTP 422.")]
    [InlineData(nameof(CoinbaseCommerceFailureKind.RateLimited), "Coinbase Commerce refund checkout failed: HTTP 422.")]
    [InlineData(nameof(CoinbaseCommerceFailureKind.ServerError), "Coinbase Commerce refund checkout failed: HTTP 422.")]
    public void Message_EveryKindHasItsOwnWording(string kind, string expected)
    {
        var exception = new CoinbaseCommerceApiException(
            "refund checkout",
            Enum.Parse<CoinbaseCommerceFailureKind>(kind),
            HttpStatusCode.UnprocessableEntity);

        Assert.Equal(expected, exception.Message);
    }

    /// <summary>
    /// The documented error type is added to the message after the status.
    /// </summary>
    [Fact]
    public void Message_AnErrorType_FollowsTheStatus()
    {
        var exception = new CoinbaseCommerceApiException(
            "get checkout",
            CoinbaseCommerceFailureKind.Refused,
            HttpStatusCode.BadRequest,
            "invalid_request");

        Assert.Equal("Coinbase Commerce get checkout failed: HTTP 400 invalid_request.", exception.Message);
    }

    /// <summary>
    /// A kind that status-bearing failures carry without a status says there was no usable response.
    /// </summary>
    [Fact]
    public void Message_AStatusKindWithoutAStatus_SaysThereWasNoUsableResponse()
    {
        var exception = new CoinbaseCommerceApiException("get checkout", CoinbaseCommerceFailureKind.Refused);

        Assert.Equal("Coinbase Commerce get checkout failed: no usable response.", exception.Message);
    }

    /// <summary>
    /// The exception keeps no inner exception and prints nothing beyond its own message and stack.
    /// </summary>
    [Fact]
    public void ToString_HoldsNoInnerExceptionAndOnlyTheMessage()
    {
        var exception = new CoinbaseCommerceApiException("get checkout", CoinbaseCommerceFailureKind.Transport);

        Assert.Null(exception.InnerException);
        Assert.StartsWith(
            "Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.CoinbaseCommerceApiException: "
            + "Coinbase Commerce get checkout failed: could not be reached.",
            exception.ToString(),
            StringComparison.Ordinal);
        Assert.DoesNotContain("--->", exception.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A value that is not a defined kind is refused, never worded as some other kind.
    /// </summary>
    [Fact]
    public void Constructor_AnUndefinedKind_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CoinbaseCommerceApiException("get checkout", (CoinbaseCommerceFailureKind)0));
    }
}
