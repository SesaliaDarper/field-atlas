param([string]$SignThumbprint = $env:FIELD_ATLAS_SIGN_THUMBPRINT, [switch]$RequireSigning)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$stage = Join-Path $root 'release-v1.7'
& (Join-Path $root 'build.ps1') -OutputDirectory $stage -SignThumbprint $SignThumbprint -RequireSigning:$RequireSigning
$exe = Join-Path $stage 'TarkovLocator.exe'
$runtime = @('data/maps.json','data/poi.json','data/tasks.json','data/floors.json','data/guides.json')
$floorFiles = @((Get-Content -LiteralPath (Join-Path $root 'data/floors.json') -Raw -Encoding UTF8 | ConvertFrom-Json).maps | ForEach-Object { $_.floors } | ForEach-Object { 'data/' + $_.image } | Sort-Object -Unique)
$runtime += $floorFiles
$guideData = Get-Content -LiteralPath (Join-Path $root 'data/guides.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$runtime += @($guideData.guides | Where-Object image | ForEach-Object { 'data/' + $_.image })
$runtime += (Get-Content -LiteralPath (Join-Path $root 'data/maps.json') -Raw -Encoding UTF8 | ConvertFrom-Json).maps | ForEach-Object { 'data/' + $_.image }
foreach ($relative in $runtime) {
    $target = Join-Path $stage $relative
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
    Copy-Item -LiteralPath (Join-Path $root $relative) -Destination $target -Force
}
function Test-Locator([string]$target) {
    foreach ($mode in '--test', '--smoke') {
        $info = New-Object System.Diagnostics.ProcessStartInfo($target, $mode)
        $info.UseShellExecute = $false
        $process = [System.Diagnostics.Process]::Start($info)
        try {
            if (!$process.WaitForExit(25000)) { $process.Kill(); throw "$mode timed out: $target" }
            if ($process.ExitCode -ne 0) { throw "$mode failed with exit code $($process.ExitCode): $target" }
            Write-Host "PASS $mode $target"
        } finally { $process.Dispose() }
    }
}
Test-Locator $exe
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$files = @(
    'TarkovLocator.exe', 'README.md', 'MAP-SOURCES.md', 'POI-SOURCES.md', 'test-results.txt', 'smoke-results.txt', 'brand/FieldAtlas-logo.png', 'brand/FieldAtlas.ico',
    'Core.cs', 'MapPoints.cs', 'MissionCatalog.cs', 'FloorCatalog.cs', 'PickupGuides.cs', 'MainForm.cs', 'MapCanvas.cs', 'DesktopStyle.cs', 'BrandMark.cs', 'TaskPicker.cs', 'CompactToolbar.cs', 'ShotCleanup.cs', 'Program.cs', 'Tests.cs', 'build.ps1', 'package.ps1',
    'tools/fetch-maps.ps1', 'tools/fetch-pois.ps1', 'tools/fetch-floors.ps1', 'tools/fetch-guides.ps1', 'FLOOR-SOURCES.md', 'GUIDE-SOURCES.md', 'data/floors.json', 'data/guides.json', 'data/maps.json', 'data/poi.json', 'data/tasks.json', 'data/validation.json',
    'data/sources/upstream-maps.json', 'data/sources/LICENSE-tarkov-dev.txt', 'data/sources/svg-LICENSE.md', 'data/sources/svg-README.md'
)
$files += (Get-Content -LiteralPath (Join-Path $root 'data/maps.json') -Raw -Encoding UTF8 | ConvertFrom-Json).maps | ForEach-Object { 'data/' + $_.image }
$files += @($floorFiles | Where-Object { $_ -notin $files })
$files += @($guideData.guides | Where-Object image | ForEach-Object { 'data/' + $_.image })
$files += @('AssemblyInfo.cs','app.manifest','tools/sign-release.ps1','docs/WINDOWS.md','docs/USAGE.md','docs/assets/logo.png','docs/assets/desktop.png','docs/assets/compact.png','NOTICE.md','CONTRIBUTING.md')
foreach ($file in $files) {
    $base = if ($file -in @('TarkovLocator.exe','test-results.txt','smoke-results.txt') -or $file.StartsWith('brand/')) { $stage } else { $root }
    if (!(Test-Path -LiteralPath (Join-Path $base $file) -PathType Leaf)) { throw "Missing release file: $file" }
}
$output = Join-Path $root 'TarkovLocator-Windows-v1.7.zip'
$stream = [IO.File]::Open($output, [IO.FileMode]::Create)
try {
    $archive = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($file in $files) {
            $base = if ($file -in @('TarkovLocator.exe','test-results.txt','smoke-results.txt') -or $file.StartsWith('brand/')) { $stage } else { $root }
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $base $file), $file, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $archive.Dispose() }
} finally { $stream.Dispose() }
$verify = Join-Path $root ('.release-check-' + [Guid]::NewGuid().ToString('N'))
$rootFull = (Resolve-Path -LiteralPath $root).Path
try {
    [IO.Compression.ZipFile]::ExtractToDirectory($output, $verify)
    Test-Locator (Join-Path $verify 'TarkovLocator.exe')
    if ($RequireSigning -or ![string]::IsNullOrWhiteSpace($SignThumbprint)) {
        $signature = Get-AuthenticodeSignature -LiteralPath (Join-Path $verify 'TarkovLocator.exe')
        if ($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate) { throw 'Packaged executable failed Authenticode verification.' }
    }
} finally {
    if (Test-Path -LiteralPath $verify -PathType Container) {
        $actual = (Resolve-Path -LiteralPath $verify).Path
        if ($actual -ne $verify -or [IO.Path]::GetDirectoryName($actual) -ne $rootFull) { throw "Unexpected cleanup target: $actual" }
        Remove-Item -LiteralPath $actual -Recurse -Force
    }
}
$hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($output + '.sha256', ($hash + '  ' + [IO.Path]::GetFileName($output) + [Environment]::NewLine), [Text.Encoding]::ASCII)
Get-Item -LiteralPath $output | Select-Object FullName, Length
