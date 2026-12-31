$root=Split-Path -Parent $PSScriptRoot
if(Test-Path -LiteralPath "$PSScriptRoot\sdk8\dotnet.exe"){
    $env:DOTNET_ROOT="$PSScriptRoot\sdk8"
    $env:PATH="$env:DOTNET_ROOT;$env:PATH"
}
$env:DOTNET_CLI_HOME="$PSScriptRoot\home"
$env:NUGET_PACKAGES="$PSScriptRoot\NuGet"
$env:NUGET_HTTP_CACHE_PATH="$root\Cache\Nuget"
New-Item -ItemType Directory -Force -Path "$root\Cache" | Out-Null
$env:TEMP=$env:TMP="$root\Cache"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
