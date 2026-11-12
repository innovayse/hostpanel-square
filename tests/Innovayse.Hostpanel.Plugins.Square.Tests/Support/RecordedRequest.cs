using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>One request the plugin sent to the fake Square, captured for assertions.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Host">The host the request was addressed to, for example <c>connect.squareupsandbox.com</c>.</param>
/// <param name="Path">The absolute path of the request, without the query.</param>
/// <param name="Headers">
/// Every request and content header, names compared without case, values joined with a comma.
/// </param>
/// <param name="Body">The request body text; empty when there was none.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Host,
    string Path,
    IReadOnlyDictionary<string, string> Headers,
    string Body)
{
    /// <summary>
    /// Reads the body as one of the plugin's own request records, so a test checks what was really sent.
    /// </summary>
    /// <typeparam name="T">The request record.</typeparam>
    /// <returns>The record the body holds.</returns>
    public T Read<T>()
    {
        return JsonSerializer.Deserialize<T>(Body) ?? throw new InvalidOperationException("The body is empty.");
    }
}
