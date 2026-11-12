using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// The fake Coinbase: answers canned JSON per method and path and records every request. A route with several replies
/// answers them in order and repeats the last one; a request to a route nobody set up fails the test loudly.
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    /// <summary>
    /// The queued replies per <c>METHOD path</c> route.
    /// </summary>
    private readonly Dictionary<string, Queue<FakeReply>> _routes = new();

    /// <summary>
    /// Gets every request received, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>
    /// Sets up the reply a route gives; later calls for the same route add to its sequence.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="status">The status to answer.</param>
    /// <param name="body">The JSON body to answer.</param>
    public void Reply(HttpMethod method, string path, HttpStatusCode status, string body)
    {
        ReplyWith(method, path, new FakeReply(status, body));
    }

    /// <summary>
    /// Sets up a route with a reply that is more than a status and a body.
    /// </summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="reply">The reply.</param>
    public void ReplyWith(HttpMethod method, string path, FakeReply reply)
    {
        var key = RouteKey(method, path);
        if (!_routes.TryGetValue(key, out var queue))
        {
            queue = new Queue<FakeReply>();
            _routes[key] = queue;
        }

        queue.Enqueue(reply);
    }

    /// <summary>
    /// Builds the key a route is stored under.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The absolute path.</param>
    /// <returns>The key.</returns>
    private static string RouteKey(HttpMethod method, string path)
    {
        return $"{method} {path}";
    }

    /// <summary>
    /// Builds the body of a canned reply.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <returns>A body that breaks when read, one that announces no length, or a plain sized one.</returns>
    private static HttpContent BuildContent(FakeReply reply)
    {
        if (reply.BodyReadFails)
        {
            return new StreamContent(new FailingReadStream());
        }

        return reply.AnnouncesLength
            ? new StringContent(reply.Body, Encoding.UTF8, "application/json")
            : new UnsizedContent(reply.Body);
    }

    /// <summary>
    /// Answers a request from the canned routes and records it.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    /// <exception cref="InvalidOperationException">Nobody set up a reply for the route of the request.</exception>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var contentHeaders = request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>();
        var headers = request.Headers.Concat(contentHeaders)
            .ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new RecordedRequest(request.Method, uri.Host, uri.AbsolutePath, uri.Query, headers, body));

        var key = RouteKey(request.Method, uri.AbsolutePath);
        if (!_routes.TryGetValue(key, out var queue))
        {
            throw new InvalidOperationException($"The fake Coinbase has no reply for {key}.");
        }

        var reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        return new HttpResponseMessage(reply.Status)
        {
            Content = BuildContent(reply),

            // The client of the host fills in the request an answer belongs to; a fake has to do the same.
            RequestMessage = reply.KnowsItsRequest
                ? new HttpRequestMessage(request.Method, reply.FinalUri ?? uri)
                : null,
        };
    }
}
