#requires -Version 7.4
param([string]$Root = "$PSScriptRoot/..")
$ErrorActionPreference = 'Stop'
$expected = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach ($line in Get-Content -LiteralPath "$Root/assets/SHA256SUMS.txt") {
    if ($line -cnotmatch '^([A-F0-9]{64})  (assets/(?:branding|character)/[a-zA-Z0-9_./-]+)$') {
        throw 'Invalid asset inventory entry'
    }
    $expected.Add($Matches[2], $Matches[1])
}
if ($expected.Count -ne 138) { throw 'Incomplete approved inventory' }
$base = (Resolve-Path -LiteralPath $Root).Path
foreach ($item in Get-ChildItem -LiteralPath "$base/assets" -Force -Recurse) {
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked asset not allowed' }
    $path = [IO.Path]::GetRelativePath($base, $item.FullName).Replace('\','/')
    if ($item.PSIsContainer -or $path -ceq 'assets/SHA256SUMS.txt') { continue }
    if (!$expected.ContainsKey($path) -or (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash -cne $expected[$path]) {
        throw "Unexpected or changed asset: $path"
    }
    [void]$expected.Remove($path)
}
if ($expected.Count) { throw "Missing assets: $($expected.Keys -join ', ')" }
Write-Host 'Verified 123 character and 15 branding files.'
