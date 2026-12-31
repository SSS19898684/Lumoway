param([switch]$Offline)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
. .\DevTools\env.ps1
Add-Type -AssemblyName System.IO.Compression.FileSystem
[xml]$project=Get-Content Source\GuideRunner.csproj -Raw -Encoding utf8
$version=$project.Project.PropertyGroup.Version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Check version'}
New-Item -ItemType Directory -Force -Path "$PSScriptRoot\Release" | Out-Null
$variant=if($Offline){"-offline"}else{""}
$out="$PSScriptRoot\Release\Lumoway-$version$variant-win-x64.zip"
if(Test-Path -LiteralPath $out){throw "Archive exists: $out"}
$cab="$PSScriptRoot\DevTools\Portable\fixed.cab"
if($Offline -and (Get-FileHash -LiteralPath $cab).Hash -ne 'D54077F554CD2C9091184320396A4264DC21507C21C5985B487287AB9840682A'){throw 'Unexpected WebView2 CAB'}
$work="$PSScriptRoot\Test\Portable-$([guid]::NewGuid().ToString('N'))"
$root="$work\伴途"
$app="$root\App"
New-Item -ItemType Directory -Path $app,"$work\bundle" |Out-Null
"Stage $work"
dotnet publish Source -c Release -r win-x64 --self-contained true --no-restore -m:2 -o $app "-p:PortableHostPath=$root\伴途.exe" -p:DebugType=None -v:q
if($LASTEXITCODE -ne 0){throw 'publish failed'}
Move-Item -LiteralPath "$app\使用说明.txt" -Destination $root
Remove-Item -LiteralPath "$app\GuideRunner.exe"
if($Offline){
expand.exe '-F:*' $cab "$work\bundle" > "$work\expand.log"
if($LASTEXITCODE -ne 0){throw 'CAB extraction failed'}
Move-Item -LiteralPath "$work\bundle\Microsoft.WebView2.FixedVersionRuntime.159.0.4402.78.x64" -Destination "$app\WebView2"
$signature=Get-AuthenticodeSignature -LiteralPath "$app\WebView2\msedgewebview2.exe"
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,'){throw 'Check runtime signature'}
}
foreach($name in '伴途.exe','App\Notices\Lumoway-MIT.txt','使用说明.txt','App\hostfxr.dll','App\coreclr.dll','App\GuideRunner.dll','App\WebView2Loader.dll','App\Models\kws\words.txt','App\Models\directions.txt'){
    if(!(Test-Path -LiteralPath "$root\$name" -PathType Leaf)){throw "Missing $name"}
}
$files=Get-ChildItem -LiteralPath $root -Recurse -File -Force
$zip=[IO.Compression.ZipFile]::Open("$work\release.zip",'Create',[Text.Encoding]::UTF8)
try{
    foreach($file in $files){
        $rel=$file.FullName.Substring($work.Length+1).Replace('\','/')
        if($rel -match '/(Data|TestBrowser|Browser|References|Cache)/|preferences\.json$|\.(log|wav|pdb|jpg)$'){throw "Unexpected personal or debug files: $rel"}
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$rel,[IO.Compression.CompressionLevel]::Optimal)
    }
}finally{$zip.Dispose()}
$zip=[IO.Compression.ZipFile]::OpenRead("$work\release.zip")
try{
    if($zip.Entries.Count -ne $files.Count){throw 'ZIP count mismatch'}
    "Files $($files.Count) expanded $(($files|Measure-Object Length -Sum).Sum)"
}finally{$zip.Dispose()}
Move-Item -LiteralPath "$work\release.zip" -Destination $out
"ZIP $out $((Get-Item -LiteralPath $out).Length)"
(Get-FileHash -LiteralPath $out).Hash
