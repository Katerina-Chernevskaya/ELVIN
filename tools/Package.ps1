#requires -Version 7.4
param(
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Tag,
    [switch]$Preflight,
    [switch]$Smoke
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot/Distribution.ps1"
$root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$compilerPath = (Resolve-Path -LiteralPath $Compiler).Path
if ((Get-FileHash $compilerPath).Hash -ne 'F02FA0E5F237B47D7ED1EDAE9B991866EC94FE02AF61EB6A73E94F92FE8E0604' -or
    (Get-FileHash (Join-Path (Split-Path $compilerPath) 'ISCmplr.dll')).Hash -ne '236555054CA65194C69544B4EF1D49EA345259745F5C4A2005ACA7B5674E7CFF') {
    throw 'Use the official Inno Setup 6.7.4 compiler and engine.'
}

function Assert-Machine($File, $Machine, [switch]$AllowPortable) {
    $reader = [Reflection.PortableExecutable.PEReader]::new($File.OpenRead())
    try {
        $headers = $reader.PEHeaders
        if ($headers.CoffHeader.Machine.ToString() -eq $Machine) { return }
        if ($AllowPortable -and $headers.CoffHeader.Machine -eq 'I386' -and $headers.CorHeader -and
            ($headers.CorHeader.Flags -band 3) -eq 1) { return }
        throw "Wrong architecture: $($File.FullName) ($($headers.CoffHeader.Machine))"
    } finally { $reader.Dispose() }
}

function Test-Payload($Directory, $Rid, $Revision) {
    $machine = if ($Rid -eq 'win-arm64') { 'Arm64' } else { 'Amd64' }
    foreach ($leaf in 'Elvin.App.exe','libSkiaSharp.dll') {
        Assert-Machine (Get-Item "$Directory/$leaf") $machine
    }
    $options = (Get-Content "$Directory/Elvin.App.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions
    if ($options.includedFrameworks -or 'Microsoft.WindowsDesktop.App' -notin $options.frameworks.name -or
        'Microsoft.NETCore.App' -notin $options.frameworks.name -or ($options.frameworks.version -ne '10.0.0')) {
        throw 'Expected external .NET 10 Desktop Runtime'
    }
    $deps = Get-Content "$Directory/Elvin.App.deps.json" -Raw | ConvertFrom-Json -AsHashtable
    if (!$deps.runtimeTarget.name.EndsWith("/$Rid")) { throw 'Wrong dependency target' }
    $files = Get-ChildItem $Directory -File -Recurse | Sort-Object FullName
    foreach ($file in $files) {
        if ($file.Extension -in '.exe','.dll') { Assert-Machine $file $machine -AllowPortable }
    }
    $source = Get-ChildItem assets/character -Recurse -File
    if ($source.Count -ne 123 -or (Get-ChildItem "$Directory/assets" -Recurse -File).Count -ne 123) { throw 'Unexpected asset count' }
    foreach ($original in $source) {
        $relative = [IO.Path]::GetRelativePath($PWD.Path, $original.FullName)
        if ((Get-FileHash $original.FullName).Hash -ne (Get-FileHash "$Directory/$relative").Hash) { throw $relative }
    }
    & "$PSScriptRoot/VerifyBranding.ps1" -Publish $Directory | Out-Host
    $product = (Get-Item "$Directory/Elvin.App.exe").VersionInfo.ProductVersion
    if ($product -notmatch "^(\d+\.\d+\.\d+)\+$Revision`$") { throw "Unexpected build: $product" }
    $version = $Matches[1]
    $hostArch = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
    if ($Smoke -and $hostArch -eq 'X64' -and $Rid -eq 'win-arm64') {
        Write-Warning 'ARM64 smoke skipped on x64; verify on Windows ARM64.'
    } elseif ($Smoke) {
        $process = Start-Process "$Directory/Elvin.App.exe" -ArgumentList '--smoke-test' -WorkingDirectory $env:TEMP -WindowStyle Hidden -PassThru
        if (!$process.WaitForExit(60000) -or $process.ExitCode -ne 0) { throw "Smoke failed: $Rid" }
        Write-Host "$Rid smoke passed on $([Runtime.InteropServices.RuntimeInformation]::OSArchitecture)"
    }
    return $version
}

Push-Location "$PSScriptRoot/.."
try {
    if (!$IsWindows) { throw 'Windows is required' }
    $revision = git rev-parse HEAD
    $expected = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
    Assert-ReleaseSource $expected $revision $Tag
    if ($Tag -and (git rev-parse --verify "refs/tags/$Tag^{commit}") -cne $revision) { throw 'Tag does not identify HEAD' }
    if (!$Preflight -and (git status --porcelain)) { throw 'Commit changes first or use -Preflight' }
    & "$PSScriptRoot/VerifyAssets.ps1"
    if ($Preflight) { $root = Join-Path $root ('preflight-' + [guid]::NewGuid()) }
    if (Test-Path -LiteralPath $root) { throw 'Choose a new output directory' }
    Write-Host "Packaging in $root"
    & "$PSScriptRoot/TestDistribution.ps1"
    New-Item -ItemType Directory -Path "$root/installers","$root/checksums" | Out-Null
    dotnet restore Elvin.slnx --locked-mode -p:NuGetAuditMode=all -warnaserror | Out-Host
    dotnet build Elvin.slnx -c Release --no-restore -warnaserror | Out-Host
    dotnet test Elvin.slnx -c Release --no-build | Out-Host
    $packages = foreach ($rid in 'win-arm64','win-x64') {
        $payload = "$root/$rid"
        dotnet publish src/Elvin.App -c Release -r $rid --self-contained false --no-restore -warnaserror -o $payload `
            -p:PublishSingleFile=false -p:PublishTrimmed=false -p:PublishAot=false -p:PublishRepositoryUrl=true | Out-Host
        Get-ChildItem $payload -File -Filter '*.pdb' | Remove-Item
        Write-Distribution $payload $rid $revision "$root/installers"
        $version = Test-Payload $payload $rid $revision
        Assert-Identity (Get-Item "$payload/Elvin.App.exe").VersionInfo $expected $revision
        if ((Get-FileHash LICENSE).Hash -ne (Get-FileHash "$payload/LICENSE").Hash) { throw 'Wrong code license' }
        if ((Get-FileHash ARTWORK-LICENSE.md).Hash -ne (Get-FileHash "$payload/ARTWORK-LICENSE.md").Hash) { throw 'Wrong artwork license' }
        $inventory = "$root/checksums/$rid.sha256"
        Get-ChildItem $payload -Recurse -File | Sort-Object FullName | ForEach-Object {
            $relative = [IO.Path]::GetRelativePath($payload, $_.FullName)
            if ($relative -notmatch '^[a-zA-Z0-9_.\\-]+$') { throw "Unsupported inventory path: $relative" }
            "{0}  {1}" -f (Get-FileHash $_.FullName).Hash, $relative
        } | Set-Content $inventory -Encoding ascii
        & $compilerPath /Q "/DRid=$rid" "/DAppVersion=$version" "/DRevision=$revision" "/DPayload=$payload" "/DOutput=$root/installers" `
            "/DInventory=$inventory" "/DInventoryHash=$((Get-FileHash $inventory).Hash)" installer/Elvin.iss | Out-Host
        $package = Get-Item "$root/installers/ELVIN-$version-Setup-$rid.exe"
        Assert-Machine $package 'I386'
        $info = $package.VersionInfo
        Assert-Identity $info $expected $revision
        if ($info.ProductName.Trim() -cne 'ELVIN' -or $info.FileVersion.Trim() -ne "$version.0" -or
            $info.FileDescription.Trim() -cne "ELVIN Desktop Companion Setup ($rid)") { throw 'Wrong installer metadata' }
        & "$PSScriptRoot/VerifyBranding.ps1" -Publish $payload -Installer $package.FullName | Out-Host
        [pscustomobject]@{ Version=$version; Commit=$revision; Target=$rid; Compiler='Inno Setup 6.7.4';
            Deployment='framework-dependent'; Prerequisite='Microsoft.WindowsDesktop.App 10.0.x'; MinimumPatch=16;
            Signing=(Get-AuthenticodeSignature $package.FullName).Status.ToString();
            AppSigning=(Get-AuthenticodeSignature "$payload/Elvin.App.exe").Status.ToString();
            Filename=$package.Name; Bytes=$package.Length; SHA256=(Get-FileHash $package.FullName).Hash }
    }
    $release = "$root/installers"
    if ((Get-FileHash "$root/win-arm64/THIRD-PARTY-NOTICES.txt").Hash -ne (Get-FileHash "$root/win-x64/THIRD-PARTY-NOTICES.txt").Hash) { throw 'Notice mismatch' }
    Copy-Item "$root/win-arm64/THIRD-PARTY-NOTICES.txt",LICENSE,ARTWORK-LICENSE.md,"$root/checksums/*.sha256" -Destination $release
    $packages | ConvertTo-Json | Set-Content "$release/packages.json"
    Get-ChildItem $release -File | Sort-Object Name | ForEach-Object { "$((Get-FileHash $_.FullName).Hash)  $($_.Name)" } | Set-Content "$root/checksums/SHA256SUMS.txt" -Encoding ascii
    Copy-Item "$root/checksums/SHA256SUMS.txt" $release
    & "$PSScriptRoot/VerifyRelease.ps1" -Directory $release -Revision $revision
    $packages | Format-List
} finally { Pop-Location }
