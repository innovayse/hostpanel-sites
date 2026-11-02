using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.OpenSsl;

namespace Innovayse.Sites.HostpanelPlugin.Tests;

/// <summary>
/// <c>scripts/sign-package.sh</c> signs a package the way the host verifies it (<c>PluginPackageSignature</c>): Ed25519
/// over the <c>sha256sum</c>-style lines of every file but <c>plugin.sig</c>, paths with <c>/</c>, ordinal order.
/// </summary>
public sealed class PackageSignatureTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("isites-pkg-").FullName;

    private readonly string _key = Path.Combine(Path.GetTempPath(), $"isites-{Guid.NewGuid():N}.pem");

    private readonly byte[] _publicKey;

    public PackageSignatureTests()
    {
        // The key is made by OpenSSL, as the signing key is, and its public half read back by BouncyCastle, as the host does.
        Run("openssl", "genpkey", "-algorithm", "ed25519", "-out", _key);
        using (var reader = new StreamReader(_key))
        {
            var key = (Ed25519PrivateKeyParameters)new PemReader(reader).ReadObject();
            _publicKey = key.GeneratePublicKey().GetEncoded();
        }

        File.WriteAllText(Path.Combine(_folder, "plugin.json"), "{\"id\":\"innovayse-sites\"}");
        Directory.CreateDirectory(Path.Combine(_folder, "locales"));
        File.WriteAllText(Path.Combine(_folder, "locales", "en.json"), "{}");
        File.WriteAllText(Path.Combine(_folder, "Innovayse.Sites.HostpanelPlugin.dll"), "binary");
    }

    [Fact]
    public void A_signed_package_verifies_with_the_hosts_rule()
    {
        Sign();

        Verify().Should().BeTrue();
        PublicKeyOfSignature().Should().Equal(_publicKey);
    }

    [Fact]
    public void A_changed_byte_fails()
    {
        Sign();
        File.WriteAllText(Path.Combine(_folder, "locales", "en.json"), "{ }");

        Verify().Should().BeFalse();
    }

    [Fact]
    public void An_added_file_fails()
    {
        Sign();
        File.WriteAllText(Path.Combine(_folder, "extra.txt"), "x");

        Verify().Should().BeFalse();
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        File.Delete(_key);
    }

    private static string Script()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "scripts", "sign-package.sh")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "scripts", "sign-package.sh");
    }

    private static void Run(string program, params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardError = true })!;
        process.WaitForExit(60_000).Should().BeTrue();
        process.ExitCode.Should().Be(0, process.StandardError.ReadToEnd());
    }

    private void Sign() => Run("sh", Script(), _folder, _key);

    private byte[] PublicKeyOfSignature()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, "plugin.sig")));
        return Convert.FromBase64String(document.RootElement.GetProperty("publicKey").GetString()!);
    }

    /// <summary>The host's verification, copied: payload lines, ordinal order, plugin.sig left out.</summary>
    private bool Verify()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, "plugin.sig")));
        var signature = Convert.FromBase64String(document.RootElement.GetProperty("signature").GetString()!);
        var text = new StringBuilder();
        foreach (var file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(_folder, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(relative => relative != "plugin.sig")
            .OrderBy(relative => relative, StringComparer.Ordinal))
        {
            text.Append(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(_folder, file))))).Append("  ").Append(file).Append('\n');
        }

        var payload = Encoding.UTF8.GetBytes(text.ToString());
        var verifier = new Ed25519Signer();
        verifier.Init(false, new Ed25519PublicKeyParameters(_publicKey));
        verifier.BlockUpdate(payload, 0, payload.Length);
        return verifier.VerifySignature(signature);
    }
}
