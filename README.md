<div align="center">

<img src="assets/icon.png" width="112" alt="logo">

# Scrcpy 控制器

**用原生 scrcpy 控制你的安卓手机 —— 跨平台图形界面（Windows / macOS / Linux）**

自动探测 IP·端口 · 多设备记忆 · 一键切换 · 默认熄屏 · 音频转发 · 配对引导

![platform](https://img.shields.io/badge/platform-Windows%20%7C%20macOS%20%7C%20Linux-blue)
![scrcpy](https://img.shields.io/badge/scrcpy-5.x-green)
![license](https://img.shields.io/badge/license-MIT-yellow)

[下载](#-下载) · [功能](#-功能特性) · [快速开始](#-快速开始) · [使用](#-使用说明) · [常见问题](#-常见问题)

</div>

> ⚠️ 本工具仅供学习，以及**控制你本人拥有或已获授权**的设备使用。请遵守当地法律法规与设备/平台的服务条款。

---

## 📦 下载

到 [**Releases**](../../releases/latest) 下载对应平台的包：

| 平台 | 文件 | 说明 |
|---|---|---|
| **Windows 10 / 11 (x64)** | `ScrcpyController-Windows-x64.zip` | 解压即用，自带 scrcpy 5.0.1 + adb，**免安装、无需 Python/Node** |
| **macOS / Linux** | `ScrcpyController-macOS.zip` | 跨平台源码版（Python + tkinter），需先 `brew install scrcpy python-tk` |

> GitHub 自动生成的 *Source code (zip / tar.gz)* 是源码归档，非安装包。

## ✨ 功能特性

- **🛰 自动探测 IP / 端口**：安卓无线调试端口随机且会变化，程序自动扫描定位，无需手填端口。
- **🖥 多设备记忆 · 一键切换**：连过的手机自动记住（名称取机型），下拉选择即可切换。
- **📴 默认熄屏**：控制时手机物理屏幕熄灭，省电、防偷看。
- **🔊 音频转发**：默认把手机声音转发到电脑（需手机媒体音量非静音）。
- **🎛 画面可调**：分辨率 / 码率 / 帧率 / 窗口置顶 / 全屏。
- **🔑 配对引导**：内置“配对设备”，新手机一次配对即可。
- **📋 实时日志**：探测、连接、scrcpy 输出全部可视，便于排查。
- **🗂 托盘最小化**（Windows）：关闭即缩到托盘，不占任务栏。

## 📋 系统要求

| 项目 | 要求 |
|---|---|
| Windows | Windows 10 / 11 (x64)，自带 .NET Framework 4.x 即可 |
| macOS / Linux | macOS 11+ / 主流 Linux；Python 3（含 tkinter）+ scrcpy（Homebrew/apt） |
| 手机 | 安卓（建议 Android 11+，支持“无线调试”） |
| 网络 | 手机与电脑同一网络（同一 WiFi，或 Tailscale / ZeroTier 等内网） |

## 🚀 快速开始

### 🪟 Windows
1. 下载 `ScrcpyController-Windows-x64.zip` 并**解压到任意目录**；
2. 双击 `ScrcpyController.exe`；
3. 手机端准备并配对（见下）→ 选设备 → 点「**自动探测并投屏**」。

### 🍎 macOS / Linux
```bash
brew install scrcpy python-tk        # Linux: apt install scrcpy adb python3-tk
python3 macos/scrcpy_controller.py
# 或：bash macos/install_macos.sh && python3 macos/scrcpy_controller.py
```

## 📱 手机端准备（首次，配对一次）

1. 设置 → 关于手机 → **连点「版本号」7 次**，开启「开发者选项」；
2. 开发者选项 → 打开「**无线调试**」；
3. 点「无线调试 → **使用配对码配对设备**」，记下弹出的 **IP:端口** 与 **6 位配对码**（弹窗先别关）；
4. 在程序「配对」处填入 IP:端口 和 配对码 → 点「**配对设备**」，看到“配对成功”；
5. 回到「无线调试」主页，顶部「设备」选手机 → 点「自动探测并投屏」。

> 之后无需再配对；只要无线调试保持开启即可。

## 🖥 使用说明

| 区域 | 说明 |
|---|---|
| 设备 | 下拉选择已记忆设备；「切换并投屏」一键切换 |
| 手机IP | 留空可自动识别（mDNS）；局域网填 `192.168.x.x`，Tailscale 填 `100.x` |
| 端口范围 | 默认 `30000-61000`；嫌慢可缩小到 `34000-47000` |
| 自动探测并投屏 | 自动扫描端口 → 连接 → 投屏 |
| 仅探测 IP/端口 | 只找设备、不投屏 |
| 停止投屏 / 取消探测 | 停止投屏；探测中则取消扫描 |
| 投屏选项 | 分辨率 / 码率 / 帧率 / 熄屏 / 保持唤醒 / 音频 / 置顶 / 全屏 |

- 屏幕操作：鼠标 = 触摸，键盘 = 输入；`Ctrl+Shift+O` 点亮手机屏，`Ctrl+O` 熄屏。
- Windows 右键托盘图标：显示 / 自动探测 / 退出。

## 🔊 没有声音？

1. **手机媒体音量**不能为 0 / 静音（按手机音量键调大），否则转发的是静音；
2. **电脑默认播放设备**别是没戴的蓝牙耳机 —— 在系统“声音设置”里切到扬声器。

## ❓ 常见问题

- **探测不到设备**：确认「无线调试」已开启、本机已配对、IP 正确。
- **端口每次变**：正常，程序会自动扫描；缩小端口范围可更快。
- **提示找不到 scrcpy / adb**：Windows 确认 exe 同目录有 `scrcpy\`；macOS `brew install scrcpy`。
- **触控失灵（小米 / 红米）**：开发者选项打开「USB 调试(安全设置)」。
- **杀毒软件误报**：本项目为自编译小程序，如被拦截请加入信任，或从源码自行构建。

## 🛠 从源码构建

**Windows**（需 .NET Framework 4.x 自带 `csc`）：
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# 产物: dist\ScrcpyController.exe
```

**macOS / Linux**（PyInstaller 打包 .app）：
```bash
cd macos && bash build_app.sh
# 产物: dist/Scrcpy 控制器.app
```

## 📁 项目结构

```
src/Program.cs            Windows 主程序（C# WinForms）
macos/scrcpy_controller.py 跨平台版（Python + tkinter）
macos/install_macos.sh     macOS 依赖安装
macos/build_app.sh         macOS 打包 .app
app.ico / assets/icon.png  图标
build.ps1                 Windows 一键构建
publish.ps1               一键发布到 GitHub
```

## ⚙️ 工作原理

本程序是 [scrcpy](https://github.com/Genymobile/scrcpy) 的图形外壳：

1. 通过 `adb` 的**无线调试**连接手机（配对一次）；
2. 自动扫描手机当前开放的 adb 端口（无线调试端口随机变化）；
3. 调用 `scrcpy` 完成投屏、触控/键盘注入、熄屏、音频转发。

## 📄 许可证与第三方

本项目代码采用 **MIT** 许可。内置/调用的 **scrcpy** 与 **Android platform-tools / adb** 均为 **Apache-2.0**，版权归各自作者所有，详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

## ☕ 请我喝杯咖啡

如果这个项目帮你省了时间，欢迎请我喝杯咖啡 ☕ —— 你的支持是我持续维护的动力。

- 💖 **爱发电**（支持支付宝 / 微信）：<https://afdian.com/a/imdawenxi>
- 📱 **微信扫码赞赏**：

<p align="center">
  <img src="assets/wechat_tip_qr_v2.png" width="200" alt="微信赞赏码">
</p>

> 也可以在爱发电页面选择金额赞助；仓库右上角「Sponsor」按钮指向爱发电。

## ⚠️ 免责声明

本工具仅供学习及**控制你拥有或已获授权**的设备使用。使用者需自行承担合规与法律责任。
