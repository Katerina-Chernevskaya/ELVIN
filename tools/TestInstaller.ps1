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
}
Invoke-Setup $arm '' -Reject
if (Test-Path $root) { throw 'Wrong architecture installed' }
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
