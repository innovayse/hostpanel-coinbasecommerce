using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The allow list that bounds the error types a message or a log line can repeat.
/// </summary>
public sealed class CoinbaseCommerceErrorCodesTests
{
    /// <summary>
    /// Every documented error type is reported as it is.
    /// </summary>
    /// <param name="errorType">The error type.</param>
    [Theory]
    [InlineData("already_exists")]
    [InlineData("bad_gateway")]
    [InlineData("forbidden")]
    [InlineData("idempotency_error")]
    [InlineData("internal_server_error")]
    [InlineData("invalid_request")]
    [InlineData("not_found")]
    [InlineData("rate_limit_exceeded")]
    [InlineData("request_canceled")]
    [InlineData("service_unavailable")]
    [InlineData("timed_out")]
    [InlineData("unauthorized")]
    public void Bound_ADocumentedErrorType_IsKept(string errorType)
    {
        Assert.Equal(errorType, CoinbaseCommerceErrorCodes.Bound(errorType));
    }

    /// <summary>
    /// Anything that is not exactly a documented error type is dropped: another case, white space, a new type Coinbase
    /// adds later, or text that could repeat what was sent.
    /// </summary>
    /// <param name="errorType">The error type.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("INVALID_REQUEST")]
    [InlineData("invalid_request ")]
    [InlineData("invalid_request\nsecret")]
    [InlineData("brand_new_error")]
    [InlineData("leaky_detail_marker")]
    public void Bound_AnythingElse_IsDropped(string? errorType)
    {
        Assert.Null(CoinbaseCommerceErrorCodes.Bound(errorType));
    }
}
