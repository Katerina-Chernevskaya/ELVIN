using System.Diagnostics;
using System.Security.Cryptography;
using System.Xml.Linq;
using Elvin.Core;
using Xunit;

namespace Elvin.Core.Tests;

public class DistributionTests
{
    private static string Read(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path));

    [Fact]
    public void CompiledVersionAndOwnerAgreeWithInstaller()
    {
        var info = FileVersionInfo.GetVersionInfo(typeof(BehaviorEngine).Assembly.Location);
        var version = XDocument.Parse(Read("Directory.Build.props")).Descendants("Version").Single().Value;
        Assert.Equal(version + ".0", info.FileVersion);
        Assert.Equal("Katerina Chernevskaya", info.CompanyName);
        Assert.Equal("© 2026 Katerina Chernevskaya", info.LegalCopyright);
        var installer = Read("installer/Elvin.iss");
        Assert.Contains("AppPublisher=" + info.CompanyName, installer);
        Assert.Contains("VersionInfoCopyright=" + info.LegalCopyright, installer);
    }

    [Fact]
    public void AboutPortraitIsTheApprovedExport()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "assets/branding/png/elvin-256.png"));
        Assert.Equal("B11622F5D32C759ED7A921BD93C7EC4251D65E4B1C4E7AEF23FCBDCF2DDAB84A", Convert.ToHexString(SHA256.HashData(bytes)));
    }

    [Fact]
    public void SoftwareAndInstallerNoticesAreAvailable()
    {
        Assert.Contains("Copyright (c) 2026 Katerina Chernevskaya", Read("LICENSE"));
        Assert.Contains("THE SOFTWARE IS PROVIDED", Read("LICENSE"));
        Assert.Contains("Jordan Russell", Read("THIRD-PARTY-NOTICES.txt"));
    }

    [Fact]
    public void ArtworkPermissionIsSeparateAndAttributed()
    {
        var terms = Read("ARTWORK-LICENSE.md");
        Assert.Contains("unmodified approved character sprites with ELVIN and its forks", terms);
        Assert.Contains("ELVIN character artwork — Katerina Chernevskaya", terms);
        Assert.Contains("ARTWORK-LICENSE.md", Read("THIRD-PARTY-NOTICES.txt"));
    }

    [Fact]
    public void PackagingDoesNotGrantPublicationRights()
    {
        var workflow = Read("package.yml");
        Assert.Contains("contents: read", workflow);
        Assert.DoesNotContain(": write", workflow);
        Assert.Contains("persist-credentials: false", workflow);
        var actions = workflow.Split('\n').Where(line => line.Contains("uses:"));
        Assert.NotEmpty(actions);
        Assert.All(actions, line => Assert.Matches("@[a-f0-9]{40}$", line.Trim()));
    }
}
