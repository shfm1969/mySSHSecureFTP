param(
    [string]$OutputDirectory = 'release\mySSHSecureFTP',
    [string]$ZipOutput = 'release\mySSHSecureFTP-win-x64.zip'
)
$ErrorActionPreference = 'Stop'
$taskRoot = $PSScriptRoot
$csprojPath = Join-Path $taskRoot 'src\MySshSecureFtp\MySshSecureFtp.csproj'
[xml]$csprojXml = Get-Content -LiteralPath $csprojPath -Encoding UTF8
$version = ($csprojXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
if ([string]::IsNullOrWhiteSpace($version)) { throw 'Version not found in csproj.' }

$dotnetPath = Join-Path $taskRoot '.tools\dotnet\dotnet.exe'
if (!(Test-Path -LiteralPath $dotnetPath)) { $dotnetPath = 'dotnet' }
$env:DOTNET_CLI_HOME = Join-Path $taskRoot '.tools\cli'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:APPDATA = Join-Path $taskRoot '.tools\appdata'
$env:LOCALAPPDATA = Join-Path $taskRoot '.tools\local'
$env:NUGET_PACKAGES = Join-Path $taskRoot '.tools\packages'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $taskRoot '.tools\http'
$env:NUGET_SCRATCH = Join-Path $taskRoot '.tools\scratch'

$outDir = Join-Path $taskRoot $OutputDirectory
& $dotnetPath publish $csprojPath "-p:RestoreConfigFile=$taskRoot\NuGet.Config" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $outDir
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

$readmeName = ([string][char]0x4F7F + [char]0x7528 + [char]0x8AAA + [char]0x660E + '.md')
$validationName = ([string][char]0x9A57 + [char]0x8B49 + [char]0x7D00 + [char]0x9304 + '.md')
Copy-Item -LiteralPath (Join-Path $taskRoot 'README.md') -Destination (Join-Path $outDir $readmeName) -Force
Copy-Item -LiteralPath (Join-Path $taskRoot 'VALIDATION.md') -Destination (Join-Path $outDir $validationName) -Force

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipFullPath = Join-Path $taskRoot $ZipOutput
$zipParent = Split-Path -Parent $zipFullPath
if (!(Test-Path -LiteralPath $zipParent)) { New-Item -ItemType Directory -Path $zipParent -Force | Out-Null }
$tempZip = "$zipFullPath.tmp"
if (Test-Path -LiteralPath $tempZip) { Remove-Item -LiteralPath $tempZip -Force }

$entryRoot = "mySSHSecureFTP-v$version"
$archive = [System.IO.Compression.ZipFile]::Open($tempZip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $requiredFiles = @($readmeName, $validationName, 'LUCIDE-LICENSE.txt', 'mySSHSecureFTP.exe', 'mySSHSecureFTP.pdb')
    $optionalFiles = @('known_hosts.json', 'settings.json')
    foreach ($name in $requiredFiles) {
        $filePath = Join-Path $outDir $name
        if (!(Test-Path -LiteralPath $filePath)) { throw "Missing required file: $filePath" }
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $filePath, "$entryRoot/$name", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    foreach ($name in $optionalFiles) {
        $filePath = Join-Path $outDir $name
        if (Test-Path -LiteralPath $filePath) {
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $filePath, "$entryRoot/$name", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    }
} finally {
    $archive.Dispose()
}
Move-Item -LiteralPath $tempZip -Destination $zipFullPath -Force
Write-Host "Published: $OutputDirectory\mySSHSecureFTP.exe (v$version)"
Write-Host "Packaged:  $ZipOutput ($entryRoot)"
