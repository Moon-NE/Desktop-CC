# Desktop CC

**Windows desktop companion · Windows 桌宠**

v4.2.1 · Unity 6000.3.28f1 · C# · Win32 · Direct3D 11

[English](#english) · [中文](#中文)

## English

Desktop CC places a 3D companion on the Windows desktop. It can sit on the taskbar, follow a moving window, react to the pointer and keep you company during a focus session. Transparent areas pass clicks through to the applications underneath.

**Source only.** Character models, baked character data, recordings and playable builds are excluded to avoid redistributing third-party assets. A fresh clone cannot render the original characters or produce the complete application.

### Interaction

- **Drag** the head or body to move the companion. Drop it on a window edge or the taskbar to rest. Scroll over the character to zoom.
- **Right-click** to change the character, outfit, language, movement intervals and display settings. The full local project supports five characters, 14 resting poses and 50 individually configurable random motions.
- **Double-click** to open the chat panel. Codex integration supports project selection, file references, draft recovery and per-request approval. Restored drafts wait for you to send them.
- **Start a focus session** for 25, 45 or 60 minutes. Local animation, interaction and timers work offline. Online chat requires a separately configured account or service.

### Reading the code

| Area | Entry points |
| --- | --- |
| Character lifecycle and motion | [FullPet](Assets/Scripts/FullPet.cs), [MotionPlayerV2](Assets/Scripts/MotionPlayerV2.cs), [RandomMotions](Assets/Scripts/RandomMotions.cs) |
| Transparent window and input | [DesktopShell](Assets/Scripts/DesktopShell.cs), [DesktopMouseInput](Assets/Scripts/DesktopMouseInput.cs), [MenuPlacement](Assets/Scripts/MenuPlacement.cs) |
| Chat and work sessions | [CharacterChat](Assets/Scripts/CharacterChat.cs), [CodexDesk](Assets/Scripts/CodexDesk.cs), [WorkCompanion](Assets/Scripts/WorkCompanion.cs) |
| Local storage | [Settings](Assets/Scripts/Settings.cs), [AtomicFile](Assets/Scripts/AtomicFile.cs), [CodexDraftStore](Assets/Scripts/CodexDraftStore.cs) |
| Build and verification | [BuildV2](Assets/Editor/BuildV2.cs), [RuntimeVerification](Assets/Scripts/RuntimeVerification.cs), [build.ps1](build.ps1) |

### Development and assets

1. Use the Unity editor version in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) with Windows x64 build support. The project uses Mono and the built-in render pipeline.
2. The original project embeds `com.unity.nuget.newtonsoft-json` 3.2.2. Restore it locally under `Packages/com.unity.nuget.newtonsoft-json` before opening the project. The package binaries are excluded.
3. Supply assets you have permission to use. The original pipeline expects a prepared scene at `Assets/V2/MintV2.unity`, motion libraries, avatars, rigs, calibration data, icons, fonts and audio. Different characters require their own mappings and baking. Copying a model into one folder is insufficient.
4. With the private inputs, license notices and your own signing configuration in place, run `./build.ps1` in PowerShell 7. The script targets `BuildV2` and signs the Windows build. Review the paths before running any distribution script.

### Source checks and release notes

Before pushing, run `python tools/check_source.py` with Python 3 and Git in a full checkout. It checks the index and local commit history for unexpected paths, binary payloads and Git LFS pointers. Review the diff as well. Keep private assets, screenshots, credentials, user settings and chat history outside Git. Do not attach full builds to GitHub Releases.

Version 4.2.1 adds safer file replacement, preserves unreadable settings, defers the original Mint outfit until first use and fixes a taskbar height offset during pose changes. The full local build was tested with private assets. The public checkout alone cannot run the character tests.

See the [architecture and verification guide](ARCHITECTURE.md) (Chinese) for more detail. No license for third-party character models, voices or artwork is granted by this repository.

---

## 中文

