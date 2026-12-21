extends SceneTree

# Rendered Vulkan showcase for ART-F24 fishing crate parity:
# 01 All 26 placed fishing crates in a clean sky gallery (2x2 tile models).
# 02 Backpack inventory holding all 26 crate items; GoldenCrate and LavaCrate
#    opened via vanilla right-click producing their real vanilla loot icons.
# 03 Table-supported WoodenCrate with a Bowl on its solid top, stacked IronCrate +
#    GoldenCrate, and the player standing on top (collision + support showcase).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var gallery_origin: Vector3i

const CRATE_IDS := [
	"WoodenCrate", "IronCrate", "GoldenCrate", "CorruptFishingCrate", "CrimsonFishingCrate",
	"DungeonFishingCrate", "FloatingIslandFishingCrate", "HallowedFishingCrate", "JungleFishingCrate",
	"WoodenCrateHard", "IronCrateHard", "GoldenCrateHard", "CorruptFishingCrateHard",
	"CrimsonFishingCrateHard", "DungeonFishingCrateHard", "FloatingIslandFishingCrateHard",
	"HallowedFishingCrateHard", "JungleFishingCrateHard", "FrozenCrate", "FrozenCrateHard",
	"OasisCrate", "OasisCrateHard", "LavaCrate", "LavaCrateHard", "OceanCrate", "OceanCrateHard",
]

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

func _right_click(slot_name: String) -> void:
	var event := InputEventMouseButton.new()
	event.pressed = true
	event.button_index = MOUSE_BUTTON_RIGHT
	var slot := ui.find_child(slot_name, true, false)
	if slot != null:
		slot.gui_input.emit(event)

func _zero_rolls(count: int = 256) -> Array:
	var rolls: Array = []
	for _i in range(count):
		rolls.append(0)
	return rolls

func _place_item(item_id: String, anchor: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(anchor))

