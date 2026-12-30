param([string]$Publish = 'artifacts/Phase7A', [string]$Installer)
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllBytes((Resolve-Path "$PSScriptRoot/../assets/branding/elvin.ico"))
$version = (Get-Item "$Publish/Elvin.App.exe").VersionInfo
if ($version.ProductName -cne 'ELVIN' -or $version.FileDescription -cne 'ELVIN Desktop Companion') {
    throw 'Unexpected executable identity'
}
if (Test-Path "$Publish/assets/branding") { throw 'Unexpected loose branding resources' }

function Resource([int]$type, [int]$id) {
    $directory = 0
    foreach ($key in $type, $id) {
        $count = [BitConverter]::ToUInt16($raw, $directory + 12) + [BitConverter]::ToUInt16($raw, $directory + 14)
        $entry = $directory + 16
        while ($count -gt 0 -and [BitConverter]::ToInt32($raw, $entry) -ne $key) {
            $entry += 8
            $count--
        }
        if (!$count) { throw "Missing resource $type/$id" }
        $directory = [BitConverter]::ToInt32($raw, $entry + 4) -band 0x7fffffff
    }
    $data = [BitConverter]::ToInt32($raw, $directory + 20)
    $address = [BitConverter]::ToInt32($raw, $data)
    $length = [BitConverter]::ToInt32($raw, $data + 4)
    return ,([byte[]]$reader.GetSectionData($address).GetContent(0, $length))
}

$targets = if ($Installer) { $Installer } else { "$Publish/Elvin.App.exe", "$Publish/Elvin.App.dll" }
foreach ($binary in $targets) {
    $reader = [Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead((Resolve-Path $binary)))
    try {
        $raw = [byte[]]$reader.GetSectionData($reader.PEHeaders.PEHeader.ResourceTableDirectory.RelativeVirtualAddress).GetContent()
        $groupId = 32512
        if ($Installer) {
            $count = [BitConverter]::ToUInt16($raw, 12) + [BitConverter]::ToUInt16($raw, 14)
            for ($slot = 16; $slot -lt 16 + 8 * $count; $slot += 8) {
                if ([BitConverter]::ToInt32($raw, $slot) -eq 14) {
                    $groups = [BitConverter]::ToInt32($raw, $slot + 4) -band 0x7fffffff
                    $groupId = [BitConverter]::ToInt32($raw, $groups + 16)
                    break
                }
            }
        }
        $group = Resource 14 $groupId
        if ([BitConverter]::ToUInt16($group, 4) -ne 10) { throw 'Expected ten embedded icons' }
        foreach ($index in 0..9) {
            $entry = 6 + 16 * $index
            $member = 6 + 14 * $index
            $icon = Resource 3 ([BitConverter]::ToUInt16($group, $member + 12))
            $offset = [BitConverter]::ToInt32($source, $entry + 12)
            $length = [BitConverter]::ToInt32($source, $entry + 8)
            if ($group[$member] -ne $source[$entry] -or $group[$member + 1] -ne $source[$entry + 1] -or
                [Convert]::ToBase64String($icon) -cne [Convert]::ToBase64String($source, $offset, $length)) {
                throw "$binary icon $index differs from the approved portrait"
            }
        }
        "$binary verified: ten original frames ($($version.ProductVersion))"
    } finally { $reader.Dispose() }
}
