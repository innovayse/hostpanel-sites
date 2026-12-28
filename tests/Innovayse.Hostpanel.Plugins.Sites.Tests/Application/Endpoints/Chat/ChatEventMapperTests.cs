using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Chat;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Chat;

/// <summary><see cref="ChatEventMapper"/>: each AI event to what the chat block shows and what the plugin keeps.</summary>
public sealed class ChatEventMapperTests
{
    /// <summary>Maps one AI event frame the way the plugin does.</summary>
    /// <param name="name">The SSE event name, e.g. <c>delta</c> or <c>tool.call</c>.</param>
    /// <param name="data">The event's JSON payload as text.</param>
    /// <param name="language">The caller's language code (<c>en</c>, <c>ru</c>, <c>hy</c>) the shown text is written in.</param>
    /// <returns>What the chat block is shown and what the plugin keeps.</returns>
    private static ChatStep Map(string name, string data, string language = "en") =>
        ChatEventMapper.Map(new SseFrame(name, JsonDocument.Parse(data).RootElement), language);

    /// <summary>The text a mapped step shows in the chat block.</summary>
    /// <param name="step">A step that carries an event to show.</param>
    /// <returns>The shown text, or null when the event has none.</returns>
    private static string? Text(ChatStep step) => step.Event?.Json().GetProperty("text").GetString();

    /// <summary>Conversation started is kept and not shown.</summary>
    [Fact]
    public void Conversation_started_is_kept_and_not_shown()
    {
        var id = Guid.NewGuid();

        var step = Map("conversation.started", $"{{\"conversationId\":\"{id}\"}}");

        step.Event.Should().BeNull();
        step.ConversationId.Should().Be(id);
    }

    /// <summary>A delta is shown and added to the answer and thinking is dropped.</summary>
    [Fact]
    public void A_delta_is_shown_and_added_to_the_answer_and_thinking_is_dropped()
    {
        var delta = Map("message.delta", "{\"text\":\"Hello\"}");

        delta.Event!.Name.Should().Be("delta");
        Text(delta).Should().Be("Hello");
        delta.Text.Should().Be("Hello");
        Map("thinking.delta", "{\"text\":\"secret plan\"}").Event.Should().BeNull();
    }

    /// <summary>A tool call names the tool from a fixed vocabulary.</summary>
    /// <param name="tool">The AI tool name the event names.</param>
    /// <param name="language">The caller's language code the sentence is written in.</param>
    /// <param name="expected">A fragment of the label the tool must be shown with.</param>
    [Theory]
    [InlineData("write_file", "en", "Editing")]
    [InlineData("deploy_preview", "ru", "предпросмотр")]
    [InlineData("list_files", "en", "Looking through")]
    [InlineData("list_blocks", "ru", "Ищу")]
    [InlineData("read_file", "hy", "Կարդում")]
    [InlineData("import_image", "en", "picture")]
    [InlineData("rm_rf_everything", "en", "Working on your site")]
    public void A_tool_call_names_the_tool_from_a_fixed_vocabulary(string tool, string language, string expected)
    {
        var step = Map("tool.call", $"{{\"invocationId\":\"{Guid.NewGuid()}\",\"tool\":\"{tool}\",\"argumentsPreview\":\"/home/x\"}}", language);

        step.Event!.Name.Should().Be("step");
        step.Event.Json().GetProperty("state").GetString().Should().Be("running");
        step.Event.Json().GetProperty("label").GetString().Should().Contain(expected).And.NotContain("/home").And.NotContain(tool == "rm_rf_everything" ? tool : "\u0000");
    }

    /// <summary>The AI's note of what it did not build is no step of the work: neither its call nor its result is shown.</summary>
    [Fact]
    public void The_note_of_what_was_not_built_is_not_shown()
    {
        Map("tool.call", "{\"tool\":\"report_unbuilt\"}").Event.Should().BeNull();
        Map("tool.result", "{\"tool\":\"report_unbuilt\",\"ok\":true}").Event.Should().BeNull();
    }

    /// <summary>A tool result never shows its summary and a loop forgets the conversation.</summary>
    [Fact]
    public void A_tool_result_never_shows_its_summary_and_a_loop_forgets_the_conversation()
    {
        var ok = Map("tool.result", "{\"tool\":\"write_file\",\"ok\":true,\"summary\":\"wrote /srv/sites/secret\"}");
        var failed = Map("tool.result", "{\"tool\":\"write_file\",\"ok\":false,\"summary\":\"EACCES /srv\"}");
        var loop = Map("tool.result", "{\"tool\":\"write_file\",\"ok\":false,\"summary\":\"x\",\"code\":\"AI_TOOL_LOOP\"}");

        ok.Event!.Json().GetProperty("state").GetString().Should().Be("done");
        ok.Event!.Data.Should().NotContain("secret");
        failed.Event!.Json().GetProperty("state").GetString().Should().Be("failed");
        failed.Event!.Data.Should().NotContain("EACCES");
        loop.ForgetConversation.Should().BeTrue();
        Text(loop).Should().Contain("new conversation");
    }

