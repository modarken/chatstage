using System.Text;
using System.Text.Json;
using AGUI.Abstractions;
using AGUI.Client;

namespace ChatStage.IntegrationTests;

/// <summary>
/// Threads kept apart per caller: with an <c>IsolationKeyProvider</c> registered, the same thread id from two callers is
/// two threads, and a caller without a key is refused rather than given the shared store.
/// </summary>
public sealed class IsolationWireTests : IAsyncLifetime
{
    private AgentServer _server = null!;
    private HttpClient _http = null!;

    public async ValueTask InitializeAsync()
    {
        _server = await AgentServer.StartAsync(isolated: true);
        _http = _server.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _server.DisposeAsync();
    }

    private async Task<HttpResponseMessage> SendAsync(string? user, string thread, string text)
    {
        var body = JsonSerializer.Serialize(new { threadId = thread, runId = "r1", messages = new[] { new { id = "m1", role = "user", content = text } } });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/agent") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Accept.ParseAdd("text/event-stream");
        if (user is not null)
        {
            request.Headers.Add(AgentServer.UserHeader, user);
        }

        return await _http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<string> ReplyAsync(string user, string thread, string text)
    {
        using var response = await SendAsync(user, thread, text);
        response.EnsureSuccessStatusCode();
        var events = new List<BaseEvent>();
        await foreach (var e in response.ReadAGUIEventStreamAsync(TestContext.Current.CancellationToken))
        {
            events.Add(e);
        }

        return string.Concat(events.OfType<TextMessageContentEvent>().Select(t => t.Delta));
    }

    [Fact]
    public async Task TheSameThreadIdFromAnotherCallerIsAnotherThread()
    {
        using (await SendAsync("alice", "t-shared", "fail: with note"))
        {
        }

        Assert.Equal("no note", await ReplyAsync("bob", "t-shared", "what's the note?"));
        Assert.Equal(AgentServer.NoteText, await ReplyAsync("alice", "t-shared", "what's the note?"));
    }

    [Fact]
    public async Task ACallerWithoutAnIsolationKeyIsRefused()
    {
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var response = await SendAsync(user: null, "t-anonymous", "hello");
            response.EnsureSuccessStatusCode();
        });
    }
}
