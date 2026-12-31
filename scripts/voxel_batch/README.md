# 六件物品离线建模实验

需要 Python、Pillow、DejaVu Sans、Blender 5.3、Godot 4.8。Linux 预览通过 `scripts/godot_offscreen.py` 自动启动独立的 Xvfb 和 Openbox，依赖见 [CONTRIBUTING.md](../../CONTRIBUTING.md)。隔离启动失败时请检查各分辨率的日志，禁止回退到用户桌面。使用去透明边后不超过 32×32、每个逻辑像素占 2×2 的单帧 Item 图标，事先确认不是图集。

    python scripts/voxel_batch/batch.py
    python scripts/voxel_batch/batch.py --go --fresh 5 29 33 32 34 63
    python -m unittest discover -s scripts/voxel_batch

第一条使用保存的 profiles.json 离线重建。第二条通过本机 OpenCode Go 订阅重新生成一批，替换为六个不同的物品 ID 即可换样。--go 允许在未缓存时发送原图拼图和多视图拼图，--fresh 创建新的输出目录。只用 opencode-go/deepseek-v4.1-flash#low。普通运行按编号顺序复用参数，素材或提示改变后请用 --fresh。只解析 JSON，不执行生成代码。格式错误会中止该批次。

输出在 .godot/voxel-batch 下。原图平面映射到 XZ，底部居中，前方为 -Y，1 单位等于 1 逻辑像素。逐行生成深度与超椭圆横截面，分腿行可留空隙。侧背颜色由本地行色板和材质规则计算。round0 为初稿，round1 为看图修改并尝试补齐仅沿边相接的体素后的版本。repairs.json 记录本地补点。每个 GLB 用单个顶点色材质。

report.csv 记录两个阶段的连通体、体积、三角面、非流形边和顶点、三个窗口正投影逻辑像素中心轮廓 IoU 最小值。hold 表示技术检查未过，visual_review 仍需人工检查。未验证游戏比例、可放置物实际帧、动画、交互和碰撞。此目录只做静态样品。

## 独立评审

先运行 batch.py，然后使用以下命令。可加 --batch 指向其他六件批次的输出目录。

    python scripts/voxel_batch/judge.py --go --limit 3
    python scripts/voxel_batch/judge.py

第一条允许使用 OpenCode Go 订阅，每次调用均为独立临时目录和新会话。评审只收到带原图的匿名多视图对照和判据。建模端收到现有作品、参数和修改建议。初次评审的 A 是 batch.py 返修成品，B 是初稿。第奇数轮 A 是保留版，B 是候选，偶数轮相反。评审记录的四项依次为 A 通过、B 通过、偏好、建议。仅修改未通过项，正面轮廓和网格过关并且胜出才能替换。胜出但未通过的版本作为后续起点。平局保留原版，避免相同图像反复请求直到偶然通过。全部通过、连续两轮无提升或达到轮数上限时停止。默认上限三轮，可设 1 至 8。

第二条只用已有评审缓存重放，不触发付费调用。缓存与模型、提示、图片绑定，输入变更需换新批次目录。输出在批次内 judge/。summary.json 记录状态及来源，selected 是当前保留版（含待审项），approved.zip 只收录已通过项。compare-编号.png 是返修尝试对照。自动评审未检查实际游玩，不代表最终美术批准。

## 规则建模与类别索引

在根目录运行 python scripts/voxel_batch/mechanical.py。无需订阅。输入为本地反编译 1.4.6.2 的 ItemID.cs、Item.cs 和原版 PNG。复用 Blender 导出与 Godot 渲染。输出在 .godot/auto-study/。

- index.csv 按存在图标的正整数物品编号索引。名称后缀只用于候选分组，不代表原版官方分类。家具适合部件组合，照明适合灯体与光源分离，地形适合连接规则，植物适合分枝，穿戴物需依附人物。未分类项及 NPC 等其他图集不参与这轮建模。
- ingot 以 createTile 239 和 placeStyle 为准，按 18 像素步长取放置帧的 16×16 区域。上方横锭、下方双锭的深度、台阶和接缝是手工定义的三维解释。背侧使用帧内颜色。
- bottle 只接受 2×2 像素网格、二值透明、每行一段居中轮廓。用像素中心到轴线的距离构造逐行实心圆盘，环向重采样同一行配色。半透明、偏轴、非整齐网格和分叉图案标记 hold。无法自动区分方形瓶腹和圆瓶，背面纹样需复核。
- checks.csv 中 shape_id 为同几何首个编号，按体素位置归组，GLB 仍单独导出。models.zip 仅含通过拓扑、体积、正面原色投影及三种分辨率逻辑采样的模型。shapes.png 每组依次为 38°、90°、155°。ingot.png 和 bottle.png 供核对全部配色。模型为静态美术样品，底部中心为原点，1 单位对应原图 2 像素。没有游戏尺寸适配、碰撞、发光或动画。

## 第二批与物品模型登记

    python scripts/voxel_batch/simple_items.py
    .venv/bin/python -m tools.tracker.cli sync

第二批按 ItemID 和名称选取钱币、宝石、染料瓶和涂料。处理图标的静态外形，不模拟染色着色器或货币动画。提手和漆滴按浮雕处理。输出在 .godot/simple-items/，复用首批网格检查与三种窗口尺寸的渲染。每个物品单独导出，未通过的不会进入模型压缩包。

物品模型仅在 `tools/tracker/` 管理。同步命令直接调用 `ledger.records()` 读取项目模型和本地检查报告。任务认领、偏差说明与验收证据均通过跟踪系统维护。程序建模和体素映射只登记已核对的代码入口，未登记不等于游戏未实现。实验模型从本机实际存在的 GLB 与技术检查报告匹配，清空 .godot 后要先重建相应批次。实验样品的同形代表编号只在该批次内有效。名称后缀分类只作初筛，家具需要按实际部件核对。

## 游戏内掉落物

在根目录先执行 simple_items.py，再执行 python scripts/voxel_batch/pack_drops.py。后者将经过本批验收的 172 件单材质 GLB 转为 src/items/models/ 下的 Godot ArrayMesh，嵌入由体素前视投影生成的备用图标。文件名使用 ItemID 的内部名。这个目录只放要登记的掉落物，加载时会为缺少物品定义的条目增加材料占位，支持拾取和堆叠，不实现额外使用效果。已有的注册项、原图标优先。客户端与主机共用 DropVisual。更新后运行 `.venv/bin/python -m tools.tracker.cli sync` 刷新登记表。导出游戏时需包含该目录资源。

原版 ItemID.Deprecated 中的 ColorOnlyDye（3978）仅保留显示资源，不增加正常物品注册。其余新物品的堆叠上限沿用原版 Item.CommonMaxStack，已有注册项仍使用原配置。

## 第三批矿石、基础材料与食物

在仓库根目录执行 `python scripts/voxel_batch/materials.py`，再运行 `.venv/bin/python -m tools.tracker.cli sync` 刷新台账。脚本读取原版 IsFood 表，按三帧纵排取掉落物首帧，剔除底部两像素间隔。矿块、木捆、杯瓶、盘装食物等按轮廓分配厚度，侧面和背面的颜色由同一行的原图像素推算。

输出在 `.godot/materials-study/`。本地打开 review.html 可筛选编号和类别、切换角度、悬停对照原图。sample.png 和 more.png 对照原图与两个角度，materials.png 和 food.png 按编号展示通过技术检查的模型。index.csv 记录全部候选和暂缓原因，checks.csv 记录已生成模型的网格检查。models.zip 保留了本批的 147 件原始 GLB。用 `python scripts/voxel_batch/pack_drops.py materials` 重建游戏内的掉落物资源，已放置的方块仍使用原来的体素映射。

## 第四批放置家具

在根目录执行 `python scripts/voxel_batch/furniture.py`，再运行 `.venv/bin/python -m tools.tracker.cli sync`。脚本从 Item.cs 读取 createTile 和 placeStyle，只处理 TileObjectData 中已核对的首段图集。跳过已有放置模型的普通木桌和木椅。桌椅每格裁掉两像素间隔，底格保留 18 像素。床和书架每格取 16 像素。原图每 2×2 像素对应一个模型单元，底部居中。原版只给出一个方向的轮廓，桌腿间距、座面深度、枕头宽度、书架凹槽和背板都由脚本推算。椅子原图是侧视，正对座面时可用预览页的侧面角度检查。

输出在 `.godot/furniture-study/`。review.html 可对照四个方向，all.png 为总览。models.zip 仅收录通过网格和投影检查的样品。index.csv 和 checks.csv 保留未通过的记录。运行 `python scripts/voxel_batch/pack_drops.py furniture` 可将通过验收的 50 件家具打包到 src/furniture/placed，内嵌原版物品图标。使用现有家具放置、朝向和存档逻辑，按 TileID.Sets.RoomNeeds 计算房屋条件。沿用单格锚点，尚未扩展阻挡碰撞、坐卧或制作交互。

## 第五批钢琴、梳妆台、长椅、沙发和浴缸

