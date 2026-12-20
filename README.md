# Codex 继续按钮（CodexContinueButton）

> 一个 Windows 桌面悬浮按钮：点一下，就把「继续」发给 Codex；Codex 任务结束时还能自动帮你发。

用 Codex 写代码时，经常要盯着它、等它停下来再手动输入「继续」。这个小工具把这件事变成一个按钮：可以换成任意图片，可以常驻最上层或贴在桌面，左键一点即发送自定义文本；开启自动发送后，Codex 桌面版一轮任务结束时会自动发出「继续」，让长任务自己接上。

平台：Windows 10 / 11（x64） · 技术栈：C# / WPF / .NET 8 · 单文件 exe，无任何第三方依赖，不联网。

## 功能特性

- **一键发送**：左键单击，把自定义文本（默认「继续」）发给 Codex。
- **自定义图片**：右键「更换图片…」支持 PNG / JPG / BMP / GIF / ICO，圆角裁切，图片自动复制到配置目录。
- **两种显示模式**：置顶显示（总在最上层）或桌面模式（贴底，像桌面挂件一样不遮挡其它窗口）。
- **任务结束自动发送**：后台监测 Codex 桌面版「运行中 → 空闲」的切换，结束后等待几秒自动发送，不会在空闲时反复刷屏。
- **安全上限**：默认最多连续自动发送 30 次，到达上限自动暂停；手动点击可清零计数。
- **右键菜单 + 托盘常驻**：改文本、调按钮大小（56–320 px，也可滚轮缩放）、开机自启、移回右下角、退出。
- **剪贴板无感**：发送时短暂占用剪贴板，发送完自动恢复原来的文本 / 图片 / 文件列表。
- **本地运行**：纯 Win32 窗口自动化 + UI Automation，不联网、不上传任何数据。

## 快速开始

1. 确认本机已安装 .NET 8 桌面运行时（装过 .NET 8 SDK 的机器自带）。
2. 双击 `dist\CodexContinueButton.exe`。
3. 屏幕右下角出现蓝色圆形按钮（默认显示白色三角和「继续」两字），右下角状态点为绿色表示自动发送待命中。
4. 左键单击即可发送；右键打开菜单可更换图片、切换模式或调整自动发送。

> 如果 Codex 以管理员身份运行，本程序也需要以管理员身份运行，否则 Windows 会阻止普通权限程序向高权限窗口发送按键。

## 操作方式

| 操作 | 效果 |
| --- | --- |
| 左键单击 | 发送当前文本（默认「继续」） |
| 按住左键拖动 | 移动按钮 |
| 滚轮 | 放大 / 缩小按钮（56–320 px） |
| 右键 | 打开菜单 |
| 双击托盘图标 | 打开设置窗口 |

### 右键菜单

- 发送「当前文本」
- 任务结束时自动发送（开关）
- 自动发送设置…：发送文本、等待秒数（0.2–120 秒）、最多连续发送次数（0–999，0 为不限）、目标窗口类型、找不到窗口时是否自动启动 Codex
- 更换图片… / 恢复默认外观
- 按钮大小：72 / 110 / 150 / 200 px
- 置顶显示 / 桌面模式
- 开机自启（写入当前用户启动项，无需管理员权限）
- 移回桌面右下角
- 退出

### 状态点含义

| 颜色 | 含义 |
| --- | --- |
| 绿色 | 自动发送待命中（Codex 空闲） |
| 橙色闪烁 | Codex 正在执行任务 |
| 蓝色闪烁 | 正在发送 |
| 灰色 | 自动发送已关闭，或没找到 Codex 窗口 |
| 红色 | 读不到 Codex 界面状态（仅支持 Codex 桌面版；手动发送仍可用） |

## 工作原理

**发送文本**

1. 查找目标窗口：默认「自动」优先找 Codex 桌面版窗口（进程 `ChatGPT.exe`，即 `OpenAI.Codex` 应用），其次找标题里带 `codex` 的终端窗口（Windows Terminal / cmd / PowerShell 等）；也可在设置里限定只发桌面版或只发终端。
2. 将窗口切到前台并聚焦输入框：桌面版优先通过 Windows UI Automation 定位底部输入框，失败时兜底点击窗口底部中央的输入区。
3. 临时写入剪贴板 → `Ctrl+V` → 等待约 0.3 秒 → 回车提交，最后恢复原剪贴板内容。

**判断任务结束（自动发送）**

- 每秒检查一次 Codex 桌面版窗口：生成回复时输入区会出现「停止生成 / Stop generating」按钮或「处理中… / Working…」等状态文字。
- 连续两次读到窗口空闲，即判定这一轮任务结束；等待设定秒数后自动发送。
- 同时旁路监听 Codex 桌面版日志中新出现的 `turn/completed`、`task_complete` 等完成事件，作为补充信号（两路信号 6 秒内去重）。
- 每次发送后会等待下一轮任务开始并结束，才会触发下一次自动发送。

## 配置文件

- 配置：`%APPDATA%\CodexContinueButton\config.json`
- 自定义图片副本：`%APPDATA%\CodexContinueButton\button_custom.*`

| 字段 | 默认值 | 说明 |
| --- | --- | --- |
| `Text` | `继续` | 要发送的文本 |
| `Size` | `110` | 按钮边长（px） |
| `Mode` | `topmost` | `topmost` 置顶显示 / `desktop` 桌面模式 |
| `AutoSend` | `true` | 是否任务结束时自动发送 |
| `AutoSendDelayMs` | `3000` | 任务结束后等待毫秒数（300–120000） |
| `MaxAutoSends` | `30` | 最多连续自动发送次数，`0` 为不限制 |
| `TargetMode` | `auto` | `auto` / `desktop` / `terminal` |
| `LaunchIfMissing` | `true` | 找不到窗口时是否尝试启动 Codex 桌面版 |

## 从源码构建

需要 .NET 8 SDK：

```powershell
cd source
.\build.ps1
```

等价命令：

```powershell
dotnet publish . -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o ..\dist
```

## 目录结构

```
Codex继续按钮/
├─ dist/
│  └─ CodexContinueButton.exe   # 可直接运行的单文件程序
├─ source/
│  ├─ Program.cs                # 入口、单实例
│  ├─ MainWindow.cs             # 悬浮按钮、拖动/缩放、右键菜单、托盘、发送流程
│  ├─ SettingsWindow.cs         # 设置窗口
│  ├─ CodexAutomation.cs        # 窗口查找、UI Automation 聚焦与状态判断、剪贴板发送
│  ├─ AutoWatcher.cs            # 后台状态轮询与日志监听
│  ├─ Native.cs                 # Win32 P/Invoke、SendInput、窗口枚举
│  ├─ AppConfig.cs              # 配置读写
│  ├─ app.manifest              # 高 DPI 声明
│  ├─ app.ico                   # 应用图标
│  ├─ CodexContinueButton.csproj
│  └─ build.ps1
├─ 使用说明.md
└─ README.md
```

## 已知限制

- **自动检测仅支持 Codex 桌面版**；终端 / CLI 里的 Codex 只能手动点击按钮发送。
- 发送时会短暂占用剪贴板（约半秒），然后恢复；剪贴板若为其它特殊格式不会被保留。
- 自动检测依赖 Codex 桌面版的界面结构与日志文案，Codex 版本更新后可能失效（状态点变红）；此时手动发送依然可用。
- 桌面模式下按 `Win+D` 显示桌面时，按钮可能被系统一起收起，切回「置顶显示」即可恢复。
- 本项目仅通过窗口自动化模拟键鼠操作，不修改 Codex 本身，也不与其进程通信。