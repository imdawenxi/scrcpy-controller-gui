# macOS 版 · Scrcpy 控制器

基于原生 **scrcpy** 的安卓无线投屏 / 远程控制图形界面（macOS）。
功能与 Windows 版一致：自动探测 IP/端口、多设备记忆、一键切换、默认熄屏、音频转发、配对。

## ✅ 环境要求
- macOS 11+
- [Homebrew](https://brew.sh)
- Python 3（含 tkinter）
- scrcpy（自带 adb）

## 🚀 安装

### 方式 A：源码直接运行（推荐）
```bash
brew install scrcpy python-tk
python3 scrcpy_controller.py
```
或一键脚本：
```bash
bash install_macos.sh
python3 scrcpy_controller.py
```

### 方式 B：打包成 .app（可选）
```bash
bash build_app.sh
# 产物：dist/Scrcpy 控制器.app
```

## 📱 首次使用（配对一次）
1. 手机：设置 → 关于手机 → 连点「版本号」7 次 → 开发者选项 → 打开「无线调试」；
2. 点「使用配对码配对设备」，记下弹出的 **IP:端口** 和 **6 位配对码**（弹窗先别关）；
3. 程序里填「配对IP:端口 / 配对码」→ 点「配对设备」，看到“配对成功”；
4. 顶部选设备 → 点「自动探测并投屏」。

## 🖥 使用
- **设备**：下拉切换已记忆设备 →「切换并投屏」。
- **手机IP**：局域网填 `192.168.x.x`；用 Tailscale 填 `100.x`。
- **端口范围**：默认 `30000-61000`；嫌慢可缩小到 `34000-47000`。
- **投屏选项**：分辨率 / 码率 / 帧率 / 熄屏 / 保持唤醒 / 音频 / 置顶 / 全屏。
- 日志窗口实时显示探测与 scrcpy 输出。

## ❓ 常见问题
- **找不到 scrcpy**：`brew install scrcpy`
- **tkinter 报错**：`brew install python-tk`，或改用 python.org 官方 Python
- **探测不到设备**：确认无线调试已开、已配对、IP 正确
- **没声音**：手机媒体音量别静音；电脑「声音 → 输出」选对设备
- macOS 首次运行若提示网络权限，请允许

## 📄 说明
- 本程序是 scrcpy 的图形外壳，调用系统的 `scrcpy` / `adb`（来自 Homebrew）。
- 仅用于控制**你本人拥有或已获授权**的设备。
