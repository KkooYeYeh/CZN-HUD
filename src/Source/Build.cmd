@echo off
setlocal
pushd "%~dp0.."
set "fw=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "wm=%WINDIR%\System32\WinMetadata"
set "dest=%CD%\Ready"
if not "%~1"=="" if not "%~1"=="HUD" (popd & exit /b 1)
if exist "%CD%\_DevTools\Source\Build.ps1" if not "%~1"=="" (
  pwsh.exe -NoProfile -NonInteractive -File "%CD%\Source\Build.ps1" -Apps "%~1"
  if errorlevel 1 exit /b 1
  exit /b 0
)
if exist "%CD%\_DevTools\Source\Build.ps1" if "%~1"=="" (
  pwsh.exe -NoProfile -NonInteractive -File "%CD%\Source\Build.ps1"
  if errorlevel 1 exit /b 1
  exit /b 0
)
if /i "%CD%"=="C:\Programs\CZN HUD" exit /b 1
if not exist "%dest%\" mkdir "%dest%"
if not exist "%dest%\" (popd & exit /b 1)
set "icon=Source\CznHUD.ico"
if not exist "%icon%" (echo Missing %icon% & popd & exit /b 1)
set "appicon=/win32icon:%icon%"
set "hashfile=%CD%\BuildHashes-%RANDOM%-%RANDOM%.tmp"
pwsh.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; @('GameData.json','Language.json') | ForEach-Object { (Get-FileHash -LiteralPath ('Source\Runtime\DB\'+$_) -Algorithm SHA256).Hash.ToLowerInvariant() } | Set-Content -LiteralPath $env:hashfile -Encoding Ascii"
if errorlevel 1 exit /b 1
"%fw%\csc.exe" /utf8output /resource:"%hashfile%",RuntimeHashes /nologo /codepage:65001 /optimize+ /target:winexe %appicon% /platform:x64 /resource:Source\UpdateKey.xml,UpdateKey.xml /out:"%dest%\CZN HUD.exe" /r:Microsoft.VisualBasic.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll,System.IO.Compression.dll,System.Xml.Linq.dll,System.Web.Extensions.dll /r:"%fw%\System.Runtime.dll" /r:"%fw%\System.Runtime.WindowsRuntime.dll" /r:"%wm%\Windows.Media.winmd" /r:"%wm%\Windows.Graphics.winmd" /r:"%wm%\Windows.Foundation.winmd" /r:"%wm%\Windows.Globalization.winmd" /r:"%wm%\Windows.Storage.winmd" Source\*.cs
set "rc=%errorlevel%"
pwsh.exe -NoProfile -NonInteractive -Command "Remove-Item -LiteralPath $env:hashfile"
if "%rc%"=="0" if exist "Source\Runtime\" (
  xcopy "Source\Runtime\DB\*.json" "%dest%\DB\" /i /y /q >nul
  if errorlevel 2 exit /b 1
)
if "%rc%"=="0" if exist "%CD%\..\dist\DB\Archv\" (
  xcopy "%CD%\..\dist\DB\Archv\*.cnlist" "%dest%\DB\Archv\" /i /y /q >nul
  if errorlevel 1 exit /b 1
)
popd
exit /b %rc%

