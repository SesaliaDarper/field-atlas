# Download only explicitly selected, credited reference screenshots for quest guides.
# No wiki scraping or inferred/guessed image URLs: edit $ImageSources after checking
# the exact file page, creator attribution, and redistribution license.
[CmdletBinding()]
param([switch]$ListOnly)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$guidesPath = Join-Path $root 'data/guides.json'
$guidesDir = Join-Path $root 'data/guides'

# Intentionally empty. Each record must include a verified image file-page URL,
# direct file URL and explicit credit/license text before the downloader will proceed.
$ImageSources = @(
    # Example (replace only after manual rights review):
    # @{ taskId='...'; objectiveName='...'; filePage='https://...'; directUrl='https://...'; credit='Creator — license and required attribution' }
)

$document = Get-Content -LiteralPath $guidesPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($ListOnly) {
    foreach ($guide in $document.guides) {
        '{0} | {1} | image={2}' -f $guide.taskId, $guide.objectiveName, $guide.image
    }
    return
}
if ($ImageSources.Count -eq 0) {
    Write-Host 'No pre-cleared image sources configured. No files downloaded or changed.'
    return
}

New-Item -ItemType Directory -Path $guidesDir -Force | Out-Null
foreach ($source in $ImageSources) {
    foreach ($field in @('taskId','objectiveName','filePage','directUrl','credit')) {
        if ([string]::IsNullOrWhiteSpace([string]$source[$field])) { throw "Image source is missing $field" }
    }
    $matches = @($document.guides | Where-Object { $_.taskId -ceq $source.taskId -and $_.objectiveName -ceq $source.objectiveName })
    if ($matches.Count -ne 1) { throw "Expected exactly one matching guide for $($source.taskId) / $($source.objectiveName); found $($matches.Count)" }
    $guide = $matches[0]
    if ($source.directUrl -notmatch '^https://') { throw 'Only HTTPS direct image URLs are accepted' }
    $extension = [IO.Path]::GetExtension(([Uri]$source.directUrl).AbsolutePath).ToLowerInvariant()
    if ($extension -notin @('.png','.jpg','.jpeg','.webp')) { throw "Unsupported image extension: $extension" }
    if ($extension -eq '.jpeg') { $extension = '.jpg' }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $objectiveHash = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($source.objectiveName))).Replace('-','').Substring(0,12).ToLowerInvariant() }
    finally { $sha.Dispose() }
    $fileName = 'guide-' + $source.taskId + '-' + $objectiveHash + $extension
    $relative = 'guides/' + $fileName
    $destination = Join-Path $guidesDir $fileName
    $temporary = $destination + '.download'
    try {
        Invoke-WebRequest -Uri $source.directUrl -OutFile $temporary -UseBasicParsing
        $bytes = [IO.File]::ReadAllBytes($temporary)
        if ($bytes.Length -lt 16) { throw 'Image response is empty or too short' }
        $signature = [BitConverter]::ToString($bytes, 0, [Math]::Min(12, $bytes.Length))
        $valid = switch ($extension) {
            '.png'  { $signature.StartsWith('89-50-4E-47-0D-0A-1A-0A') }
            '.jpg'  { $signature.StartsWith('FF-D8-FF') }
            '.webp' { $signature.StartsWith('52-49-46-46') -and $signature.Contains('57-45-42-50') }
        }
        if (!$valid) { throw "Response bytes do not match $extension image signature" }
        Move-Item -LiteralPath $temporary -Destination $destination -Force
        $guide.image = $relative
        $guide.imageCredit = $source.credit
        Write-Host "Saved $relative from $($source.filePage)"
    }
    finally {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force }
    }
}
$json = ConvertTo-Json -InputObject $document -Depth 8
[IO.File]::WriteAllText($guidesPath, $json + [Environment]::NewLine, (New-Object Text.UTF8Encoding($false)))
