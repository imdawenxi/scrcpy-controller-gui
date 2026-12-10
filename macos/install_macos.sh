#!/usr/bin/env bash
set -euo pipefail
echo "== Scrcpy 控制器 · macOS 安装 =="

if ! command -v brew >/dev/null 2>&1; then
  echo "未检测到 Homebrew，请先安装：https://brew.sh"
  exit 1
fi

echo "[1/2] 安装 scrcpy（自带 adb）..."
brew install scrcpy || true

echo "[2/2] 检查 Python tkinter..."
if ! python3 -c "import tkinter" >/dev/null 2>&1; then
  echo "缺少 tkinter，安装 python-tk ..."
  brew install python-tk || true
fi

echo ""
echo "依赖就绪。运行程序："
echo "  python3 scrcpy_controller.py"
