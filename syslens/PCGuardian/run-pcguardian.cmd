@echo off
setlocal
set "APP=%~dp0src\PCGuardian.App\bin\Debug\net10.0-windows\PCGuardian.App.exe"
dotnet build "%~dp0PCGuardian.slnx" --configuration Debug
if errorlevel 1 exit /b 1
powershell.exe -NoProfile -Command "Start-Process -FilePath $env:APP -Verb RunAs -ErrorAction Stop"
if errorlevel 1 exit /b 1
endlocal
