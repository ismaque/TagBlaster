@echo off
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /win32icon:TagBlaster.ico /platform:anycpu /optimize+ /out:..\TagBlaster.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll Desktop.cs Core.cs
if errorlevel 1 exit /b 1
if /I not "%1"=="test" exit /b 0
"%CSC%" /nologo /target:exe /main:TagBlaster.Tests /out:Tests.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll Desktop.cs Core.cs Tests.cs
if errorlevel 1 exit /b 1
Tests.exe
