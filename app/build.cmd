@echo off
rem Rebuilds "Radio HUD.exe" with the compiler that comes with Windows
cd /d "%~dp0"
set N=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set OUT=%~1
if "%OUT%"=="" set OUT=Radio HUD.exe
"%N%\csc.exe" /nologo /target:winexe /platform:x64 /optimize /codepage:65001 /win32icon:source\radio-hud.ico /out:"%OUT%" /lib:"%N%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:UIAutomationTypes.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /res:source\Window.xaml,window /res:source\radio-hud.ico,icon /res:radio\main.lua,widget /res:radio\main-before.lua,oldwidget /res:radio\main-1.lua,widget1 /res:radio\main-2.lua,widget2 /res:radio\model.yml,model /res:radio\light.lua,light /res:radio\light-before.lua,oldlight source\*.cs