运行 `python scripts/voxel_batch/interiors.py`，再用 `.venv/bin/python -m tools.tracker.cli sync` 更新登记。分组编号按 Item.cs 中的 type 范围和 placeStyle 偏移量选取。钢琴键盘、梳妆台抽屉、坐垫和浴缸内槽的深度均为三维推算。输出在 `.godot/interiors-study/`，可打开 review.html 对照原图。运行 `python scripts/voxel_batch/pack_drops.py interiors` 打包已验收的 69 件家具。保留已有金家具的注册和掉落规则，梳妆台的交互见第二十七批。

## 第六批灯具

在根目录运行 `python scripts/voxel_batch/lights.py`，再运行 `.venv/bin/python -m tools.tracker.cli sync`。按原版 TileObjectData 裁切蜡烛、吊灯、灯笼、落地灯和烛台。比较开关两帧，结合 TileDrawing 的 Flame 图集确定发光像素。Blender 按这些像素分出 Flame 自发光材质，并在节点 extras 中记录 light_anchor。位置为发光像素的平均中心，使用 glTF 模型局部坐标。颜色取材于像素，亮度为预览近似值。运行 `python scripts/voxel_batch/pack_lights.py` 将亮灭两帧和图标打包到 src/furniture/placed。灯光颜色从 TileLightScanner.cs 提取。玻璃灯具在熄灭时保留半透明外壳。

输出在 `.godot/lights-study/`，review.html 支持按编号和类型核验。models.zip 只含点亮帧。游戏使用双状态资源，支持右键和电路脉冲切换，多格灯具在同一脉冲中只切换一次。悬挂灯从顶格向下，其他灯具从底格向上。照明范围和强度沿用项目金灯的 3D 映射。存档新增可选 LightOff，旧存档默认点亮。

## 第七批落地钟与水槽

运行 `python scripts/voxel_batch/fixtures.py`，再运行 `.venv/bin/python -m tools.tracker.cli sync`。根据 Item.cs 的 placeStyle 和 TileObjectData 的尺寸读取 104、172 号图集。钟面和外框前凸，摆锤区域内凹，水槽分为盆沿、内槽、龙头与基座。输出在 `.godot/fixtures-study/`。运行 `python scripts/voxel_batch/pack_drops.py fixtures` 打包通过检查的 51 件静态放置模型。

## 第八批工作台与马桶

运行 `python scripts/voxel_batch/workshop.py` 后重建台账。用 18 和 497 号图集各自的帧距，还原工作台的台面、支腿或柜体，以及马桶的座圈、水箱和底座。跳过已有专用实现的基础工作台。静态样品、检查表和多角度对照页在 `.godot/workshop-study/`，运行 `python scripts/voxel_batch/pack_drops.py workshop` 打包已验收的 101 件。

## 第九批雕像与花瓶

运行 `python scripts/voxel_batch/statues.py` 生成 105 号图集首行的 46 座雕像和 4 件花瓶。蘑菇雕像使用独立的 349 号图集，本批跳过。基座按图中横向石层生成，雕像逐行按连续轮廓生成椭圆截面。翅膀、耳朵和花瓶口有独立的深度规则。对仅在角上接触的像素，向上补四分之一单元的连接。对照页和审查报告输出到 `.godot/statues-study/`。运行 `python scripts/voxel_batch/pack_drops.py statues` 打包 50 件原生 Godot 资源。

运行 `.venv/bin/python -m tools.tracker.cli sync` 同步，按任务提交测试、截图和偏差说明。技术检查通过的样品保持实验状态，接入后再核对游戏内模型状态。

### 第九批电路与三维映射

依据原版 Wiring.HitWireSingle 的 105 号图格分支，21 种雕像有电路功能。6 格触发区沿放置朝向的局部 X 轴取两列，由底部锚点向上取三格。同一脉冲穿过多格只触发一次。以世界内的放置格为冷却键，瞬时状态不写入存档。按 60 Hz 模拟时间计，生物冷却 30 帧，国王与王后 300 帧，红心、星星与炸弹 600 帧。原版先计冷却再检查数量和障碍，失败也消耗冷却。

原版按平面距离判定上限。这里按 3D 节点到基座的球形距离计算，16 原版像素对应一格。为避免实体被网格遮挡，优先在前方一格生成，前三格高度内有实心方块则退回原位。蜂和鲨鱼的额外空间检查沿雕像平面进行。国王和王后只传送已有的合格居民。心和星拾取即恢复，不占背包。

生物使用原版基础数值和图集，复用项目的普通移动、接触伤害和距离清理。雕像生物不占自然刷新名额，暂时不掉落战利品。尚未还原各物种专用 AI、稀有掉落、派对兔和魔力热度。运行 `python specified_godot.py test --test-path tests/gdunit/test_statues.gd` 验证接线、计时、上限、拾取与传送。

## 第十批字母数字与生物雕像

运行 `python scripts/voxel_batch/monuments.py`。337 号图集使用 36 个字形，105 号图集取样式 51 至 82，按每行 55 个样式换行。字形保留等厚笔画和分层石座，生物沿用上一批的分段椭圆截面和对角连接。检查表、GLB 和多角度对照页在 `.godot/monuments-study/`。运行 `python scripts/voxel_batch/pack_drops.py monuments` 接入 68 件模型。337 号仅作装饰，105 号后续样式沿用生物雕像冷却和限额，处理随机变体、蜗牛权重、鸭与蜻蜓等共享上限。独角兽和猪龙需检查净空，爬墙蜘蛛另计墙面形态数量。仍复用通用 AI。运行 `.venv/bin/python -m tools.tracker.cli sync` 同步。


## 第十一批音乐盒

在仓库根目录执行 `python scripts/voxel_batch/musicboxes.py`。读取 Item.DefaultToMusicBox 和 TileObjectData 的 139 号图集，从第 56 号样式开始换到下一组列。每组相邻两帧分别为关闭和播放状态。两帧使用同一底部轴心，盒盖向背面移，球形和异形款按横截面塑形。5639 的一处底脚保留原图单像素高度。渲染时额外使用高反差底色检查轮廓。

输出到 `.godot/musicboxes-study/`。打开 `review.html` 切换状态和角度，`musicboxes.zip` 按物品 ID 打包两种 GLB。

执行 `python scripts/voxel_batch/pack_music.py`，以关闭模型作为放置资源，将播放网格和曲目编号嵌入同一个资源。曲目来自原版 `Main.cs` 中的 `SceneMetrics.ActiveMusicBox` 分支，WAV 编号按 Sound Bank.xsb 的波形顺序换算。需要 FFmpeg。复用昼夜两首音乐，另烘焙 98 首 Ogg Vorbis，样式 100 仅做静音。脚本还会复制机械开关音效到 `resources/sounds/`。接着运行 `python specified_godot.py import`。

原版 `SceneMetrics.ScanOnScreenTiles` 扫描屏幕覆盖区域，后扫描到的音乐盒优先。3D 版以玩家为中心，将横向范围旋转为 X/Z 平面的圆，纵向仍按视口高度，转动镜头不会切歌。多个盒子按 X 递增、Y 递减、Z 递增确定扫描顺序。饰品和时装栏覆盖摆放曲目，静音独立叠加，按原版 240 帧二次曲线淡出。左键放置，右键或电路切换，每次脉冲同一物件仅响应一次。存档缺少 `MusicPlaying` 时按关闭处理。未包含空白音乐盒录制、片尾动画或联机状态同步。

在临时世界运行 `T3_ALL_MUSIC=1 bash scripts/capture-game.sh music-sweep tests/placed_music_boxes.gd 1280x720`，检查右键命中、电路、播放进度、读档和 101 款音乐盒逐个切换。隔离桌面使用 Dummy 音频驱动。

## 第十二批大师圣物

运行 `python scripts/voxel_batch/relics.py` 生成 28 个 GLB，再运行 `python scripts/voxel_batch/render_relics.py` 生成 5 秒循环预览。输出位于 `.godot/relics-study/`，含 `review.html`、`models.zip`、`relics.mp4` 和 `checks.csv`。用 `.venv/bin/python -m tools.tracker.cli sync` 同步到项目跟踪系统。

依据 `Item.cs` 与 `TileDrawing.DrawMasterTrophies`，底座从 Tiles_617 提取，浮雕从 Extra_198 的 28 帧中提取。每个模型含固定的 Pedestal 和独立的 Relic，后者按原版 5 秒周期上下移动 4 个源像素。3D 预览为避免穿插，在中位保留 3 个逻辑像素空隙，比原版最低位置略高。检验时要求两个独立连通体，其他批次仍要求单个。运行 `python scripts/voxel_batch/pack_drops.py relics` 将底座、金像、物品图标和原版 43 号粒子的三帧打包。游戏沿用 MoonTrophies 存档字段和底部中心支撑格，正面朝向放置时的玩家。相比原版的 3×4 图格范围，目前只校验支撑格和重复占用的中心格。

按 `TileDrawing.DrawMasterTrophies` 在相机平面上绘制六个加法混合轮廓，2 秒脉动一次，随 5 秒浮动周期改变半径。按 `DrawTiles_EmitParticles` 和 `Dust.UpdateDust` 每秒计算 60 次闪光，亮度取 3D 局部光照网格和日照，视野外暂停生成。使用有深度的粒子分布，未给每个光点再添加动态点光源。用 `T3_RELIC_VIDEO=1 bash scripts/capture-game.sh relic-show tests/placed_relics.gd 1280x720` 验证快捷栏使用、底座、光效和存档，并保存 120 帧画面。

