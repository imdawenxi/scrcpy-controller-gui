# build.ps1 - 一键构建 Scrcpy 控制器
# 依赖: Windows + .NET Framework 4.x (自带 csc.exe)
param(
    [string]$ScrcpyVersion = "v5.0.1"
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
$scrcpyDir = Join-Path $dist 'scrcpy'

New-Item -ItemType Directory -Force -Path $dist, $scrcpyDir | Out-Null

# 1) 下载并解压 scrcpy（若不存在）
if (-not (Test-Path (Join-Path $scrcpyDir 'scrcpy.exe'))) {
    $zipName = "scrcpy-win64-$ScrcpyVersion.zip"
    $url = "https://github.com/Genymobile/scrcpy/releases/download/$ScrcpyVersion/$zipName"
    $tmp = Join-Path $env:TEMP $zipName
    if (-not (Test-Path $tmp)) {
        Write-Host "下载 scrcpy $ScrcpyVersion ..."
        Invoke-WebRequest -Uri $url -OutFile $tmp
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $extract = Join-Path $env:TEMP ("scrcpy_" + [guid]::NewGuid().ToString("N"))
    [System.IO.Compression.ZipFile]::ExtractToDirectory($tmp, $extract)
    $inner = Get-ChildItem $extract -Directory | Select-Object -First 1
    Copy-Item (Join-Path $inner.FullName '*') $scrcpyDir -Recurse -Force
    Remove-Item $extract -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "scrcpy 已就绪: $scrcpyDir"
}

# 2) 编译
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Write-Host "使用 csc: $csc"
& $csc /nologo /codepage:65001 /target:winexe /win32icon:"$root\app.ico" `
    /out:"$dist\ScrcpyController.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "$root\src\Program.cs"
if ($LASTEXITCODE -ne 0) { throw "编译失败 (exit $LASTEXITCODE)" }

# 3) 附带一份使用说明（若存在）
$usage = Join-Path $root '使用说明.txt'
if (Test-Path $usage) { Copy-Item $usage $dist -Force }

Write-Host ""
Write-Host "构建完成: $dist\ScrcpyController.exe"
Write-Host "可直接运行，或把 dist 目录打成一个 zip 分发。"
