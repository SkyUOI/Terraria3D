extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-DRUNK-FINISHGEN-CRACKED-BRICKS-AND-SNOW-TO-MUD:
# 01: Placed CrackedBlue/Green/PinkBrick voxel blocks near spawn with inventory open on
#     the Cracked Blue Brick tooltip.
# 02: Buried Dungeon Blue vault floor with a generated CrackedBlueBrick pit-trap strip
#     painted with the Drunk FinishDrunkGen dungeon brick color.
# 03: Drunk-world natural JungleGrass/Snow border near (-139,52,-74) where FinishDrunkGen
#     converts Snow/Ice within JungleGrass 3x3x3 adjacency into Mud.

const CX := 118
const CZ := -26
const BORDER_TARGET := Vector3(-139.5, 51.8, -74.5)
const SAMPLE_JUNGLE := Vector3i(-139, 52, -74)
const SAMPLE_SNOW := Vector3i(-140, 51, -75)
const BORDER_ORIGIN := Vector3i(-160, 30, -95)
const BORDER_SIZE := Vector3i(50, 40, 50)
const CRACKED_IDS := ["CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick"]
const BRICK_IDS := [
	"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
	"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
]

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var progress: Node
var free_cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _write_drunk_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": true,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	root.push_input(ev, true)

func _hover(node_name: String) -> void:
	var node := ui.find_child(node_name, true, false) as Control
	if node == null:
		return
	_push_motion(node.get_global_rect().get_center())
	await process_frame
	await process_frame

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 80) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 70.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await process_frame
	world.Lighting.RebuildNow()
	for _i in range(12):
		await process_frame