func _crate_at(cell: Vector3i):
	for node in get_nodes_in_group("fishing_crates"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == cell:
			return node
	return null

func _fit_for_viewport() -> float:
	var aspect: float = root.size.x / maxf(root.size.y, 1.0)
	return maxf(1.0, 1.7 / aspect)

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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
			npc.velocity = Vector3.ZERO
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.SetThirdPersonView(false)
	player.PlayerModel.visible = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true

	# Build the gallery well above the forest canopy so the sky chunk streams cleanly.
	var p_local: Vector3 = world.Terrain.to_local(player.global_position)
	var origin := Vector3i(int(floor(p_local.x)) - 16, int(floor(p_local.y)) + 90, int(floor(p_local.z)) - 8)
	gallery_origin = origin
	var floor_y: int = origin.y
	player.global_position = world.Terrain.to_global(Vector3(origin.x + 15.5, floor_y + 4.0, origin.z + 12.5))
	await create_timer(1.2).timeout
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(32):
		for z in range(26):
			tool.set_voxel(Vector3i(origin.x + x, floor_y, origin.z + z), stone)
	for x in range(32):
		for y in range(1, 6):
			tool.set_voxel(Vector3i(origin.x + x, floor_y + y, origin.z), stone)
	await create_timer(1.5).timeout
	for _i in range(15):
		await process_frame

	cam = Camera3D.new()
	cam.name = "CrateShowcaseCamera"
	cam.fov = 56.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	# Row 1 (9), Row 2 (9), Row 3 (8) display all 26 crates with walkways.
	var display_floor: int = floor_y + 1
	var placed := 0
	for i in range(9):
		if _place_item(str(CRATE_IDS[i]), Vector3i(origin.x + 3 + i * 3, display_floor, origin.z + 3)):
			placed += 1
	for i in range(9):
		if _place_item(str(CRATE_IDS[9 + i]), Vector3i(origin.x + 4 + i * 3, display_floor, origin.z + 9)):
			placed += 1
	for i in range(8):
		if _place_item(str(CRATE_IDS[18 + i]), Vector3i(origin.x + 5 + i * 3, display_floor, origin.z + 15)):
			placed += 1
	player.ClearMainInventory()
	await create_timer(1.5).timeout
	for _i in range(20):
		await process_frame
	var all_crates := get_nodes_in_group("fishing_crates").size()

	# 01: all 26 crates on display.
	var fit := _fit_for_viewport()
	var target := Vector3(origin.x + 15.5, floor_y + 2.4, origin.z + 9.5)
	cam.global_position = world.Terrain.to_global(target + Vector3(0.0, 8.0, 19.5) * fit)
	cam.look_at(world.Terrain.to_global(target), Vector3.UP)
	await process_frame
	await process_frame
	await shot("01_crates_all_26_display")
	print("Crate showcase display: placed=%d group=%d" % [placed, all_crates])

	# 02: inventory with all 26 crates, then right-click-open GoldenCrate and LavaCrate.
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	for i in range(CRATE_IDS.size()):
		player.GiveItem(str(CRATE_IDS[i]), 1)
	player.SetCrateRollQueueForTest(_zero_rolls())
	await process_frame
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	_right_click("InvSlot_2")
	await process_frame
	await process_frame
	_right_click("InvSlot_22")
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await process_frame
	var inventory_ok: bool = bool(ui.PlayerInventoryOpen) \
		and int(player.CountInventoryItem("GoldenCrate")) == 0 \
		and int(player.CountInventoryItem("LavaCrate")) == 0 \
		and int(player.CountInventoryItem("LifeCrystal")) == 1 \
		and int(player.CountInventoryItem("EnchantedSword")) == 1 \
		and int(player.CountInventoryItem("LavaCharm")) == 1 \
		and int(player.CountInventoryItem("Hellforge")) == 1 \
		and int(player.CountInventoryItem("SilverOre")) == 25 \
		and int(player.TotalCopperCoins) == 130000
	await shot("02_crates_inventory_loot")
	print("Crate showcase inventory: open=%s ok=%s copper=%d" % [
		str(ui.PlayerInventoryOpen), str(inventory_ok), int(player.TotalCopperCoins)])
	ui.SetPlayerInventoryOpen(false)
	player.SetCrateRollQueueForTest(null)
	await process_frame
	await process_frame

	# 03: table-supported crate + Bowl on top, stacked crates, player standing atop.
	var floor_surface: int = floor_y + 1
	var table_cell := Vector3i(origin.x + 5, floor_surface + 2, origin.z + 20)
	var tables_ok := true
	for dz in 2:
		if not _place_item("AshWoodTable", Vector3i(table_cell.x + 1, floor_surface, table_cell.z + dz)):
			tables_ok = false
	var table_crate_ok := _place_item("WoodenCrate", table_cell)
	var bowl_ok := _place_item("Bowl", table_cell + Vector3i(0, 2, 0))
	var stack_cell := Vector3i(origin.x + 11, floor_surface, origin.z + 20)
	var stack_bottom_ok := _place_item("IronCrate", stack_cell)
	var stack_top_ok := _place_item("GoldenCrate", stack_cell + Vector3i.UP * 2)
	player.ClearMainInventory()
	await process_frame
	var stack_top = _crate_at(stack_cell + Vector3i.UP * 2)
	var player_on_crate := false
	if stack_top != null and stack_top_ok:
		player.SetThirdPersonView(true)
		player.PlayerModel.visible = true
		var feet_offset := 1.0
		if player.BodyShape != null and player.BodyShape.shape is CapsuleShape3D:
			feet_offset = float(player.BodyShape.shape.height) * 0.5
		player.global_position = Vector3(
			stack_top.global_position.x,
			stack_top.global_position.y + 1.0 + feet_offset,
			stack_top.global_position.z)
		player.velocity = Vector3.ZERO
		player.rotation.y = PI
		player_on_crate = true
	await process_frame
	var target3 := Vector3(origin.x + 8.5, floor_surface + 3.0, origin.z + 20.5)
	var fit3 := _fit_for_viewport()
	cam.fov = 55.0
	cam.global_position = world.Terrain.to_global(target3 + Vector3(0.0, 4.2, 11.5) * fit3)
	cam.look_at(world.Terrain.to_global(target3), Vector3.UP)
	await process_frame
	await process_frame
	await shot("03_crates_table_stack_player")
	var support_ok: bool = tables_ok and table_crate_ok and bowl_ok and stack_bottom_ok and stack_top_ok and player_on_crate \
		and get_nodes_in_group("floor_models").size() >= 3 \
		and _crate_at(table_cell) != null \
		and _crate_at(stack_cell) != null \
		and _crate_at(stack_cell + Vector3i.UP * 2) != null
	print("Crate showcase support: tables=%s crate=%s bowl=%s stack=%s/%s player=%s ok=%s" % [
		str(tables_ok), str(table_crate_ok), str(bowl_ok), str(stack_bottom_ok), str(stack_top_ok),
		str(player_on_crate), str(support_ok)])

	var all_ok: bool = placed == 26 and all_crates == 26 and inventory_ok and support_ok
	print("Crate showcase complete: display=%s inventory=%s support=%s ok=%s" % [
		str(placed == 26 and all_crates == 26), str(inventory_ok), str(support_ok), str(all_ok)])
	world.queue_free()
	await create_timer(1.0).timeout
	quit(0 if all_ok else 1)
