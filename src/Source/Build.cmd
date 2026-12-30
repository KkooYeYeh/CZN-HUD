@echo off
setlocal
pushd "%~dp0.."
set "fw=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "wm=%WINDIR%\System32\WinMetadata"
set "dest=%CD%\Ready"
if "%~1"=="" (
  pwsh.exe -NoProfile -NonInteractive -File "%CD%\Source\Build.ps1"
  if errorlevel 1 exit /b 1
  exit /b 0
)
if /i "%CD%"=="C:\Programs\CZN HUD" exit /b 1
if not "%~1"=="HUD" if not "%~1"=="Navi" if not "%~1"=="Achv" exit /b 1
if not exist "%dest%\" mkdir "%dest%"
if not exist "%dest%\" (popd & exit /b 1)
set "icon=Source\Czn%~1.ico"
if "%~1"=="Navi" set "icon=Source\ChaosNavigation.ico"
if not exist "%icon%" (echo Missing %icon% & popd & exit /b 1)
set "appicon=/win32icon:%icon%"
"%fw%\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe %appicon% /platform:x64 /define:%1 /resource:Source\UpdateKey.xml,UpdateKey.xml /out:"%dest%\CZN %1.exe" /r:Microsoft.VisualBasic.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll,System.IO.Compression.dll,System.Xml.Linq.dll,System.Web.Extensions.dll /r:"%fw%\System.Runtime.dll" /r:"%fw%\System.Runtime.WindowsRuntime.dll" /r:"%wm%\Windows.Media.winmd" /r:"%wm%\Windows.Graphics.winmd" /r:"%wm%\Windows.Foundation.winmd" /r:"%wm%\Windows.Globalization.winmd" /r:"%wm%\Windows.Storage.winmd" /resource:Source\Default.tsv,Default.tsv Source\*.cs
set "rc=%errorlevel%"
popd
exit /b %rc%