## 第十三批挂墙奖杯

运行 `python scripts/voxel_batch/trophies.py`。用 Item.SetDefaults 的 240 号图集样式提取 29 件首领奖杯和 4 件钓鱼奖杯，每行 36 帧。高尔夫奖杯属于 560 号图集，不在此批。木底板取自同类奖杯共有的木纹颜色，背面贴墙，圆眼、骨角、鱼鳍和书页按不同截面成形。对角衔接处仅填充内部纵深空隙，保留源图轮廓与每个像素的颜色。结果位于 `.godot/trophies-study/`，包含 `models.zip`、`review.html`、`sample.png`、`all.png` 和 `checks.csv`。执行 `.venv/bin/python -m tools.tracker.cli sync` 同步模型记录。

已通过目检的 33 件奖杯用 `python scripts/voxel_batch/pack_drops.py trophies` 打包到 `src/furniture/placed/`。依据 `TileObjectData.Style3x3Wall`、`TileObject.CanPlace` 与 `WorldGen.Check3x3Wall`，以瞄准格为中心检查九格背景墙。3D 中只接受同朝向的竖直木墙、石墙，要求背后有体素，前方九格无体素。奖杯之间按九格排斥，普通家具只检查锚点。镐取下奖杯，锤拆任一支撑墙面或挖掉背衬都会使奖杯掉落一次。新增存档字段 Nx、Ny、Nz 表示墙面法线，旧存档缺少法线时保留原落地位置。

运行 `bash scripts/capture-game.sh mounted1280 tests/placed_trophies.gd 1280x720` 在隔离桌面和临时存档中验证铺墙、四件奖杯、读档与拆取。1280×720、1536×900、1024×768、1440×900 分别测试 +Z、−X、−Z、+X。每次使用不同的输出目录。

## 第十四批 3×3 挂画

运行 `python scripts/voxel_batch/paintings.py`，再用 `.venv/bin/python -m tools.tracker.cli sync` 更新模型状态。可在 `.godot/paintings-study/review.html` 比对原图、正面、侧面及背面，另有 `models.zip`、`sample.png`、`all.png` 和 `checks.csv`。56 幅挂画共 23 种几何形状。画面使用原版图格去除间隔后的像素，按外轮廓和画框类型设计内凹画布、凸起角件、包边和四联画接缝。纵深为 3D 设计值。图集中的骷髅、武器架、航海挂件和太阳饰物另行建模。

运行 `python scripts/voxel_batch/pack_drops.py paintings` 安装已验收的 56 幅挂画。它们与奖杯共用 240 号图集的九格放置检测、墙面法线和拆取逻辑，存档沿用 MoonTrophies 列表，通过物品 ID 区分挂画和奖杯。运行 `T3_PAINTINGS=1 bash scripts/capture-game.sh gallery1280 tests/placed_trophies.gd 1280x720` 验证铺墙、挂画、读档和拆卸，其余三种朝向按上一节切换分辨率。

## 第十五批异形墙饰

运行 `python scripts/voxel_batch/wall_decor.py` 生成 12 件装饰，输出目录为 `.godot/wall-decor-study/`，含 `review.html`、`all.png`、`models.zip` 和 `checks.csv`。用 `.venv/bin/python -m tools.tracker.cli sync` 登记。原版 Item.SetDefaults 对应 240 号图集的样式 16–17、41–49、92。与前两批合计覆盖 0–100。骷髅区分铁链、头骨和骨架，工具架分开处理横梁和金属件，救生圈保留内孔和外绳，舵轮凸出轮毂，锚绳绕过锚身。厚度和背面依据正面轮廓设计。工具与武器架为原版装饰图案。本批已经通过目检。

三批共用 `trophies.build_wall_art` 导出与渲染流程。运行 `python -m unittest discover -s scripts/voxel_batch` 验证样式无重复、原图像素投影、贴墙深度和镂空轮廓。

运行 `python scripts/voxel_batch/pack_drops.py wall-decor` 安装 12 件墙饰。运行 `T3_WALL_DECOR=1 bash scripts/capture-game.sh decor1280 tests/placed_trophies.gd 1280x720` 在隔离桌面验证快捷栏、存档、镐取、锤拆和背衬移除。支持的另外三个朝向见第十三批。原版 240 号图集的工具架是静态装饰，交互式武器架使用独立的 471 号图格与 TEWeaponsRack。

## 第十六批矩形墙饰

运行 `python scripts/voxel_batch/rectangular_art.py`，输出到 `.godot/rectangular-art-study/`。用 `.venv/bin/python -m tools.tracker.cli sync` 更新模型记录。打开 `review.html` 查看原图和四个角度，`models.zip` 包含所有外观，另有 `all.png`、`sample.png` 和 `checks.csv`。这批已通过目检。

按照 Item.SetDefaults、TileObjectData 和 WorldGen 的掉落映射，245 号图集按列切出 32 幅 2×3 竖画，246 号图集按行切出 37 幅 3×2 横画及挂饰。保留图格透明边，去掉每格的两像素间隔。奇异植株 5247 的随机外观对应样式 15–18。基础模型沿用物品 ID，另三款文件的后缀为 -16、-17、-18，在清单标为 stage 2，仅登记一次物品。游戏沿用原版的放置原点，2×3 以左列中格为原点，3×2 以上行中格为原点。

卷轴端头、画框、椭圆边和冬青枝叶按轮廓单独成形。4728 与 5530 的非全透明像素使用 RGBA 顶点色和混合材质。4728 的画框下有三处独立滴痕，校验时要求四个连通体，其余仍要求一个。运行 `python -m unittest discover -s scripts/voxel_batch` 验证完整投影、透明度和变体数量。

运行 `python scripts/voxel_batch/pack_drops.py rectangles` 打包 66 个 Godot 资源。奇异植株的三个附加模型内嵌在同一资源中。按 TileObjectData 的 RandomStyleRange 和 TileObject 的随机选择，放置检查通过后均匀抽取 0–3，映射到样式 15–18。用 MoonTrophies 的可选 Variant 字段存档，旧记录默认为 0。拆取仍掉落 5247，重新放置再抽。3D 使用面向墙时的右向和世界上向展开六格，保留完整透明边和原版原点。

运行 `T3_RECT_ART=1 T3_CAPTURE_SIZE=1536x900 bash scripts/capture-game.sh rect1536 tests/placed_trophies.gd 1536x900`，隔离环境为同框展示自动取下并重放重复款，检查存读档后每个位置的样式不变。其他三种分辨率使用混合墙饰，按第十三批选择朝向。截图脚本显式设置无边框视口，防止窗口管理器截短宽度。

## 第十七批 6×4 大幅墙饰

运行 `python scripts/voxel_batch/large_art.py`，然后用跟踪系统的 tracker_sync_repo 刷新。样品位于 `.godot/large-art-study/`，含 `review.html`、`sample.png`、`all.png`、`models.zip` 和 `checks.csv`。已通过目检。

按 WorldGen.Place6x4Wall 的 27 行换列规则从 242 号图集拆出 75 幅，物品映射来自 Item.SetDefaults 和 Check6x4Wall。每幅保留 48×32 个逻辑像素及原版透明度。画框分层处理包角、横杆与内沿，兽皮突出头部和肩部，化石和石板采用浮雕，藏宝图增加折痕。厚度和背面为三维设计值。原版原点为左上角向右两格、向下两格。运行 `python -m unittest discover -s scripts/voxel_batch` 验证换列、样式、轮廓和颜色。

运行 `python scripts/voxel_batch/pack_drops.py large-art` 安装 75 件大幅墙饰。以瞄准格为原点，面向墙时向左两格、向右三格、向上两格、向下一格。与其他挂画共用逐格墙面、前方空间、拆取和存读档逻辑。运行 `T3_LARGE_ART=1 T3_CAPTURE_SIZE=1536x900 bash scripts/capture-game.sh wide1536 tests/placed_trophies.gd 1536x900`，验证四件 6×4 墙饰紧邻挂放，读档后分别用镐、锤和背衬移除测试。其他分辨率和朝向见第十三批。

## 第十八批地下墓穴、宝石锁与大宝石

运行 `python scripts/voxel_batch/special_walls.py`，通过 tracker_sync_repo 或 `.venv/bin/python -m tools.tracker.cli sync` 登记。输出位于 `.godot/special-walls-study/`，包含 `review.html`、`all.png`、`sample.png`、`models.zip`、`checks.csv`。运行 `python scripts/voxel_batch/pack_drops.py special-walls` 安装 15 件物品、30 个模型。Stage 1 为物品主模型，Stage 2 为样式或状态，避免在物品表重复登记。

