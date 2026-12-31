# Git Worktree 多 Agent 并行开发指南

多 Agent 并行开发 Terraria3D 时，必须使用 **隔离的 Git Worktree** + **全局 Tracker 锁**（https://terraria.limuy.top/tracker），避免多个会话互踩 `.godot/mono/` 编译产物、Git index、测试报告和脏工作区。

> **严禁裸敲 `git worktree add`**：请始终通过 [`scripts/worktree.py`](../scripts/worktree.py) 创建、体检和回收工作树，确保重资产正确软链、编译缓存严格隔离。

---

## 1. 仓库角色与命名约定

| 角色 | 路径 | 分支约定 | 职责 |
| :--- | :--- | :--- | :--- |
| **主仓（Integration Hub）** | `<parent>/Terraria3D` | 永远保持干净的 `main` | 存放共享重资产（`specified_godot/`、`.nuget/`、`vanilla-*`、`.venv/`）；串行合入分支；执行引擎编译与最终全量门禁。**禁止 Agent 直接在主仓开发功能。** |
| **任务 Worktree** | `<parent>/Terraria3D-wt/<TASK_ID>` | `wt/<task-id>-<short-slug>` | 单个任务隔离开发、构建、单套回归测试与截图验收。**绝不能建在主仓内部。** |

---

## 2. 重资产共享与隔离策略

| 目录 / 文件 | 策略 | 说明 |
| :--- | :--- | :--- |
| `specified_godot` | 只读软链 | 约 4.7 GB 自编译 Godot 4.9-dev + Voxel + Mono；`capture-game.sh`、`project_mcp.py` 等均按 `<ROOT>/specified_godot/bin/...` 查找 |
| `vanilla-source` | 只读软链 | 1.4.6.2 反编译权威源码（纯只读查规格） |
| `vanilla-resource` | 只读软链 | TConvert 提取素材（仅离线脚本读取） |
| `.venv` | 只读软链 | Python 环境（tracker / ruff / Pillow） |
| `.nuget/engine` | 只读软链 | 本地构建的 `GodotSharp` + Voxel NuGet 包 |
| `.nuget/packages` | CoW 拷贝，否则软链 | 支持 reflink（Btrfs/XFS）时自动零空间隔离；ext4 自动退回软链（并发构建建议加 `--no-restore`） |
| **`.godot/`** | **必须独立目录** | **严禁软链整个 `.godot/`！** `.godot/mono/`（C# `obj/bin`）、`.godot/editor/`、`.godot/continuation/` 必须按 worktree 隔离 |
| `.godot/imported` | CoW 拷贝，否则按需导入 | ext4 下默认跳过以省空间；涉及贴图/音频/场景测试时在 worktree 内跑 `python specified_godot.py import` |
| `reports/` & `.agent/` | 必须独立 | 防止 gdUnit4 报告与 handoff 互相覆盖 |

---

## 3. 模块并发冲突拓扑

拆分后的巨型类已按职责拆为多个 `partial` 文件，便于并发作业：

- **🟢 高并行安全域（放心多开 Worktree）**：
  - 独立机制的 `partial` 文件（`Player.AttackDispatch.cs`、`Player.MiningAndCrates.cs`、`Player.TerrainAndTrees.cs`、`Player.PlacementAndInteractions.cs`、`Player.WeaponsAndProjectiles.cs`、`Player.BuffsAndSentries.cs`、`Player.EquipmentAndPotions.cs` 等）
  - 独立 Boss `partial`（`Boss.Betsy.cs`、`Boss.Deerclops.cs`、`Boss.QueenSlime.cs`、`Boss.EmpressOfLight.cs`）
  - 独立世界特征（`WorldFeatures.SeedsAndMoss.cs`、`WorldFeatures.Structures.cs`、`WorldFeatures.RemixBiomes.cs`、`WorldFeatures.UndergroundAndTrees.cs`）
  - 独立弹幕/目录类、独立 `tests/gdunit/test_<feature>.gd`、独立 `scripts/voxel_batch/` 批次
- **🟡 需配合 Tracker `owned_files` 锁的半共享域（同一时刻最多 1 个 Worktree 修改）**：
  - 主分发文件：`src/Player.cs`、`src/Main.cs`、`src/entities/bosses/Boss.cs`、`src/entities/enemies/Enemy.cs`、`src/entities/spawning/SpawnManager.cs`、`src/world/WorldEventManager.cs`、`src/net/MultiplayerManager.cs`、`src/WorldPersistence.cs`、`src/audio/SoundManager.cs`
  - **开发习惯**：新功能优先写到新建的 `partial` 文件里，主分发文件只保留 1–3 行钩子。
- **🔴 强串行禁区（绝不并行改）**：
  - **`src/BlockPalette.cs`**：严格 **append-only**，并发追加会导致体素整数 ID 漂移并破坏旧存档。
  - **巨型静态 JSON**：`resources/data/vanilla/{items,recipes,entities,loot_tables}.json`。
  - **二进制翻译包 `resources/locales/*.translation`**：可并行改 `overrides/{en-US,zh-Hans}.json`，但 Rebase 后应统一重跑 `scripts/bake_locales.gd` 重新烘焙，不要手工解二进制冲突。
  - **`.tscn` 场景文件**：必须经 `godot-ai` MCP（固定端口 `8642`/`9500`）编辑，全局一次只开一个编辑器实例。

