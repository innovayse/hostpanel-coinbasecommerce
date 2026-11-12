namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// A handler that fails the way a broken connection does, so a test can see how the client reports it.
/// </summary>
internal sealed class ThrowingHttpMessageHandler : HttpMessageHandler
{
    /// <summary>
    /// Throws an <see cref="HttpRequestException"/> whose message carries a marker, which must never reach a report.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="HttpRequestException">Always.</exception>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        throw new HttpRequestException("connection_marker_secret");
    }
}