- 地下墓穴 1417 对应 Tiles_241 的 4×3 墙饰。Item.SetDefaults 使用样式 0，DungeonGlobalPaintings 生成时从 9 个样式中选择。三种边框分别有两种朝向和垂臂姿势，颅骨、骨架与石质外框单独处理深度。
- 宝石锁 3644–3650 对应 Tiles_440。依据 Player 和 WorldGen 的映射，横向七列分别使用 1526、1524、1525、1523、1522、1527、3643，纵向两行分别为空槽和已嵌入。文件后缀 -gem 表示已嵌入。锁体与宝石的分界取自两帧实际像素差。右键命中墙面任一锁格，插入时从主背包消耗同色大宝石，拔出时在锁前掉落。原版 TripWire 的 3×3 映射到墙前平行的九个空气格，沿用项目单色电路，所有接触点共用一次遍历。拆除返还锁和宝石，不发送脉冲。沿用 Variant 存储锁状态和墓穴样式。尚未增加地牢生成或联机客户端操作。
- 独立大宝石使用原版物品图标，两侧围绕中心面展开，宝石锁的镶嵌模型共用七种切面规则。深度和背面为三维设计值。运行 `python -m unittest discover -s scripts/voxel_batch` 检查各状态、原图像素、贴墙面与独立宝石轴心。

## 第十九批悬挂装饰旗

运行 `python scripts/voxel_batch/banners.py` 生成 `.godot/banners-study/` 下的 review.html、all.png、sample.png、models.zip 和 checks.csv，再运行 `.venv/bin/python -m tools.tracker.cli sync`。运行 `python scripts/voxel_batch/pack_drops.py banners` 安装 22 个装饰旗模型。

按 Item.SetDefaults 和 TileObjectData 91 的样式 0–21，取原版 1×3 格旗帜，每格裁 16×16 并去掉 2 像素间隙。旗杆居中，顶部位于模型局部 Y=24。两面同步起伏，褶皱转弯处增加重叠以避免顶点单点接触。杆径、布厚、背面和弯曲程度为三维设计值。按顶格定位，向下保留三格。实心块、半砖和上表面斜坡保留实体底面。平台按 BlockPalette 的实际形状抬高悬挂点，三维旗面沿世界 X 轴展开。保存沿用家具坐标。拆掉支撑或用镐直接拆旗均掉落一面。

风速取 WorldEvents.WindSpeedCurrent。按 TileDrawing.GetWindCycle 和 DrawMultiTileVinesInWind 使用共享周期，0.08 到 0.18 逐渐增加幅度。顶点着色器将原版分格转角连续插值到布面，避免出现接缝。原版 WorldGen.InAPlaceWithWind 映射到项目 Surface 层与三个格子，任意水平侧的背景墙或格心液体都会挡风。不含玩家经过时的 WindGrid 扰动、特殊世界反转和怪物旗增益。

## 第二十批生物旗

运行 `python scripts/voxel_batch/creature_banners.py` 与 `.venv/bin/python -m tools.tracker.cli sync`。对应 Item.SetDefaults 1615–1701，共 87 件，Tiles_91 样式 22–108。根据每行连通像素段独立处理圆弧、分叉、触须和末端，保留原图透明间隔。深度和背面为三维设计，原图顶部空白也予以保留。输出在 `.godot/creature-banners-study/`，可通过 review.html 对照原图和四个视角。运行 `python scripts/voxel_batch/pack_drops.py creature-banners` 安装。运行 `python scripts/voxel_batch/banner_catalog.py` 从 NPCID、ItemID 和 BannerSystem 生成旗帜映射、计数例外和门槛，并复制 HUD 原版增益图标。

世界存档 BannerKills 和 BannerClaims 按旗帜物品分别记录击杀和未领数量。旧档只保留既有计数，不追发。门槛取自 ItemID.Sets.KillsToBanner，排除 NPC.ExcludedFromDeathTally 的对象。击杀达到整倍数时广播消息，最多积存 9999 面。背包中点击旗帜切换到列表，再点切换网格，选中后左右键均可领取，长按加速。主机处理共享库存，客户端加入时读取快照，领取响应回到光标，关闭背包后改为收进背包，剩余掉在脚边。

场景扫描沿用 SceneMetrics 的 169×124 格，水平 X、Z 两轴各向两侧扩展 84 格。以角色所在格为中心，旗面任意格进入范围即生效，同族不叠加。经典难度造成伤害乘 1.5，受到接触和已关联敌弹伤害乘 0.75，专家和大师分别乘 2 和 0.5，防御前截断。事件怪物的项目编号由生成器转换为对应的原版 NPC 编号。没有来源信息的弹幕不推断归属。

## 第二十一批生物旗

运行 `python scripts/voxel_batch/creature_banners_2.py` 生成物品 2897–2994 共 98 面旗，样式 109–206。按 TileObjectData 91 的 111 列限制换行，第二行从黑史莱姆旗开始。输出位于 `.godot/creature-banners-2-study/`，包含原图和多视角 review.html、all.png、sample.png、models.zip 和 checks.csv。运行 `.venv/bin/python -m tools.tracker.cli sync` 登记。运行 `python scripts/voxel_batch/pack_drops.py creature-banners-2` 安装。这两批共 185 面，原版索引 94、181、182 没有对应 NPC，保留模型和放置能力。

## 第二十二批生物旗

运行 `python scripts/voxel_batch/creature_banners_3.py` 生成剩余 107 件，物品编号段取自 BannerSystem.BannerToItem，样式 207–310、313–315，按 SceneMetrics 跳过 311 和 312。结果位于 `.godot/creature-banners-3-study/`，运行 `.venv/bin/python -m tools.tracker.cli sync` 登记。使用 `python scripts/voxel_batch/pack_drops.py creature-banners-3` 安装。三批共 292 面，原版 194、200 与前述 94、181、182 一样没有独立的击杀对象。撒旦军队 3837–3846 使用 ItemID.BannerEffect.Reduced 的 0.2 强度，经典造成伤害乘 1.1，专家及大师乘 1.2。减伤分量按单精度计算，专家和大师乘 1 / 1.2，经典乘 (1 + 1 / 1.2) / 2。场景内没有来源信息的弹幕无法匹配，平台和风摆的三维差异同第十九批。

## 第二十三批钓鱼宝匣

运行 `python scripts/voxel_batch/crates.py`。依据原版 WorldGen 的 376 号方块掉落顺序生成 26 个样式，按 TileObjectData 的 16、18 像素分行，剔除间隔后逐像素还原正面。13 组几何轮廓按主题制作框板、斜撑、角饰、积雪和舷窗，侧面和箱盖由正面配色推演。预览和检查报告在 `.godot/crates-study/`。

运行 `python scripts/voxel_batch/pack_drops.py crates` 安装。快捷栏使用放置，挖掘可回收。原版 2×2 在深度方向扩为两格，底部四格需要实体块、平台或宝匣支撑。移除支撑会连带掉落。顶部使用双向薄碰撞体，尚未实现单向穿越、其他桌面承托、熔岩破坏及专用联机同步。背包右键木匣和金匣沿用简化奖励，其余开匣掉落表待补。

## 第二十四批储物箱

运行 `python scripts/voxel_batch/chests.py`。按 WorldGen.GetItemDrop_Chests 读取 21 和 467 号方块，去重上锁变体并跳过已有模型的 9 款。按 TileDrawing 的 38 像素帧距生成关闭、半开、打开三套独立模型。原版正面保留透明度，箱盖深度、内腔和背面由轮廓推演。玻璃箱打开时的悬空高光使用四分之一像素连接。打开 `.godot/chests-study/review.html` 比较 70 款的状态与角度，`chests.zip` 按物品分目录。运行 `.venv/bin/python -m tools.tracker.cli sync` 登记通过全部三态检查的物品。

使用 `python scripts/voxel_batch/pack_drops.py chests` 将每款的三帧和图标封装到一个原生资源中。70 款均已有物品定义，跳过模型扫描时的兜底注册，避免与稍后加载的物品表冲突。

原版 2×2 沿 Z 轴扩展为 2 格，底部四格需平整实体或平台，不能叠放。右键瞄准目标或按 E 使用附近箱子，E 或 Esc 关闭。沿用项目 4.5 世界单位的交互距离，走远也会关闭。Chest.UpdateChestFrames 以 60 Hz 在 0 到 10 刻间计数，中间 9 刻用半开帧，反向操作从当前进度继续。箱子使用已有 PlacedChest、40 格面板和 ChestKey 存档字段，保留物品词缀。旧箱型沿用原场景。已有联机互斥锁，跨端箱体、开合和物品同步待补。无新上锁变体。

验证命令为 `python specified_godot.py test --test-path tests/gdunit/test_storage_chests.gd` 和 `T3_CAPTURE_SIZE=1280x720 T3_LID_PREVIEW=1 bash scripts/capture-game.sh storage-detail tests/placed_storage.gd 1280x720`。后者在隔离显示器中输出摆放、储物界面和三帧近景，并核对重新加载后的坐标、数量和词缀。

## 第二十五批机关箱

运行 `python scripts/voxel_batch/chests.py --trapped`，由 WorldGen.GetItemDrop_FakeChests 和 ItemID 取得 441、468 号方块的 76 个有效样式，跳过无掉落的样式。使用机关箱自身的三帧图集，包括触发后的红色机关细节。五帧存在局部非均匀 2×2 色块，按最近邻采样并核对透明遮罩。雪箱末帧含 6 个离散雪粒，体积和封闭性分别核验。打开 `.godot/trapped-study/review.html` 切换视角和状态，或查阅 `trapped.zip` 中的 228 个模型。此批尚未接入游戏，接入时应走机关触发路径，不共享普通箱子的储物逻辑。

## 第二十六批门扇

