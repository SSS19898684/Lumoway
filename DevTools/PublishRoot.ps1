$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$release = Join-Path $root 'Release\GuideRunner'
if (!(Test-Path -LiteralPath "$release\GuideRunner.exe" -PathType Leaf)) { throw '请先发布伴途。' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /optimize+ /reference:System.Windows.Forms.dll "/win32icon:$root\Source\wander.ico" "/out:$root\伴途.exe" "$PSScriptRoot\Launcher.cs"
if ($LASTEXITCODE -ne 0) { throw '伴途启动程序生成失败。' }
Copy-Item -LiteralPath "$release\使用说明.txt" -Destination "$root\使用说明.txt" -Force
