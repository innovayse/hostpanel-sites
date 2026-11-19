using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints;

/// <summary><see cref="SiteLinks"/>: the plugin's records in the host store, per client.</summary>
public sealed class SiteLinksTests
{
    /// <summary>Site links over an empty fake store.</summary>
    /// <returns>The links and the store they write to.</returns>
    private static (SiteLinks Links, FakeStore Store) Create()
    {
        var store = new FakeStore();
        return (new SiteLinks(store, NullLogger.Instance), store);
    }

    /// <summary>A site record round trips and an unknown one is null.</summary>
    [Fact]
    public async Task A_site_record_round_trips_and_an_unknown_one_is_null()
    {
        var (links, _) = Create();
        var record = new SiteRecord(Guid.NewGuid(), 13, Guid.NewGuid(), Guid.NewGuid(), SiteState.Ready, DateTimeOffset.UnixEpoch);

        await links.SaveSiteAsync(10, record, CancellationToken.None);

        (await links.SiteAsync(10, CancellationToken.None)).Should().Be(record);
        (await links.SiteAsync(11, CancellationToken.None)).Should().BeNull();
    }

    /// <summary>A malformed record is treated as missing.</summary>
    [Fact]
    public async Task A_malformed_record_is_treated_as_missing()
    {
        var (links, store) = Create();
        store.Values["site:10"] = "{\"siteId\":\"not-a-guid\"}";
        store.Values["conv:10"] = "[1,2]";

        (await links.SiteAsync(10, CancellationToken.None)).Should().BeNull();
        (await links.ConversationAsync(10, CancellationToken.None)).Should().BeNull();
    }

    /// <summary>
    /// The state is stored by name. A record stored with a number was written when the states were numbered from 0
    /// (0 creating, 1 ready) and reads with that numbering; an unknown number makes the record missing.
    /// </summary>
    /// <param name="stored">The stored state.</param>
    /// <param name="expected">The name of the state read, or null for a record treated as missing.</param>
    [Theory]
    [InlineData("\"Creating\"", nameof(SiteState.Creating))]
    [InlineData("\"Ready\"", nameof(SiteState.Ready))]
    [InlineData("\"StageBound\"", nameof(SiteState.Creating))]
    [InlineData("\"Targeted\"", nameof(SiteState.Targeted))]
    [InlineData("\"WebsitesReady\"", nameof(SiteState.WebsitesReady))]
    [InlineData("\"LivePrepared\"", nameof(SiteState.LivePrepared))]
    [InlineData("0", nameof(SiteState.Creating))]
    [InlineData("1", nameof(SiteState.Ready))]
    [InlineData("2", null)]
    [InlineData("\"2\"", null)]
    [InlineData("\"Gone\"", null)]
    public async Task A_stored_state_reads_by_name_or_by_the_old_numbering(string stored, string? expected)
    {
        var (links, store) = Create();
        store.Values["site:10"] = $$"""{"siteId":"{{Guid.NewGuid()}}","state":{{stored}},"createdAt":"1970-01-01T00:00:00+00:00"}""";

        var record = await links.SiteAsync(10, CancellationToken.None);

        record?.State.ToString().Should().Be(expected);
        (record is null).Should().Be(expected is null);
    }

    /// <summary>The states are numbered from 1 and a saved record holds the state's name, never a number.</summary>
    [Fact]
    public async Task States_are_numbered_from_one_and_saved_by_name()
    {
        var (links, store) = Create();
        ((int)SiteState.Creating).Should().Be(1);
        ((int)SiteState.Ready).Should().Be(2);

        await links.SaveSiteAsync(10, new SiteRecord(Guid.NewGuid(), null, SiteState.Creating, DateTimeOffset.UnixEpoch), CancellationToken.None);

        store.Json("site:10").GetProperty("state").GetString().Should().Be("Creating");
    }

    /// <summary>The conversation and the chat of a service round trip and are cleared together by a reset.</summary>
    [Fact]
    public async Task Conversations_and_their_reset_round_trip()
    {
        var (links, _) = Create();
        var conversation = Guid.NewGuid();

        await links.SaveConversationAsync(10, conversation, CancellationToken.None);
        await links.AppendChatAsync(10, "user", "Hi", CancellationToken.None);

        (await links.ConversationAsync(10, CancellationToken.None)).Should().Be(conversation);
        await links.ResetChatAsync(10, CancellationToken.None);
        (await links.ConversationAsync(10, CancellationToken.None)).Should().BeNull();
        (await links.ChatAsync(10, CancellationToken.None)).Should().BeEmpty();
    }

    /// <summary>The chat keeps the last 40 messages each cut to 4000 characters.</summary>
    [Fact]
    public async Task The_chat_keeps_the_last_40_messages_each_cut_to_4000_characters()
    {
        var (links, store) = Create();
        for (var i = 0; i < 45; i++)
        {
            await links.AppendChatAsync(10, i % 2 == 0 ? "user" : "assistant", $"m{i}", CancellationToken.None);
        }

        await links.AppendChatAsync(10, "assistant", new string('x', 5000), CancellationToken.None);

        var chat = await links.ChatAsync(10, CancellationToken.None);
        chat.Should().HaveCount(40);
        chat[0].Text.Should().Be("m6");
        chat[^1].Text.Should().HaveLength(4000);
        store.Values.Keys.Should().OnlyContain(key => key.Length <= 200);
    }
}
