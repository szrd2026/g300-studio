@echo off
setlocal
cd /d "%~dp0"
set "compiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" (
    echo Missing .NET Framework 4.x C# compiler.
    exit /b 2
)
if not "%~1"=="" if /i not "%~1"=="test" if /i not "%~1"=="link" (
    echo Usage: Build.cmd [test^|link]
    exit /b 2
)
if not exist "dist\Runtime" mkdir "dist\Runtime"
if not exist "dist\Runtime" exit /b 1
set "options=/nologo /codepage:65001 /optimize+ /win32icon:assets\Camera.ico /r:System.Drawing.dll /r:System.Windows.Forms.dll"
set "sources=src\Assistant\*.cs"
set "GOOS=windows"
set "GOARCH=amd64"
set "CGO_ENABLED=0"
go -C src\Bridge build -mod=readonly -trimpath -buildvcs=false -ldflags "-s -w" -o ..\..\dist\G300.Link.exe .
if errorlevel 1 exit /b 1
if /i "%~1"=="link" exit /b 0

"%compiler%" %options% /platform:x64 /target:winexe /out:dist\G300.exe %sources%
if errorlevel 1 exit /b 1
"%compiler%" %options% /platform:x86 /target:winexe /win32manifest:src\Console\Console.manifest /out:dist\Runtime\G300.Console.exe src\Console\*.cs
if errorlevel 1 exit /b 1
if /i not "%~1"=="test" exit /b 0

go -C src\Bridge mod verify
if errorlevel 1 exit /b 1
go -C src\Bridge vet ./...
if errorlevel 1 exit /b 1
"%compiler%" %options% /platform:x64 /target:exe /out:dist\Checks.exe /main:G300.Checks %sources% tests\Checks.cs
if errorlevel 1 exit /b 1
dist\Checks.exe
exit /b %errorlevel%
