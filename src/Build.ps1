param([ValidateSet('full','route','achv')][string]$edition='full',[string]$dest=(Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference='Stop'
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wm="$env:WINDIR\System32\WinMetadata"
$source=Join-Path $PSScriptRoot $edition
New-Item -ItemType Directory -Force -Path $dest|Out-Null
$name='CZN Navi'
$opts=@('/nologo','/codepage:65001','/optimize+','/target:winexe','/platform:x64','/r:System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll')
if($edition -ne 'route'){
 $source=Join-Path $PSScriptRoot 'full'
 $help="Help.txt"
 if($edition -eq 'achv'){
  $opts+='/define:ACHV'
  $name='CZN Achv'
  $help="HelpAchv.txt"
 }else{
  $name='CZN HUD'
  $opts+='/define:FULL'
 }
 $opts+=@('/r:Microsoft.CSharp.dll,Microsoft.VisualBasic.dll,System.Xml.Linq.dll',"/r:$fw\System.Runtime.dll","/r:$fw\System.Runtime.WindowsRuntime.dll","/resource:$source\Default.tsv,Default.tsv","/resource:$source\$help,Help.txt")
 foreach($item in 'Media','Graphics','Foundation','Globalization','Storage'){$opts+="/r:$wm\Windows.$item.winmd"}
}
& "$fw\csc.exe" @opts "/win32icon:$source\App.ico" "/out:$dest\$name.exe" "$source\*.cs" "$PSScriptRoot\PortableStorage.cs" "$PSScriptRoot\CornerSwitches.cs" "$PSScriptRoot\Versions.cs" "$PSScriptRoot\AppSession.cs" "$PSScriptRoot\NavigationSettings.cs" "$PSScriptRoot\Map.cs" "$PSScriptRoot\Overlay.cs" "$PSScriptRoot\Skin.cs" "$PSScriptRoot\Navigation.cs"
if($LASTEXITCODE){throw "빌드 실패 $edition"}
