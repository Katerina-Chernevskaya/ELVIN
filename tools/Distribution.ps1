function Assert-ReleaseSource($Version, $Revision, $Tag) {
    if ($Version -cnotmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$' -or
        ($Version.Split('.') | Where-Object { [int]$_ -gt 65535 }) -or $Revision -cnotmatch '^[a-f0-9]{40}$' -or
        ($Tag -and $Tag -cne "v$Version")) { throw 'Invalid release version, revision or tag' }
}

function Assert-Identity($Info, $Version, $Revision) {
    if ($Info.CompanyName.Trim() -cne 'Katerina Chernevskaya' -or
        $Info.LegalCopyright.Trim() -cne '© 2026 Katerina Chernevskaya' -or
        $Info.FileVersion.Trim() -cne "$Version.0" -or $Info.ProductVersion.Trim() -cne "$Version+$Revision") {
        throw "Identity mismatch: $($Info.FileName)"
    }
}

function Write-Distribution($Payload, $Rid, $Revision, $Destination) {
    $pins = @{
        'SkiaSharp/3.119.4' = 'E32A449D31945C0B9D169EB5BC676E1E3F589AAB69888E49D703FDC1C384C176'
        'SkiaSharp.NativeAssets.Win32/3.119.4' = '5A5698B1B4E1FDC9FFE9868DF6874DB5FA69F21A4DE76BA71A01A542E9B43391'
        'Microsoft.NETCore.App.Runtime.win-x64/10.0.8' = 'BACAC504B1398A5E60B64204E32143C1D2F0CA56FB1127D8157E4D20AC880411'
        'Microsoft.NETCore.App.Runtime.win-arm64/10.0.8' = '9707D0C95C1A298AFF6CD2E6B3987B7271646653E75D3EE1000B2D447850DBBE'
        'Microsoft.WindowsDesktop.App.Runtime.win-x64/10.0.8' = 'ECAD7A91E6846EEE9F9B17381733360EB3EAA54C3DA6242472450AA3884EB6FE'
        'Microsoft.WindowsDesktop.App.Runtime.win-arm64/10.0.8' = '4C08650661998B5195D67CE71D8D1D06105382EDFB54634B0E32963137BAF52E'
    }
    $cache = (Get-Content src/Elvin.App/obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable).packageFolders.Keys | Select-Object -First 1
    $deps = Get-Content "$Payload/Elvin.App.deps.json" -Raw | ConvertFrom-Json -AsHashtable
    $target = $deps.targets[$deps.runtimeTarget.name]
    $notices = Get-Content THIRD-PARTY-NOTICES.txt -Raw
    foreach ($repo in 'wpf','winforms') {
        $notices += "`n`ndotnet/$repo v10.0.8`n" + (Get-Content "docs/notices/$repo.txt" -Raw)
    }
    $edges = foreach ($entry in $target.GetEnumerator()) {
        $children = @(foreach ($child in $entry.Value.dependencies.psbase.Keys) { "$child/$($entry.Value.dependencies[$child])" })
        if ($children | Where-Object { !$target.Contains($_) }) { throw 'Incomplete dependency graph' }
        @{ ref=$entry.Key; dependsOn=$children }
    }
    $components = foreach ($key in $target.psbase.Keys) {
        $id = $key -replace '^runtimepack\.', ''
        $name, $number = $id.Split('/')
        $component = @{ type='library'; 'bom-ref'=$key; name=$name; version=$number; licenses=@(@{ license=@{ id='MIT' } }) }
        if ($name -like 'Elvin.*') {
            $component.externalReferences = @(@{type='vcs';url="https://github.com/Katerina-Chernevskaya/ELVIN/tree/$Revision"})
        } else {
            $archive = "$cache/$id/$name.$number.nupkg"
            $hash = (Get-FileHash -LiteralPath $archive).Hash
            if ($pins[$id] -ne $hash) { throw "Review package and license changes: $id" }
            $component.purl = "pkg:nuget/$name@$number"
            $component.hashes = @(@{alg='SHA-256';content=$hash})
            $component.externalReferences = @(@{type='distribution';url="https://www.nuget.org/packages/$id"})
            $zip = [IO.Compression.ZipFile]::OpenRead($archive)
            try {
                $texts = @($zip.Entries | Where-Object FullName -Match '^(LICENSE(\.txt)?|THIRD-PARTY-NOTICES\.txt)$')
                if (!$texts.Count -or ($name -match 'NETCore|NativeAssets' -and $texts.Count -lt 2)) { throw "Missing notices: $id" }
                foreach ($text in $texts) {
                    $reader = [IO.StreamReader]::new($text.Open())
                    $label = $id.Replace(".$Rid/",'/')
                    try { $notices += "`n`n$label — $($text.Name)`n" + $reader.ReadToEnd() } finally { $reader.Dispose() }
                }
            } finally { $zip.Dispose() }
        }
        $component
    }
    if (@($components | Where-Object purl).Count -ne 4) { throw 'Review redistributed packages' }
    Set-Content "$Payload/THIRD-PARTY-NOTICES.txt" $notices -Encoding utf8
    $app = $components | Where-Object name -eq Elvin.App
    $app.type = 'application'
    $files = foreach ($file in Get-ChildItem $Payload -File -Recurse | Sort-Object FullName) {
        $path = [IO.Path]::GetRelativePath($Payload, $file.FullName).Replace('\','/')
        if ($path -match '\.(pdb|cs|ps1|log|zip)$|(^|/)(settings\.json|testhost|xunit|Microsoft\.TestPlatform)') { throw $path }
        @{ type='file'; name=$path; hashes=@(@{alg='SHA-256';content=(Get-FileHash $file.FullName).Hash}) }
    }
    $app.components = @($files)
    @{ bomFormat='CycloneDX'; specVersion='1.5'; version=1; metadata=@{component=$app; properties=@(
        @{name='elvin:revision';value=$Revision}, @{name='elvin:rid';value=$Rid})}; dependencies=@($edges);
        components=@($components | Where-Object name -ne Elvin.App) } |
        ConvertTo-Json -Depth 15 | Set-Content "$Destination/$Rid.cdx.json" -Encoding utf8
}
