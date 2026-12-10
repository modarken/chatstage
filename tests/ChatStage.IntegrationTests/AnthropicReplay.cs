using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Globalization;
using Anthropic;
using ChatStage.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace ChatStage.IntegrationTests;

/// <summary>
/// A thinking-enabled conversation with an approval, through the real stack below ChatStage: the Agent Framework's
/// <see cref="ChatClientAgent"/>, Microsoft.Extensions.AI's function invocation and the Anthropic SDK's <c>IChatClient</c>,
/// against a fake Anthropic API that records every request body. The session is saved and loaded between runs, as the
/// AG-UI hosting does on every request. No model is called.
/// </summary>
internal sealed class AnthropicReplay : IDisposable
{
    private readonly FakeAnthropic _api = new();
    private readonly AnthropicClient _client;

    public AnthropicReplay()
    {
        _client = new AnthropicClient { ApiKey = "test", HttpClient = new HttpClient(_api) };
        var tool = new ApprovalRequiredAIFunction(AIFunctionFactory.Create((double rate) => $"rate set to {rate}", "set_sales_tax_rate", "Sets the sales tax rate."));
        var chat = new ChatClientBuilder(_client.Beta.AsIChatClient("claude-test", 1000)).UseFunctionInvocation().Build();
        Inner = new ChatClientAgent(chat, new ChatClientAgentOptions
        {
            Name = "replay",
            ChatOptions = new ChatOptions { Tools = [tool] },
            UseProvidedChatClientAsIs = true,
        });
    }

    /// <summary>The agent without ChatStage.</summary>
    public AIAgent Inner { get; }

    /// <summary>The request bodies sent to the fake API, in order.</summary>
    public IReadOnlyList<JsonNode> Requests => _api.Requests;

    /// <summary>
    /// Asks for the tool (the model answers with thinking and a tool call, which needs approval), answers with
    /// <paramref name="answer"/>, then sends another message on the same thread. The session is saved and loaded between runs.
    /// </summary>
    /// <param name="chatStage">Whether to run the agent as ChatStage serves it (in an <see cref="ApprovalBindingAgent"/>), or bare.</param>
    /// <param name="answer">The second run's input, from the approval request.</param>
    /// <param name="streaming">Whether to run streaming, as the AG-UI hosting does.</param>
    public async Task RunAsync(bool chatStage, Func<ToolApprovalRequestContent, ChatMessage> answer, bool streaming)
    {
        var agent = chatStage ? new ApprovalBindingAgent(Inner) : Inner;
        async Task<AgentResponse> Run(ChatMessage message, AgentSession session) => streaming
            ? await agent.RunStreamingAsync([message], session).ToAgentResponseAsync()
            : await agent.RunAsync([message], session);

        var session = await agent.CreateSessionAsync();
        var first = await Run(new ChatMessage(ChatRole.User, "Set the Phoenix sales tax rate to 8.6 percent."), session);
        var request = first.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().Single();

        session = await RoundTripAsync(agent, session);
        await Run(answer(request), session);

        session = await RoundTripAsync(agent, session);
        await Run(new ChatMessage(ChatRole.User, "Quote my first message."), session);
    }

    /// <summary>
    /// The messages of the last request, up to the reply whose thinking the model signed in the request before it: what
    /// was sent then and what is replayed now. Anthropic rejects the signed thinking unless they are the same.
    /// </summary>
    public (string Signed, string Replayed) SignedPrefix()
    {
        var signed = Requests[^2]["messages"]!.AsArray();
        var replayed = Requests[^1]["messages"]!.AsArray();
        return (signed.ToJsonString(), new JsonArray([.. replayed.Take(signed.Count).Select(m => m!.DeepClone())]).ToJsonString());
    }

    public void Dispose()
    {
        _client.Dispose();
        _api.Dispose();
    }

    private static async Task<AgentSession> RoundTripAsync(AIAgent agent, AgentSession session) =>
        await agent.DeserializeSessionAsync(await agent.SerializeSessionAsync(session));

    /// <summary>
    /// The Anthropic Messages API, streaming or not: the first call answers with thinking and a tool call, later calls
    /// with thinking and text. Every thinking block carries a signature.
    /// </summary>
    private sealed class FakeAnthropic : HttpMessageHandler
    {
        public List<JsonNode> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            Requests.Add(body);
            var n = Requests.Count;
            object thinking = new { type = "thinking", thinking = $"thinking {n}", signature = $"signature-{n}" };
            object last = n == 1
                ? new { type = "tool_use", id = "toolu_1", name = "set_sales_tax_rate", input = new { rate = 8.6 } }
                : new { type = "text", text = $"reply {n}" };
            var stop = n == 1 ? "tool_use" : "end_turn";

            if (body["stream"]?.GetValue<bool>() != true)
            {
                var message = new
                {
                    id = $"msg_{n}", type = "message", role = "assistant", model = "claude-test",
                    content = new[] { thinking, last }, stop_reason = stop, usage = new { input_tokens = 1, output_tokens = 1 },
                };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(message), Encoding.UTF8, "application/json") };
            }

            var sse = new StringBuilder();
            void Event(string type, object data) => sse.Append(CultureInfo.InvariantCulture, $"event: {type}\ndata: {JsonSerializer.Serialize(data)}\n\n");
            Event("message_start", new { type = "message_start", message = new { id = $"msg_{n}", type = "message", role = "assistant", model = "claude-test", content = Array.Empty<object>(), stop_reason = (string?)null, usage = new { input_tokens = 1, output_tokens = 1 } } });
            Event("content_block_start", new { type = "content_block_start", index = 0, content_block = new { type = "thinking", thinking = "", signature = "" } });
            Event("content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "thinking_delta", thinking = $"thinking {n}" } });
            Event("content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "signature_delta", signature = $"signature-{n}" } });
            Event("content_block_stop", new { type = "content_block_stop", index = 0 });
            if (n == 1)
            {
                Event("content_block_start", new { type = "content_block_start", index = 1, content_block = new { type = "tool_use", id = "toolu_1", name = "set_sales_tax_rate", input = new { } } });
                Event("content_block_delta", new { type = "content_block_delta", index = 1, delta = new { type = "input_json_delta", partial_json = "{\"rate\":8.6}" } });
            }
            else
            {
                Event("content_block_start", new { type = "content_block_start", index = 1, content_block = new { type = "text", text = "" } });
                Event("content_block_delta", new { type = "content_block_delta", index = 1, delta = new { type = "text_delta", text = $"reply {n}" } });
            }

            Event("content_block_stop", new { type = "content_block_stop", index = 1 });
            Event("message_delta", new { type = "message_delta", delta = new { stop_reason = stop }, usage = new { output_tokens = 5 } });
            Event("message_stop", new { type = "message_stop" });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(sse.ToString(), Encoding.UTF8, "text/event-stream") };
        }
    }
}