运行 `python scripts/voxel_batch/doors.py`。从 WorldGen.GetDoorItem 按样式读取 67 款，跳过已有基础木门和没有物品掉落的样式 11。按 TileObjectData 和 WorldGen.OpenDoor 每 36 种样式换列，以 11 号图集向右开的门扇作正面，以 10 号图集第一种闭合帧作侧面。去除 2 像素间隔，保留完整 24 像素高度，原点位于图格底边中心。每格 8 个逻辑像素。

两张原图约束正面、侧面的轮廓与配色。门板内部的凹凸深度由边框、横档和把手分区推演，背面沿用正面色。玻璃门和办公室门的悬空反光用四分之一像素薄接缝连接。仙人掌门与蒸汽朋克门的环形把手沿高度细分以保留开孔。每款为一个连通网格。

使用 `python scripts/voxel_batch/pack_drops.py doors` 安装。67 款复用既有物品定义、家具存档和 IsOpen 字段。原版门关闭时侧视占 1×3，开启时占 2×3。三维中以所选格为底部铰链，铰链列下方和上方需实心支撑，门扇宽度延伸至 +X 的一格，高三格。右键瞄准切换 90°，打开时沿 +Z，门扇和盒形碰撞体同步旋转。房屋检测仍按闭合的 2×3 边界封闭。可用镐回收，挖掉支撑时连带掉落。当前固定朝向，不含玩家朝向选边、自动开门、线路、角色防夹和专用联机同步。旧木门保留原场景。

使用 `python specified_godot.py test --test-path tests/gdunit/test_doors.gd` 逐款验证，使用 `T3_CAPTURE_SIZE=1280x720 bash scripts/capture-game.sh doors1280 tests/placed_doors.gd 1280x720` 在隔离显示器中检查放置、阻挡、实际碰撞射线及重新载入后的铰链位置。

在 `.godot/doors-study/review.html` 中悬停查看并列的开、关原图，切换四个视角检查门板。三种分辨率下分别检查正面和侧面轮廓。检查表为 `checks.csv`，模型压缩包为 `models.zip`。运行 `.venv/bin/python -m tools.tracker.cli sync` 同步管理系统。

## 第二十七批梳妆台

运行 `python scripts/voxel_batch/dressers.py`。由 WorldGen.GetItemDrop_Dressers 读取 88 号方块样式 16–64，跳过 interiors.py 已接入的前 16 款。按 TileObjectData 的 StyleWrapLimitVisualOverride 每 37 种样式换行，剔除图块间距后保持 24×16 逻辑像素。用抽屉式、柜门式、偏置柜体、异形柜体四组规则推演进深、台面、把手、接缝及柜脚。正面逐像素核验，侧背面为推演。

`.godot/dressers-study/review.html` 提供原图与四视角，`models.zip` 为 49 款预览，`checks.csv` 记录三种分辨率下的轮廓和网格检查。执行 `python scripts/voxel_batch/pack_drops.py dressers` 打包新增 49 款。全部 65 款以底行中心为放置点，朝向固定，宽 3、高 2、深 1，需要三格支撑。右键上排打开独立 40 格储物，下排预览和修改上衣、内衬、裤子、鞋子、眼睛、皮肤六色。旧存档的装饰梳妆台在读取时原位转换，沿用箱子存档结构。换装面板布局适配本项目，未实现服装款式、语音和多人同步。

## 第二十八批钢琴

运行 `python scripts/voxel_batch/pianos.py`。从 WorldGen.GetItemDrop_Pianos 读取 87 号方块的玻璃钢琴（样式 8）及样式 21–64。立式、单柱式、展翼式、矮柜式分别处理琴身、键盘、谱架和踏板，侧背进深为推演。玻璃高光用四分之一像素厚的连接面固定。与已接入的 20 款合计覆盖 65 种样式。

在 `.godot/pianos-study/review.html` 搜索物品编号、按类型筛选、切换四个视角对照原图。模型和检查结果为同目录的 `models.zip`、`checks.csv`。执行 `python scripts/voxel_batch/pack_drops.py pianos` 打包 45 款。全部 65 款按 87 号方块校验 3×2 占位（深一格、正面固定），可站立、回收、存档。云钢琴保留底部两行透明像素。原版无弹奏操作，放置、拆除使用现有音效。执行 `.venv/bin/python -m tools.tracker.cli sync` 同步管理系统。

## 第二十九批家具系列

执行 `python scripts/model_pipeline/reference.py` 从本地 Item.cs 的默认分支导出 6195 条建模信息到 `.godot/art-all/items.json`。以仓库提供的源码和图集为准，`vanilla-source/decompiled/Terraria/Main.cs` 的 versionNumber 为 v1.4.6.2。程序只提取外观相关字段，不能用来同步玩法数值。没有独立物品图的 62 个机关箱编号和 28 个废弃编号分别核对。

执行 `python scripts/voxel_batch/furniture_sets.py` 后查看 `.godot/furniture-sets-study/{tables,beds,baths,fixtures}/review.html` 和 checks.csv。107 款桌椅、104 款床和沙发、103 款浴缸和书架、109 款工作台、钟、水槽及马桶共 423 款。按 TileDrawing 逐图集换页，玻璃高光和悬空镶件在背面用窄连接，三张非完整像素网格的图取 2×2 中的主色。运行 `python scripts/voxel_batch/pack_drops.py sets` 打包，所有批次运行 `.venv/bin/python -m tools.tracker.cli sync` 同步。

放置沿 X 轴横向展开，地面锚点沿用存档坐标，偶数宽向右多占一格。桌、工作台、书架和钢琴有可站立的顶面。现有存档里的家具位置不动，更新前不检查邻格的存档可能有重叠。模型厚度、背面、朝向为三维推演。此批不含睡眠、坐下或多人放置同步。模型资源目录中对应既有方块或电路定义的条目（`Blocks.BlockIdFromItem` 已映射的平台与 `DontStarveShaderItem`、`Blocks.BlockIdFromItem` 的 `GoldenPlatform`，以及 `WiringSystem.IsWiringDeviceItem` 的机关装置）保留原版放置、锤击和电路交互路径，不注册进通用 `PlacedHouseItem` 模型表；对应 `.res` 仍保留为离线原版资源索引供核对。

## 第三十批灯具系列

执行 `python scripts/voxel_batch/light_sets.py` 生成其余 262 款可开关灯具的亮、灭两套模型（117 款悬挂吊灯与灯笼、145 款落地灯、烛台与蜡烛），输出到 `.godot/lighting-sets-study/{hanging,standing}/{on,off}/`。通体变化的半透明灯具（如雪蜡烛、水母蜡烛）按亮度中位数保留深色描边不自发光，玻璃吊灯熄灭帧保留半透明灯罩。运行 `python scripts/voxel_batch/light_sets.py install` 打包并安装到 `src/furniture/placed/`，复用第六批的双态开关、电路脉冲、点光源色值和存档字段；补充识别 `OilRagSconse`、`StarinaBottle`、`Jackelier`、`TikiTorch`、`MartianLamppost` 与 `DiablostLamp` 的照明/悬挂判定及黑曜石系列脉动光色。运行 `.venv/bin/python -m tools.tracker.cli sync` 同步管理系统。

## 第三十一批墓碑与篝火

- 运行 `python scripts/voxel_batch/tombstones.py` 生成 85 号图集全部 11 款墓碑，输出到 `.godot/tombstones-study/`（含 `review.html`、`sample.png`、`all.png`、`models.zip` 与 `checks.csv`）。按款式独立塑形：拱顶斜角石碑与基座、木牌立柱与前挂木板、立体十字架、台座墓碑、凯尔特雕饰碑、四棱锥石质方尖碑（纵深随四面收窄）、金质展翼天使像、台阶碑与旋转球顶骨灰坛碑。
- 运行 `python scripts/voxel_batch/campfires.py` 生成 215 号图集全部 16 款篝火的亮、灭双态共 32 个模型，输出到 `.godot/campfires-study/{on,off}/`。底座按圆形火塘塑形并避开侧面的深色描边像素，火焰按分层立体火芯塑形并分离 `Flame` 自发光材质，保留原版第 0 帧火星与 `TileLightScanner.cs` 光色。暂保留在预览阶段待目检验收。

## 第三十二至三十七批 · 全量物品 3D 建模收尾

- **第三十二批 (`ART-F32`)**：将已验收的 65 款金属锭/药水（`auto-study`）、76 款三态机关箱（`trapped-study`，使用 `trapped_ajar`/`trapped_open` 独立元数据避免误入普通储物箱）及 `scripts/voxel_batch/torches.py` 塑形的 24 款火把接入游戏。
- **第三十三至三十七批 (`ART-F33`–`ART-F37`)**：通过 `scripts/voxel_batch/catalog_sculptor.py` 与 `scripts/voxel_batch/pack_voxels.gd.txt` 按 11 类几何原型（切角方块、嵌框墙面、搁板平台、菱形开刃刀剑、圆柱柄工具、枪械/弓弩、晶顶法杖、圆顶头盔、立体胸甲/羽翼、双腿护胫/战靴、旋转体容器、精装法典与距离场圆润有机体）完成全部剩余 3,377 件物品（1,013 可放置物与墙体 + 488 武器工具 + 666 穿戴与翅膀 + 320 药水/法典/弹药/生物与鱼类 + 890 饰品/坐骑/宠物/召唤物与杂项）的 3D 掉落物建模与打包。每批均导出 Godot 多视角样片图核验，全量 6,195 条目中 6,020 项 `integrated_3d` + 173 项 `voxel_mapped` 覆盖全部 6,193 个有贴图的原版物品（仅 2 个无贴图废弃占位编号 `Fake_newchest1`/`Fake_newchest2` 留空）。

