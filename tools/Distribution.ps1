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

function Assert-FrameworkFiles([string[]]$Paths) {
    $allowed = 'Elvin.App.exe','Elvin.App.dll','Elvin.Core.dll','Elvin.Rendering.dll','Elvin.Windows.dll','SkiaSharp.dll','libSkiaSharp.dll',
        'Elvin.App.runtimeconfig.json','Elvin.App.deps.json','LICENSE','ARTWORK-LICENSE.md','THIRD-PARTY-NOTICES.txt'
    $actual = @($Paths | Where-Object { $_ -cnotmatch '^assets/character/[a-zA-Z0-9_./-]+\.(png|json)$' })
    if (Compare-Object $allowed $actual -CaseSensitive) { throw 'Unexpected or missing framework-dependent file' }
}

function Write-Distribution($Payload, $Rid, $Revision, $Destination) {
    $pins = @{
        'SkiaSharp/3.119.4' = 'E32A449D31945C0B9D169EB5BC676E1E3F589AAB69888E49D703FDC1C384C176'
        'SkiaSharp.NativeAssets.Win32/3.119.4' = '5A5698B1B4E1FDC9FFE9868DF6874DB5FA69F21A4DE76BA71A01A542E9B43391'
        'Microsoft.NETCore.App.Host.win-x64/10.0.16' = 'D62E00BBC67DCF36519F938FC36CDA246DA8DB8C06AC9DF98F31BAC9B3206555'
        'Microsoft.NETCore.App.Host.win-arm64/10.0.16' = 'DA24CD8CB5C520621D65B97AA91EA2AC7CC25B36A39B88B0B3375C4E52CA9F51'
    }
    $cache = (Get-Content src/Elvin.App/obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable).packageFolders.Keys | Select-Object -First 1
    $deps = Get-Content "$Payload/Elvin.App.deps.json" -Raw | ConvertFrom-Json -AsHashtable
    $target = $deps.targets[$deps.runtimeTarget.name]
    $notices = Get-Content THIRD-PARTY-NOTICES.txt -Raw
    $hostName = "Microsoft.NETCore.App.Host.$Rid"
    $appKey = $target.Keys | Where-Object { $_ -like 'Elvin.App/*' }
    $target["$hostName/10.0.16"] = @{}
    $target[$appKey].dependencies[$hostName] = '10.0.16'
    $edges = foreach ($entry in $target.GetEnumerator()) {
        $children = @(foreach ($child in $entry.Value.dependencies.psbase.Keys) { "$child/$($entry.Value.dependencies[$child])" })
        if ($children | Where-Object { !$target.Contains($_) }) { throw 'Incomplete dependency graph' }
        @{ ref=$entry.Key; dependsOn=$children }
    }
    $components = foreach ($key in $target.psbase.Keys) {
        $id = $key
        $name, $number = $id.Split('/')
        $component = @{ type='library'; 'bom-ref'=$key; name=$name; version=$number; licenses=@(@{ license=@{ id='MIT' } }) }
        if ($name -like 'Elvin.*') {
            $component.externalReferences = @(@{type='vcs';url="https://github.com/Katerina-Chernevskaya/ELVIN/tree/$Revision"})
        } else {
            $archive = "$cache/$id/$name.$number.nupkg"
            if ($name -eq $hostName -and !(Test-Path $archive)) {
                $archive = "$(Split-Path $Destination)/$name.nupkg"
                $slug = $name.ToLowerInvariant()
                Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$slug/$number/$slug.$number.nupkg" -OutFile $archive
            }
            $hash = (Get-FileHash -LiteralPath $archive).Hash
            if ($pins[$id] -ne $hash) { throw "Review package and license changes: $id" }
            $component.purl = "pkg:nuget/$name@$number"
            $component.hashes = @(@{alg='SHA-256';content=$hash})
            $component.externalReferences = @(@{type='distribution';url="https://www.nuget.org/packages/$id"})
            $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $archive).Path)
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
    if (@($components | Where-Object purl).Count -ne 3) { throw 'Review redistributed packages' }
    Set-Content "$Payload/THIRD-PARTY-NOTICES.txt" $notices -Encoding utf8
    $app = $components | Where-Object name -eq Elvin.App
    $app.type = 'application'
    $files = foreach ($file in Get-ChildItem $Payload -File -Recurse | Sort-Object FullName) {
        $path = [IO.Path]::GetRelativePath($Payload, $file.FullName).Replace('\','/')
        if ($path -match '\.(pdb|cs|ps1|log|zip)$|(^|/)(settings\.json|testhost|xunit|Microsoft\.TestPlatform)') { throw $path }
        @{ type='file'; name=$path; hashes=@(@{alg='SHA-256';content=(Get-FileHash $file.FullName).Hash}) }
    }
    $app.components = @($files)
    Assert-FrameworkFiles $app.components.name
    @{ bomFormat='CycloneDX'; specVersion='1.5'; version=1; metadata=@{component=$app; properties=@(
        @{name='elvin:revision';value=$Revision}, @{name='elvin:rid';value=$Rid},
        @{name='elvin:prerequisite';value='Microsoft.WindowsDesktop.App 10.0.x'})}; dependencies=@($edges);
        components=@($components | Where-Object name -ne Elvin.App) } |
        ConvertTo-Json -Depth 15 | Set-Content "$Destination/$Rid.cdx.json" -Encoding utf8
}
