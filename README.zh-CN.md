# Terraria3D

> ⚠️ **警告：早期开发阶段** ⚠️
> 
> 本项目处于非常早期的开发阶段。功能尚不完整，游戏在当前状态下不可玩，且可能存在大量bug。

<div align="center">
    <img src="Terraria.png"/ width="16%">
</div>

《泰拉瑞亚》的 3D 重制版，使用 Godot 引擎和 C#构建。在完全 3D 的方块世界中探索、建造和生存，享受无限地形生成的乐趣。

## 🎮 游戏特色

-   **3D 体素世界**：完全可破坏和放置的 3D 方块

-   **无限地形**：程序化世界生成，包含多种生物群系

-   **跨平台**：支持 Windows、macOS 和 Linux

由 Terraria3D 开发团队用 ❤️ 制作

## 本地开发与 MCP

在仓库根目录启动 Codex，项目配置见 `.codex/config.toml`。Godot AI 4.6.1 使用本机 HTTP 8642 和 WebSocket 9500。若编辑器保留旧端口，在编辑器设置中将 `godot_ai/http_port` 调整为 8642。请使用带体素模块的 .NET 编辑器。

```bash
dotnet build -p:DisableTransitiveFrameworkReferenceDownloads=true \
  --source "$PWD/specified_godot/bin/GodotSharp/Tools/nupkgs" \
  --source https://api.nuget.org/v3/index.json
specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --editor --path .
```

Blender 新环境可用 `uvx mcp-for-blender@2.5.3 install-addon` 安装插件。在偏好设置中启用 MCP for Blender，打开模型后在侧栏点击 Connect to MCP server。仅在可信的本机环境启用，使用完毕后断开。无需打开编辑器时，`terraria_blender` 可检查模型或导出 GLB，`terraria_godot` 可编译或用临时存档运行场景。

## 昼夜测试

本地音乐为可选项。将解包音频所在目录作为第一个参数传给下列脚本，再打开编辑器导入。未提供音乐时场景保持静音。

```bash
bash scripts/prepare_music.sh "$HOME/桌面/save"
XDG_DATA_HOME="$(mktemp -d)" specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script tests/day_cycle_smoke.gd
```
