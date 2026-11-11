using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>One canned answer of the fake Square.</summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
internal sealed record FakeReply(HttpStatusCode Status, string Body);
