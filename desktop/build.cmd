@echo off
setlocal
cd /d "%~dp0.."
set "net=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
cargo build --locked --release || exit /b 1
set "flags=/target:winexe /out:target\release\GodotDoctor.exe"
if /i "%1"=="smoke" set "flags=/define:SMOKE /target:exe /out:target\release\Smoke.exe"
"%net%\csc.exe" /nologo /win32icon:desktop\doctor.ico /platform:x64 /optimize+ /codepage:65001 %flags% /resource:desktop\Main.xaml,Main.xaml "/lib:%net%\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Web.Extensions.dll desktop\Doctor.cs
