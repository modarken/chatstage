using ChatStage.Server;
using Microsoft.Extensions.AI;

namespace ChatStage.IntegrationTests;

/// <summary>
/// After an approval is answered, the next message on the same thread replays the history exactly as the model saw it,
/// so Anthropic accepts the signed thinking in it (bidsentinel#38, UPSTREAM-BUG in <see cref="ApprovalBindingAgent"/>).
/// </summary>
public sealed class DeclinedApprovalReplayTests
{
    public static TheoryData<string, bool> Answers => new()
    {
        { "declined", false },
        { "declined", true },
        { "declined with a reason", true },
        { "left unanswered", true },
        { "approved", false },
        { "approved", true },
    };

    [Theory]
    [MemberData(nameof(Answers))]
    public async Task NextMessageReplaysWhatTheModelSigned(string answer, bool streaming)
    {
        using var replay = new AnthropicReplay();
        await replay.RunAsync(chatStage: true, request => answer switch
        {
            "declined" => new ChatMessage(ChatRole.User, [request.CreateResponse(approved: false)]),
            "declined with a reason" => new ChatMessage(ChatRole.User, [request.CreateResponse(approved: false, reason: "Not now.")]),
            "left unanswered" => new ChatMessage(ChatRole.User, "Never mind, what time is it?"),
            _ => new ChatMessage(ChatRole.User, [request.CreateResponse(approved: true)]),
        }, streaming);

        var (signed, replayed) = replay.SignedPrefix();
        Assert.Contains("tool_result", signed, StringComparison.Ordinal);
        Assert.Equal(signed, replayed);
    }
}
