[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Path,
    [string]$Thumbprint = $env:FIELD_ATLAS_SIGN_THUMBPRINT,
    [switch]$MachineStore = ($env:FIELD_ATLAS_SIGN_MACHINE_STORE -eq '1'),
    [string]$TimestampUrl = $env:FIELD_ATLAS_TIMESTAMP_URL,
    [string]$SignToolPath = $env:FIELD_ATLAS_SIGNTOOL_PATH
)
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($Thumbprint)) { throw 'An installed code-signing certificate thumbprint is required.' }
$Thumbprint = ($Thumbprint -replace '[\s\u200E\u200F]', '').ToUpperInvariant()
if ($Thumbprint -notmatch '\A[0-9A-F]{40}\z') { throw 'Expected a 40-digit certificate thumbprint.' }

$item = Get-Item -LiteralPath $Path
if ($item.PSIsContainer -or $item.Extension -ne '.exe' -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Specify a regular .exe file to sign.' }
$exe = $item.FullName

$location = if ($MachineStore) { 'LocalMachine' } else { 'CurrentUser' }
$certPath = "Cert:\$location\My\$Thumbprint"
$cert = Get-Item -LiteralPath $certPath -ErrorAction SilentlyContinue
if (!$cert) { throw "Certificate was not found in $certPath." }
if (!$cert.HasPrivateKey) { throw 'The installed certificate does not have an accessible private key.' }
$now = Get-Date
if ($now -lt $cert.NotBefore -or $now -gt $cert.NotAfter) { throw 'The certificate is not currently valid.' }
$eku = @($cert.EnhancedKeyUsageList | ForEach-Object { $_.ObjectId.Value })
if ('1.3.6.1.5.5.7.3.3' -notin $eku) { throw 'The installed certificate does not have the Code Signing EKU.' }

if ([string]::IsNullOrWhiteSpace($TimestampUrl)) { $TimestampUrl = 'http://timestamp.digicert.com' }
$timestampUri = $null
if (![Uri]::TryCreate($TimestampUrl, [UriKind]::Absolute, [ref]$timestampUri) -or $timestampUri.Scheme -notin @('https', 'http') -or $timestampUri.UserInfo) {
    throw 'TimestampUrl must be an HTTP(S) RFC 3161 timestamp endpoint without embedded credentials.'
}

if ([string]::IsNullOrWhiteSpace($SignToolPath)) {
    $command = Get-Command signtool.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) { $SignToolPath = $command.Source }
}
if ([string]::IsNullOrWhiteSpace($SignToolPath)) {
    $sdkRoots = @(${env:ProgramFiles(x86)}, $env:ProgramFiles) | Where-Object { $_ } | Select-Object -Unique
    $arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } elseif ([Environment]::Is64BitOperatingSystem) { 'x64' } else { 'x86' }
    foreach ($sdkRoot in $sdkRoots) {
        $sdkBin = Join-Path $sdkRoot 'Windows Kits\10\bin'
        if (!(Test-Path -LiteralPath $sdkBin -PathType Container)) { continue }
        $versions = Get-ChildItem -LiteralPath $sdkBin -Directory | Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } | Sort-Object { [Version]$_.Name } -Descending
        foreach ($version in $versions) {
            $candidate = Join-Path $version.FullName "$arch\signtool.exe"
            if (Test-Path -LiteralPath $candidate -PathType Leaf) { $SignToolPath = $candidate; break }
        }
        if ($SignToolPath) { break }
    }
}
if (!$SignToolPath -or !(Test-Path -LiteralPath $SignToolPath -PathType Leaf)) { throw 'SignTool was not found. Install the Windows SDK signing tools or set FIELD_ATLAS_SIGNTOOL_PATH.' }
$signTool = (Resolve-Path -LiteralPath $SignToolPath).Path

# Sign a copy first; a failed timestamp or trust check cannot replace the input EXE.
$dir = $item.Directory.FullName
$tempName = '.field-atlas-sign-' + [Guid]::NewGuid().ToString('N') + '.exe'
$temp = Join-Path $dir $tempName
if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($temp)) -ne $dir -or $temp -eq $exe) { throw 'Unexpected signing scratch path.' }
$owned = $false
try {
    [IO.File]::Copy($exe, $temp, $false)
    $owned = $true
    $sign = @('sign', '/s', 'My', '/sha1', $Thumbprint, '/fd', 'SHA256', '/tr', $TimestampUrl, '/td', 'SHA256')
    if ($MachineStore) { $sign += '/sm' }
    $sign += $temp
    & $signTool @sign
    if ($LASTEXITCODE -ne 0) { throw "SignTool signing or timestamping failed ($LASTEXITCODE)." }
    & $signTool verify /pa /all /tw /v $temp
    if ($LASTEXITCODE -ne 0) { throw "SignTool verification failed ($LASTEXITCODE)." }
    $signature = Get-AuthenticodeSignature -LiteralPath $temp
    if ($signature.Status -ne 'Valid' -or !$signature.SignerCertificate -or !$signature.TimeStamperCertificate -or $signature.SignerCertificate.Thumbprint -ne $Thumbprint) {
        throw "Expected a trusted signature from the selected certificate and a timestamp. Status: $($signature.Status)."
    }
    [IO.File]::Replace($temp, $exe, $null)
    $owned = $false
    Write-Host "Verified timestamped Authenticode signature: $($signature.SignerCertificate.Subject)"
} finally {
    if ($owned -and [IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
}
