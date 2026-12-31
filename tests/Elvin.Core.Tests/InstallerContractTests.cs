using Xunit;

namespace Elvin.Core.Tests;

public class InstallerContractTests
{
    private static readonly string Script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "installer", "Elvin.iss"));

    [Fact]
    public void SetupIsPerUserAndNeverOwnsPreferences()
    {
        Assert.Contains("PrivilegesRequired=lowest", Script);
        Assert.Contains(@"{localappdata}\Programs\ELVIN", Script);
        Assert.Contains("if HasContents(Root) then exit", Script);
        foreach (string forbidden in new[] { "PrivilegesRequiredOverridesAllowed", "HKLM", "settings.json", "elvin.log",
            "[UninstallDelete]", "[InstallDelete]", "DelTree(", "[UninstallRun]", "restartreplace" })
            Assert.DoesNotContain(forbidden, Script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StartupIsOptInAndRemovalIsGuardedByExactOwnership()
    {
        Assert.Contains(@"Software\Microsoft\Windows\CurrentVersion\Run", Script);
        Assert.Matches("Name: startup; .*Flags: unchecked; Check: OfferStartup", Script);
        Assert.Contains("not Upgrading and not RegValueExists", Script);
        Assert.Contains("ValueData: \"\"\"{app}\\{#AppExe}\"\"\"; Tasks: startup; Check: OfferStartup; Flags: createvalueifdoesntexist", Script);
        Assert.Matches(@"\(CompareText\(Command, InstalledCommand\) = 0\) then\s+if not RegDeleteValue\(HKCU, '\{#RunKey\}', 'ELVIN'\)", Script);
        Assert.DoesNotContain("uninsdeletevalue", Script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ArchitectureVersionAndInventoryGuardReplacement()
    {
        Assert.Contains("EncodeVer(6, 7, 4)", Script);
        Assert.Contains("ArchitecturesAllowed=arm64", Script);
        Assert.Contains("ArchitecturesAllowed=x64os", Script);
        Assert.Contains("GetPreviousData('Architecture', '') <> '{#Rid}' then exit", Script);
        Assert.Contains("ComparePackedVersion(Installed, Candidate) > 0 then exit", Script);
        Assert.Contains("GetSHA256OfFile(Inventory), GetPreviousData('Inventory', '')", Script);
        Assert.Contains("Current.IndexOf(Relative) >= 0", Script);
        Assert.Contains("GetSHA256OfFile(Target), Copy(Entry, 1, 64)", Script);
    }

    [Fact]
    public void DesktopPrerequisiteIsArchitectureSpecificAndOffline()
    {
        Assert.Contains("Microsoft.WindowsDesktop.App", Script);
        Assert.Contains("Microsoft.NETCore.App", Script);
        Assert.Contains("DOTNET_ROOT_{#RuntimeArch}", Script);
        Assert.Contains("$AA64", Script);
        Assert.Contains("$8664", Script);
        Assert.Contains("if not HasRuntime(RuntimeRoot) then begin", Script);
        Assert.Contains("https://dotnet.microsoft.com/download/dotnet/10.0", Script);
        Assert.DoesNotContain("DownloadTemporaryFile", Script);
    }

    [Fact]
    public void SetupDoesNotForceCloseOrLaunchSilently()
    {
        Assert.Contains(@"AppMutex=Local\ELVIN.Desktop.Companion", Script);
        Assert.Contains("CloseApplications=no", Script);
        Assert.Contains("RestartApplications=no", Script);
        Assert.Contains("postinstall skipifsilent", Script);
        Assert.DoesNotContain("taskkill", Script, StringComparison.OrdinalIgnoreCase);
    }
}
