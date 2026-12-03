using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// The fake Square: answers canned JSON per method and path and records every request. A route with several replies
/// answers them in order and repeats the last one; a request to a route nobody set up fails the test loudly.
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    /// <summary>The queued replies per <c>METHOD path</c> route.</summary>
    private readonly Dictionary<string, Queue<FakeReply>> _routes = new();

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>Sets up the reply a route gives; later calls for the same route add to its sequence.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The absolute path of the route, without the query.</param>
    /// <param name="status">The status to answer.</param>
    /// <param name="body">The JSON body to answer.</param>
    /// <param name="accessToken">
    /// The access token the reply is for; <see langword="null"/> answers a call made with any token.
    /// </param>
    public void Reply(HttpMethod method, string path, HttpStatusCode status, string body, string? accessToken = null)
    {
        var key = RouteKey(method, path, accessToken is null ? null : "Bearer " + accessToken);
        if (!_routes.TryGetValue(key, out var queue))
        {
            queue = new Queue<FakeReply>();
            _routes[key] = queue;
        }

        queue.Enqueue(new FakeReply(status, body));
    }

    /// <summary>Replaces every reply queued for a route with one reply.</summary>
    /// <param name="method">The HTTP method of the route.</param>
    /// <param name="path">The path of the route, without a query.</param>
    /// <param name="status">The status of the reply.</param>
    /// <param name="body">The body of the reply.</param>
    public void Replace(HttpMethod method, string path, HttpStatusCode status, string body)
    {
        _routes.Remove(RouteKey(method, path, null));
        Reply(method, path, status, body);
    }

    /// <summary>Builds the key a route is stored under.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The absolute path.</param>
    /// <param name="authorization">
    /// The <c>Authorization</c> header value the route is specific to, or <see langword="null"/> for any.
    /// </param>
    /// <returns>The key.</returns>
    private static string RouteKey(HttpMethod method, string path, string? authorization)
    {
        return authorization is null ? $"{method} {path}" : $"{method} {path} {authorization}";
    }

    /// <summary>Answers a request from the canned routes and records it.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var contentHeaders = request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>();
        var headers = request.Headers.Concat(contentHeaders)
            .ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new RecordedRequest(request.Method, uri.Host, uri.AbsolutePath, headers, body));

        headers.TryGetValue("Authorization", out var authorization);
        var key = RouteKey(request.Method, uri.AbsolutePath, authorization);
        var anyToken = RouteKey(request.Method, uri.AbsolutePath, null);
        if (!_routes.TryGetValue(key, out var queue) && !_routes.TryGetValue(anyToken, out queue))
        {
            throw new InvalidOperationException($"The fake Square has no reply for {key}.");
        }

        var reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        return new HttpResponseMessage(reply.Status)
        {
            Content = new StringContent(reply.Body, Encoding.UTF8, "application/json"),
            RequestMessage = request,
        };
    }
}
