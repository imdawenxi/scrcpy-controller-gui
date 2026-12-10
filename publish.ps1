<#
  publish.ps1 — 一键把本项目发布到 GitHub（创建仓库 + 推送 + 建 Release + 上传开箱即用 zip）

  用法：
    1) 在 GitHub 生成 Token（classic，勾选 repo 权限）：
       Settings → Developer settings → Personal access tokens → Tokens (classic) → Generate new token
    2) 本目录打开 PowerShell，执行：
         $env:GITHUB_TOKEN = "你的token"
         powershell -ExecutionPolicy Bypass -File .\publish.ps1 -Owner 你的GitHub用户名

  可选参数：
    -Repo  仓库名（默认 scrcpy-controller-gui）
    -Tag   版本号（默认 v1.0.0）
    -Zip   开箱即用 zip 路径（默认取桌面或本目录的 “scrcpy控制器-开箱即用.zip”）
#>
param(
  [Parameter(Mandatory=$true)][string]$Owner,
  [string]$Repo = "scrcpy-controller-gui",
  [string]$Tag = "v1.0.0",
  [string]$Zip = "",
  [string]$Description = "Scrcpy 控制器 · 安卓无线投屏 GUI（自动探测IP/端口、多设备记忆、托盘最小化、熄屏、音频转发）"
)
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_TOKEN) { throw "请先设置环境变量 GITHUB_TOKEN（Personal Access Token，需 repo 权限）" }
$token = $env:GITHUB_TOKEN
$H = @{ Authorization = "token $token"; "User-Agent" = "scrcpy-controller"; "Accept" = "application/vnd.github+json" }

Write-Host "== 1/4 创建仓库 =="
try {
  $b = @{ name = $Repo; description = $Description; private = $false; has_issues = $true; has_wiki = $false } | ConvertTo-Json
  Invoke-RestMethod -Method Post -Uri "https://api.github.com/user/repos" -Headers $H -Body $b -ContentType "application/json" | Out-Null
  Write-Host "已创建 $Owner/$Repo"
} catch { Write-Host "创建返回: $($_.Exception.Message)（已存在则忽略）" }

Write-Host "== 2/4 推送代码 =="
if (-not (Test-Path .git)) { git init | Out-Null; git branch -M main }
git add .
git -c user.name=$Owner -c user.email="$Owner@users.noreply.github.com" commit -m "Update: docs & build" 2>$null | Out-Null
git remote remove origin 2>$null | Out-Null
$b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("x-access-token:$token"))
git -c http.extraheader="AUTHORIZATION: basic $b64" push -u origin main --force

Write-Host "== 3/4 创建 Release =="
$rel = $null
try {
  $all = Invoke-RestMethod -Uri "https://api.github.com/repos/$Owner/$Repo/releases" -Headers $H
  $rel = $all | Where-Object { $_.tag_name -eq $Tag } | Select-Object -First 1
  if (-not $rel) {
    $rb = @{ tag_name = $Tag; name = "$Tag"; body = "Scrcpy 控制器 GUI $Tag（开箱即用）"; draft = $false; prerelease = $false } | ConvertTo-Json
    $rel = Invoke-RestMethod -Method Post -Uri "https://api.github.com/repos/$Owner/$Repo/releases" -Headers $H -Body $rb -ContentType "application/json"
  }
} catch { Write-Host "Release: $($_.Exception.Message)" }

Write-Host "== 4/4 上传开箱即用 zip =="
if (-not $Zip) {
  $cand = @(
    (Join-Path ([Environment]::GetFolderPath('Desktop')) 'scrcpy控制器-开箱即用.zip'),
    (Join-Path $PSScriptRoot 'scrcpy控制器-开箱即用.zip')
  ) | Where-Object { Test-Path $_ } | Select-Object -First 1
  $Zip = $cand
}
if ($rel -and $Zip -and (Test-Path $Zip)) {
  $up = ($rel.upload_url -replace '\{.*\}', '') + "?name=" + [uri]::EscapeDataString((Split-Path $Zip -Leaf))
  try {
    Invoke-RestMethod -Method Post -Uri $up -Headers @{ Authorization = "token $token"; "User-Agent" = "scrcpy-controller" } -ContentType "application/zip" -InFile $Zip | Out-Null
    Write-Host "已上传 $(Split-Path $Zip -Leaf)"
  } catch { Write-Host "上传失败: $($_.Exception.Message)" }
} else { Write-Host "跳过上传（未找到 zip：$Zip）" }

Write-Host ""
Write-Host "完成 → https://github.com/$Owner/$Repo"
