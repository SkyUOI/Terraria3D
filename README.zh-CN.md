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

## 多人联机与专用服务器

- **图形流程**：主菜单 →「多人游戏」→ 选择角色 → 联机大厅。「加入」页签列出历史/收藏/局域网发现服务器与「直接连接」弹窗；「主持游戏」页签列出本地世界并打开开房选项（端口、人数上限、密码、欢迎公告、安全聊天、自动关闭、UPnP）。客户端进服使用独立 `user://MultiplayerCache/` 缓存，不修改或覆盖本地单人 `.wld` 与区块存档。
- **局内联机**：联机 Boss 血条、地图队友头像（按队伍着色）与 Boss 图标、全屏地图点击同队队友用虫洞药水传送、背包侧边原版 PvP 开关与 6 色队伍图标（5 秒冷却）、在线玩家面板与断开/返回大厅或主菜单。
- **游戏内聊天指令**：`/playing`、`/death`、`/pvpdeath`、`/alldeath`、`/allpvpdeath`、`/bossdamage`（普通好友开房默认无需登录）。

```bash
# 无头内置服务器（原版 1.4.6.2 风格参数）
specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --path . -- \
  -server -worldname MyWorld -autocreate 2 -seed 12345 -port 7777 \
  -maxplayers 8 -pass secret -motd "欢迎！" -banlist banlist.txt -language zh-Hans

# 客户端直连（host:port 也可写进 -j）
specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --path . -- \
  -j 127.0.0.1 -p 7777 -pass secret
```

支持参数：`-config`、`-world`、`-worldname`、`-autocreate`、`-seed`、`-worldevil`、`-difficulty`、`-port`/`-p`、`-maxplayers`/`-players`、`-pass`/`-password`、`-motd`、`-banlist`、`-lang`/`-language`、`-worldrollbackstokeep`、`-autoshutdown`、`-secure`、`-noupnp`；未指定世界时进入交互式选图/建图向导。`serverconfig.txt` 支持 `worldname=`、`world=`、`autocreate=`、`seed=`、`worldevil=`、`difficulty=`、`port=`、`maxplayers=`、`password=`、`motd=`、`banlist=`、`language=`、`worldrollbackstokeep=`、`autoshutdown=`、`secure=`、`upnp=`，命令行参数优先于配置。控制台支持 `help`/`playing`/`clear`/`exit`/`exit-nosave`/`save`/`kick`/`ban`/`password`/`version`/`time`/`port`/`maxplayers`/`say`/`motd`/`dawn`/`noon`/`dusk`/`midnight`/`settle`/`seed`/`fps` 并桥接既有管理指令。

## 昼夜测试

本地音乐为可选项。将解包音频所在目录作为第一个参数传给下列脚本，再打开编辑器导入。未提供音乐时场景保持静音。

```bash
bash scripts/prepare_music.sh "$HOME/桌面/save"
XDG_DATA_HOME="$(mktemp -d)" specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script tests/day_cycle_smoke.gd
```
