# 六件物品离线建模实验

需要 Python、Pillow、DejaVu Sans、Blender 5.3、Godot 4.8 和图形桌面。使用去透明边后不超过 32×32、每个逻辑像素占 2×2 的单帧 Item 图标，事先确认不是图集。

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

在根目录运行 python scripts/voxel_batch/mechanical.py。无需订阅。输入为本地反编译 1.4.8.5 的 ItemID.cs、Item.cs 和原版 PNG。复用 Blender 导出与 Godot 渲染。输出在 .godot/auto-study/。

- index.csv 按存在图标的正整数物品编号索引。名称后缀只用于候选分组，不代表原版官方分类。家具适合部件组合，照明适合灯体与光源分离，地形适合连接规则，植物适合分枝，穿戴物需依附人物。未分类项及 NPC 等其他图集不参与这轮建模。
- ingot 以 createTile 239 和 placeStyle 为准，按 18 像素步长取放置帧的 16×16 区域。上方横锭、下方双锭的深度、台阶和接缝是手工定义的三维解释。背侧使用帧内颜色。
- bottle 只接受 2×2 像素网格、二值透明、每行一段居中轮廓。用像素中心到轴线的距离构造逐行实心圆盘，环向重采样同一行配色。半透明、偏轴、非整齐网格和分叉图案标记 hold。无法自动区分方形瓶腹和圆瓶，背面纹样需复核。
- checks.csv 中 shape_id 为同几何首个编号，按体素位置归组，GLB 仍单独导出。models.zip 仅含通过拓扑、体积、正面原色投影及三种分辨率逻辑采样的模型。shapes.png 每组依次为 38°、90°、155°。ingot.png 和 bottle.png 供核对全部配色。模型为静态美术样品，底部中心为原点，1 单位对应原图 2 像素。没有游戏尺寸适配、碰撞、发光或动画。

## 第二批与物品模型登记

    python scripts/voxel_batch/simple_items.py
    python scripts/voxel_batch/ledger.py
    uv run --no-project --with xlsxwriter python scripts/voxel_batch/workbook.py

第二批按 ItemID 和名称选取钱币、宝石、染料瓶和涂料。处理图标的静态外形，不模拟染色着色器或货币动画。提手和漆滴按浮雕处理。输出在 .godot/simple-items/，复用首批网格检查与三种窗口尺寸的渲染。每个物品单独导出，未通过的不会进入模型压缩包。

物品模型台账已统一迁移至 `tools/tracker/`（运行 `ledger.py` 会直接同步到进度跟踪系统并在 `.godot/tracker/ITEM_MODELS.csv` 生成本地缓存）。可选的 `.godot/ITEM_MODELS.xlsx` 按状态排序、可筛选。两个文件均为生成结果。模型绑定新增时维护 ledger.py 的 bindings 和 experiments，再运行后两条命令。程序建模和体素映射只登记已核对的代码入口，未登记不等于游戏未实现。实验模型从本机实际存在的 GLB 与技术检查报告匹配，清空 .godot 后要先重建相应批次。实验样品的同形代表编号只在该批次内有效。名称后缀分类只作初筛，家具需要按实际部件核对。

## 游戏内掉落物

在根目录先执行 simple_items.py，再执行 python scripts/voxel_batch/pack_drops.py。后者将经过本批验收的 172 件单材质 GLB 转为 src/items/models/ 下的 Godot ArrayMesh，嵌入由体素前视投影生成的备用图标。文件名使用 ItemID 的内部名。这个目录只放要登记的掉落物，加载时会为缺少物品定义的条目增加材料占位，支持拾取和堆叠，不实现额外使用效果。已有的注册项、原图标优先。客户端与主机共用 DropVisual。更新后运行 ledger.py 和 workbook.py 刷新登记表。导出游戏时需包含该目录资源。

原版 ItemID.Deprecated 中的 ColorOnlyDye（3978）仅保留显示资源，不增加正常物品注册。其余新物品的堆叠上限沿用原版 Item.CommonMaxStack，已有注册项仍使用原配置。

## 第三批矿石、基础材料与食物

