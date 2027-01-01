#requires -Version 7.2
param(
 [ValidateSet('HUD')][string[]]$Apps=@(),
 [switch]$Plan,
 [Alias('Preview')][switch]$Quick,
 [switch]$VerifyPreview
)
$ErrorActionPreference='Stop'
if($Quick -and $VerifyPreview){throw '빠른 빌드와 검증은 따로 실행하세요.'}
$parent=Split-Path $PSScriptRoot -Parent
if($parent -eq 'C:\Programs\CZN HUD'){throw '운영 폴더 밖의 작업용 소스에서 빌드하세요.'}
. "$PSScriptRoot\Inputs.ps1"
$ready="$parent\Ready"
$preview="$parent\Preview"
$archive="$parent\Archive\Builds"
$schema=[ordered]@{settings=1;common=1;season=1}

function Compare-CznCatalogs($left,$right){
 return (($left.name -join '|') -ceq ($right.name -join '|') -and ($left.sha256 -join '|') -eq ($right.sha256 -join '|'))
}
function Get-NextCznNumber {
 $day=Get-Date -Format 'yyyy.M.d'
 $n=1
 $numbers=@(Get-ChildItem -LiteralPath $archive -Directory -Filter "$day.*" -ErrorAction SilentlyContinue|ForEach-Object Name)
 $numbers+=@(Get-ChildItem -LiteralPath "$parent\Rehearsal" -Directory -Filter "Preview-$day.*" -ErrorAction SilentlyContinue|ForEach-Object {$_.Name.Substring(8)})
 foreach($dir in $ready,$preview){
  if(Test-Path -LiteralPath "$dir\CZN HUD.exe"){$numbers+=(Get-Item -LiteralPath "$dir\CZN HUD.exe").VersionInfo.FileVersion}
 }
 foreach($v in $numbers){
  if($v -match ('^'+[regex]::Escape($day)+'\.\d+$')){$n=[Math]::Max($n,([version]$v).Revision+1)}
 }
 "$day.$n"
}
function Publish-CznFolder($output){
 $previous="$session\Previous"
 if(Test-Path -LiteralPath $output){
  if(!(Test-Path -LiteralPath "$output\BuildInfo.json" -PathType Leaf) -or
     (Get-ChildItem -LiteralPath $output -Force -Recurse -Attributes ReparsePoint)){throw "빌드 폴더 확인 필요 $output"}
  [IO.Directory]::Move($output,$previous)
 }
 try{[IO.Directory]::Move("$session\Ready",$output)}
 catch{
  if((Test-Path -LiteralPath $previous) -and !(Test-Path -LiteralPath $output)){[IO.Directory]::Move($previous,$output)}
  throw
 }
}
$gate=[Threading.Mutex]::new($false,'Local\CZN-build-'+(Get-CznTextHash $parent.ToLowerInvariant()))
$session=$null
try{
 try{$locked=$gate.WaitOne(0)}catch [Threading.AbandonedMutexException]{$locked=$true}
 if(!$locked){throw '이미 빌드가 진행 중입니다.'}
 foreach($dir in $parent,$ready,$preview,"$parent\Rehearsal"){
  if((Test-Path -LiteralPath $dir) -and ((Get-Item -LiteralPath $dir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "빌드 폴더 링크 제외 $dir"}
 }
 if($Quick -and $Plan){'HUD';return}
 $reuse=$null
 if(!$Quick){
  $base=Get-CznBuildPath $parent
  $prior=(Read-CznBuild $base).apps.HUD
  $state=Get-CznInputs $PSScriptRoot
  $catalogs=@(Get-CznCatalogs "$parent\Catalogs")
  $same=$prior.inputId -eq $state.ids.HUD -and (Compare-CznCatalogs $catalogs $prior.catalogs)
  if($Plan){if(!$same -or $VerifyPreview){'HUD'};return}
  if((Split-Path $parent -Leaf) -eq '_Dev'){
   $runtime=@($state.inputs.HUD.Keys|Where-Object {$_ -like 'Runtime/*'}|ForEach-Object {@{installPath=$_.Substring(8)}})
   Test-CznOperatingLayout (Split-Path $parent) @{files=$runtime}
  }
  if($same -and !$VerifyPreview){'UNCHANGED HUD';return}
  if($VerifyPreview -or (Test-Path -LiteralPath "$preview\BuildInfo.json")){
   try{
    $r=(Read-CznBuild $preview -Preview).apps.HUD
    if($r.inputId -ne $state.ids.HUD -or $r.sourceId -ne $state.sourceId -or !(Compare-CznCatalogs $catalogs $r.catalogs) -or
       [version]$r.build -le [version]$prior.build){throw '빠른 빌드가 최신 소스·목록 또는 개발 번호와 맞지 않습니다.'}
    $reuse=$r
   }catch{
    if($VerifyPreview){throw "빠른 빌드를 다시 생성하세요. $($_.Exception.Message)"}
    Write-Warning "빠른 빌드를 재사용하지 않고 새로 컴파일합니다. $($_.Exception.Message)"
   }
  }
 }
 $buildNumber=if($reuse){$reuse.build}else{Get-NextCznNumber}
 $session="$parent\Rehearsal\Build-$([Guid]::NewGuid().ToString('N'))"
 $out="$session\Ready"
 $snapshot="$out\Source"
 $null=New-Item -ItemType Directory -Path "$session\Source","$out\DB\Archv" -Force
 # Freeze source and catalog inputs without running the normal checks on a quick build.
 Copy-CznSources $PSScriptRoot "$session\Source"
 Copy-Item "$parent\Catalogs\*.cnlist" "$out\DB\Archv"
 if($Quick){
  $state=Get-CznInputs "$session\Source" -HashesOnly
  $catalogs=@(Get-CznCatalogs "$out\DB\Archv")
 }else{
  if((Get-CznInputs "$session\Source").sourceId -ne $state.sourceId){throw '빌드 도중 입력 변경'}
  Copy-CznSources "$session\Source" $snapshot
 }
 $edition="$session\Source\Edition.cs"
 $original=[IO.File]::ReadAllBytes($edition)
 $code=[IO.File]::ReadAllText($edition)
 if(!$code.Contains('Build="2000.1.1.1"')){throw '개발 버전 자리 누락'}
 [IO.File]::WriteAllText($edition,$code.Replace('Build="2000.1.1.1"',('Build="'+$buildNumber+'"')),[Text.UTF8Encoding]::new($true))
 $name='CZN HUD.exe'
 if($reuse){
  Copy-Item -LiteralPath "$preview\$name" -Destination $out
  if((Get-FileHash -LiteralPath "$out\$name").Hash -ne $reuse.files[0].sha256){throw '검증 준비 중 빠른 빌드 변경'}
  "빠른 빌드 $buildNumber · 재컴파일 없이 검증"
 }else{
  & "$session\Source\Build.cmd" HUD
  if($LASTEXITCODE){throw '컴파일 실패 HUD'}
 }
 $file=Get-Item -LiteralPath "$out\$name"
 $runtimeFiles=@(foreach($rel in $state.inputs.HUD.Keys|Where-Object {$_ -like 'Runtime/*'}){
  $path=$rel.Substring(8)
  if(!$Quick){Copy-Item -LiteralPath "$session\Source\$rel" -Destination "$out\$path" -Force}
  [ordered]@{installPath=$path;sha256=$state.inputs.HUD[$rel].ToLowerInvariant()}
 })
 $record=[ordered]@{
  catalogs=$catalogs;dataSchema=$schema;build=$buildNumber
  builtAt=if($reuse){$reuse.builtAt}else{[DateTimeOffset]::Now.ToString('o')}
  sourceId=$state.sourceId;inputId=$state.ids.HUD;inputs=$state.inputs.HUD
  files=@([ordered]@{installPath=$name;sha256=(Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant()})+$runtimeFiles
  checks='NOT RUN'
 }
 $info=[ordered]@{format=2;apps=@{HUD=$record}}
 if($Quick){
  $info.kind='Preview'
  [IO.File]::WriteAllBytes($edition,$original)
  [IO.Directory]::Move("$session\Source",$snapshot)
  $info|ConvertTo-Json -Depth 10|Set-Content -LiteralPath "$out\BuildInfo.json" -Encoding utf8
  Publish-CznFolder $preview
  "빠른 빌드 $buildNumber · 미검증"
  $preview
  return
 }

 $dir=New-Item -ItemType Directory -Path "$session\Test-HUD"
 foreach($item in $record.files){
  $target=Join-Path $dir $item.installPath
  $null=New-Item -Type Directory -Path (Split-Path $target) -Force
  Copy-Item -LiteralPath "$out\$($item.installPath)" -Destination $target
 }
 $null=New-Item -Type Directory -Force -Path "$dir\DB\Archv"
 $verifier="$parent\_DevTools\검증 도구.exe"
 if(!(Test-Path -LiteralPath $verifier)){throw '검증 도구를 먼저 빌드하세요.'}
 & $verifier --build --session $session | Out-Host
 if($LASTEXITCODE){throw '빌드 검증 실패'}
 if(Get-ChildItem -LiteralPath $dir -File -Recurse | Where-Object {$_.Extension -eq '.html' -or $_.Name -in 'Style.json','Help.txt'}){throw '실행 중 제외 파일 생성 HUD'}
 if((Get-CznInputs $PSScriptRoot).sourceId -ne $state.sourceId -or !(Compare-CznCatalogs $catalogs @(Get-CznCatalogs "$parent\Catalogs"))){throw '빌드 도중 소스 또는 목록 변경'}
 $record.checks='PASS: external regression, styles, 9 reference renders, 6 scale modes, layout, edition, features, preferences, exit; shared regression, OCR and merge'
 if(Test-Path -LiteralPath "$session\Link\ok.txt"){$record.checks+='; data import, deduplication, rollback and legacy cleanup'}
 $info|ConvertTo-Json -Depth 10|Set-Content -LiteralPath "$out\BuildInfo.json" -Encoding utf8
 $null=Read-CznBuild $out
 if($reuse){
  $last=(Read-CznBuild $preview -Preview).apps.HUD
  if($last.build -ne $buildNumber -or $last.files[0].sha256 -ne $record.files[0].sha256){throw '검증 중 빠른 빌드 변경'}
  [IO.Directory]::Move($preview,"$session\VerifiedPreview")
 }
 try{Publish-CznFolder $ready}
 catch{
  if($reuse){[IO.Directory]::Move("$session\VerifiedPreview",$preview)}
  throw
 }
 "CZN HUD Dev $buildNumber"
 $ready
}finally{
 try{
  if($session -and (Split-Path $session) -eq "$parent\Rehearsal" -and (Split-Path $session -Leaf) -match '^Build-[a-f0-9]{32}$' -and
     (Test-Path -LiteralPath $session) -and !(Test-Path -LiteralPath "$session\Ready") -and
     !((Get-Item -LiteralPath $session).Attributes -band [IO.FileAttributes]::ReparsePoint) -and
     !(Get-ChildItem -LiteralPath $session -Force -Recurse -Attributes ReparsePoint)){
   Remove-Item -LiteralPath $session -Recurse -Force -ErrorAction Continue
  }
 }finally{
  if($locked){$gate.ReleaseMutex()}
  $gate.Dispose()
 }
}
