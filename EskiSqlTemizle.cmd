@echo off
chcp 65001 >nul
cd /d "%~dp0"
dotnet run --project EmlakciPlatformu.csproj --no-launch-profile -- --eski-sql-temizle
pause
