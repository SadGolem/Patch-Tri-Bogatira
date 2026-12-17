@echo off
setlocal
cd /d "%~dp0" || goto fail
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" goto no_compiler
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:"%~dp0ForestFix.exe" "%~dp0ForestFix.cs"
if errorlevel 1 goto fail
start "" "%~dp0ForestFix.exe"
if errorlevel 1 goto fail
exit /b 0
:no_compiler
echo .NET Framework 4.x C# compiler not found. See README.txt.
pause
exit /b 1
:fail
echo Could not build or start Forest Fix. See the error above.
pause
exit /b 1
