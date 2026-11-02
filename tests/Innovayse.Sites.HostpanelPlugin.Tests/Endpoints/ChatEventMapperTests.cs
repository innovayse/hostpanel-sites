using System.Text.Json;
using Innovayse.Sites.HostpanelPlugin.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;
using Innovayse.Sites.HostpanelPlugin.Upstream;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Endpoints;

/// <summary><see cref="ChatEventMapper"/>: each AI event to what the chat block shows and what the plugin keeps.</summary>
public sealed class ChatEventMapperTests
{
    private static ChatStep Map(string name, string data, string language = "en") =>
        ChatEventMapper.Map(new SseFrame(name, JsonDocument.Parse(data).RootElement), language);

    private static string? Text(ChatStep step) => step.Event?.Json().GetProperty("text").GetString();

    [Fact]
    public void Conversation_started_is_kept_and_not_shown()
    {
        var id = Guid.NewGuid();

        var step = Map("conversation.started", $"{{\"conversationId\":\"{id}\"}}");

        step.Event.Should().BeNull();
        step.ConversationId.Should().Be(id);
    }

    [Fact]
    public void A_delta_is_shown_and_added_to_the_answer_and_thinking_is_dropped()
    {
        var delta = Map("message.delta", "{\"text\":\"Hello\"}");

        delta.Event!.Name.Should().Be("delta");
        Text(delta).Should().Be("Hello");
        delta.Text.Should().Be("Hello");
        Map("thinking.delta", "{\"text\":\"secret plan\"}").Event.Should().BeNull();
    }

    [Theory]
    [InlineData("write_file", "en", "Editing")]
    [InlineData("deploy_stage", "ru", "тестов")]
    [InlineData("rm_rf_everything", "en", "Working on your site")]
    public void A_tool_call_names_the_tool_from_a_fixed_vocabulary(string tool, string language, string expected)
    {
        var step = Map("tool.call", $"{{\"invocationId\":\"{Guid.NewGuid()}\",\"tool\":\"{tool}\",\"argumentsPreview\":\"/home/x\"}}", language);

        step.Event!.Name.Should().Be("status");
        Text(step).Should().Contain(expected).And.NotContain("/home").And.NotContain(tool == "rm_rf_everything" ? tool : "\u0000");
    }

    [Fact]
    public void A_tool_result_never_shows_its_summary_and_a_loop_forgets_the_conversation()
    {
        var ok = Map("tool.result", "{\"tool\":\"write_file\",\"ok\":true,\"summary\":\"wrote /srv/sites/secret\"}");
        var failed = Map("tool.result", "{\"tool\":\"write_file\",\"ok\":false,\"summary\":\"EACCES /srv\"}");
        var loop = Map("tool.result", "{\"tool\":\"write_file\",\"ok\":false,\"summary\":\"x\",\"code\":\"AI_TOOL_LOOP\"}");

        ok.Event.Should().BeNull("a step that worked leaves the current step on screen until the next one starts");
        Text(failed).Should().NotContain("EACCES");
        loop.ForgetConversation.Should().BeTrue();
        Text(loop).Should().Contain("new conversation");
    }

    [Fact]
    public void Usage_shows_the_whole_credits_left()
    {
        Text(Map("usage", "{\"tokensIn\":1,\"tokensOut\":2,\"chargedCredits\":3.5,\"remainingCredits\":96.5}")).Should().Contain("96");
        Map("usage", "{\"tokensIn\":1,\"tokensOut\":2,\"chargedCredits\":0,\"remainingCredits\":null}").Event.Should().BeNull();
    }

    [Theory]
    [InlineData("BUDGET_EXCEEDED", "Not enough")]
    [InlineData("SITES_OWNER_PAUSED", "paused")]
    [InlineData("AI_UNAVAILABLE", "temporarily unavailable")]
    public void An_error_is_a_sentence_by_code_never_the_upstream_message(string code, string expected)
    {
        var step = Map("error", $"{{\"code\":\"{code}\",\"message\":\"sk-AI-SECRET at /srv\",\"partial\":false}}");

        step.Event!.Name.Should().Be("error");
        Text(step).Should().Contain(expected).And.NotContain("sk-").And.NotContain("/srv");
    }

    [Theory]
    [InlineData("AI_RATE_LIMITED", "en", "usage limit")]
    [InlineData("QUOTA_EXCEEDED", "en", "usage limit")]
    [InlineData("CONCURRENCY_LIMITED", "en", "previous message")]
    [InlineData("AI_UNAVAILABLE", "en", "temporarily unavailable. Please try again shortly")]
    [InlineData("AI_TIMEOUT", "en", "too long")]
    [InlineData("AI_PROVIDER_MISCONFIGURED", "en", "We have been notified")]
    [InlineData("AI_TIER_NOT_ROUTABLE", "en", "We have been notified")]
    [InlineData("HTTP_401", "en", "We have been notified")]
    [InlineData("BUDGET_EXCEEDED", "en", "Not enough AI credits")]
    [InlineData("SOMETHING_ELSE", "en", "could not finish")]
    [InlineData("AI_RATE_LIMITED", "ru", "лимит")]
    [InlineData("AI_PROVIDER_MISCONFIGURED", "ru", "уведомлены")]
    [InlineData("AI_UNAVAILABLE", "hy", "ժամանակավորապես")]
    public void Each_failure_class_has_its_own_sentence(string code, string language, string expected)
    {
        ChatEventMapper.ErrorText(code, language).Should().Contain(expected);
    }

    [Fact]
    public void Failure_classes_do_not_collapse_into_one_sentence()
    {
        string[] codes = ["AI_RATE_LIMITED", "CONCURRENCY_LIMITED", "AI_UNAVAILABLE", "AI_TIMEOUT", "AI_PROVIDER_MISCONFIGURED", "BUDGET_EXCEEDED", "AI_INVALID_REQUEST"];

        codes.Select(code => ChatEventMapper.ErrorText(code, "en")).Distinct().Should().HaveCount(codes.Length);
    }

    [Fact]
    public void Done_ends_the_turn()
    {
        var step = Map("done", "{\"conversationId\":\"x\",\"stopReason\":\"end_turn\"}");

        step.IsDone.Should().BeTrue();
        step.Event!.Name.Should().Be("done");
    }
}
