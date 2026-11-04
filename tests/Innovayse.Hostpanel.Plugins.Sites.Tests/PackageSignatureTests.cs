using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.OpenSsl;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests;

/// <summary>
/// <c>scripts/sign-package.sh</c> signs a package the way the host verifies it (hostpanel <c>PluginSignaturePayload</c>,
/// format v1): Ed25519 over the header line, the <c>key &lt;keyId&gt;</c> line and one <c>&lt;sha256&gt; &lt;path&gt;</c>
/// line per file but <c>plugin.sig</c>, paths with <c>/</c>, ordinal order; <c>plugin.sig</c> is <c>{"keyId","signature"}</c>.
/// </summary>
public sealed class PackageSignatureTests : IDisposable
{
    /// <summary>A temporary package folder the test signs and tampers with.</summary>
    private readonly string _folder = Directory.CreateTempSubdirectory("isites-pkg-").FullName;

    /// <summary>Path of the temporary Ed25519 private key, PEM.</summary>
    private readonly string _key = Path.Combine(Path.GetTempPath(), $"isites-{Guid.NewGuid():N}.pem");

    /// <summary>The raw public key of <see cref="_key"/>, as the host holds it.</summary>
    private readonly byte[] _publicKey;

    /// <summary>The 32-byte private key of <see cref="_key"/>, as hostpanel's PluginSigner stores it.</summary>
    private readonly byte[] _privateKey;

    /// <summary>The key id the test signs under.</summary>
    private const string KeyId = "innovayse-test.1";

    /// <summary>Creates a key pair and a small package to sign.</summary>
    public PackageSignatureTests()
    {
        // The key is made by OpenSSL, as the signing key is, and its public half read back by BouncyCastle, as the host does.
        Run("openssl", "genpkey", "-algorithm", "ed25519", "-out", _key);
        using (var reader = new StreamReader(_key))
        {
            var key = (Ed25519PrivateKeyParameters)new PemReader(reader).ReadObject();
            _publicKey = key.GeneratePublicKey().GetEncoded();
            _privateKey = key.GetEncoded();
        }

        File.WriteAllText(Path.Combine(_folder, "plugin.json"), "{\"id\":\"innovayse-sites\"}");
        Directory.CreateDirectory(Path.Combine(_folder, "locales"));
        File.WriteAllText(Path.Combine(_folder, "locales", "en.json"), "{}");
        File.WriteAllText(Path.Combine(_folder, "Innovayse.Hostpanel.Plugins.Sites.dll"), "binary");
    }

    /// <summary>A signed package verifies with the hosts rule.</summary>
    [Fact]
    public void A_signed_package_verifies_with_the_hosts_rule()
    {
        Sign();

        Verify().Should().BeTrue();
        KeyIdOfSignature().Should().Be(KeyId);
    }

    /// <summary>A key in hostpanel PluginSigner's format (base64 of the 32-byte private key) signs the same way.</summary>
    [Fact]
    public void A_raw_base64_key_signs_with_the_hosts_rule()
    {
        File.WriteAllText(_key, Convert.ToBase64String(_privateKey) + "\n");

        Sign();

        Verify().Should().BeTrue();
    }

    /// <summary>A key id the host could never trust is refused before anything is signed.</summary>
    [Fact]
    public void An_invalid_key_id_is_refused()
    {
        using var process = Process.Start(new ProcessStartInfo("sh", [Script(), _folder, _key, "Bad Id"]) { RedirectStandardError = true })!;
        process.WaitForExit(60_000).Should().BeTrue();

        process.ExitCode.Should().NotBe(0);
        File.Exists(Path.Combine(_folder, "plugin.sig")).Should().BeFalse();
    }

    /// <summary>A changed byte fails.</summary>
    [Fact]
    public void A_changed_byte_fails()
    {
        Sign();
        File.WriteAllText(Path.Combine(_folder, "locales", "en.json"), "{ }");

        Verify().Should().BeFalse();
    }

    /// <summary>An added file fails.</summary>
    [Fact]
    public void An_added_file_fails()
    {
        Sign();
        File.WriteAllText(Path.Combine(_folder, "extra.txt"), "x");

        Verify().Should().BeFalse();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        File.Delete(_key);
    }

    /// <summary>Finds the plugin's signing script by walking up from the test output.</summary>
    /// <returns>The script's full path.</returns>
    private static string Script()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "scripts", "sign-package.sh")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "scripts", "sign-package.sh");
    }

    /// <summary>Runs a program and asserts it succeeds within a minute.</summary>
    /// <param name="program">The executable to start.</param>
    /// <param name="arguments">Its command-line arguments.</param>
    private static void Run(string program, params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardError = true })!;
        process.WaitForExit(60_000).Should().BeTrue();
        process.ExitCode.Should().Be(0, process.StandardError.ReadToEnd());
    }

    /// <summary>Signs the package folder with the temporary key.</summary>
    private void Sign()
    {
        Run("sh", Script(), _folder, _key, KeyId);
    }

    /// <summary>Reads the key id the signature names.</summary>
    /// <returns>The <c>keyId</c> of <c>plugin.sig</c>.</returns>
    private string KeyIdOfSignature()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, "plugin.sig")));
        return document.RootElement.GetProperty("keyId").GetString()!;
    }

    /// <summary>The host's verification, copied: header, key line, payload lines in ordinal order, plugin.sig left out.</summary>
    private bool Verify()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, "plugin.sig")));
        var signature = Convert.FromBase64String(document.RootElement.GetProperty("signature").GetString()!);
        var keyId = document.RootElement.GetProperty("keyId").GetString()!;
        var text = new StringBuilder().Append("innovayse-plugin-signature-v1\n").Append("key ").Append(keyId).Append('\n');
        foreach (var file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(_folder, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(relative => relative != "plugin.sig")
            .OrderBy(relative => relative, StringComparer.Ordinal))
        {
            text.Append(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(_folder, file))))).Append(' ').Append(file).Append('\n');
        }

        var payload = Encoding.UTF8.GetBytes(text.ToString());
        var verifier = new Ed25519Signer();
        verifier.Init(false, new Ed25519PublicKeyParameters(_publicKey));
        verifier.BlockUpdate(payload, 0, payload.Length);
        return verifier.VerifySignature(signature);
    }
}
