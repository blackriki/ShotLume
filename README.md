<p align="center">
  <img src="src/ShotLume.App/Assets/AppIcon.svg" width="96" height="96" alt="ShotLume icon">
</p>

<h1 align="center">ShotLume</h1>

<p align="center">
  轻量、纯本地的 Windows 11 截图与标注工具
</p>

<p align="center">
  <a href="https://github.com/blackriki/ShotLume/actions/workflows/windows-ci.yml"><img src="https://github.com/blackriki/ShotLume/actions/workflows/windows-ci.yml/badge.svg" alt="Windows CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-2ea44f" alt="MIT License"></a>
</p>

ShotLume 是使用 C#、.NET 10 和 WPF 开发的 Windows 11 x64 截图工具。
它常驻系统托盘，通过全局快捷键快速截图，提供接近常见聊天软件的选区与标注体验。
所有截图均在本机处理，不上传、不联网、不加入遥测。

## 功能特性

### 截图

- 自由框选、移动选区和八方向缩放。
- 顶层窗口识别与窗口吸附。
- 多显示器、负坐标和混合 DPI 支持。
- 基于 Win32 GDI `BitBlt` 的虚拟桌面捕获。
- `Enter` 或双击完成，`Esc` 或鼠标右键直接取消。

### 标注

- 矩形、箭头、自由画笔、文字和真实像素化马赛克。
- 颜色、线宽、字号和马赛克参数调整。
- 实时预览、选区裁剪、删除、撤销和重做。
- 中文文字输入和一次性最终图像合成。

### 输出

- 保存为 PNG。
- 同一份剪贴板内容同时包含 PNG、Bitmap 和 FileDrop。
- 支持粘贴到画图、Word、聊天软件和其他图片接收程序。
- 在文件资源管理器或桌面粘贴时可生成真实 PNG 文件。

### 系统集成

- 启动后仅显示托盘图标，无常驻主窗口。
- 单实例运行，重复启动可触发已有实例截图。
- 使用 Win32 `RegisterHotKey` 注册可配置全局快捷键。
- 当前用户级开机启动，无需管理员权限。
- 七天/200 MB 截图缓存清理和受限本地错误日志。
- 空闲时不轮询键盘、鼠标或屏幕。

## 快速开始

