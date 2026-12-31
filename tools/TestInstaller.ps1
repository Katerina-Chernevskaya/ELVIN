param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
if ($env:ELVIN_RUNNER -ne 'github-hosted' -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ARCH -ne 'X64') {
    throw 'Use only on a disposable GitHub-hosted x64 runner'
}
$root = "$env:LOCALAPPDATA\Programs\ELVIN"
$data = "$env:LOCALAPPDATA\ELVIN"
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'ELVIN.lnk'
$start = Join-Path ([Environment]::GetFolderPath('Programs')) 'ELVIN.lnk'
foreach ($path in $root,$data,$desktop,$start) { if (Test-Path $path) { throw 'Not a fresh runner' } }
$setup = (Get-Item "$Directory/installers/*-win-x64.exe").FullName
$arm = (Get-Item "$Directory/installers/*-win-arm64.exe").FullName
$remove = "$root\unins000.exe"
function Invoke-Setup($File, $Tasks, [switch]$Reject) {
    $options = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /TASKS="{0}" /LOG="{1}\elvin-setup.log"' -f $Tasks,$env:RUNNER_TEMP
    $result = Start-Process $File -ArgumentList $options -Wait -PassThru -WindowStyle Hidden
    if (($result.ExitCode -eq 0) -eq $Reject.IsPresent) {
        Get-Content "$env:RUNNER_TEMP/elvin-setup.log" -Tail 12 -ErrorAction SilentlyContinue
        throw "Unexpected installer result $($result.ExitCode): $File"
    }
    return $result.ExitCode
}
Invoke-Setup $arm '' -Reject
if (Test-Path $root) { throw 'Wrong architecture installed' }
function Assert-PrerequisiteFailure {
    if ((Invoke-Setup $setup '' -Reject) -ne 7 -or (Test-Path $root) -or (Test-Path $start) -or
        !(Select-String -Path "$env:RUNNER_TEMP/elvin-setup.log" -SimpleMatch 'ELVIN requires the .NET 10 Desktop Runtime for Windows X64')) {
        throw 'Expected prerequisite exit 7, actionable log and no installation'
    }
}
$previousRoot = $env:DOTNET_ROOT_X64
$dotnetRoot = Split-Path (Get-Command dotnet.exe).Source
$fixture = (New-Item "$env:RUNNER_TEMP/runtime-fixture" -ItemType Directory).FullName
try {
    $env:DOTNET_ROOT_X64 = $fixture
    Assert-PrerequisiteFailure
    $patch = Get-ChildItem "$dotnetRoot/shared/Microsoft.WindowsDesktop.App" -Directory |
        Where-Object Name -Match '^10\.0\.\d+$' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1 -ExpandProperty Name
    if (!$patch) { throw 'Hosted Desktop Runtime required' }
    foreach ($part in 'host/fxr','shared/Microsoft.NETCore.App') {
        New-Item "$fixture/$part" -ItemType Directory -Force | Out-Null
        Copy-Item "$dotnetRoot/$part/$patch" "$fixture/$part" -Recurse
    }
    Assert-PrerequisiteFailure
    $desktopPath = 'shared/Microsoft.WindowsDesktop.App'
    New-Item "$fixture/$desktopPath" -ItemType Directory -Force | Out-Null
    Copy-Item "$dotnetRoot/$desktopPath/$patch" "$fixture/$desktopPath/$patch-preview" -Recurse
    Assert-PrerequisiteFailure
    New-Item "$fixture/$desktopPath/$patch" -ItemType Directory | Out-Null
    Copy-Item "$dotnetRoot/$desktopPath/$patch/PresentationFramework.dll" "$fixture/$desktopPath/$patch"
    Copy-Item "$dotnetRoot/$desktopPath/$patch/Microsoft.WindowsDesktop.App.runtimeconfig.json" "$fixture/$desktopPath/$patch"
    Copy-Item "$Directory/win-arm64/Elvin.App.exe" "$fixture/$desktopPath/$patch/PresentationNative_cor3.dll"
    Assert-PrerequisiteFailure
    Write-Host 'Missing, base-only, preview and wrong-machine Desktop Runtime rejected before installation.'
} finally { $env:DOTNET_ROOT_X64 = $previousRoot }
Invoke-Setup $setup 'desktopicon'
if (!(Test-Path $desktop) -or !(Test-Path $start)) { throw 'Missing shortcut' }
foreach ($notice in 'LICENSE','ARTWORK-LICENSE.md','THIRD-PARTY-NOTICES.txt') {
    if ((Get-FileHash "$root/$notice").Hash -ne (Get-FileHash "$Directory/installers/$notice").Hash) {
        throw "Installed notice mismatch: $notice"
    }
}
Write-Host 'Installed software license, artwork license and complete notices verified.'
foreach ($line in Get-Content "$Directory/installers/win-x64.sha256") {
    if ((Get-FileHash -LiteralPath "$root\$($line.Substring(66))").Hash -ne $line.Substring(0,64)) { throw 'Installed bytes differ' }
}
if ((Start-Process "$root\Elvin.App.exe" -ArgumentList '--smoke-test' -Wait -PassThru -WindowStyle Hidden).ExitCode) { throw 'Installed startup failed' }
New-Item $data -ItemType Directory -Force | Out-Null
Set-Content "$data/settings.json" '{"SizeDip":160}'
$saved = (Get-FileHash "$data/settings.json").Hash
$outside = New-Item "$env:RUNNER_TEMP/elvin-sentinel" -ItemType Directory
Set-Content "$outside/keep.txt" 'keep'
$junction = New-Item "$root/assets/test-link" -ItemType Junction -Target $outside.FullName
Invoke-Setup $setup '' -Reject
Invoke-Setup $remove '' -Reject
if ((Get-Content "$outside/keep.txt") -ne 'keep' -or !(Test-Path $remove)) { throw 'Link guard failed' }
$junction.Delete()
Invoke-Setup $setup ''
if (Test-Path $desktop) { throw 'Deselected shortcut remains' }
Set-Content "$root/sentinel.txt" 'keep'
Invoke-Setup $remove ''
if ((Test-Path "$root/Elvin.App.exe") -or (Test-Path $start) -or (Get-Content "$root/sentinel.txt") -ne 'keep') { throw 'Uninstall ownership failed' }
Remove-Item -LiteralPath "$root/sentinel.txt"
Invoke-Setup $setup ''
Invoke-Setup $remove ''
if ((Get-FileHash "$data/settings.json").Hash -ne $saved) { throw 'Preferences changed' }
Write-Host 'Hosted x64 silent install, startup, repair, junction refusal, shortcut change, uninstall and reinstall passed.'
