# Builds the Release DLL and packs it for testers:
#   dist/CornifersCorner-v<version>.zip and dist/CornifersCorner-v<version>.zip.sha256
#
# Usage:  powershell -ExecutionPolicy Bypass -File scripts/package.ps1
# Needs the game's Managed folder, from local.props or HOLLOW_KNIGHT_MANAGED (see DEVELOPMENT.md, "Build").
# Never copies anything into the game. The version comes from CornifersCorner.csproj.
# Nothing is left in dist/ if the DLL or the zip names this PC, its user or any local path.

Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

# The build started below inherits this.
[System.Diagnostics.Process]::GetCurrentProcess().PriorityClass = 'BelowNormal'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'CornifersCorner.csproj'
$dist = Join-Path $root 'dist'
$latin1 = [System.Text.Encoding]::GetEncoding(28591)

# Returns one line per place where the bytes hold something that points to this PC.
# The bytes are read as Latin-1 (one character per byte), so ASCII, UTF-8 and UTF-16 text is found
# at any offset.
function Find-Leak([string]$name, [byte[]]$bytes) {
    $text = $latin1.GetString($bytes)
    $patterns = @()
    $terms = @($env:USERNAME, $env:COMPUTERNAME, 'C:\Users', 'C:/Users') | Where-Object { $_ }
    foreach ($term in $terms) {
        foreach ($encoding in @([System.Text.Encoding]::UTF8, [System.Text.Encoding]::Unicode)) {
            $patterns += [regex]::Escape($latin1.GetString($encoding.GetBytes($term)))
        }
    }
    # Any drive-letter path. Only the end of "http:/" and "https:/" is let through.
    $patterns += '(?<!htt|http)[a-z]:[\\/]'
    $patterns += '(?<!h\x00t\x00t\x00|h\x00t\x00t\x00p\x00)[a-z]\x00:\x00[\\/]'

    foreach ($pattern in $patterns) {
        foreach ($match in [regex]::Matches($text, $pattern, 'IgnoreCase, CultureInvariant')) {
            $start = [Math]::Max(0, $match.Index - 20)
            $length = [Math]::Min(140, $text.Length - $start)
            $context = $text.Substring($start, $length) -replace '\x00', '' -replace '[^\x20-\x7e]', '.'
            '{0} at byte {1}: {2}' -f $name, $match.Index, $context
        }
    }
}

function Assert-NoLeak([string]$name, [byte[]]$bytes) {
    $hits = @(Find-Leak $name $bytes)
    if ($hits.Count -gt 0) {
        throw "Leak scan failed, no package made:`n  " + ($hits -join "`n  ")
    }
    Write-Host ("  clean: {0} ({1} bytes)" -f $name, $bytes.Length)
}

# ---- version ------------------------------------------------------------------------------------

$version = (& dotnet msbuild $project -nologo -getProperty:Version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^\d+\.\d+\.\d+[0-9A-Za-z.\-]*$') {
    throw "Could not read the version from CornifersCorner.csproj (got '$version')."
}

# The title screen shows what GetVersion returns. If that is written out in the source, it must agree.
foreach ($file in Get-ChildItem (Join-Path $root 'src') -Filter *.cs -Recurse) {
    $found = [regex]::Match([System.IO.File]::ReadAllText($file.FullName), 'GetVersion\(\)\s*=>\s*"([^"]*)"')
    if ($found.Success -and $found.Groups[1].Value -ne $version) {
        throw "$($file.Name) says version $($found.Groups[1].Value), CornifersCorner.csproj says $version."
    }
}
Write-Host "Packaging version $version"

# ---- build --------------------------------------------------------------------------------------

$zipPath = Join-Path $dist "CornifersCorner-v$version.zip"
$shaPath = "$zipPath.sha256"
foreach ($old in @((Join-Path $root 'bin/Release'), (Join-Path $root 'obj'), $zipPath, $shaPath)) {
    if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force }
}

& dotnet build $project -c Release -p:InstallMod=false -p:UseSharedCompilation=false -nodeReuse:false -nologo | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

$dll = Join-Path $root 'bin/Release/netstandard2.1/CornifersCorner.dll'
$built = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion
if ($built -ne $version) { throw "The DLL says version $built, expected $version." }

# ---- contents -----------------------------------------------------------------------------------

$readme = @"
Cornifer's Corner $version
A small map in the top right corner of the screen for Hollow Knight.

You need
  - Hollow Knight 1.5.12620 (the number is on the title screen)
  - Hollow Knight Modding API v78, the pre-release 1.5.12620-78:
    https://github.com/hk-modding/api/releases

Install
  Put this whole CornifersCorner folder into the game's Mods folder:
    Hollow Knight\hollow_knight_Data\Managed\Mods\
  so that you end up with
    Hollow Knight\hollow_knight_Data\Managed\Mods\CornifersCorner\CornifersCorner.dll

Remove
  Delete the CornifersCorner folder again.

Step by step guide, problems and ideas:
  https://github.com/springah/cornifers_corner

This is an unofficial fan project. Hollow Knight belongs to Team Cherry.
"@ -replace "`r?`n", "`r`n"

$files = [ordered]@{
    'CornifersCorner/CornifersCorner.dll' = [System.IO.File]::ReadAllBytes($dll)
    'CornifersCorner/README.txt'          = [System.Text.Encoding]::ASCII.GetBytes($readme + "`r`n")
    'CornifersCorner/LICENSE'             = [System.IO.File]::ReadAllBytes((Join-Path $root 'LICENSE'))
}

Write-Host 'Leak scan, files:'
foreach ($name in $files.Keys) { Assert-NoLeak $name $files[$name] }

# ---- zip ----------------------------------------------------------------------------------------

New-Item -ItemType Directory -Force -Path $dist | Out-Null
try {
    $zip = [System.IO.Compression.ZipFile]::Open($zipPath, 'Create')
    try {
        foreach ($name in $files.Keys) {
            $stream = $zip.CreateEntry($name, 'Optimal').Open()
            try { $stream.Write($files[$name], 0, $files[$name].Length) } finally { $stream.Dispose() }
        }
    }
    finally { $zip.Dispose() }

    # Look at what is really in the finished zip, not at what was meant to go in. The entries are
    # scanned unpacked; compressed bytes would only match by chance.
    Write-Host 'Leak scan, files read back from the zip:'
    $zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $names = @($zip.Entries | ForEach-Object { $_.FullName })
        if (Compare-Object $names @($files.Keys)) { throw "Unexpected zip contents: $($names -join ', ')" }
        foreach ($entry in $zip.Entries) {
            $memory = New-Object System.IO.MemoryStream
            $stream = $entry.Open()
            try { $stream.CopyTo($memory) } finally { $stream.Dispose() }
            Assert-NoLeak $entry.FullName $memory.ToArray()
        }
    }
    finally { $zip.Dispose() }
}
catch {
    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    throw
}

$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText($shaPath, "$hash  $(Split-Path -Leaf $zipPath)`n")

Write-Host ''
Write-Host "Made dist/$(Split-Path -Leaf $zipPath) ($((Get-Item -LiteralPath $zipPath).Length) bytes)"
Write-Host "SHA-256 $hash"
