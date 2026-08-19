# Publish DuckDNS Updater.
# Produces exactly two outputs:
#   bin\compact-publish\DuckDnsUpdater.exe  - 378 KB, needs .NET 10 Desktop Runtime (already installed)
#   bin\portable-publish\                   - self-contained, runs on any Windows PC
# Intermediates (bin\Release) are deleted afterwards so Malwarebytes never flags them.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Remove-Item -Recurse -Force bin, obj -ErrorAction SilentlyContinue

Write-Host "== compact (framework-dependent) =="
dotnet publish -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o "bin\compact-publish"

Write-Host "== portable (self-contained) =="
dotnet publish -c Release -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o "bin\portable-publish"

Remove-Item -Recurse -Force bin\Release, obj\Release -ErrorAction SilentlyContinue

Write-Host ""
Write-Host "Done. Use: bin\compact-publish\DuckDnsUpdater.exe"