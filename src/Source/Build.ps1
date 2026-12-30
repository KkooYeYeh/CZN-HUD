$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$parent=Split-Path $PSScriptRoot -Parent
$ready=Join-Path $parent 'Ready'
if($parent -eq 'C:\Programs\CZN HUD'){throw '운영 폴더 밖의 작업용 소스에서 빌드하세요.'}
$session=Join-Path ([IO.Path]::GetTempPath()) ('czn-build-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path "$session\Source"
Get-ChildItem -File | Where-Object Extension -In '.cs','.cmd','.ps1','.tsv','.ico','.xml' | Copy-Item -Destination "$session\Source"
$source=Get-ChildItem "$session\Source" -File | Sort-Object Name | ForEach-Object { $_.Name+' '+(Get-FileHash $_.FullName).Hash }
$sha=[Security.Cryptography.SHA256]::Create()
$sourceId=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($source -join "|")))).Replace('-','')
$sha.Dispose()
$now=Get-Date
$day=$now.ToString('yyyy.M.d')
$counter=1
if(Test-Path "$ready\BuildInfo.json"){
 $prior=(Get-Content "$ready\BuildInfo.json" -Raw|ConvertFrom-Json).developmentVersion
 if($prior -and $prior.StartsWith("$day.")){$counter=([version]$prior).Revision+1}
}
$buildNumber="$day.$counter"
$edition="$session\Source\Edition.cs"
$code=[IO.File]::ReadAllText($edition)
if(!$code.Contains('Build="2000.1.1.1"')){throw '개발 버전 자리 누락'}
[IO.File]::WriteAllText($edition,$code.Replace('Build="2000.1.1.1"',('Build="'+$buildNumber+'"')),[Text.UTF8Encoding]::new($true))
$apps=[ordered]@{}
foreach($key in 'HUD','Navi','Achv'){
 & "$session\Source\Build.cmd" $key
 if($LASTEXITCODE){throw "컴파일 실패 $key"}
 $name="CZN $key.exe"
 $file=Get-Item -LiteralPath "$session\Ready\$name"
 $dir=New-Item -ItemType Directory -Path "$session\Test-$key"
 Copy-Item -LiteralPath $file.FullName -Destination $dir
 & "$parent\Tests\Check-Design.ps1" -Session $session -App "$dir\$name"
 if($key -eq "HUD"){& "$parent\Tests\Test-Review.ps1"}
 $proc=Start-Process -FilePath "$dir\$name" -ArgumentList '--check .' -WorkingDirectory $dir -WindowStyle Hidden -PassThru
 if(!$proc.WaitForExit(60000)){throw "검증 시간 초과 $dir"}
 if($proc.ExitCode -or !(Test-Path "$dir\EditionPass.txt") -or ($key -eq 'HUD' -and !(Test-Path "$dir\PASS.txt"))){
  if(Test-Path "$dir\fail.txt"){Get-Content "$dir\fail.txt" -Encoding UTF8}
  throw "검증 실패 $dir"
 }
 if(Get-ChildItem -LiteralPath $dir -File -Recurse | Where-Object {$_.Extension -eq '.html' -or $_.Name -in 'Style.json','Help.txt'}){throw "실행 중 개발 자료 생성 $key"}
 $v=$file.VersionInfo
 if($v.ProductName -cne "CZN $key" -or $v.ProductVersion -cne "CZN $key Dev $buildNumber" -or [version]$v.FileVersion -ne [version]$buildNumber){throw "개발 버전 불일치 $key"}
 $apps[$key]=[ordered]@{build=$buildNumber;files=@([ordered]@{installPath=$name;sha256=(Get-FileHash $file.FullName).Hash.ToLowerInvariant()});checks='PASS: style baseline, no embedded guides or editor, 9 render comparisons, edition UI, feature, preferences, close'}
 if($key -eq 'HUD'){$apps[$key].checks+='; HUD shared regression, OCR and merge decisions'}
 Write-Output "$($v.ProductVersion) PASS"
}
$info=[ordered]@{developmentVersion=$buildNumber;builtAt=[DateTimeOffset]::Now.ToString('o');sourceId=$sourceId;apps=$apps}
$info | ConvertTo-Json -Depth 8 | Set-Content "$session\Ready\BuildInfo.json" -Encoding UTF8
if(Test-Path -LiteralPath $ready){
 $null=New-Item -ItemType Directory -Force -Path (Join-Path $parent 'Archive')
 $dest=Join-Path $parent ('Archive\Previous-'+[guid]::NewGuid().ToString('N'))
 Move-Item -LiteralPath $ready -Destination $dest
}
Copy-Item -LiteralPath "$session\Ready" -Destination $ready -Recurse
foreach($item in $apps.Values){
 if((Get-FileHash -LiteralPath (Join-Path $ready $item.files[0].installPath)).Hash -ne $item.files[0].sha256){throw '빌드 보관본 손상'}
}
if([IO.Path]::GetDirectoryName($session).TrimEnd('\') -eq [IO.Path]::GetTempPath().TrimEnd('\') -and (Split-Path $session -Leaf) -match '^czn-build-[a-f0-9]{32}$'){Remove-Item -LiteralPath $session -Force -Recurse}
Write-Output $ready