在仓库根目录执行 `python scripts/voxel_batch/materials.py`，再运行 ledger.py 和 workbook.py 刷新台账。脚本读取原版 IsFood 表，按三帧纵排取掉落物首帧，剔除底部两像素间隔。矿块、木捆、杯瓶、盘装食物等按轮廓分配厚度，侧面和背面的颜色由同一行的原图像素推算。

输出在 `.godot/materials-study/`。本地打开 review.html 可筛选编号和类别、切换角度、悬停对照原图。sample.png 和 more.png 对照原图与两个角度，materials.png 和 food.png 按编号展示通过技术检查的模型。index.csv 记录全部候选和暂缓原因，checks.csv 记录已生成模型的网格检查。models.zip 保留了本批的 147 件原始 GLB。用 `python scripts/voxel_batch/pack_drops.py materials` 重建游戏内的掉落物资源，已放置的方块仍使用原来的体素映射。

## 第四批放置家具

在根目录执行 `python scripts/voxel_batch/furniture.py`，再运行 ledger.py 和 workbook.py。脚本从 Item.cs 读取 createTile 和 placeStyle，只处理 TileObjectData 中已核对的首段图集。跳过已有放置模型的普通木桌和木椅。桌椅每格裁掉两像素间隔，底格保留 18 像素。床和书架每格取 16 像素。原图每 2×2 像素对应一个模型单元，底部居中。原版只给出一个方向的轮廓，桌腿间距、座面深度、枕头宽度、书架凹槽和背板都由脚本推算。椅子原图是侧视，正对座面时可用预览页的侧面角度检查。

输出在 `.godot/furniture-study/`。review.html 可对照四个方向，all.png 为总览。models.zip 仅收录通过网格和投影检查的样品。index.csv 和 checks.csv 保留未通过的记录。运行 `python scripts/voxel_batch/pack_drops.py furniture` 可将通过验收的 50 件家具打包到 src/furniture/placed，内嵌原版物品图标。使用现有家具放置、朝向和存档逻辑，按 TileID.Sets.RoomNeeds 计算房屋条件。沿用单格锚点，尚未扩展阻挡碰撞、坐卧或制作交互。

## 第五批钢琴、梳妆台、长椅、沙发和浴缸

运行 `python scripts/voxel_batch/interiors.py`，再用 ledger.py 和 workbook.py 更新登记。分组编号按 Item.cs 中的 type 范围和 placeStyle 偏移量选取。钢琴键盘、梳妆台抽屉、坐垫和浴缸内槽的深度均为三维推算。输出在 `.godot/interiors-study/`，可打开 review.html 对照原图。运行 `python scripts/voxel_batch/pack_drops.py interiors` 打包已验收的 69 件家具。保留已有金家具的注册和掉落规则，梳妆台仅作放置展示，未增加储物或换装界面。

## 第六批灯具

在根目录运行 `python scripts/voxel_batch/lights.py`，再运行 ledger.py 和 workbook.py。按原版 TileObjectData 裁切蜡烛、吊灯、灯笼、落地灯和烛台。比较开关两帧，结合 TileDrawing 的 Flame 图集确定发光像素。Blender 按这些像素分出 Flame 自发光材质，并在节点 extras 中记录 light_anchor。位置为发光像素的平均中心，使用 glTF 模型局部坐标。颜色取材于像素，亮度为预览近似值。运行 `python scripts/voxel_batch/pack_lights.py` 将亮灭两帧和图标打包到 src/furniture/placed。灯光颜色从 TileLightScanner.cs 提取。玻璃灯具在熄灭时保留半透明外壳。

输出在 `.godot/lights-study/`，review.html 支持按编号和类型核验。models.zip 只含点亮帧。游戏使用双状态资源，支持右键和电路脉冲切换，多格灯具在同一脉冲中只切换一次。悬挂灯从顶格向下，其他灯具从底格向上。照明范围和强度沿用项目金灯的 3D 映射。存档新增可选 LightOff，旧存档默认点亮。

## 第七批落地钟与水槽

运行 `python scripts/voxel_batch/fixtures.py`，再运行 ledger.py 和 workbook.py。根据 Item.cs 的 placeStyle 和 TileObjectData 的尺寸读取 104、172 号图集。钟面和外框前凸，摆锤区域内凹，水槽分为盆沿、内槽、龙头与基座。输出在 `.godot/fixtures-study/`。仅做静态样品，尚未接入游戏。
