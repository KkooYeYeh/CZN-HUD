#requires -Version 7.2
param([Parameter(Mandatory)][string]$Tag, [Parameter(Mandatory)][string]$Source,
      [Parameter(Mandatory)][string]$Header, [Parameter(Mandatory)][string]$OutputDir)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Hash($path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() }

# Use the exact signed manifest and binaries from this checkout.
$index = Join-Path $Source 'update.json'
$raw = [IO.File]::ReadAllText($index, [Text.UTF8Encoding]::new($false, $true))
$signature = [regex]::Match($raw, ',"signature":"([A-Za-z0-9+/=]+)"}\z')
$key = Join-Path $Source 'src/Source/UpdateKey.xml'
if ((Hash $key) -ne '39595a5e7d8ef68a86b53b8b7e2287570c5f84c4239e16e4e0d2f7edb8db46d9') { throw 'Unexpected signing key' }
$rsa = [Security.Cryptography.RSA]::Create()
try {
    $rsa.FromXmlString([IO.File]::ReadAllText($key))
    if (!$signature.Success -or !$rsa.VerifyData([Text.Encoding]::UTF8.GetBytes($raw.Substring(0,$signature.Index)+'}'),
        [Convert]::FromBase64String($signature.Groups[1].Value), [Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1)) { throw 'Invalid update signature' }
} finally { $rsa.Dispose() }

$feed = $raw | ConvertFrom-Json
$app = $feed.apps.HUD
$build = (Get-Content -Raw -LiteralPath "$Source/src/BuildInfo.json" | ConvertFrom-Json).apps.HUD
if ($feed.layoutVersion -ne 3 -or $Tag -cne "v$($feed.releaseVersion)" -or $app.version -cne $feed.releaseVersion -or
    $build.build -cne $app.build) { throw 'Release version mismatch' }

$files = [ordered]@{'update.json' = $index}
foreach ($item in $app.files) {
    $path = $item.installPath
    if ($path -cnotin 'CZN HUD.exe','DB/GameData.json','DB/Language.json' -or $item.path -cne "dist/$path") { throw "Invalid path: $path" }
    $files.Add($path, "$Source/$($item.path)")
}
if ($files.Count -ne 4 -or (Hash $files['CZN HUD.exe']) -ne $build.sha256) { throw 'Incomplete or inconsistent application' }
foreach ($season in $feed.seasons) {
    if ($season.path -cnotmatch '^dist/DB/Archv/Season[0-9]+\.cnlist$') { throw 'Invalid season path' }
    $files.Add($season.path.Substring(5), "$Source/$($season.path)")
}
foreach ($item in @($app.files) + @($feed.seasons)) {
    if ((Hash "$Source/$($item.path)") -ne $item.sha256) { throw "Invalid file: $($item.path)" }
}

# Header.png is customizable, never part of the update or repair manifest.
$png = [IO.File]::ReadAllBytes($Header)
if ($png.Length -lt 33 -or [Convert]::ToHexString($png,0,24) -cne '89504E470D0A1A0A0000000D4948445200000DD4000001AA') {
    throw 'Expected a 3540 x 426 PNG header'
}
[void][IO.Directory]::CreateDirectory($OutputDir)
foreach ($name in 'CZN-HUD-Update.zip','CZN-HUD.zip') {
    $entries = [ordered]@{}
    if ($name -eq 'CZN-HUD.zip') {
        foreach ($file in $files.Keys) { $entries.Add("CZN HUD/$file", $files[$file]) }
        $entries.Add('CZN HUD/DB/Header.png', $Header)
    } else { $entries = $files }
    $path = Join-Path $OutputDir $name
    $zip = [IO.Compression.ZipFile]::Open($path, 'Create')
    try {
        foreach ($entry in $entries.Keys) {
            $part = $zip.CreateEntry($entry)
            $part.LastWriteTime = [DateTimeOffset]'2000-01-01T00:00:00Z'
            $stream = $part.Open()
            try { $stream.Write([IO.File]::ReadAllBytes($entries[$entry])) }
            finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    $zip = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        if ($zip.Entries.Count -ne $entries.Count) { throw "Invalid archive size: $name" }
        foreach ($entry in $entries.Keys) {
            $stream = $zip.GetEntry($entry).Open()
            try { $digest = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
            finally { $stream.Dispose() }
            if ($digest -ne (Hash $entries[$entry])) { throw "Archive verification failed: $entry" }
        }
        Write-Host "$name ($($entries.Count) files) SHA256 $(Hash $path)"
    } finally { $zip.Dispose() }
}
