using Innovayse.Sites.HostpanelPlugin.Settings;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Sites.HostpanelPlugin.Tests.Settings;

/// <summary>
/// <see cref="PluginSettings"/>: the typed read of the plugin's settings, under the host's
/// <c>integration:{id}:{field}</c> keys, and the refusal of a bad value by field name, never by value.
/// </summary>
public sealed class PluginSettingsTests
{
    /// <summary>The test innovayse-sites API key.</summary>
    public const string SitesKey = "sk-SITES-SECRET";

    /// <summary>The test innovayse-ai service key.</summary>
    public const string AiKey = "sk-AI-SECRET";

    /// <summary>A complete, valid set of plugin settings.</summary>
    /// <returns>Configuration keys and values; a fresh copy each call.</returns>
    public static Dictionary<string, string?> Valid() => new()
    {
        ["integration:innovayse-sites:sitesApiBaseUrl"] = "http://sites-api:8080",
        ["integration:innovayse-sites:sitesApiKey"] = SitesKey,
        ["integration:innovayse-sites:aiApiBaseUrl"] = "http://ai-api:8080/",
        ["integration:innovayse-sites:aiServiceKey"] = AiKey,
        ["integration:innovayse-sites:ownerPrefix"] = "hp1",
        ["integration:innovayse-sites:prodProductIds"] = "4, 7",
        ["integration:innovayse-sites:stageProductIds"] = "5",
        ["integration:innovayse-sites:bound_products"] = "4,5, 7",
        ["integration:innovayse-sites:creditsProductIds"] = "6",
        ["integration:innovayse-sites:creditsSku"] = "ISITES.credits",
        ["integration:innovayse-sites:orderUrl"] = "https://panel.example.test/store/ai-hosting",
        ["integration:innovayse-sites:nameservers"] = "ns1.example.test\r\n ns2.example.test \n\n",
        ["integration:innovayse-sites:upstreamTimeoutSeconds"] = "15",
    };

    /// <summary>Configuration over the given values, as the host hands it to the plugin.</summary>
    /// <param name="values">Configuration keys and values; a null value is an unset key.</param>
    /// <returns>The configuration.</returns>
    public static IConfiguration Config(Dictionary<string, string?> values) => new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    /// <summary>Reads every setting.</summary>
    [Fact]
    public void Reads_every_setting()
    {
        var settings = PluginSettings.Read(Config(Valid())).Settings!;

        settings.SitesApi.BaseUrl.Should().Be(new Uri("http://sites-api:8080"));
        settings.SitesApi.Key.Should().Be(SitesKey);
        settings.AiApi.Key.Should().Be(AiKey);
        settings.SitesApi.Timeout.Should().Be(TimeSpan.FromSeconds(15));
        settings.OwnerPrefix.Should().Be("hp1");
        settings.ProdProductIds.Should().BeEquivalentTo([4, 7]);
        settings.StageProductIds.Should().BeEquivalentTo([5]);
        settings.CreditsProductIds.Should().BeEquivalentTo([6]);
        settings.CreditsSku.Should().Be("isites.credits");
        settings.OrderUrl.Should().Be(new Uri("https://panel.example.test/store/ai-hosting"));
        settings.Nameservers.Should().Equal("ns1.example.test", "ns2.example.test");
    }

    /// <summary>Reads the bound products.</summary>
    [Fact]
    public void Reads_the_bound_products()
    {
        PluginSettings.Read(Config(Valid())).Settings!.BoundProductIds.Should().BeEquivalentTo([4, 5, 7]);
    }

    /// <summary>Bound products must be ids covering every live and stage product.</summary>
    /// <param name="value">The bound-products setting under test, or null for unset.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("4,x,5,7")]
    [InlineData("4,7")]
    [InlineData("4,5")]
    public void Bound_products_must_be_ids_covering_every_live_and_stage_product(string? value)
    {
        var values = Valid();
        values["integration:innovayse-sites:bound_products"] = value;

        PluginSettings.Read(Config(values)).InvalidField.Should().Be("bound_products");
    }

    /// <summary>Optional settings have their defaults.</summary>
    [Fact]
    public void Optional_settings_have_their_defaults()
    {
        var values = Valid();
        foreach (var field in new[] { "creditsProductIds", "creditsSku", "orderUrl", "nameservers", "upstreamTimeoutSeconds" })
        {
            values.Remove($"integration:innovayse-sites:{field}");
        }

        var settings = PluginSettings.Read(Config(values)).Settings!;

        settings.CreditsSku.Should().Be("isites.credits");
        settings.CreditsProductIds.Should().BeEmpty();
        settings.OrderUrl.Should().BeNull();
        settings.Nameservers.Should().BeEmpty();
        settings.SitesApi.Timeout.Should().Be(TimeSpan.FromSeconds(20));
    }

    /// <summary>A bad value is invalid by field name never by value.</summary>
    /// <param name="field">The setting's field name.</param>
    /// <param name="value">The bad value, or null for unset.</param>
    [Theory]
    [InlineData("sitesApiBaseUrl", "not a url")]
    [InlineData("sitesApiBaseUrl", "ftp://sites-api")]
    [InlineData("sitesApiBaseUrl", "http://sites.example.com")]
    [InlineData("aiApiBaseUrl", "")]
    [InlineData("sitesApiKey", " ")]
    [InlineData("aiServiceKey", null)]
    [InlineData("ownerPrefix", "HP-1")]
    [InlineData("ownerPrefix", "abcdefghijklmnopq")]
    [InlineData("prodProductIds", "4, x")]
    [InlineData("prodProductIds", "")]
    [InlineData("stageProductIds", "-1")]
    [InlineData("creditsProductIds", "1;2")]
    [InlineData("orderUrl", "javascript:alert(1)")]
    [InlineData("previewPort", "0")]
    [InlineData("previewPort", "70000")]
    [InlineData("previewPort", "abc")]
    [InlineData("upstreamTimeoutSeconds", "0")]
    [InlineData("upstreamTimeoutSeconds", "600")]
    public void A_bad_value_is_invalid_by_field_name_never_by_value(string field, string? value)
    {
        var values = Valid();
        values[$"integration:innovayse-sites:{field}"] = value;

        var read = PluginSettings.Read(Config(values));

        read.Settings.Should().BeNull();
        read.InvalidField.Should().Be(field);
        read.ToString().Should().NotContain(SitesKey).And.NotContain(AiKey);
        if (value is { Length: > 3 })
        {
            read.ToString().Should().NotContain(value);
        }
    }

    /// <summary>Https anywhere and plain HTTP to container names and local hosts are accepted.</summary>
    [Fact]
    public void Https_anywhere_and_plain_http_to_container_names_and_local_hosts_are_accepted()
    {
        foreach (var url in new[] { "https://sites.example.com", "http://sites-api:8080", "http://sites.local", "http://localhost:5000" })
        {
            var values = Valid();
            values["integration:innovayse-sites:sitesApiBaseUrl"] = url;

            PluginSettings.Read(Config(values)).Settings.Should().NotBeNull(url);
        }
    }

    /// <summary>Nothing printed carries a key.</summary>
    [Fact]
    public void Nothing_printed_carries_a_key()
    {
        var settings = PluginSettings.Read(Config(Valid())).Settings!;

        settings.ToString().Should().NotContain(SitesKey).And.NotContain(AiKey);
        settings.SitesApi.ToString().Should().NotContain(SitesKey);
        settings.AiApi.ToString().Should().NotContain(AiKey);
    }
}
