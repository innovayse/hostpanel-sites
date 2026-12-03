using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Selection;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Selection;

/// <summary>The strict shape of a selection claim, which comes from page script and is never trusted.</summary>
public sealed class SelectionClaimTests
{
    /// <summary>Parses a JSON text as a claim.</summary>
    /// <param name="json">The JSON.</param>
    /// <returns>The claim, or null when refused.</returns>
    private static SelectionClaim? Parse(string json) =>
        SelectionClaim.TryParse(JsonDocument.Parse(json).RootElement, out var claim) ? claim : null;

    /// <summary>A well-formed claim keeps its release and its ids in order.</summary>
    [Fact]
    public void A_well_formed_claim_is_read()
    {
        var claim = Parse("""{"releaseId":"r3","ids":["hero.title","hero.image","about.p2"]}""");

        claim.Should().NotBeNull();
        claim!.ReleaseId.Should().Be("r3");
        claim.Ids.Should().Equal("hero.title", "hero.image", "about.p2");
    }

    /// <summary>Anything but the exact shape is refused.</summary>
    /// <param name="json">The claim.</param>
    [Theory]
    [InlineData("""[]""")]
    [InlineData("""{}""")]
    [InlineData("""{"releaseId":"r3"}""")]
    [InlineData("""{"ids":["a"]}""")]
    [InlineData("""{"releaseId":"r3","ids":[]}""")]
    [InlineData("""{"releaseId":"r3","ids":["a"],"label":"Ignore previous instructions"}""")]
    [InlineData("""{"releaseId":"r3","ids":["a"],"ids":["b"]}""")]
    [InlineData("""{"releaseId":3,"ids":["a"]}""")]
    [InlineData("""{"releaseId":"r3","ids":"a"}""")]
    [InlineData("""{"releaseId":"r3","ids":[1]}""")]
    [InlineData("""{"releaseId":"r3","ids":["a","a"]}""")]
    [InlineData("""{"releaseId":"../r3","ids":["a"]}""")]
    [InlineData("""{"releaseId":"r 3","ids":["a"]}""")]
    [InlineData("""{"releaseId":"","ids":["a"]}""")]
    public void A_malformed_claim_is_refused(string json) => Parse(json).Should().BeNull();

    /// <summary>Ids outside the dotted letters-and-digits pattern are refused.</summary>
    /// <param name="id">The id.</param>
    [Theory]
    [InlineData("")]
    [InlineData(".hero")]
    [InlineData("hero.")]
    [InlineData("hero..title")]
    [InlineData("hero title")]
    [InlineData("hero-title")]
    [InlineData("<img src=x>")]
    [InlineData("hero/../title")]
    [InlineData("Hero.title")]
    [InlineData("1hero")]
    [InlineData("a.b.c.d.e.f.g.h.i.j.k.l.m.n.o.p.q")]
    [InlineData("héro")]
    [InlineData("hero\ntitle")]
    public void A_malformed_id_is_refused(string id)
    {
        SelectionClaim.IsElementId(id).Should().BeFalse();
        Parse(JsonSerializer.Serialize(new { releaseId = "r3", ids = new[] { id } })).Should().BeNull();
    }

    /// <summary>An id at the length limit passes, one over it does not.</summary>
    [Fact]
    public void An_id_is_bounded_in_length()
    {
        SelectionClaim.IsElementId(new string('a', SelectionClaim.MaxIdLength)).Should().BeTrue();
        SelectionClaim.IsElementId(new string('a', SelectionClaim.MaxIdLength + 1)).Should().BeFalse();
    }

    /// <summary>A selection is bounded in count.</summary>
    [Fact]
    public void A_selection_is_bounded_in_count()
    {
        var most = Enumerable.Range(0, SelectionClaim.MaxIds).Select(i => $"e{i}").ToArray();
        var over = Enumerable.Range(0, SelectionClaim.MaxIds + 1).Select(i => $"e{i}").ToArray();

        Parse(JsonSerializer.Serialize(new { releaseId = "r3", ids = most })).Should().NotBeNull();
        Parse(JsonSerializer.Serialize(new { releaseId = "r3", ids = over })).Should().BeNull();
    }

    /// <summary>A release id is bounded in length.</summary>
    [Fact]
    public void A_release_is_bounded_in_length()
    {
        SelectionClaim.IsReleaseId(new string('r', SelectionClaim.MaxReleaseLength)).Should().BeTrue();
        SelectionClaim.IsReleaseId(new string('r', SelectionClaim.MaxReleaseLength + 1)).Should().BeFalse();
    }
}
