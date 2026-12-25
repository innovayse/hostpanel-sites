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

    /// <summary>The test AI account address.</summary>
    public const string AiAccountUrl = "https://account.example.test";

    /// <summary>A complete, valid set of plugin settings.</summary>
    /// <returns>Configuration keys and values; a fresh copy each call.</returns>
    public static Dictionary<string, string?> Valid() => new()
    {
        ["integration:innovayse-sites:sitesApiBaseUrl"] = "https://sites.example.test",
        ["integration:innovayse-sites:sitesApiKey"] = SitesKey,
        ["integration:innovayse-sites:aiApiBaseUrl"] = "https://ai.example.test/",
        ["integration:innovayse-sites:ownerPrefix"] = "hp1",
        ["integration:innovayse-sites:aiAccountUrl"] = AiAccountUrl + "/",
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
        settings.AiApi.Key.Should().BeNull();
        settings.SitesApi.Timeout.Should().Be(TimeSpan.FromSeconds(15));
        settings.OwnerPrefix.Should().Be("hp1");
        settings.AiAccountUrl.Url.Should().Be(AiAccountUrl);
        settings.Nameservers.Should().Equal("ns1.example.test", "ns2.example.test");
    }

    /// <summary>The AI service endpoint carries no key of its own: every chat call uses the key of the client it serves.</summary>
    [Fact]
    public void The_ai_endpoint_carries_no_key_of_its_own()
    {
        var values = Valid();
        values["integration:innovayse-sites:aiServiceKey"] = "sk-LEFTOVER";
        values["integration:innovayse-sites:creditsAiKey"] = "ak-LEFTOVER";

        var settings = PluginSettingsReader.Read(Config(values)).Settings!;

        settings.AiApi.Key.Should().BeNull("a leftover key of an older install is not a setting any more");
    }

    /// <summary>The AI account address is kept without a trailing slash, and the key page is built under it.</summary>
    [Fact]
    public void The_ai_account_address_is_read_without_a_trailing_slash()
    {
        var values = Valid();
        values["integration:innovayse-sites:aiAccountUrl"] = $"  {AiAccountUrl}/  ";

        PluginSettingsReader.Read(Config(values)).Settings!.AiAccountUrl.Url.Should().Be(AiAccountUrl);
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
        foreach (var field in new[] { "nameservers", "upstreamTimeoutSeconds" })
        {
            values.Remove($"integration:innovayse-sites:{field}");
        }

        var settings = PluginSettingsReader.Read(Config(values)).Settings!;

        settings.Nameservers.Should().BeEmpty();
        settings.SitesApi.Timeout.Should().Be(TimeSpan.FromSeconds(20));
    }

    /// <summary>A service address, the owner prefix or the AI account address that is not set takes its default.</summary>
    /// <param name="field">The setting's field name.</param>
    /// <param name="value">A blank value, or null for unset.</param>
    /// <param name="expected">The default the setting takes.</param>
    [Theory]
    [InlineData("sitesApiBaseUrl", null, PluginSettings.DefaultSitesApiBaseUrl)]
    [InlineData("sitesApiBaseUrl", "  ", PluginSettings.DefaultSitesApiBaseUrl)]
    [InlineData("aiApiBaseUrl", null, PluginSettings.DefaultAiApiBaseUrl)]
    [InlineData("aiApiBaseUrl", "", PluginSettings.DefaultAiApiBaseUrl)]
    [InlineData("ownerPrefix", null, PluginSettings.DefaultOwnerPrefix)]
    [InlineData("ownerPrefix", " ", PluginSettings.DefaultOwnerPrefix)]
    [InlineData("aiAccountUrl", null, PluginSettings.DefaultAiAccountUrl)]
    [InlineData("aiAccountUrl", "", PluginSettings.DefaultAiAccountUrl)]
    public void A_missing_or_blank_value_takes_its_default(string field, string? value, string expected)
    {
        var values = Valid();
        values[$"integration:innovayse-sites:{field}"] = value;

        var settings = PluginSettingsReader.Read(Config(values)).Settings!;

        var actual = field switch
        {
            "sitesApiBaseUrl" => settings.SitesApi.BaseUrl.ToString().TrimEnd('/'),
            "aiApiBaseUrl" => settings.AiApi.BaseUrl.ToString().TrimEnd('/'),
            "ownerPrefix" => settings.OwnerPrefix,
            _ => settings.AiAccountUrl.Url,
        };
        actual.Should().Be(expected);
    }

    /// <summary>A value stored by an earlier version, or set in the host's configuration, wins over the default.</summary>
    [Fact]
    public void A_stored_value_wins_over_the_default()
    {
        var values = Valid();
        values["integration:innovayse-sites:ownerPrefix"] = "panel7";

        var settings = PluginSettingsReader.Read(Config(values)).Settings!;

        settings.SitesApi.BaseUrl.Should().Be(new Uri("https://sites.example.test"));
        settings.AiApi.BaseUrl.Should().Be(new Uri("https://ai.example.test/"));
        settings.OwnerPrefix.Should().Be("panel7");
        settings.AiAccountUrl.Url.Should().Be(AiAccountUrl);
    }

    /// <summary>A bad value is invalid by field name never by value.</summary>
    /// <param name="field">The setting's field name.</param>
    /// <param name="value">The bad value, or null for unset.</param>
    [Theory]
    [InlineData("sitesApiBaseUrl", "not a url")]
    [InlineData("sitesApiBaseUrl", "ftp://sites.example.test")]
    [InlineData("sitesApiBaseUrl", "http://sites.example.com")]
    [InlineData("aiApiBaseUrl", "not a url")]
    [InlineData("aiApiBaseUrl", "http://ai.example.com")]
    [InlineData("sitesApiKey", " ")]
    [InlineData("ownerPrefix", "HP-1")]
    [InlineData("ownerPrefix", "abcdefghijklmnopq")]
    [InlineData("aiAccountUrl", "javascript:alert(1)")]
    [InlineData("aiAccountUrl", "http://account.example.test")]
    [InlineData("aiAccountUrl", "https://user:pw@account.example.test")]
    [InlineData("aiAccountUrl", "https://account.example.test?next=1")]
    [InlineData("aiAccountUrl", "https://account.example.test/#keys")]
    [InlineData("aiAccountUrl", "not a url")]
    [InlineData("clientPortalUrl", "javascript:alert(1)")]
    [InlineData("clientPortalUrl", "not a url")]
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
        read.ToString().Should().NotContain(SitesKey);
        if (value is { Length: > 3 })
        {
            read.ToString().Should().NotContain(value);
        }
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

        settings.ToString().Should().NotContain(SitesKey);
        settings.SitesApi.ToString().Should().NotContain(SitesKey);
    }
}
