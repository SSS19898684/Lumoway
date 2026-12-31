$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
. .\DevTools\env.ps1
dotnet restore Source --disable-parallel -p:SelfContained=true
if($LASTEXITCODE -ne 0){throw "Restore failed"}
dotnet build Source --no-restore -p:SelfContained=true -m:2 -o "$PSScriptRoot\Test\bin" -v:q
if($LASTEXITCODE -ne 0){throw "Build failed"}
dotnet publish Source -c Release -r win-x64 --self-contained true --no-restore -m:2 -o "$PSScriptRoot\Release\GuideRunner" -p:DebugType=None -v:minimal
if($LASTEXITCODE -ne 0){throw "Publish failed"}
& "$PSScriptRoot\DevTools\PublishRoot.ps1"
