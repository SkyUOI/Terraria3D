extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-SCALYTRUFFLE-FISHING-OVERLAP:
# 01: PurpleIceBlock frozen pond (Snow + Corruption overlap) in Hardmode Cavern:
#     Sonar shows localized "带鳞松露" above the bobber before the bite is reeled.
# 02: Reeled catch in the live inventory with the vanilla ScalyTruffle tooltip.
# 03: PinkIceBlock frozen pond (Snow + Hallow overlap): same Sonar catch preview.

const LEVEL_ROLLS := [0, 1, 1, 1, 1, 0, 50]
const SCALY_ROLLS := [1, 1, 1, 1, 0]
const DIORAMA_W := 13
const DIORAMA_D := 9
const DIORAMA_WALL_H := 5

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var fishing: Node
var cam: Camera3D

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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _pool_center(origin: Vector3i) -> Vector3:
	# Water basin occupies cells x 3..9 (7 wide), z 3..7 (4 deep) on the floor layer.
	return world.Terrain.to_global(Vector3(origin.x + 6.5, origin.y, origin.z + 5.0))

func _build_diorama(tool, origin: Vector3i, block_id: String, pool_name: String) -> void:
	var model: int = int(world.GetBlockModel(block_id))
	var snow: int = int(world.GetBlockModel("Snow"))
	# Floor 13 x 9 on y = origin.y - 1.
	for x in range(DIORAMA_W):
		for z in range(DIORAMA_D):
			tool.set_voxel(origin + Vector3i(x, -1, z), model)
	# Back wall 13 x 2 x 5 above the floor.
	for x in range(DIORAMA_W):
		for z in range(2):
			for y in range(DIORAMA_WALL_H):
				tool.set_voxel(origin + Vector3i(x, y, z), model)
	# Side parapets x = 0 and 12, z = 2..4, y = 0..2.
	for z in range(2, 5):
		for y in range(3):
			tool.set_voxel(origin + Vector3i(0, y, z), model)
			tool.set_voxel(origin + Vector3i(DIORAMA_W - 1, y, z), model)
	# Snow front apron + a few white snow cap blocks for readable biome contrast.
	for x in range(DIORAMA_W):
		tool.set_voxel(origin + Vector3i(x, -1, DIORAMA_D), snow)
		if x % 3 == 1:
			tool.set_voxel(origin + Vector3i(x, DIORAMA_WALL_H - 1, 0), snow)
			tool.set_voxel(origin + Vector3i(x, 2, 2), snow)
	var pool := _pool_center(origin)
	# World size = 7 x 0.5 = 3.5 wide, 4 x 0.5 = 2.0 deep, 0.14 thick just above floor top.
	var water_center := pool + Vector3(0.0, 0.03, 0.0)
	world.FluidSystem.AddFluidBox(pool_name, 1, water_center, Vector3(3.5, 0.14, 2.0))

func _frame_pool(origin: Vector3i, name: String) -> void:
	var pool := _pool_center(origin)
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = name
	cam.fov = 40.0
	cam.near = 0.05
	cam.far = 120.0
	world.add_child(cam)
	cam.global_position = pool + Vector3(0.75, 2.75, 6.5)
	cam.look_at(pool + Vector3(0.0, 0.35, 0.0), Vector3.UP)
	cam.current = true

func _prime_fishing() -> void:
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	player.SelectItemById("GoldenFishingRod")
	player.ApplyBuff("Sonar", 3600.0)
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = 3
	fishing.Water1000OverrideForTest = 0
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest(LEVEL_ROLLS + [0] + SCALY_ROLLS + [1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])

func _sonar_scaly_ok() -> bool:
	var expected := _tr("Items.ItemName.ScalyTruffle")
	return bool(fishing.SonarTextVisible) and str(fishing.SonarText) == expected

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	fishing = world.Fishing
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	world.SetHardmodeForTest(true)
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var purple_origin := base + Vector3i(-14, 0, -4)
	var pink_origin := base + Vector3i(2, 0, -4)
	var tool = world.Terrain.get_voxel_tool()
	var clear_box := AABB(Vector3(base.x - 17, base.y, base.z - 8), Vector3(35, 8, 24))
	for _i in range(240):
		if tool.is_area_editable(clear_box):
			break
		await physics_frame
	for x in range(base.x - 17, base.x + 18):
		for y in range(base.y, base.y + 8):
			for z in range(base.z - 8, base.z + 16):
				tool.set_voxel(Vector3i(x, y, z), 0)
	_build_diorama(tool, purple_origin, "PurpleIceBlock", "ScalyTruffleCorruptPool")
	_build_diorama(tool, pink_origin, "PinkIceBlock", "ScalyTruffleHallowPool")
	tool = null
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.92, 0.95, 1.0)
	fill.light_energy = 1.8
	fill.omni_range = 26.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = _pool_center(purple_origin) + Vector3(1.5, 2.6, 2.4)
	player.visible = false

	# Wait for real VoxelTerrain remesh of the edited frozen ponds.
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(500):
		await physics_frame
	await create_timer(2.0).timeout
	for _i in range(30):
		await process_frame

	var zones := Array(player.GetActiveBiomeIds())
	var zones_ok: bool = zones.has("Snow") and zones.has("Corruption") and zones.has("Hallow")

	# 01: PurpleIceBlock corrupted frozen pond with Sonar preview of ScalyTruffle.
	_frame_pool(purple_origin, "ScalyTruffleCorruptCam")
	_prime_fishing()
	fishing.ArmCastForTest(_pool_center(purple_origin) + Vector3(0.0, 0.22, 0.0))
	fishing.ForceBiteForTest(player)
	await process_frame
	var sonar1_ok := _sonar_scaly_ok()
	await shot("01_corrupt_purple_ice_pond_sonar_scaly_truffle")

	# 02: Reel the bite into the real inventory, hover ScalyTruffle for its tooltip.
	var caught_ok: bool = bool(fishing.ReelIn(player)) \
		and int(player.CountInventoryItem("ScalyTruffle")) == 1 \
		and int(player.CountInventoryItem("MasterBait")) == 1
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.RefreshAllHud()
	await _hover("InvSlot_2")
	await shot("02_caught_scaly_truffle_inventory_tooltip")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var tooltip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.ScalyTruffle"))
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	await process_frame

	# 03: PinkIceBlock Hallowed frozen pond, same vanilla Sonar preview.
	_frame_pool(pink_origin, "ScalyTruffleHallowCam")
	_prime_fishing()
	fishing.ArmCastForTest(_pool_center(pink_origin) + Vector3(0.0, 0.22, 0.0))
	fishing.ForceBiteForTest(player)
	await process_frame
	var sonar2_ok := _sonar_scaly_ok()
	await shot("03_hallow_pink_ice_pond_sonar_scaly_truffle")

	print("ScalyTruffle fishing showcase complete: zones=%s sonar=%s reel=%s tooltip=%s hallow_sonar=%s" % [
		str(zones_ok), str(sonar1_ok), str(caught_ok), str(tooltip_ok), str(sonar2_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if zones_ok and sonar1_ok and caught_ok and tooltip_ok and sonar2_ok else 1)
