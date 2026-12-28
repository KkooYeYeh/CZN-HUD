param([ValidateSet('full','route')][string]$edition='full',[string]$dest=(Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference='Stop'
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wm="$env:WINDIR\System32\WinMetadata"
$source=Join-Path $PSScriptRoot $edition
New-Item -ItemType Directory -Force -Path $dest|Out-Null
$name='Chaos Navigation'
$opts=@('/nologo','/codepage:65001','/optimize+','/target:winexe','/platform:x64','/r:System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll')
if($edition -eq 'full'){
 $name='Chaos Achievements'
 $opts+='/define:FULL'
 $opts+=@('/r:Microsoft.VisualBasic.dll,System.Xml.Linq.dll',"/r:$fw\System.Runtime.dll","/r:$fw\System.Runtime.WindowsRuntime.dll","/resource:$source\Default.tsv,Default.tsv","/resource:$source\Help.txt,Help.txt")
 foreach($item in 'Media','Graphics','Foundation','Globalization','Storage'){$opts+="/r:$wm\Windows.$item.winmd"}
}
& "$fw\csc.exe" @opts "/win32icon:$source\App.ico" "/out:$dest\$name.exe" "$source\*.cs" "$PSScriptRoot\PortableStorage.cs" "$PSScriptRoot\CornerSwitches.cs"
if($LASTEXITCODE){throw "빌드 실패 $edition"}