    /// <summary>Usage shows the whole credits left.</summary>
    [Fact]
    public void Usage_shows_the_whole_credits_left()
    {
        Text(Map("usage", "{\"tokensIn\":1,\"tokensOut\":2,\"chargedCredits\":3.5,\"remainingCredits\":96.5}")).Should().Contain("96");
        Map("usage", "{\"tokensIn\":1,\"tokensOut\":2,\"chargedCredits\":0,\"remainingCredits\":null}").Event.Should().BeNull();
    }

    /// <summary>An error ends the turn with a sentence by code, never the upstream message, and shows no event of its own.</summary>
    /// <param name="code">The error code the upstream answers with.</param>
    /// <param name="expected">A fragment the shown sentence must contain.</param>
    [Theory]
    [InlineData("BUDGET_EXCEEDED", "out of AI credits")]
    [InlineData("SITES_OWNER_PAUSED", "paused")]
    [InlineData("AI_UNAVAILABLE", "temporarily unavailable")]
    public void An_error_is_a_sentence_by_code_never_the_upstream_message(string code, string expected)
    {
        var step = Map("error", $"{{\"code\":\"{code}\",\"message\":\"sk-AI-SECRET at /srv\",\"partial\":false}}");

        step.Event.Should().BeNull("the host reserves the name error; the routes write the sentence into the reply");
        step.IsDone.Should().BeTrue();
        step.Failure.Should().Contain(expected).And.NotContain("sk-").And.NotContain("/srv");
    }

    /// <summary>Each failure class has its own sentence.</summary>
    /// <param name="code">The error code the upstream answers with.</param>
    /// <param name="language">The caller's language code the sentence is written in.</param>
    /// <param name="expected">A fragment the shown sentence must contain.</param>
    [Theory]
    [InlineData("AI_RATE_LIMITED", "en", "usage limit")]
    [InlineData("QUOTA_EXCEEDED", "en", "usage limit")]
    [InlineData("CONCURRENCY_LIMITED", "en", "previous message")]
    [InlineData("AI_UNAVAILABLE", "en", "temporarily unavailable. Please try again shortly")]
    [InlineData("AI_TIMEOUT", "en", "too long")]
    [InlineData("AI_PROVIDER_MISCONFIGURED", "en", "We have been notified")]
    [InlineData("AI_TIER_NOT_ROUTABLE", "en", "We have been notified")]
    [InlineData("HTTP_401", "en", "not valid")]
    [InlineData("HTTP_403", "en", "issued for another account")]
    [InlineData("HTTP_429", "en", "usage limit")]
    [InlineData("BUDGET_EXCEEDED", "en", "out of AI credits")]
    [InlineData("AI_KEY_MISSING", "en", "No AI key reached")]
    [InlineData("AI_KEY_INVALID", "en", "not valid")]
    [InlineData("AI_KEY_REVOKED", "en", "AI key was revoked")]
    [InlineData("AI_KEY_OWNER_FORBIDDEN", "en", "issued for another account")]
    [InlineData("AI_KEY_EXPIRED", "ru", "истёк")]
    [InlineData("AI_KEY_MISSING", "hy", "չի հասել")]
    [InlineData("SOMETHING_ELSE", "en", "could not finish")]
    [InlineData("AI_RATE_LIMITED", "ru", "лимит")]
    [InlineData("AI_PROVIDER_MISCONFIGURED", "ru", "уведомлены")]
    [InlineData("AI_UNAVAILABLE", "hy", "ժամանակավորապես")]
    [InlineData("LAUNCH_ACCESS_FORBIDDEN", "en", "contact support")]
    [InlineData("LAUNCH_ACCESS_FORBIDDEN", "ru", "поддержку")]
    [InlineData("LAUNCH_ACCESS_FORBIDDEN", "hy", "աջակցման")]
    public void Each_failure_class_has_its_own_sentence(string code, string language, string expected)
    {
        ChatEventMapper.ErrorText(code, language).Should().Contain(expected);
    }

    /// <summary>Failure classes do not collapse into one sentence.</summary>
    [Fact]
    public void Failure_classes_do_not_collapse_into_one_sentence()
    {
        string[] codes = ["AI_RATE_LIMITED", "CONCURRENCY_LIMITED", "AI_UNAVAILABLE", "AI_TIMEOUT", "AI_PROVIDER_MISCONFIGURED", "BUDGET_EXCEEDED", "AI_KEY_MISSING", "AI_KEY_INVALID", "AI_KEY_REVOKED", "AI_KEY_EXPIRED", "AI_KEY_OWNER_FORBIDDEN", "AI_INVALID_REQUEST"];

        codes.Select(code => ChatEventMapper.ErrorText(code, "en")).Distinct().Should().HaveCount(codes.Length);
    }

    /// <summary>Done ends the turn and shows nothing, because the host reserves the name done.</summary>
    [Fact]
    public void Done_ends_the_turn()
    {
        var step = Map("done", "{\"conversationId\":\"x\",\"stopReason\":\"end_turn\"}");

        step.IsDone.Should().BeTrue();
        step.Event.Should().BeNull();
        step.Failure.Should().BeNull();
    }
}
