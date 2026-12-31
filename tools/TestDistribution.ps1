$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Distribution.ps1"
$commit = 'a' * 40
Assert-ReleaseSource '1.0.0' $commit 'v1.0.0'
function Assert-Rejected([scriptblock]$Check) {
    try { & $Check } catch { return }
    throw "Expected rejection: $Check"
}
$payload = 'Elvin.App.exe','Elvin.App.dll','Elvin.Core.dll','Elvin.Rendering.dll','Elvin.Windows.dll','SkiaSharp.dll','libSkiaSharp.dll',
    'Elvin.App.runtimeconfig.json','Elvin.App.deps.json','LICENSE','ARTWORK-LICENSE.md','THIRD-PARTY-NOTICES.txt'
Assert-FrameworkFiles $payload
foreach ($extra in 'coreclr.dll','hostfxr.dll','PresentationNative_cor3.dll','D3DCompiler_47_cor3.dll','assets/character/unknown.dll') {
    Assert-Rejected { Assert-FrameworkFiles ($payload + $extra) }
}
foreach ($invalid in '1.0','01.0.0','1.0.0-rc1','1.0.65536','1.0.0/other') {
    Assert-Rejected { Assert-ReleaseSource $invalid $commit '' }
}
Assert-Rejected { Assert-ReleaseSource '1.0.0' $commit 'v1.0.1' }
Assert-Rejected { Assert-ReleaseSource '1.0.0' 'short' '' }
$identity = @{ CompanyName='Katerina Chernevskaya'; LegalCopyright='© 2026 Katerina Chernevskaya';
    FileVersion='1.0.0.0'; ProductVersion="1.0.0+$commit" }
Assert-Identity $identity '1.0.0' $commit
foreach ($field in @($identity.Keys)) {
    $changed = $identity.Clone()
    $changed[$field] = 'incorrect'
    Assert-Rejected { Assert-Identity $changed '1.0.0' $commit }
}
Write-Host 'Version, commit, tag and publisher guard checks passed.'
