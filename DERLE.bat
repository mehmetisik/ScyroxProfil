@echo off
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set REFS=/r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll
rem Kilavuz ve kaynak kodu exe'nin icine gomulur (Hakkinda - Gelistirme)
set RES=/resource:AGENTS.md,AGENTS.md /resource:DERLE.bat,DERLE.bat /resource:test\Test.cs,test/Test.cs /resource:src\simge.ico,src/simge.ico
for %%f in (src\*.cs) do call set RES=%%RES%% /resource:%%f,src/%%~nxf
if not exist Program mkdir Program
"%CSC%" /nologo /codepage:65001 /optimize+ /target:winexe /win32icon:src\simge.ico /platform:x64 %REFS% %RES% /out:Program\ScyroxProfil-2.3.exe src\*.cs || exit /b 1
"%CSC%" /nologo /codepage:65001 /platform:x64 /main:Test %REFS% %RES% /out:test\Test.exe src\*.cs test\Test.cs || exit /b 1
set SHOT=%~1
if "%SHOT%"=="" set SHOT=%TEMP%\ScyroxProfil-ekran.png
test\Test.exe "%SHOT%" || exit /b 1
echo Hazir: Program\ScyroxProfil-2.3.exe