## 第三十八批喷泉（Tiles_207）

运行 `python scripts/voxel_batch/fountains.py` 从原版 207 号图集生成全部 10 款喷泉的开启与关闭双态（共 20 个模型），输出到 `.godot/fountains-study/{on,off}/`，包含四视角交互对照页 `review.html`、`sample.png`、`all.png`、`models.zip` 与 `checks.csv`。底层石盆与台座按圆形阶梯水池塑形，顶部雕饰与水柱分层塑形并避开深色描边像素；绿洲喷泉开启帧保留原版飞溅水滴（2 个连通体）。运行 `python scripts/voxel_batch/fountains.py install` 打包安装到 `src/furniture/placed/`，接入 `2×4` 落地占地、右键与电路开关切换及存档保留（水体换色渲染待后续补齐）。

## 第三十九批盆栽与吊盆（Tiles_547 / 548 / 591）

运行 `python scripts/voxel_batch/potted_plants.py` 从原版 547（5 款盆栽树）、548（9 款盆栽棕榈/竹/熔岩植物）与 591（9 款悬挂草药吊盆）图集生成全部 23 款植物装饰模型，输出到 `.godot/potted-plants-study/`。运行 `python scripts/voxel_batch/potted_plants.py install` 安装到 `src/furniture/placed/`，14 款落地盆栽接入 `2×5`/`3×6` 占地与防重叠，9 款悬挂吊盆使用 `ceiling_hang` 贴顶悬挂。

## 第四十批餐具、种植盆与魂瓶（Tiles_13 / 103 / 380 / 572）

运行 `python scripts/voxel_batch/tableware_planters.py` 从原版 13（9 款瓶杯花瓶）、103（4 款碗碟）、380（8 款种植盆）与 572（6 款悬挂魂瓶）图集生成全部 27 款模型，输出到 `.godot/tableware-planters-study/`。运行 `python scripts/voxel_batch/tableware_planters.py install` 安装到 `src/furniture/placed/`，21 款落地餐具与种植盆接入 `1×1`/`2×1` 占地，6 款魂瓶使用 `ceiling_hang` 贴顶悬挂。

## 第四十一批机关电路、高尔夫旗与贝壳（Tiles_135 / 137 / 144 / 420 / 423 / 493 / 324）

运行 `python scripts/voxel_batch/mechanisms_props.py` 生成 43 款模型，输出到 `.godot/mechanisms-props-study/`。运行 `python scripts/voxel_batch/mechanisms_props.py install` 将 42 款接入 `src/furniture/placed/`（`DartTrap` 保留原有 `WiringSystem` 独立电路装置路径不覆盖），接入 `1×1`/`1×2` 落地占地与存档。

## 第四十二批制作站与增益台（34 款经典工作站）

运行 `python scripts/voxel_batch/crafting_stations.py` 从原版各放置图集生成 34 款核心制作站与增益台（含工匠作坊、炼金台、附魔桌、水晶球、锯木机、织布机、地狱熔炉、铅砧、提炼机、叶绿提炼机、自动锤、天磨、玻璃窑、蜂巢分配器、冰雪机、利器站、弹药箱、蛋糕块等），输出到 `.godot/crafting-stations-study/`。运行 `python scripts/voxel_batch/crafting_stations.py install` 安装到 `src/furniture/placed/`，接入对应 `3×3`/`3×2`/`2×2`/`2×1` 落地占地与存档。

## 第四十三批平台系列（Tiles_19 其余 69 款）

运行 `python scripts/voxel_batch/platforms.py` 生成除已有木平台外的全部 69 款平台，输出到 `.godot/platforms-study/`。运行 `python scripts/voxel_batch/platforms.py install` 安装到 `src/furniture/placed/`，接入 `1×1` 占地、顶部可站立碰撞体与存档。

## 第四十四批鱼缸、昆虫瓶与小型生态箱（50 款）

运行 `python scripts/voxel_batch/critter_jars_terrariums.py` 从原版图集生成 27 款 2×2 鱼缸/蝴蝶瓶/蜻蜓瓶/仙灵瓶/水母瓶与 23 款 3×2 小型动物生态箱，输出到 `.godot/critter-jars-study/`。运行 `python scripts/voxel_batch/critter_jars_terrariums.py install` 安装到 `src/furniture/placed/`，接入 `2×2`/`3×2` 占地与存档。

## 第四十五批大型动物生态箱（41 款 6×3）

运行 `python scripts/voxel_batch/large_terrariums.py` 从原版各 6×3 动物笼图集生成全部 41 款大型生态箱，输出到 `.godot/large-terrariums-study/`。运行 `python scripts/voxel_batch/large_terrariums.py install` 安装到 `src/furniture/placed/`，接入 `6×3` 占地与存档。

## 第四十六批天塔柱、祭坛复制体、奖杯与地标装饰（29 款）

运行 `python scripts/voxel_batch/monuments_pylons.py` 生成 12 款天界与环境天塔柱、6 款祭坛与复制体、3 款高尔夫奖杯、6 款水晶与熔岩盆栽以及 2 款野餐桌，输出到 `.godot/monuments-pylons-study/`（保留原有 `src/pylons/` 传送晶塔与 `PlacedStation` 困难模式工作站不覆盖）。运行 `python scripts/voxel_batch/monuments_pylons.py install` 安装到 `src/furniture/placed/`，接入对应占地与存档。

## 第四十七批经典家居、灯具、烟花与派对装置（30 款）

运行 `python scripts/voxel_batch/classic_props.py` 生成猪猪存钱罐、保险箱、王座、礼物盒、陶盆、木牌、路灯、全圆形南瓜灯、中式灯笼、骷髅灯笼、迪斯科球、铂金烛台/蜡烛、水蜡烛、红蓝绿彩灯、雪球发射器、泡泡机、四色烟花火箭、修复生命水晶、向日葵、进/出水泵与三色系绳气球共 30 款经典摆件，输出到 `.godot/classic-props-study/`。运行 `python scripts/voxel_batch/classic_props.py install` 安装到 `src/furniture/placed/`，接入对应落地占地与 `ceiling_hang` 贴顶悬挂（中式灯笼、迪斯科球）。

## 第四十八批壁炉、虫瓶、庭院派对与奇观摆件（45 款）

运行 `python scripts/voxel_batch/specialty_decor.py` 生成壁炉、烟囱、虚空保险库、附魔日晷/月晷、训练假人、架子鼓、帽架、巴斯特雕像、便携窑炉、瓶中船、熔岩鱼缸、四款悬挂荧光虫瓶、熔岩灯、等离子灯、和平/暗影蜡烛、悬吊火盆、神灯、庭院/派对装饰及蘑菇/巨石雕像、TNT 桶等 45 款特色摆件，输出到 `.godot/specialty-decor-study/`。运行 `python scripts/voxel_batch/specialty_decor.py install` 安装到 `src/furniture/placed/`，接入 39 款落地占地与 6 款 `ceiling_hang` 贴顶悬挂。

## 第四十九批巨石、团队平台、电路机关与 1.4.5 地标（42 款）

运行 `python scripts/voxel_batch/boulders_wiring_landmarks.py` 生成全部 8 款全圆形巨石、6 款团队平台、15 款逻辑门灯/加权压力板/机关陷阱（保留 `Switch`/`DartTrap`/`Teleporter` 原有电路路径）、以及巨型提基、卷须熔岩盆栽、方向标牌、蜂巢、滚球仙人掌、武器架、物品框、收音机、死亡细胞展示瓶、岩石巨人头等 13 款地标，输出到 `.godot/boulders-wiring-study/`。运行 `python scripts/voxel_batch/boulders_wiring_landmarks.py install` 安装到 `src/furniture/placed/`，接入全部 42 款落地占地与团队平台顶部可站立碰撞。

## 第五十批收官：圣诞树、特殊大炮与剩余静态可放置物（12 款）

运行 `python scripts/voxel_batch/final_placeables.py` 生成圣诞树（4×8 全圆锥立体树）、水平圆柱炮身兔兔炮/彩纸炮/传送枪站、活板门、高门、珊瑚、水晶碎块、蚁狮卵、加农炮弹及两款臭虫阻挡器共 12 款最后剩余的静态可放置物，输出到 `.godot/final-placeables-study/`。运行 `python scripts/voxel_batch/final_placeables.py install` 安装到 `src/furniture/placed/`，接入全部 12 款落地占地与存档，至此全库 2,655 款静态精雕放置物与 3,792 款 3D 掉落物（覆盖全部 6,193/6,193 有贴图原版物品）建模收官。

## Boss 3D 模型（第一、二、三批）

