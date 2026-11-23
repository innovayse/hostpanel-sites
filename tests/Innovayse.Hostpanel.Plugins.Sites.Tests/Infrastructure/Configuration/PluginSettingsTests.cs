using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;

/// <summary>
/// <see cref="PluginSettings"/>: the typed read of the plugin's settings, under the host's
/// <c>integration:{id}:{field}</c> keys, and the refusal of a bad value by field name, never by value.
/// </summary>
public sealed class PluginSettingsTests
{
    /// <summary>The test the site service API key.</summary>
    public const string SitesKey = "sk-SITES-SECRET";

    /// <summary>The test the AI service service key.</summary>
    public const string AiKey = "sk-AI-SECRET";

    /// <summary>The invented AI key pasted from the AI service.</summary>
    public const string CreditsAiKey = "ak-CREDITS-SECRET";

    /// <summary>A complete, valid set of plugin settings.</summary>
    /// <returns>Configuration keys and values; a fresh copy each call.</returns>
    public static Dictionary<string, string?> Valid() => new()
    {
        ["integration:innovayse-sites:sitesApiBaseUrl"] = "https://sites.example.test",
        ["integration:innovayse-sites:sitesApiKey"] = SitesKey,
        ["integration:innovayse-sites:aiApiBaseUrl"] = "https://ai.example.test/",
        ["integration:innovayse-sites:aiServiceKey"] = AiKey,
        ["integration:innovayse-sites:ownerPrefix"] = "hp1",
        ["integration:innovayse-sites:prodProductIds"] = "4, 7",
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
        var settings = PluginSettingsReader.Read(Config(Valid())).Settings!;

        settings.SitesApi.BaseUrl.Should().Be(new Uri("https://sites.example.test"));
        settings.SitesApi.Key.Should().Be(SitesKey);
        settings.AiApi.Key.Should().Be(AiKey);
        settings.SitesApi.Timeout.Should().Be(TimeSpan.FromSeconds(15));
        settings.OwnerPrefix.Should().Be("hp1");
        settings.ProdProductIds.Should().BeEquivalentTo([4, 7]);
        settings.CreditsProductIds.Should().BeEquivalentTo([6]);
        settings.CreditsSku.Should().Be("isites.credits");
        settings.OrderUrl.Should().Be(new Uri("https://panel.example.test/store/ai-hosting"));
        settings.Nameservers.Should().Equal("ns1.example.test", "ns2.example.test");
    }

    /// <summary>The AI key is optional: without it the endpoint carries none, and a pasted one reaches only the AI service endpoint, trimmed.</summary>
    [Fact]
    public void The_ai_key_is_optional_and_reaches_only_the_ai_endpoint()
    {
        PluginSettingsReader.Read(Config(Valid())).Settings!.SitesApi.AiKey.Should().BeNull();

        var values = Valid();
        values["integration:innovayse-sites:creditsAiKey"] = $"  {CreditsAiKey}  ";
        var settings = PluginSettingsReader.Read(Config(values)).Settings!;

        settings.SitesApi.AiKey.Should().BeNull("the site service never receives the AI key");
        settings.AiApi.AiKey.Should().Be(CreditsAiKey);
        settings.ToString().Should().NotContain(CreditsAiKey);
    }

    /// <summary>A blank AI key is the same as none.</summary>
    [Fact]
    public void A_blank_ai_key_is_none()
    {
        var values = Valid();
        values["integration:innovayse-sites:creditsAiKey"] = "   ";

        var settings = PluginSettingsReader.Read(Config(values)).Settings!;

        settings.SitesApi.AiKey.Should().BeNull();
        settings.AiApi.AiKey.Should().BeNull();
    }

    /// <summary>An AI key that cannot travel in a header is invalid by field name, never by value.</summary>
    /// <param name="value">The bad key.</param>
    [Theory]
    [InlineData("ak with space")]
    [InlineData("ak-буквы")]
    [InlineData("ak-line\nbreak")]
    public void An_ai_key_that_cannot_travel_in_a_header_is_invalid_by_field_name(string value)
    {
        var values = Valid();
        values["integration:innovayse-sites:creditsAiKey"] = value;

        var read = PluginSettingsReader.Read(Config(values));

        read.Settings.Should().BeNull();
        read.InvalidField.Should().Be("creditsAiKey");
        read.ToString().Should().NotContain(value);
    }

    /// <summary>An AI key longer than the limit is invalid.</summary>
    [Fact]
    public void An_ai_key_longer_than_the_limit_is_invalid()
    {
        var values = Valid();
        values["integration:innovayse-sites:creditsAiKey"] = new string('a', PluginSettings.MaxAiKeyLength + 1);

        PluginSettingsReader.Read(Config(values)).InvalidField.Should().Be("creditsAiKey");
    }

