# Current Task
- **Goal**: 完善 Terraria3D 多人联机核心体验闭环：修复客户端加入覆盖本地存档问题、升级联机大厅与断线反馈、补齐客户端 Boss 血条/地图队友标记/虫洞传送/局内切队与 PvP 开关，并同步世界进度、城镇 NPC 核心状态及远程玩家动作（手持/挥舞、坐骑、抓钩、弹幕/召唤物、阵亡播报）。
- **Scope (In)**:
  - `src/net/`（联机协议扩展：世界完整身份含尺寸与特殊种子、房间密码/状态、世界进度与城镇 NPC 核心状态同步、局内队伍/PvP/阵亡同步、远程玩家动作/坐骑/抓钩/弹幕与召唤物同步）
  - `src/ui/start_game/`、`src/WorldFile.cs`、`src/Main.cs`（升级多人联机面板、区分开房与直连加入流程、客户端独立隔离缓存世界不覆盖本地存档、连接中/失败/断线提示）
  - `src/ui/main_game_ui/`、`src/Player.cs`、`src/items/SpecialEquipment.cs`（客户端 Boss 血条兼容联机代理、小地图/全屏地图队友与 Boss 标记、全屏地图点击队友触发虫洞药水、局内队伍与 PvP 图标栏、在线玩家状态与断开入口）
  - `resources/locales/overrides/zh-Hans.json`、`resources/locales/overrides/en-US.json` 及通过 `scripts/bake_locales.gd` 重新烘焙的 `resources/locales/*.translation`
  - `tests/` 与 `tests/gdunit/`（新增及扩展双进程联机回归测试与 UI 渲染截图验证脚本）
- **Scope (Out)**:
  - 严禁手动文本编辑任何 `.tscn` 场景文件（如需场景改动须走 Godot AI MCP 或纯代码挂载）
  - 严禁修改既有 `.plr` / `.wld` / chunk 存档字段的向后兼容性，严禁改动既有物品 ID 或 `BlockPalette` 既有索引顺序
  - 严禁改动或运行时引用 `vanilla-source/`、`vanilla-resource/`，严禁测试写入用户真实存档目录
  - 不纳入本轮：公网 NAT 穿透/中继服务器、Steam 联机 SDK 集成、独立无头专用服务端打包、全武器 PvP 平衡微调
- **Acceptance Criteria**:
  1. **进服不损档与完整世界匹配**：客户端通过多人面板直连加入房主时跳过本地世界选择，使用隔离缓存世界（不出现在单人世界列表、不修改或覆盖任何本地单人 `.wld`/区块数据）；房主的世界尺寸与特殊种子标记正确同步至客户端；连接失败、密码错误或房主断开时弹出清晰的本地化提示并支持返回主菜单。
  2. **客户端战斗与团队 HUD 完整**：客户端在联机 Boss 战中正常显示底部 Boss 血条与数值；小地图/半透明地图/全屏地图实时显示队友头像（按队伍着色）与客户端 Boss 图标；局内可切换队伍与 PvP 开关并同步到所有端；携带虫洞药水时在全屏地图点击同队队友可消耗药水并传送至其身边；局内可查看当前在线玩家与连接状态。
  3. **世界进度与玩家动态同步**：房主的困难模式标记、已击败 Boss、入侵/NPC 解锁标记及核心城镇 NPC 状态可同步给客户端（含中途加入与重连）；远程玩家模型可同步展示当前手持物品/挥舞动作、坐骑、抓钩链条、基础玩家弹幕/召唤物及阵亡聊天播报。
  4. **零硬编码本地化与全量验收通过**：所有新增界面与提示文案同步写入 `zh-Hans` 与 `en-US` 并完成语言包烘焙；`dotnet build --nologo` 零警告零错误；`python scripts/pre-commit.py`、`typos` 与 `python specified_godot.py test`（含新增双进程联机回归测试）全部通过；联机大厅及局内联机 HUD 通过 `scripts/capture-game.sh` 在 `1536x900`、`1280x720`、`1024x768` 三个分辨率下完成离屏渲染截图核验。