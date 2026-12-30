@echo off
rem Compile VeilleAuto.exe avec le compilateur fourni par Windows (.NET Framework 4.x, C# 5).
rem   compiler.cmd          compile VeilleAuto.exe
rem   compiler.cmd tests    compile puis lance les tests (ne modifie aucun reglage du PC)
rem   compiler.cmd icone    redessine src\VeilleAuto.ico
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo Compilateur introuvable : %CSC%
    exit /b 1
)
set OPTIONS=/nologo /codepage:65001 /optimize+ /warn:4 /warnaserror+ /platform:anycpu
set REFERENCES=/r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll

if /i "%~1"=="tests" goto tests
if /i "%~1"=="icone" goto icone

"%CSC%" %OPTIONS% /target:winexe /out:VeilleAuto.exe /win32icon:src\VeilleAuto.ico /win32manifest:src\app.manifest %REFERENCES% src\*.cs
if errorlevel 1 (
    echo Echec. Si VeilleAuto est en cours d'execution, quittez-le puis recommencez.
    exit /b 1
)
echo VeilleAuto.exe est pret.
exit /b 0

:tests
call :compiler_tests || exit /b 1
tests\Tests.exe
exit /b %ERRORLEVEL%

:icone
call :compiler_tests || exit /b 1
tests\Tests.exe --icone src\VeilleAuto.ico
exit /b %ERRORLEVEL%

:compiler_tests
"%CSC%" %OPTIONS% /target:exe /out:tests\Tests.exe /main:VeilleAuto.Tests.ProgrammeTests /win32manifest:src\app.manifest %REFERENCES% src\*.cs tests\Tests.cs
exit /b %ERRORLEVEL%