运行 `python scripts/voxel_batch/bosses_batch1.py`、`python scripts/voxel_batch/bosses_batch2.py` 与 `python scripts/voxel_batch/bosses_batch3.py` 由原版 NPC 帧雕刻 38 款 Boss、阶段、蠕虫节段、事件首领与天界柱体素模型，预览分别输出在 `.godot/bosses-batch1/`、`.godot/bosses-batch2/` 与 `.godot/bosses-batch3/`（第三批附交互审阅页 `review.html`）。运行 `specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_bosses.gd -- <src_dir>` 将对应批次 GLB 打包为 `src/entities/bosses/models/*.scn`。

`BossModel3D` 为程序化 Boss 挂载 3D 模型，保留原 2D 精灵节点供缩放与显隐动画钩子同步，同时压制其公告板网格；Plantera 按阶段切换到 `_P2` 模型；`DarkMageT3` 与 `OgreT3` 复用 `DarkMage.scn` / `Ogre.scn`；四大天界柱在护盾光环内缓慢自转与浮沉；`Betsy` 与 `PirateShip` 在挂载 3D 模型后隐藏冗余 2D 翅膀/帆布公告板；`Pumpking` 与 `MartianSaucer` 分别挂载动态挥舞的 `PumpkingBlade` 双镰与自转核心 `MartianSaucerCore`。毁灭者的 80 节身体与尾节沿轨迹切线逐节朝向，头颅模型随头部速度转向；魔像独立头与双拳部件挂接 `GolemHead.scn` / `GolemFistLeft.scn` / `GolemFistRight.scn`；机械骷髅王四臂、克苏鲁之脑爬行者、火星飞碟炮塔/火炮、飞翔荷兰人舰炮、永恒水晶与撒旦军队传送门亦在各自生成点挂载 3D 模型并压制冗余 2D 网格。使用 `T3_CAPTURE_SIZE=1536x900 bash scripts/capture-game.sh bosses3d tests/bosses_3d_showcase.gd 1536x900`、`T3_CAPTURE_SIZE=1536x900 bash scripts/capture-game.sh bosses_b3 tests/bosses_batch3_showcase.gd 1536x900`、`bash scripts/capture-game.sh town_v2_batch_a_1536 tests/town_npcs_v2_and_batch_a_showcase.gd 1536x900` 及另外两种分辨率复核表现。旧场景 Boss（克苏鲁之眼、史莱姆王、骷髅王、血肉墙、月亮领主）继续使用 `resources/model/` 中的既有 GLB。

## 城镇 NPC v2（36 个高精度重制）与 Batch A 部件管线

- **高精体素框架**：`scripts/voxel_batch/town_npc_rig.py` 提供 `0.041m`（原 `0.082m` 的 2× 细化）分件体素建模器，支持 4 阶色阶渐变、1 体素服装/绳索/饰品立体浮雕与烘焙体素角点 AO，且保留 `ArmL`/`ArmR`/`LegL`/`LegR` 行走关节与贴地 `Y = 0`。
- **全部 36 个城镇 NPC（29 常驻 + 7 待解救）**：`blender -b --python-exit-code 1 -P scripts/voxel_batch/town_npcs_v2.py` 输出至 `.godot/town-npcs-v2/`，再经 `specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_npcs.gd -- .godot/town-npcs-v2` 打包至 `src/entities/npcs/models/*.scn`（`town_npc` 36/36、`town_pet` 11/11 全覆盖）。
- **Batch A Boss 部件与撒旦军队结构（14 个）**：`scripts/voxel_batch/batch_a_bound_and_parts.py` 生成并经 `pack_bosses.gd` 打包至 `src/entities/bosses/models/*.scn`（`boss_part` 18/18 全覆盖）。
- **Batch B 经典小动物（32 个，已打包接入）**：`scripts/voxel_batch/critters_batch1.py` 以 `0.026m` 精致微缩体素尺度生成 32 种经典小动物至 `.godot/batch-b-critters/`，经 `specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_critters.gd -- .godot/batch-b-critters` 打包为 `src/entities/critters/models/*.scn`；`AmbientCritter`、`GraveyardCritter` 与 `StatueCritter` 统一按 `TypeId` 自动挂载 3D 模型并压制原 2D 公告板网格，驱动地面跳跃拉伸与飞行悬停摆动，通过 `tests/gdunit/test_critters_3d.gd`、`test_statues.gd` 及三分辨率实景展示验证。
- **Batch C1 特色/水生/蜻蜓/热带鸟/仙灵/特殊小动物（34 个，已打包接入）**：`scripts/voxel_batch/critters_batch2.py` 生成 34 种小动物至 `.godot/batch-c1-critters/` 并经 `pack_critters.gd` 打包至 `src/entities/critters/models/*.scn`，已完成 `test_critters_3d.gd` 扩展回归与三分辨率游戏内实景展示验证（`critter` 达 66/99）。
- **Batch C2 最终 33 种金/宝石/姿态变体小动物（33 个，已打包接入）**：`scripts/voxel_batch/critters_batch3.py` 生成 5 款步行/飞行/拟态变体、14 款金属质感金小动物及 14 款晶面宝石兔/松鼠并经 `pack_critters.gd` 打包至 `src/entities/critters/models/*.scn`，已完成 99/99 小动物全覆盖测试（`test_critters_3d.gd`）与三分辨率实景展示验收。
- **Batch D1 史莱姆与恶魔眼敌怪家族（39 个，已打包接入）**：`scripts/voxel_batch/enemies_batch1.py` 生成 29 款史莱姆/凝胶系敌怪与 10 款恶魔眼家族，经 `scripts/voxel_batch/pack_enemies.gd` 打包至 `src/entities/enemies/models/*.scn`；新增通用 `src/entities/enemies/EnemyModel3D.cs` 接入 `Enemy.cs` 与 `QueenSlimeMinion.cs`，自动挂载 3D 敌怪模型并驱动转向、史莱姆弹性跳跃、浮空悬停与四肢步态，通过 `tests/gdunit/test_enemies_3d.gd` 与三分辨率游戏内实景展示验收。
- **Batch D2 僵尸与血月亡灵敌怪家族（36 个，已打包接入）**：`scripts/voxel_batch/enemies_batch2.py` 以 `0.041m` 2× 高精人偶尺度与可动 `ArmL`/`ArmR`/`LegL`/`LegR` 关节生成全部 36 款僵尸系敌怪并经 `pack_enemies.gd` 打包至 `src/entities/enemies/models/*.scn`；`EnemyModel3D` 进一步扩展接入 `MoonEventEnemy.cs` 与 `BloodMoonFishingEnemy.cs` 并自动隐藏借用 `green_slime.tscn` 模板的冗余 `SlimeModel`，通过 `tests/gdunit/test_enemies_3d.gd`（75 个敌怪模型 + 36 项实时生成）与三分辨率实景展示验收。
- **Batch D3 哥布林军队与经典/地牢骷髅法师家族（36 个，已打包接入）**：`scripts/voxel_batch/enemies_batch3.py` 以 `0.041m` 可动四肢人偶尺度生成 7 款哥布林军队敌怪（苦力/盗贼/战士/巫士/侦察兵/弓箭手/术士）、19 款地下/生态/万圣节骷髅（含不死矿工、装甲骷髅、骷髅弓箭手、维京海盗、头插长剑/拼错/无裤/礼帽/宇航员/外星人/投骨/希腊步兵/孢子/图书管理员骷髅）与 10 款地牢亡灵与悬浮骷髅头（四款愤怒骷髅怪、暗黑法师、蒂姆、符文巫师、诅咒/巨型诅咒骷髅头、地牢幽魂），经 `pack_enemies.gd` 打包至 `src/entities/enemies/models/*.scn`；`EnemyModel3D` 补充 `CursedSkull`/`GiantCursedSkull`/`DungeonSpirit`/`GoblinSummoner` 悬浮飞行动画标记，通过 `tests/gdunit/test_enemies_3d.gd`（111 个敌怪模型 + 58 项实时生成）与三分辨率实景展示验收。
- **Batch D4 世纪之花后困难模式地牢军团与全量蝙蝠/经典飞禽（36 个，已打包接入）**：`scripts/voxel_batch/enemies_batch4.py` 生成全部 23 款花后地牢敌怪（12 款生锈/蓝/地狱装甲骷髅、6 款褴褛邪教徒/死灵法师/魔教徒、5 款骷髅李/1.18×英雄比例圣骑士/骷髅狙击手/骷髅特警/骷髅突击手，带独立 `ArmL`/`ArmR`/`LegL`/`LegR` 关节）、全部 10 款蝙蝠家族（洞穴/丛林/地狱/巨型/夜明/冰雪/熔岩/巨型飞狐/吸血鬼/孢子蝙蝠）与 3 款经典飞禽（鸟妖/秃鹰/乌鸦，均带独立可动 `WingL`/`WingR` 翅翼），经 `pack_enemies.gd` 打包至 `src/entities/enemies/models/*.scn`；`EnemyModel3D` 新增 `WingL`/`WingR` 实时拍翼动画与全部 13 款飞禽悬浮标记，通过 `tests/gdunit/test_enemies_3d.gd`（147 个敌怪模型 + 81 项实时生成）与三分辨率实景展示验收。
- **Batch D5 地狱、腐化、猩红、神圣与经典幽灵/木乃伊军团（36 个，已打包接入）**：`scripts/voxel_batch/enemies_batch5.py` 生成 6 款地狱与流星敌怪（流星头、火焰小鬼、恶魔、携向导巫毒娃娃的巫毒恶魔、持邪恶三叉戟的红魔鬼、痛苦亡魂）、7 款腐化敌怪（噬魂怪、腐化者、爬藤怪、诅咒锤、腐化兔兔/金鱼/企鹅）、10 款猩红敌怪（猩红喀迈拉、脸怪、陆行/爬墙血爬虫、蹦蹦兽、恶心浮游怪、灵液黏黏怪、猩红斧、嗜血怪、血水母）、4 款神圣敌怪（发光妖精、独角兽、混沌精、附魔剑）及 9 款经典幽灵与木乃伊（幻灵、挥镰死神、鬼魂、装甲幻影魔、胡闹鬼、四款普通/暗黑/光明/血木乃伊），经 `pack_enemies.gd` 打包至 `src/entities/enemies/models/*.scn`；同步将 `EnemyModel3D` 接入全部剩余专有敌怪脚本（`WraithEnemy`、`FrostLegionEnemy`、`PirateEnemy`、`OldOnesArmyEnemy`、`MartianEnemy`、`MartianProbe`、`MartianForceBubble`、`LunarEnemy`、`MothronEnemy`）。
- **Batch D6 宝箱怪、发光蘑菇、蜘蛛与洞穴经典（43 个，已打包接入）**：`scripts/voxel_batch/enemies_batch6.py` 生成 9 款宝箱怪/礼物/水箭/雕像宝箱怪、6 款蘑菇生态敌怪、6 款陆行与爬墙蜘蛛、3 款洞穴甲虫、迷失女孩/宁芙、美杜莎、花岗岩巨人/精、岩石巨人、2 款小龙虾、2 款巨型卷壳怪及 9 款洞穴蝾螈，经 `pack_enemies.gd` 打包接入。
- **Batch D7 丛林、神庙、雪原、海洋与地表经典（43 个，已打包接入）**：`scripts/voxel_batch/enemies_batch7.py` 生成 9 款胡蜂与蜜蜂家族、3 款食人/抓人草、巨型陆龟、跳跳兽、飞蛾、2 款丛林蜥蜴、飞蛇、6 款雪原敌怪（含冰雪巨人）、3 款腐化/猩红/神圣猪龙、13 款水生/海洋敌怪（含食人鱼、水母、鲨鱼、虎鲸、愤怒雨云怪）与 3 款地表敌怪（侏儒、愤怒蒲公英、风气球），经 `pack_enemies.gd` 打包接入。
- **Batch D8 沙漠、血月钓鱼、猩红小动物与杂项地表（35 个，已打包接入）**：`scripts/voxel_batch/enemies_batch8.py` 生成 6 款蚁狮家族、4 款食尸鬼、2 款蛇发女妖、2 款沙漠蝎、沙贼、沙漠幽魂、沙尘精、4 款沙鲨、风滚草、4 款血月钓鱼敌怪（眼球飞鱼、恐惧鹦鹉螺、血乌贼、哥布林鲨）、3 款猩红腐化动物与狼人、小丑、喋喋不休炸弹、爆炸兔、训练假人、松露虫，经 `pack_enemies.gd` 打包接入。
- **Batch D9 雪人军团、海盗入侵、日食、南瓜月与霜月（46 个，已打包接入）**：`scripts/voxel_batch/enemies_batch9.py` 生成 3 款雪人军团、7 款海盗入侵（含鹦鹉、持幽灵弯刀的海盗诅咒幽魂与海盗船长）、15 款日食怪（含吸血鬼、弗兰肯斯坦、眼怪、屠夫、沼泽/深渊生物、钉头、蛾怪/卵/幼虫）、13 款南瓜月敌怪（10 款稻草人、无头骑士、树精、地狱犬）与 8 款霜月敌怪（姜饼人、雪兽、精灵直升机、胡桃夹子、精灵弓箭手、坎卜斯、雪花怪），经 `pack_enemies.gd` 打包接入。
- **Batch D10 火星暴乱与撒旦军队 DD2（37 个，已打包接入）**：`scripts/voxel_batch/enemies_batch10.py` 生成 13 款火星暴乱敌怪（含扰脑怪、火星军官、能量护盾泡泡、电击炮塔、火星无人机、鳞甲怪、火星探测器与三足火星走妖）与 24 款撒旦军队各阶哥布林、双足翼龙、掷矛手、骷髅、枯萎兽、德拉克龙、狗头人与闪电虫，经 `pack_enemies.gd` 打包接入。
- **Batch D11 天界四柱、邪教徒与月亮领主随从（45 个，已打包接入）**：`scripts/voxel_batch/enemies_batch11.py` 生成 10 款星尘柱、11 款日耀柱（含千足蜈蚣、火龙战士/骑手与火球）、4 款星云柱、5 款星旋柱及 15 款邪教徒弓手/信徒/神秘碑牌/幻影龙六节、远古幻影妖、远古光明/末日与克苏鲁真眼/水蛭凝块，经 `pack_enemies.gd` 打包接入。
- **全量敌怪 v2 精修重塑（方案 C：487 / 487 原版像素级立体体素雕塑）**：新增 [sprite_sculpt3d.py](sprite_sculpt3d.py)、[enemies_v2_catalog.py](enemies_v2_catalog.py) 与 [enemies_v2_master.py](enemies_v2_master.py)，直接解析 `vanilla-source/` 的 `Main.npcFrameCount` 与 `vanilla-resource/Images/NPC_*.png` 1:1 逻辑像素画，通过五种真 3D 体积雕塑模式（`side_3d` 侧视对称躯干 + 左右分离 3D 四足 + 独立拍翼 `WingL`/`WingR`、`front_3d` 正面五官保护 + 干净背侧包裹 + 三脚架展开、`revolve_y` 360° 旋转/平滑魔法球体、`slime_revolve` 史莱姆圆顶与彩虹/微光虹彩、`worm_tube` 圆柱蠕虫与锥形尾尖）将全部 **487 款敌怪（Batch D1–D12）** 统一重塑并经 `pack_enemies.gd` 打包至 `src/entities/enemies/models/*.scn`（火把神 `TorchGod` 保留既有高挑多层火焰版）。`EnemyModel3D.cs` 同步新增地面整体步态弹跳与微倾动画，通过全部 10 张全员质检图集人工巡检、21 项 `gdUnit4` 回归与三分辨率实景展示验收。

