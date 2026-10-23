param([string]$OutputDirectory = 'release\mySSHSecureFTP')
$ErrorActionPreference = 'Stop'
$taskRoot = $PSScriptRoot
$dotnetPath = Join-Path $taskRoot '.tools\dotnet\dotnet.exe'
if (!(Test-Path -LiteralPath $dotnetPath)) { $dotnetPath = 'dotnet' }
$env:DOTNET_CLI_HOME = Join-Path $taskRoot '.tools\cli'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:APPDATA = Join-Path $taskRoot '.tools\appdata'
$env:LOCALAPPDATA = Join-Path $taskRoot '.tools\local'
$env:NUGET_PACKAGES = Join-Path $taskRoot '.tools\packages'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $taskRoot '.tools\http'
$env:NUGET_SCRATCH = Join-Path $taskRoot '.tools\scratch'
& $dotnetPath publish (Join-Path $taskRoot 'src\MySshSecureFtp\MySshSecureFtp.csproj') "-p:RestoreConfigFile=$taskRoot\NuGet.Config" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o (Join-Path $taskRoot $OutputDirectory)
if ($LASTEXITCODE -ne 0) { throw '建置失敗。' }
Write-Host "完成：$OutputDirectory\mySSHSecureFTP.exe"



