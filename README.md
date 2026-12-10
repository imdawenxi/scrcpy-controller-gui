<div align="center">

<img src="assets/icon.png" width="120" alt="icon">

# Scrcpy 控制器 · 安卓无线投屏

**基于原生 scrcpy 5.x 的 Windows 图形化安卓投屏 / 远程控制工具**

自动探测 IP 与端口 · 多设备记忆 · 一键切换 · 托盘最小化 · 默认熄屏 · 音频转发

![platform](https://img.shields.io/badge/platform-Windows%2010%2F11-blue)
![scrcpy](https://img.shields.io/badge/scrcpy-5.0.1-green)
![license](https://img.shields.io/badge/license-MIT-yellow)

</div>

> ⚠️ 本工具仅供学习，以及**控制你本人拥有或已获授权**的设备使用。请遵守当地法律法规与设备/平台的使用条款。

---

## ✨ 功能特性

- **自动探测 IP / 端口**：安卓无线调试端口随机且会变化，程序自动扫描定位，无需手填端口。
- **多设备记忆 · 一键切换**：连过的手机自动记住（名称取机型），下拉选择即可切换。
- **托盘最小化**：关闭窗口即缩到系统托盘，不占任务栏；双击托盘图标恢复。
- **默认熄屏**：控制时手机物理屏幕熄灭，省电防偷看。
- **音频转发**：默认把手机声音转发到电脑（需手机媒体音量非静音；见下方“没有声音”）。
- **画面可调**：分辨率 / 码率 / 帧率 / 窗口置顶 / 全屏。
- **零安装**：解压即用，自带 scrcpy 5.0.1 与 adb，无需 Python / Node / 安装包。

## 📋 系统要求

| 项目 | 要求 |
|---|---|
| 电脑 | Windows 10 / 11（x64），自带 .NET Framework 4.x 即可 |
| 手机 | 安卓（建议 Android 11+，支持“无线调试”） |
| 网络 | 手机与电脑在同一网络（同一 WiFi，或 Tailscale / ZeroTier 等内网） |

## 🍎 macOS / Linux 跨平台版

除 Windows 外，还提供 **macOS / Linux 可用的跨平台版本**（Python + tkinter GUI，功能一致：自动探测、多设备、熄屏、音频、配对）：

- 目录：[`macos/`](macos/) · 说明：[`macos/README-macOS.md`](macos/README-macOS.md)
- 安装依赖：`brew install scrcpy python-tk`
- 运行：`python3 macos/scrcpy_controller.py`
- 打包成 `.app`：`bash macos/build_app.sh`

## 🚀 快速开始

### 1. 下载
到 [**Releases**](../../releases) 下载最新 `scrcpy控制器-开箱即用.zip`，解压到任意目录。

### 2. 手机端准备（首次，仅一次）
1. 设置 → 关于手机 → 连点「版本号」7 次，开启「开发者选项」；
2. 开发者选项 → 打开「无线调试」；
3. 点「无线调试 → 使用配对码配对设备」，记下弹出的 **IP:端口** 和 **6 位配对码**（弹窗先别关）。

### 3. 电脑端配对（首次，仅一次）
双击 `ScrcpyController.exe` → 在「配对(新设备)」填入 **IP:端口** 和 **配对码** → 点「配对设备」，日志出现“配对成功”。

### 4. 连接投屏
顶部「设备」选中手机 → 点「**自动探测并投屏**」，几秒即连上并自动熄屏。

## 🖥 使用说明

| 区域 | 说明 |
|---|---|
| 设备 | 下拉选择已记忆设备；「切换并投屏」一键切换 |
| 手机IP | 留空可尝试自动识别（mDNS / Tailscale）；局域网填手机 IP |
| 端口范围 | 默认 `30000-61000`；嫌慢可缩小到 `34000-47000` |
| 自动探测并投屏 | 自动扫描端口 → 连接 → 投屏 |
| 仅探测 IP/端口 | 只找设备不投屏 |
| 停止投屏 / 取消探测 | 停止投屏；探测中则取消扫描 |
| 声音设置 | 打开 Windows 声音面板，切换输出设备 |
| 投屏选项 | 分辨率 / 码率 / 帧率 / 熄屏 / 保持唤醒 / 音频 / 置顶 / 全屏 |

- **托盘**：右键托盘图标 → 「显示主窗口 / 自动探测并投屏 / 退出」。
- 屏幕上的操作：鼠标 = 触摸，键盘 = 输入；`Ctrl+Shift+O` 点亮手机屏，`Ctrl+O` 熄屏。

## 🔊 没有声音？先看这两点

1. **手机媒体音量**不能为 0 / 静音（按手机音量键调大）；
2. **电脑默认播放设备**别是没戴的蓝牙耳机 —— 点程序里「声音设置」切到扬声器。

> scrcpy 转发的是手机“输出声音”，手机静音则转发静音。

## ❓ 常见问题

- **探测不到设备**：确认「无线调试」已开启、本机已配对、IP 正确。
- **端口每次变**：正常，程序会自动扫描；缩小端口范围可更快。
- **触控失灵（小米 / 红米）**：开发者选项打开「USB 调试(安全设置)」。
- **杀毒软件误报**：本项目为自编译的小程序，如被拦截请加入信任，或从源码自行构建。

## 🛠 从源码构建

需要 Windows + .NET Framework 4.x（系统自带 `csc.exe`）。直接运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1` 会自动下载对应版本的 scrcpy、用 `csc` 编译 `src/Program.cs`，产物在 `dist\`。

手动编译（已备好 `dist\scrcpy` 时）：

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" `
  /target:winexe /win32icon:app.ico /out:dist\ScrcpyController.exe `
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  src\Program.cs
```

## 📁 项目结构

```
src/Program.cs            主程序（C# WinForms，单文件）
app.ico                   程序图标
assets/icon.png           图标预览
build.ps1                 一键构建脚本（下载 scrcpy + 编译 + 打包）
dist/                     构建产物（不入库）
```

## ⚙️ 工作原理

本程序是 [scrcpy](https://github.com/Genymobile/scrcpy) 的图形外壳：

1. 通过 `adb` 的**无线调试**连接手机（配对一次即可）；
2. 自动扫描手机当前开放的 adb 端口（无线调试端口随机变化）；
3. 调用 `scrcpy.exe` 完成投屏、触控/键盘注入、熄屏、音频转发。

## 📄 许可证

本项目代码采用 **MIT** 许可。内置的 **scrcpy**（Apache-2.0）与 Android **platform-tools / adb**（Apache-2.0）版权归各自作者所有，详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

## ⚠️ 免责声明

本工具仅供学习及**控制你拥有或已获授权**的设备使用。使用者需自行承担合规与法律责任。