    /// <summary>
    /// A leftover <c>bound_products</c> value from an older install is not a setting any more and changes nothing: product
    /// binding is the host operator's (slot widgets, SSH access), not the plugin's.
    /// </summary>
    [Fact]
    public void A_leftover_bound_products_value_changes_nothing()
    {
        var values = Valid();
        values["integration:innovayse-sites:bound_products"] = "not ids";

        PluginSettingsReader.Read(Config(values)).InvalidField.Should().BeNull();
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

        var settings = PluginSettingsReader.Read(Config(values)).Settings!;

        settings.CreditsSku.Should().Be("isites.credits");
        settings.CreditsProductIds.Should().BeEmpty();
        settings.StartCredits.Should().BeEmpty();
        settings.OrderUrl.Should().BeNull();
        settings.Nameservers.Should().BeEmpty();
        settings.SitesApi.Timeout.Should().Be(TimeSpan.FromSeconds(20));
    }

    /// <summary>A bad value is invalid by field name never by value.</summary>
    /// <param name="field">The setting's field name.</param>
    /// <param name="value">The bad value, or null for unset.</param>
    [Theory]
    [InlineData("sitesApiBaseUrl", "not a url")]
    [InlineData("sitesApiBaseUrl", "ftp://sites.example.test")]
    [InlineData("sitesApiBaseUrl", "http://sites.example.com")]
    [InlineData("aiApiBaseUrl", "")]
    [InlineData("sitesApiKey", " ")]
    [InlineData("aiServiceKey", null)]
    [InlineData("ownerPrefix", "HP-1")]
    [InlineData("ownerPrefix", "abcdefghijklmnopq")]
    [InlineData("prodProductIds", "4, x")]
    [InlineData("prodProductIds", "")]
    [InlineData("creditsProductIds", "1;2")]
    [InlineData("startCredits", "41")]
    [InlineData("startCredits", "41:")]
    [InlineData("startCredits", "41:0")]
    [InlineData("startCredits", "0:500")]
    [InlineData("startCredits", "41:-5")]
    [InlineData("startCredits", "41:500:1")]
    [InlineData("startCredits", "41:500, 41:600")]
    [InlineData("startCredits", "x:500")]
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

        var read = PluginSettingsReader.Read(Config(values));

        read.Settings.Should().BeNull();
        read.InvalidField.Should().Be(field);
        read.ToString().Should().NotContain(SitesKey).And.NotContain(AiKey);
        if (value is { Length: > 3 })
        {
            read.ToString().Should().NotContain(value);
        }
    }

    /// <summary>Start credits are productId:credits pairs, comma-separated, spaces allowed.</summary>
    [Fact]
    public void Start_credits_are_product_credit_pairs()
    {
        var values = Valid();
        values["integration:innovayse-sites:startCredits"] = " 41:500 , 42 : 100,";

        var settings = PluginSettingsReader.Read(Config(values)).Settings!;

        settings.StartCredits.Should().BeEquivalentTo(new Dictionary<int, long> { [41] = 500, [42] = 100 });
    }

    /// <summary>An empty start credits value is none.</summary>
    [Fact]
    public void An_empty_start_credits_value_is_none()
    {
        var values = Valid();
        values["integration:innovayse-sites:startCredits"] = "  ";

        PluginSettingsReader.Read(Config(values)).Settings!.StartCredits.Should().BeEmpty();
    }

    /// <summary>Https anywhere and plain HTTP to container names and local hosts are accepted.</summary>
    [Fact]
    public void Https_anywhere_and_plain_http_to_container_names_and_local_hosts_are_accepted()
    {
        foreach (var url in new[] { "https://sites.example.com", "http://sites:8080", "http://sites.local", "http://localhost:5000" })
        {
            var values = Valid();
            values["integration:innovayse-sites:sitesApiBaseUrl"] = url;

            PluginSettingsReader.Read(Config(values)).Settings.Should().NotBeNull(url);
        }
    }

    /// <summary>Nothing printed carries a key.</summary>
    [Fact]
    public void Nothing_printed_carries_a_key()
    {
        var settings = PluginSettingsReader.Read(Config(Valid())).Settings!;

        settings.ToString().Should().NotContain(SitesKey).And.NotContain(AiKey);
        settings.SitesApi.ToString().Should().NotContain(SitesKey);
        settings.AiApi.ToString().Should().NotContain(AiKey);
    }
}
