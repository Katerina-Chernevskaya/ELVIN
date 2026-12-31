param([Parameter(Mandatory)][string]$Directory, [Parameter(Mandatory)][string]$Revision)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Distribution.ps1"
$version = ([xml](Get-Content "$PSScriptRoot/../Directory.Build.props" -Raw)).Project.PropertyGroup.Version
Assert-ReleaseSource $version $Revision ''
$records = Get-Content "$Directory/packages.json" -Raw | ConvertFrom-Json
if ($records.Count -ne 2) { throw 'Expected two installers' }
$expected = @('LICENSE','ARTWORK-LICENSE.md','THIRD-PARTY-NOTICES.txt','packages.json')
foreach ($rid in 'win-arm64','win-x64') {
    $record = @($records | Where-Object Target -CEQ $rid)
    $name = "ELVIN-$version-Setup-$rid.exe"
    $expected += $name,"$rid.cdx.json","$rid.sha256"
    $file = Get-Item -LiteralPath "$Directory/$name"
    if ($record.Count -ne 1 -or $record[0].Filename -cne $name -or $record[0].Version -cne $version -or
        $record[0].Deployment -cne 'framework-dependent' -or $record[0].Prerequisite -cne 'Microsoft.WindowsDesktop.App 10.0.x' -or
        $record[0].MinimumPatch -ne 16 -or $record[0].Commit -cne $Revision -or $record[0].Bytes -ne $file.Length -or
        $record[0].SHA256 -ne (Get-FileHash $file.FullName).Hash) { throw "Wrong package: $rid" }
    Assert-Identity $file.VersionInfo $version $Revision
    $bom = Get-Content "$Directory/$rid.cdx.json" -Raw | ConvertFrom-Json
    $app = $bom.metadata.component
    if ($bom.bomFormat -ne 'CycloneDX' -or $app.version -ne $version -or $app.name -ne 'Elvin.App' -or
        $Revision -notin $bom.metadata.properties.value -or $rid -notin $bom.metadata.properties.value -or
        "Microsoft.NETCore.App.Host.$rid" -notin $bom.components.name -or
        ($bom.components.name -match 'runtimepack|\.App\.Runtime\.') -or
        'Microsoft.WindowsDesktop.App 10.0.x' -notin $bom.metadata.properties.value -or
        'SkiaSharp' -notin $bom.components.name -or
        'SkiaSharp.NativeAssets.Win32' -notin $bom.components.name) { throw "Wrong BOM: $rid" }
    $inventory = @(Get-Content "$Directory/$rid.sha256")
    Assert-FrameworkFiles $app.components.name
    $entries = @($app.components | ForEach-Object { "$($_.hashes[0].content)  $($_.name.Replace('/','\'))" })
    if (Compare-Object $inventory $entries) { throw "Inventory mismatch: $rid" }
    foreach ($notice in 'LICENSE','ARTWORK-LICENSE.md','THIRD-PARTY-NOTICES.txt') {
        if ("$((Get-FileHash "$Directory/$notice").Hash)  $notice" -notin $entries) { throw "Missing $notice" }
    }
}
$actual = (Get-ChildItem $Directory -File).Name
if (Compare-Object ($expected + 'SHA256SUMS.txt') $actual -CaseSensitive) { throw 'Unexpected release files' }
$lines = $expected | ForEach-Object { "$((Get-FileHash -LiteralPath "$Directory/$_").Hash)  $_" }
if (Compare-Object $lines (Get-Content "$Directory/SHA256SUMS.txt") -CaseSensitive) { throw 'Wrong checksums' }
Write-Host "Both distributions verified for $Revision"
