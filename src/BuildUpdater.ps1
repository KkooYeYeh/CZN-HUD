param([string]$dest=(Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference='Stop'
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Path $dest -Force | Out-Null
& "$fw\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe "/win32icon:$PSScriptRoot\updater\App.ico" /platform:x64 /r:System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll,System.Xml.Linq.dll "/out:$dest\Achievements Update.exe" "$PSScriptRoot\updater\*.cs" "$PSScriptRoot\PortableStorage.cs" "$PSScriptRoot\full\Catalog.cs" "$PSScriptRoot\full\Validation.cs"
if($LASTEXITCODE){throw "업데이트 프로그램 빌드 실패"}