Desktop CC 是一款 Windows 3D 桌宠。角色可以坐在任务栏上、跟随窗口移动、回应鼠标互动，也能在专注计时期间陪伴你。角色周围的透明区域允许鼠标点击穿透到下方应用。

**本仓库仅提供源码。** 为避免二次发布第三方素材，仓库不包含角色模型、烘焙后的角色数据、语音录音和可运行成品。仅克隆仓库无法显示原角色或构建完整程序。

### 使用方式

- **拖动头部或身体**可移动桌宠，松开在窗口上沿或任务栏附近可让角色休息。鼠标指向角色时滚动滚轮即可缩放。
- **右键**可切换角色、穿搭、语言、活动间隔和画面设置。完整本地工程支持五个角色、14 种休息姿势和 50 个可单独开关的随机动作。
- **双击**打开聊天面板。Codex 集成支持选择项目、引用文件、恢复草稿和逐次审批。恢复的草稿需要手动发送。
- **工作陪伴**支持 25、45 或 60 分钟专注计时。本地动画、互动和计时可离线使用，在线聊天需另行配置账号或服务。

### 源码导览

| 模块 | 入口 |
| --- | --- |
| 角色生命周期与动作 | [FullPet](Assets/Scripts/FullPet.cs)、[MotionPlayerV2](Assets/Scripts/MotionPlayerV2.cs)、[RandomMotions](Assets/Scripts/RandomMotions.cs) |
| 透明窗口与输入 | [DesktopShell](Assets/Scripts/DesktopShell.cs)、[DesktopMouseInput](Assets/Scripts/DesktopMouseInput.cs)、[MenuPlacement](Assets/Scripts/MenuPlacement.cs) |
| 聊天与专注计时 | [CharacterChat](Assets/Scripts/CharacterChat.cs)、[CodexDesk](Assets/Scripts/CodexDesk.cs)、[WorkCompanion](Assets/Scripts/WorkCompanion.cs) |
| 本地存储 | [Settings](Assets/Scripts/Settings.cs)、[AtomicFile](Assets/Scripts/AtomicFile.cs)、[CodexDraftStore](Assets/Scripts/CodexDraftStore.cs) |
| 构建与验证 | [BuildV2](Assets/Editor/BuildV2.cs)、[RuntimeVerification](Assets/Scripts/RuntimeVerification.cs)、[build.ps1](build.ps1) |

### 开发环境与素材

1. 使用 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) 指定的 Unity 编辑器，安装 Windows x64 构建支持。项目使用 Mono 和内置渲染管线。
2. 原工程内嵌 `com.unity.nuget.newtonsoft-json` 3.2.2。打开工程前，需自行将该依赖恢复到 `Packages/com.unity.nuget.newtonsoft-json`。仓库未包含依赖二进制文件。
3. 请自备有权使用的素材。原构建流程依赖已准备好的 `Assets/V2/MintV2.unity` 场景、动作库、头像、骨架、校准数据、图标、字体和音频。换用其他角色时，还要完成对应的骨骼映射和烘焙。
4. 备齐本地素材、许可说明和自己的签名配置后，在 PowerShell 7 中执行 `./build.ps1`，即可向 `BuildV2` 输出并签名 Windows 成品。运行分发脚本前请先核对目标路径。

### 源码检查与版本说明

推送前，使用 Python 3 和 Git 在完整克隆的仓库根目录执行 `python tools/check_source.py`，检查暂存区和本地提交历史中是否存在未允许的路径、二进制内容或 Git LFS 指针。还应人工复查改动。模型、截图、凭据、个人设置及聊天记录应保留在本机，也请勿将含模型的完整成品上传到 GitHub Releases。

4.2.1 改进了文件替换和异常配置保护，薄荷原皮改为首次使用时加载，并修复姿势切换时的任务栏高度残留。完整程序的运行验证使用本机素材完成，公开仓库本身无法执行角色相关测试。

更多开发细节见[架构与验证文档](ARCHITECTURE.md)。本仓库不授予第三方角色模型、语音或美术素材的使用与再发布许可。
