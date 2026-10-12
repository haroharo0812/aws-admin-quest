@echo off
rem AWS 管理者クエスト を起動する。dist が無ければ発行してから起動する。
chcp 65001 >nul
pushd "%~dp0"
if not exist "dist\AwsAdminQuest.exe" (
  echo dist が無いので発行します...
  dotnet publish src\AwsQuest.App -c Release -o dist -nologo -v:q || pause
)
start "" "dist\AwsAdminQuest.exe"
popd