1. 打开 [最新 Release](https://github.com/blackriki/ShotLume/releases/latest)。
2. 下载 `ShotLume-1.0.0-win-x64-self-contained.zip`。
3. 解压完整 ZIP，运行 `ShotLume.exe`。
4. 在系统托盘中找到 ShotLume，或按 `Ctrl+Alt+A` 开始截图。

自包含版本已经携带 .NET 10 Desktop Runtime，目标电脑无需另行安装 .NET。
ShotLume 目前采用便携 ZIP 发布，不需要管理员权限或安装程序。

## 系统要求

- Windows 11 x64。
- 自包含版本无需预装 .NET。
- 框架依赖版本需要 .NET 10 Desktop Runtime x64。

## 使用方法

1. 按 `Ctrl+Alt+A`，或从托盘菜单选择“开始截图”。
2. 拖动鼠标创建选区；未拖动时可单击高亮窗口进行窗口截图。
3. 移动、缩放选区，或使用工具栏添加标注。
4. 单击完成、按 `Enter` 或双击选区，将结果复制到剪贴板。
5. 使用保存按钮可直接写出 PNG 文件。

默认快捷键可在设置中修改，也支持配置为 `Alt+A`。快捷键冲突时程序会明确提示。

## 快捷键

| 快捷键 | 操作 |
| --- | --- |
| `Ctrl+Alt+A` | 默认全局截图快捷键 |
| `Enter` | 完成截图并复制 |
| 双击选区 | 完成截图并复制 |
| `Esc` | 取消整个截图会话 |
| 鼠标右键 | 取消整个截图会话 |
| `Ctrl+Z` | 撤销 |
| `Ctrl+Y` | 重做 |
| `Delete` | 删除当前选中的标注 |

## 剪贴板兼容

截图确认后，ShotLume 将以下格式写入同一个 Windows Clipboard `DataObject`：

- PNG 数据流。
- Bitmap 兼容图片数据。
- FileDrop 文件列表，指向真实的本地 PNG 缓存文件。

因此，同一张截图既可以作为图片粘贴到文档或聊天软件，也可以在文件资源管理器目录中粘贴为 PNG 文件。剪贴板被其他程序短暂占用时会有限次数重试，不会无限循环。

## 隐私

ShotLume 的截图、标注、编码、缓存和日志全部在本机完成。应用不包含：

- 网络请求、上传或遥测。
- 账号、云同步或截图历史。
- OCR、长截图、录屏或 AI 处理。
- 全局 `Ctrl+V` 监听或拦截。

本地数据位置：

- 设置：`%LocalAppData%\ShotLume\settings.json`
- 截图缓存：`%LocalAppData%\ShotLume\ClipboardCache\`
- 日志：`%LocalAppData%\ShotLume\Logs\`

从 ClipLume 或早期 LiteShot 名称升级时，ShotLume 会在首次启动时迁移旧设置和当前用户启动项。旧截图缓存不会立即删除，以保护仍被剪贴板引用的 FileDrop 文件。

## 从源码构建

开发环境：

- Windows 11 x64
- .NET 10 SDK
- PowerShell 5.1 或更高版本
- Git

```powershell
dotnet restore ShotLume.sln -r win-x64
dotnet build ShotLume.sln -c Debug
dotnet test ShotLume.sln -c Debug
dotnet build ShotLume.sln -c Release
dotnet test ShotLume.sln -c Release
```

运行 Debug 版本：

```powershell
dotnet run --project src/ShotLume.App/ShotLume.App.csproj -c Debug
```

生产应用不包含第三方 NuGet 依赖。MSTest 相关包仅用于测试项目。

## 项目结构

```text
src/ShotLume.App/
  Annotation/   标注模型、渲染和撤销重做
  Capture/      GDI 截图、显示器和窗口命中
  Diagnostics/  本地日志和构建信息
  Input/        全局快捷键
  Output/       PNG、剪贴板和缓存
  Overlay/      截图遮罩、选区和工具栏
  Settings/     设置模型与设置窗口
  Startup/      当前用户开机启动
  Tray/         托盘应用生命周期
tests/ShotLume.Tests/
docs/
scripts/
```

设计与实现说明见：

- [产品规格](docs/PRODUCT_SPEC.md)
- [架构说明](docs/ARCHITECTURE.md)
- [UI 设计规范](docs/UI_DESIGN_SPEC.md)
- [路线图](docs/ROADMAP.md)
- [人工测试清单](docs/MANUAL_TESTS.md)
- [发布指南](docs/RELEASE.md)
- [版本记录](CHANGELOG.md)

## 发布构建

```powershell
dotnet restore ShotLume.sln -r win-x64
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\package-release.ps1
```

输出：

- `artifacts/packages/ShotLume-1.0.0-win-x64-self-contained.zip`
- `artifacts/packages/ShotLume-1.0.0-win-x64-framework-dependent.zip`

GitHub Actions 会在 `main` 分支的 push、pull request 和手动触发时执行 Debug/Release 构建、116 项自动化测试及两个 win-x64 发布包的生成。

## 卸载

1. 从托盘退出 ShotLume。
2. 删除解压后的程序目录。
3. 如需彻底清理，可删除 `%LocalAppData%\ShotLume`。

如果启用了开机启动，建议先在设置中关闭“开机自动启动”。ShotLume 不需要管理员级卸载程序。

## 已知限制

- 特殊自绘或受保护窗口可能无法正确吸附，此时仍可自由框选。
- 截图期间显示器拓扑发生变化时会安全取消当前截图。
- 托盘图标会在启动时匹配任务栏主题；运行期间切换任务栏主题需要重启 ShotLume 才会刷新图标。
- 当前发布包尚未进行代码签名，Windows SmartScreen 可能显示未知发布者提示。
- OCR、长截图、录屏、云同步、截图历史和 AI 功能不在 V1 范围内。

## 参与贡献

欢迎通过 Issue 报告可复现的问题，也欢迎提交范围清晰的 Pull Request。提交前请确保 Debug/Release 构建均为 0 错误、0 警告，且全部测试通过。

## License

ShotLume 使用 [MIT License](LICENSE) 开源。
