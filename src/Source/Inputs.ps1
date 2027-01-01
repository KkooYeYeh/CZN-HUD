#requires -Version 7.2
function Get-CznTextHash([string]$Value) {
 [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($Value)))
}
function Get-CznSourceFiles([string]$Root){
 Get-ChildItem -LiteralPath $Root -File | Where-Object Extension -In '.cs','.cmd','.ps1','.ico','.xml' | Sort-Object Name
 $runtime=Join-Path $Root Runtime
 if(Test-Path -LiteralPath $runtime){
  if((Get-Item -LiteralPath $runtime).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Runtime 링크 제외'}
  foreach($item in Get-ChildItem -LiteralPath $runtime -Recurse -Force |Sort-Object FullName){
   if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "링크 입력 제외 $item"}
   if(!$item.PSIsContainer){
    $rel=[IO.Path]::GetRelativePath($runtime,$item.FullName).Replace('\','/')
    if($rel -ieq 'DB/Header.png'){continue}
    if($rel -cnotmatch '^DB/(GameData|Language)\.json$'){throw "필수 파일 검토 필요 $rel"}
    $item
   }
  }
 }
}
function Copy-CznSources($Source,$Target){
 foreach($f in Get-CznSourceFiles $Source){
  $dest=Join-Path $Target ([IO.Path]::GetRelativePath($Source,$f.FullName))
  $null=New-Item -Type Directory -Path (Split-Path $dest) -Force
  Copy-Item -LiteralPath $f.FullName -Destination $dest
 }
}
function Get-CznInputs([string]$Root,[switch]$HashesOnly){
 $source=[ordered]@{}
 $names=@('HUD')
 $inputs=@{HUD=[ordered]@{}}
 foreach($file in Get-CznSourceFiles $Root){
  if($file.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "링크 입력 제외 $file"}
  $name=[IO.Path]::GetRelativePath($Root,$file.FullName).Replace('\','/')
  $source[$name]=(Get-FileHash -LiteralPath $file.FullName).Hash
  if($name -ne 'Sign-Update.ps1'){$inputs.HUD[$name]=$source[$name]}
 }
 $db=Join-Path $Root Runtime\DB
 if(!$HashesOnly -and (Test-Path -LiteralPath "$db\Language.json")){
  $maps=@{ T=(Get-Content "$db\Language.json" -Raw|ConvertFrom-Json -AsHashtable)
           G=(Get-Content "$db\GameData.json" -Raw|ConvertFrom-Json -AsHashtable).terms }
  foreach($code in Get-ChildItem -LiteralPath $Root -File -Filter '*.cs'){
   foreach($m in [regex]::Matches([IO.File]::ReadAllText($code.FullName),'Assets\.([TG])\("([^"]+)"\)')){
    if(!$maps[$m.Groups[1].Value].Contains($m.Groups[2].Value)){throw "DB 참조 누락 $($m.Value)"}
   }
  }
 }
 $rows=foreach($n in $source.Keys){$n+' '+$source[$n]}
 $ids=@{}
 foreach($key in $names){
  $rowsForApp=foreach($n in $inputs[$key].Keys){$n+' '+$inputs[$key][$n]}
  $ids[$key]=Get-CznTextHash ($key+'|'+($rowsForApp -join '|'))
 }
 [pscustomobject]@{sourceId=Get-CznTextHash ($rows -join '|');inputs=$inputs;ids=$ids}
}
function Test-CznBinary([string]$Root,[string]$Key,$Record,[switch]$Preview){
 $file="$Root\CZN $Key.exe"
 $eligible=if($Preview){$Record.checks -ceq 'NOT RUN'}else{$Record.checks -like 'PASS*'}
 if(!$Record -or !$eligible -or $Record.files.Count -lt 1 -or
    $Record.files[0].installPath -cne "CZN $Key.exe" -or !(Test-Path -LiteralPath $file -PathType Leaf)){return $false}
 foreach($item in $Record.files){
  $path=[IO.Path]::GetFullPath($item.installPath,$Root)
  if(!$path.StartsWith($Root.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase) -or !(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-FileHash -LiteralPath $path).Hash -ne $item.sha256){return $false}
 }
 $v=(Get-Item -LiteralPath $file).VersionInfo
 return ($v.ProductName -ceq "CZN $Key" -and $v.ProductVersion -ceq "CZN $Key Dev $($Record.build)" -and
  $v.FileVersion -eq $Record.build)
}

function Test-CznOperatingLayout([string]$Root,$Record){
 $expected=@('update.json','CZN HUD.exe')+@($Record.files|Where-Object {$_}|ForEach-Object installPath)
 $seen=@{}
 function Compare-CznFolder($Folder){
  foreach($item in Get-ChildItem -LiteralPath $Folder -Force){
   $name=[IO.Path]::GetRelativePath($Root,$item.FullName).Replace('\','/')
   if($name -eq '_Dev' -or (!$item.PSIsContainer -and $name -eq 'DB/Header.png')){continue}
   if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){Write-Warning "연결 경로 확인 필요 $name";continue}
   if($item.PSIsContainer){
    if($name -eq 'DB/Backup'){continue}
    if($name -notin 'DB','DB/Archv' -and !($expected -like "$name/*")){Write-Warning "배포 기준에 없는 폴더 $name";continue}
    Compare-CznFolder $item.FullName
   }elseif($name -in $expected){$seen[$name]=$true}
   elseif($name -notmatch '^(Settings\.json|DB/common\.czn|DB/Archv/[^/]+\.(czn|cnlist))$'){Write-Warning "배포 기준에 없는 파일 $name"}
  }
 }
 Compare-CznFolder $Root
 foreach($path in $expected|Sort-Object -Unique){if(!$seen[$path]){Write-Warning "운영 폴더에 필수 경로 누락 $path"}}
}

function Get-CznBuildPath([string]$Dev,[switch]$Adopted){
 if(!$Adopted -and (Test-Path -LiteralPath "$Dev\Ready\BuildInfo.json")){return "$Dev\Ready"}
 $v=(Get-Item -LiteralPath "$(Split-Path $Dev)\CZN HUD.exe").VersionInfo.FileVersion
 if($v -notmatch '^\d+\.\d+\.\d+\.\d+$'){throw '운영 버전 확인 필요'}
 "$Dev\Archive\Builds\$v"
}
function Get-CznCatalogs([string]$Root){
 foreach($f in Get-ChildItem -LiteralPath $Root -Filter '*.cnlist' -File|Sort-Object Name){
  if($f.Attributes -band [IO.FileAttributes]::ReparsePoint){throw '목록 링크 제외'}
  [ordered]@{name=$f.Name;sha256=(Get-FileHash -LiteralPath $f.FullName).Hash.ToLowerInvariant()}
 }
}
function Read-CznBuild([string]$Path,[switch]$Preview){
 if(((Get-Item -LiteralPath $Path).Attributes -band [IO.FileAttributes]::ReparsePoint) -or (Get-ChildItem -LiteralPath $Path -Force -Recurse -Attributes ReparsePoint)){throw "빌드 경로에 링크 포함 $Path"}
 $info=Get-Content -LiteralPath "$Path\BuildInfo.json" -Raw|ConvertFrom-Json -AsHashtable
 $r=$info.apps.HUD
 if($Preview -and ((Split-Path $Path -Leaf) -ne 'Preview' -or $info.kind -cne 'Preview')){throw '빠른 빌드 경로 또는 기록 오류'}
 if(!$Preview -and $info.kind -eq 'Preview'){throw '미검증 빠른 빌드는 사용할 수 없습니다.'}
 $state=Get-CznInputs "$Path\Source" -HashesOnly:$Preview
 if(!(Test-CznBinary $Path HUD $r -Preview:$Preview) -or $r.sourceId -ne $state.sourceId -or $state.ids.HUD -ne $r.inputId -or $r.build -notmatch '^\d+\.\d+\.\d+\.\d+$'){throw "빌드 파일 또는 소스 불일치 $Path"}
 $expected=@('CZN HUD.exe')+@($state.inputs.HUD.Keys|Where-Object {$_ -like 'Runtime/*'}|ForEach-Object {$_.Substring(8)})
 if(($expected -join '|') -cne ($r.files.installPath -join '|') -or ($r.files.installPath|Where-Object {$_ -cnotmatch '^(CZN HUD\.exe|DB/(Language|GameData)\.json)$'})){throw '설치 경로 확인 필요'}
 $list=@(Get-CznCatalogs "$Path\DB\Archv")
 if(($list.name -join '|') -cne ($r.catalogs.name -join '|') -or ($list.sha256 -join '|') -ne ($r.catalogs.sha256 -join '|')){throw '공식 목록 기록 불일치'}
 foreach($k in 'settings','common','season'){if($r.dataSchema[$k] -notmatch '^[1-9]\d*$'){throw "저장 형식 누락 $k"}}
 return $info
}