## 野外生命水晶方块（TileID 12，2×2 三维体素道具）

运行 `python scripts/voxel_batch/wild_life_crystal.py` 可由 `resources/images/Tiles_12.png` 样式 0（2×2 子格，去除 2 px 格缝后 32×32，按 2×2 源像素降采样为 16×16 逻辑体素）重建野外生命水晶心形模型。模型按原版 16 px = 1 方块映射到 `TileObjectData/Style2x2` 的四个实心体素格（2 列 × 2 行 × 1 格深）：左下角锚点格为网格原点，模型包络严格占 `[0,2]×[0,2]×[0,1]` 方块，逐行取连续不透明像素段按椭圆截面生成厚度（最大深度 8 逻辑体素 = 1 格），前后表面保留原版像素配色、内部按层加深，并依亮度写入 `props_palette` 自发光通道（暗处仍可见粉色微光）。`build_crossed_props_3d.py` 将其列为第 23 个图块道具，输出到 `.godot/tile-props-3d/lifecrystalblock.json`，共享调色板仅追加新颜色，旧 22 个道具的 UV 与索引保持不变。

执行 `specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_tile_props.gd` 将网格打包到 `resources/tiles/models/lifecrystalblock.res`（既有 22 个 `.res` 无需保留重打包差异）。运行时 `WildLifeCrystalVisual.Install(Library)` 在 `Blocks.SetRegistry` 内把 `LifeCrystalBlock` 锚点与 echo-coated 克隆替换为同索引的空网格全格碰撞模型，并在模型库末尾追加 `lifecrystalblock_part` / `lifecrystalblock_part_echo_coated` 两个空网格伴随格模型；四个格子均映射到方块 ID `LifeCrystalBlock`（TileID 12），提供完整 2×2×1 实心碰撞。世界生成 `PlaceNaturalLifeCrystals` 在左下角写锚点、其余三格写伴随格，按原版 2×2 检查四格空洞与底行两列实心地板（保留 Remix 屋顶/地表带与跨区块确定性，相邻冲突由最左锚点优先）。挖掘任意一格由 `HandleMinedBlockDropsAndSpecials` 清除整颗水晶并只掉落一个 `LifeCrystal`；沙崩摧毁整颗并只掉落一次；锤击不再改变水晶形状。`PropLodSystem` 仅对锚点格用独立不受风摆影响的水晶材质（`sway_strength = 0`）和自发光调色板渲染一份 2×2×1 三维模型，基底 0–46 m 可见。回归套件为 `tests/gdunit/test_wild_life_crystal.gd`、`tests/gdunit/WildLifeCrystalRulesTests.cs` 与 `tests/gdunit/test_remix_natural_life_crystals.gd`，实景截图脚本为 `tests/wild_life_crystal_showcase.gd`（自然地表台地放置三颗 2×2 自然水晶，输出白天与午夜两张截图）。
