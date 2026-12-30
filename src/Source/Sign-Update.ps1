# Input is an unsigned JSON object with apps and seasons. Keep the key in the Windows user keystore.
param([Parameter(Mandatory)][string]$InputFile,[Parameter(Mandatory)][string]$OutputFile)
$ErrorActionPreference='Stop'
$utf=[Text.UTF8Encoding]::new($false,$true)
$body=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $InputFile).Path,$utf).Trim()
$parsed=$body | ConvertFrom-Json -AsHashtable
if(!$parsed.apps -or !$parsed.Contains('seasons') -or $parsed.Contains('signature') -or !$body.EndsWith('}')){throw '서명 전 목록 형식 오류'}
# Keep a single line so a Git checkout cannot normalize line breaks inside the signed bytes.
$body=$body.Replace([string][char]13,'').Replace([string][char]10,'')
$key=[Security.Cryptography.CngKey]::Open('CZN-HUD-Update-Signing-1')
$rsa=[Security.Cryptography.RSACng]::new($key)
try{
 if($rsa.ToXmlString($false) -cne [IO.File]::ReadAllText("$PSScriptRoot\UpdateKey.xml").Trim()){throw '서명 키가 빌드의 공개 키와 다릅니다.'}
 $bytes=$utf.GetBytes($body)
 $hash=[Security.Cryptography.HashAlgorithmName]::SHA256
 $padding=[Security.Cryptography.RSASignaturePadding]::Pkcs1
 $sig=$rsa.SignData($bytes,$hash,$padding)
 if(!$rsa.VerifyData($bytes,$sig,$hash,$padding)){throw '서명 확인 실패'}
 $signed=$body.Substring(0,$body.Length-1)+',"signature":"'+[Convert]::ToBase64String($sig)+'"}'
 $file=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputFile)
 $stream=[IO.File]::Open($file,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
 try{$data=$utf.GetBytes($signed);$stream.Write($data,0,$data.Length);$stream.Flush($true)}finally{$stream.Dispose()}
}finally{$rsa.Dispose();$key.Dispose()}