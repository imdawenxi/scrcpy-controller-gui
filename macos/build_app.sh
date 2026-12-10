#!/usr/bin/env bash
set -e
echo "== 打包 macOS .app（需系统已装 scrcpy：brew install scrcpy）=="
python3 -m pip install --upgrade pyinstaller || true
python3 -m PyInstaller --noconfirm --windowed --name "Scrcpy 控制器" scrcpy_controller.py
echo "完成：dist/Scrcpy 控制器.app"
echo "（该 .app 通过系统 PATH 调用 scrcpy/adb；分发时请让用户 brew install scrcpy）"