---

## 4. `scripts/worktree.py` CLI 速查

```bash
# 创建任务工作树（默认建在 ../Terraria3D-wt/<TASK_ID>，分支 wt/<task-id>-<slug>）
python scripts/worktree.py create COM-21 --slug harpy-charm

# 列出所有工作树及隔离健康状态（OK / WARN / ERROR）
python scripts/worktree.py list

# 体检当前工作树（检查 .godot 未软链、引擎/NuGet/软链完好、无 untracked 依赖）
python scripts/worktree.py doctor
python scripts/worktree.py doctor ../Terraria3D-wt/COM-21

# 回收干净的工作树并删除对应分支（脏树默认拒绝，确认丢弃时加 --force）
python scripts/worktree.py remove COM-21 --delete-branch
```

可选参数：
- `--base <ref>`：指定基础分支/提交（默认 `main`）
- `--root <dir>`：指定 worktree 父目录（默认 `../Terraria3D-wt`）
- `--nuget-packages-mode auto|symlink|copy`：控制 `.nuget/packages` 策略
- `--imported-mode auto|copy|symlink|skip`：控制 `.godot/imported` 策略

---

## 5. Agent 标准 7 步 SOP（Tracker × Worktree 闭环）

1. **领任务（Claim）**：调用 `tracker_next_task` 选无锁冲突任务 → `tracker_claim_task(agent=..., branch="wt/<task-id>-<slug>", owned_files=...)`。遇到 `409 Conflict` 直接换单。
2. **创建 Worktree 并切换工作目录**：运行 `python scripts/worktree.py create <TASK_ID> --slug <slug>`，随后**直接以新 worktree 根目录作为会话 cwd**。
3. **定向开发 + 续租**：对照 `docs/ARCHITECTURE.md` 路由表与 `vanilla-source/`；仅改 `owned_files` 范围内的文件；长任务定期调用 `tracker_heartbeat_task`。
4. **Worktree 内快循环验证**：
   - `dotnet build --nologo`（若 `.nuget/packages` 为软链且未改 `.csproj`，并发时可加 `--no-restore`）
   - `python specified_godot.py test --no-python --test-path tests/gdunit/<suite>`
   - 渲染截图：`bash scripts/capture-game.sh <task-id>-1536 tests/<showcase>.gd 1536x900`
5. **Rebase 对齐 + 门禁检查**：
   - `git rebase main`
   - 若修改了 `resources/locales/overrides/*.json`，Rebase 后重跑 `specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/bake_locales.gd`
   - 若修改了 `src/BlockPalette.cs`，确认新增条目仍在末尾且原有索引未变
   - 跑 `python scripts/pre-commit.py && typos && dotnet build --nologo` + 目标 gdUnit4 套件
6. **原子提交 & 上报 Tracker**：在 worktree 分支做干净提交，确认 `git status` 无临时残留，再调用 `tracker_update_item`/`tracker_update_npc` 与 `tracker_complete_task(status="in_review", commit=..., tests=...)`。
7. **主仓串行合入 & 回收 Worktree**：回到主仓 `main` 串行 merge（优先 `--ff-only` 或 `--no-ff`），由主仓统一跑全量 `python specified_godot.py test`，合入后执行 `python scripts/worktree.py remove <TASK_ID> --delete-branch`。

---

## 6. Terraria3D 专属 Worktree 避坑清单

1. **绝不软链整个 `.godot/`**：否则多个 Agent 互踩 `.godot/mono/temp/{obj,bin}`，导致随机编译错误或跑旧 DLL。
2. **禁止在 Worktree 内编译引擎**：`specified_godot` 是指向主仓的软链，跑 `setup` / `compile` / `sync` / `clean` 会破坏主仓 4.7 GB 引擎；这些命令只允许在主仓执行。
3. **联机测试端口冲突**：`MultiplayerFeatureTests.cs` 已改用 `ProcessTestHelper.FindFreeUdpPort()` 动态端口，但其他部分 `tests/multiplayer_*_host.gd` 脚本仍保留固定端口 `17792–17873`，请避免在两个 worktree 同时跑同一组固定端口的联机脚本。
4. **`godot-ai` MCP 单实例端口**：默认固定绑定 `8642`/`9500`；需改 `.tscn` 时全局一次只开一个编辑器，并核对当前打开的是目标 worktree。
5. **多进程测试内存与并发上限**：每套多进程 gdUnit4 测试占约 **2–2.5 GB RAM**，单机同时跑 Godot 测试的 worktree 建议 **≤ 2 个**；全量 878 套件留给主仓合入阶段串行跑。
6. **MCP `cwd` 路径绑定**：`scripts/project_mcp.py` 按脚本自身所在目录解析 `ROOT`，请直接以目标 worktree 目录启动 Agent 会话，避免误操作主仓。
7. **`tracker sync` 与历史模型报告**：`.godot/*-study/` 批次报告存于主仓 `.godot/`，新 worktree 默认不含这些历史目录，请在主仓（或刚生成该批次的 worktree）运行 `tracker_sync_repo` / `cli sync`。
8. **软链目录 `.gitignore` 规则**：`specified_godot`、`/.nuget`、`/.venv`、`/vanilla-source`、`/vanilla-resource` 均已去掉尾部 `/` 以便正确忽略软链；若 `worktree.py doctor` 报 untracked 依赖项，请立即检查 `.gitignore`。
