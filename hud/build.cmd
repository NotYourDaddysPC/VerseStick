@echo off
rem Rebuilds "Radio HUD.exe" with the compiler that comes with Windows
cd /d "%~dp0"
set N=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%N%\csc.exe" /nologo /target:winexe /platform:x64 /optimize /out:"%~1Radio HUD.exe" /lib:"%N%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll RadioHud.cs Seat.cs Tests.cs