func _gen(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	return buf

func _block_id(buf: VoxelBuffer, x: int, y: int, z: int) -> String:
	var m := int(buf.get_voxel(x, y, z, 0))
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func run() -> void:
	_write_drunk_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	# Showcase-only: smaller viewer radius avoids loading the full 9-chunk cube at
	# teleported showcase sites so seeded terrain meshes and voxel edits finish promptly.
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.5
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	progress = world.get_node("WorldProgress")
	for _i in range(180):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	var spawn_cell := Vector3i(terrain.to_local(player.global_position).floor())
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.visible = false
	world.SetWorldDifficulty("Classic")
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var flags_ok := bool(world.DrunkWorldActiveForTest)
	var paint_color := int(world.DrunkDungeonPaintColorForTest)

	# Validate FinishDrunkGen snow-to-mud border sample.
	var border_buf := _gen(BORDER_ORIGIN, BORDER_SIZE)
	var snow_local := SAMPLE_SNOW - BORDER_ORIGIN
	var jungle_local := SAMPLE_JUNGLE - BORDER_ORIGIN
	var snow_id := _block_id(border_buf, snow_local.x, snow_local.y, snow_local.z)
	var jungle_id := _block_id(border_buf, jungle_local.x, jungle_local.y, jungle_local.z)
	var border_ok := flags_ok and jungle_id == "JungleGrass" and snow_id == "Mud"

	# Validate generated cracked brick vault strips + FinishDrunkGen paint.
	var dtop := int(world.DungeonTopY)
	var d_origin := Vector3i(CX - 16, dtop - 72, CZ - 16)
	var d_size := Vector3i(33, 83, 33)
	var d_buf := _gen(d_origin, d_size)
	var brick_cells := 0
	var cracked_style_count := {"CrackedBlueBrick": 0, "CrackedGreenBrick": 0, "CrackedPinkBrick": 0}
	var cracked_samples := {}
	for z in d_size.z:
		for x in d_size.x:
			for y in d_size.y:
				var m := int(d_buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if id in BRICK_IDS:
					brick_cells += 1
				if id in CRACKED_IDS:
					cracked_style_count[id] = int(cracked_style_count[id]) + 1
					if not cracked_samples.has(id):
						cracked_samples[id] = d_origin + Vector3i(x, y, z)
	# FinishDrunkGen also paints exposed LihzahrdBrick (TileID 226) with color 16.
	var temple_color := int(world.DrunkTemplePaintColorForTest)
	var tcx := int(world.TempleCenterX)
	var tcz := int(world.TempleCenterZ)
	var ttop := int(world.TempleTopY)
	var t_origin := Vector3i(tcx - 15, ttop - 34, tcz - 15)
	var t_size := Vector3i(31, 36, 31)
	var t_buf := _gen(t_origin, t_size)
	var exposed_temple := 0
	var temple_sample := Vector3i.ZERO
	for tz_i in range(1, t_size.z - 1):
		for tx_i in range(1, t_size.x - 1):
			for ty_i in range(1, t_size.y - 1):
				var tm := int(t_buf.get_voxel(tx_i, ty_i, tz_i, 0))
				if tm == 0 or str(progress.GetBlockIdForModel(tm)) != "LihzahrdBrick":
					continue
				var exposed: bool = int(t_buf.get_voxel(tx_i - 1, ty_i, tz_i, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i + 1, ty_i, tz_i, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i, ty_i - 1, tz_i, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i, ty_i + 1, tz_i, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i, ty_i, tz_i - 1, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i, ty_i, tz_i + 1, 0)) == 0
				if exposed:
					exposed_temple += 1
					if temple_sample == Vector3i.ZERO:
						temple_sample = t_origin + Vector3i(tx_i, ty_i, tz_i)
	var temple_ok: bool = temple_color == 16 and exposed_temple > 200 \
		and int(player.BlockPaintColorForTest(temple_sample)) == 16
	var final_style := str(world.DrunkDungeonPaintFinalStyleForTest)
	var scanned_bricks := int(world.DrunkDungeonPaintScannedBricksForTest)
	var overlay_count := int(player.PaintOverlayBlockCountForTest)
	var paint_ok: bool = flags_ok and brick_cells > 1000 and overlay_count == brick_cells + exposed_temple \
		and paint_color >= 13 and paint_color <= 24 and temple_ok and scanned_bricks > 0 \
		and final_style in ["BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick"]
	for id in CRACKED_IDS:
		if int(cracked_style_count[id]) < 3:
			paint_ok = false
		if cracked_samples.has(id):
			var cell: Vector3i = cracked_samples[id]
			if int(player.BlockPaintColorForTest(cell)) != paint_color:
				paint_ok = false

	# 01: Place the three cracked brick blocks on a raised cleared stage near spawn
	#     (matching the ColoredIceBlock showcase staging) and show the inventory tooltip.
	await process_frame
	var base_cell := Vector3i(terrain.to_local(player.global_position).floor())
	var stage_z := base_cell.z - 4
	var target_origin := Vector3i(base_cell.x - 2, base_cell.y + 2, stage_z)
	var tool = terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(target_origin) - Vector3(1, 1, 1), Vector3(8, 6, 3))):
			break
		await physics_frame
	for x in range(-1, 7):
		for y in range(-1, 5):
			for z in range(-1, 2):
				tool.set_voxel(target_origin + Vector3i(x, y, z), 0)
	var stone_model := int(world.GetBlockModel("Stone"))
	var placed_ok := true
	for i in range(3):
		var cell := target_origin + Vector3i(i * 2, 0, 0)
		tool.set_voxel(cell, 0)
		tool.set_voxel(cell + Vector3i(0, -1, 0), stone_model)
		player.ClearMainInventory()
		player.GiveItem(str(CRACKED_IDS[i]), 1)
		if not player.SelectItemById(str(CRACKED_IDS[i])):
			placed_ok = false
		if not bool(player.PlaceSelectedBlockAt(cell)):
			placed_ok = false
		if str(progress.GetBlockIdForModel(int(tool.get_voxel(cell)))) != str(CRACKED_IDS[i]):
			placed_ok = false
	tool = null
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.fov = 44.0
	var row_center: Vector3 = terrain.to_global(
		Vector3(float(target_origin.x) + 2.0, float(target_origin.y) + 0.5, float(stage_z) + 0.5))
	free_cam.global_position = row_center + Vector3(0.0, 0.35, 3.3)
	free_cam.look_at(row_center, Vector3.UP)
	# Wait for VoxelTerrain to remesh the staged voxel edits.
	for _i in range(70):
		await process_frame
	world.Lighting.RebuildNow()
	for _i in range(8):
		await process_frame
	var row_light := OmniLight3D.new()
	row_light.light_color = Color(1.0, 0.97, 0.9)
	row_light.light_energy = 1.8
	row_light.omni_range = 9.0
	row_light.shadow_enabled = false
	root.add_child(row_light)
	row_light.global_position = row_center + Vector3(0.0, 0.8, 2.0)
	player.ClearMainInventory()
	player.GiveItem("CrackedBlueBrick", 1)
	player.GiveItem("CrackedGreenBrick", 1)
	player.GiveItem("CrackedPinkBrick", 1)
	player.SelectHotbarSlot(0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.RefreshAllHud()
	await _hover("InvSlot_0")
	for _i in range(12):
		await process_frame
	await shot("01_drunk_cracked_bricks_blocks_and_inventory")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(str(TranslationServer.translate("Items.ItemName.CrackedBlueBrick")))
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: Blue Dungeon vault floor with painted CrackedBlueBrick pit-trap strip
	#     (south surviving 3x3 strip cells span x=CX-1..CX+1, z=CZ+3..CZ+5;
	#     camera views from the west to avoid the BlueDungeonTable/WorkBench props).
	var blue_vault_y := dtop - 18
	var vault_light := OmniLight3D.new()
	vault_light.light_color = Color(1.0, 0.97, 0.92)
	vault_light.light_energy = 0.8
	vault_light.omni_range = 8.0
	vault_light.shadow_enabled = false
	root.add_child(vault_light)
	vault_light.global_position = terrain.to_global(Vector3(CX + 0.5, blue_vault_y + 2.8, CZ + 4.5))
	await _look_at_site(
		Vector3(CX + 1.2, blue_vault_y + 4.7, CZ + 5.4),
		Vector3(CX + 0.5, blue_vault_y + 1.0, CZ + 4.5),
		45)
	free_cam.fov = 70.0
	await shot("02_drunk_cracked_brick_vault_floor")

	# 03: Drunk Jungle/Snow border with FinishDrunkGen Snow->Mud conversion.
	# Pick an open-air surface Mud cell still touching BOTH Snow and JungleGrass.
	var best_mud := Vector3i(-140, 51, -75)
	var best_score := -1
	for z in range(1, BORDER_SIZE.z - 1):
		for x in range(1, BORDER_SIZE.x - 1):
			for y in range(1, BORDER_SIZE.y - 1):
				var wy := BORDER_ORIGIN.y + y
				if wy < 46 or wy > 58:
					continue
				if _block_id(border_buf, x, y, z) != "Mud":
					continue
				var open_above := true
				for dy in range(1, 15):
					if y + dy >= BORDER_SIZE.y or _block_id(border_buf, x, y + dy, z) != "Air":
						open_above = false
						break
				if not open_above:
					continue
				var snow_n := 0
				var jungle_n := 0
				for dz in range(-1, 2):
					for dx in range(-1, 2):
						for dy in range(-1, 2):
							var nx := x + dx
							var nz := z + dz
							var ny := y + dy
							if nx < 0 or nz < 0 or ny < 0 or nx >= BORDER_SIZE.x or nz >= BORDER_SIZE.z or ny >= BORDER_SIZE.y:
								continue
							var nid := _block_id(border_buf, nx, ny, nz)
							if nid == "Snow":
								snow_n += 1
							elif nid == "JungleGrass":
								jungle_n += 1
				if snow_n == 0 or jungle_n == 0:
					continue
				var score := snow_n + jungle_n * 2
				if score > best_score:
					best_score = score
					best_mud = BORDER_ORIGIN + Vector3i(x, y, z)
	var border_look := Vector3(float(best_mud.x) + 0.5, float(best_mud.y) + 0.5, float(best_mud.z) + 0.5)
	var border_light := OmniLight3D.new()
	border_light.light_color = Color(1.0, 0.97, 0.9)
	border_light.light_energy = 1.3
	border_light.omni_range = 26.0
	border_light.shadow_enabled = false
	root.add_child(border_light)
	border_light.global_position = terrain.to_global(border_look + Vector3(0.0, 9.0, 0.0))
	await _look_at_site(
		border_look + Vector3(0.8, 16.0, 1.2),
		border_look,
		55)
	free_cam.fov = 42.0
	await shot("03_drunk_snow_jungle_border_mud")

	var ok := border_ok and paint_ok and placed_ok and tip_ok
	print("Drunk FinishDrunkGen cracked bricks & snow-to-mud showcase complete: ok=%s border=%s paint=%s temple=%s placed=%s tip=%s color=%d style=%s scanned=%d temple_color=%d exposed=%d snow=%s jungle=%s bricks=%d overlays=%d cracked=%s" % [
		str(ok), str(border_ok), str(paint_ok), str(temple_ok), str(placed_ok), str(tip_ok),
		paint_color, final_style, scanned_bricks, temple_color, exposed_temple,
		snow_id, jungle_id, brick_cells, overlay_count, str(cracked_style_count)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
