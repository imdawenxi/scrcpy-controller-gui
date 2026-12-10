# 第三方组件声明 / Third-Party Notices

本项目的发布包（`scrcpy控制器-开箱即用.zip`）内置了以下第三方开源组件：

## scrcpy
- Project: https://github.com/Genymobile/scrcpy
- License: Apache License 2.0
- Copyright: Genymobile and scrcpy contributors
- 说明：安卓投屏/控制核心。本项目仅提供其 Windows 图形界面外壳。

## Android SDK Platform-Tools (adb)
- Project: https://developer.android.com/tools/releases/platform-tools
- License: Apache License 2.0 (Android Open Source Project)
- 说明：用于通过无线调试与设备通信。

## 其他运行库
- SDL2/SDL3、FFmpeg(libav*) 等由 scrcpy 官方 Windows 发行版一并提供，遵循其各自许可。

---

本仓库自身代码（`src/Program.cs`、`build.ps1` 等）以 MIT 许可发布，见 `LICENSE`。
分发内置组件时，请保留对应组件的版权与许可声明。
