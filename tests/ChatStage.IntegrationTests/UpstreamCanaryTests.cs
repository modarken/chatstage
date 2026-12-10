using Microsoft.Extensions.AI;

namespace ChatStage.IntegrationTests;

/// <summary>
/// Canaries for upstream bugs ChatStage works around (search for UPSTREAM-BUG). Each one checks the upstream behaviour
/// without the workaround and passes while the bug is there. When one fails, upstream has fixed the bug: remove the
/// workaround it names, then this test.
/// </summary>
public sealed class UpstreamCanaryTests
{
    [Fact]
    public async Task DeclinedCallResultStillChangesAfterASessionRoundTrip()
    {
        // The agent without ChatStage's ApprovalBindingAgent, so nothing restores the declined call's result.
        using var replay = new AnthropicReplay();
        await replay.RunAsync(chatStage: false, request => new ChatMessage(ChatRole.User, [request.CreateResponse(approved: false)]), streaming: true);

        var (signed, replayed) = replay.SignedPrefix();
        Assert.True(signed != replayed,
            "UPSTREAM FIXED: a declined tool call now replays unchanged after a session round-trip (Microsoft.Extensions.AI " +
            "FunctionInvokingChatClient and the Anthropic SDK IChatClient adapter). Remove the UPSTREAM-BUG workaround " +
            "ApprovalBindingAgent.RestoreRejectedResults (and its call in Bind), then this canary.");
        Assert.Contains("\\u0022Tool call invocation rejected.\\u0022", replayed, StringComparison.Ordinal);
    }
}
