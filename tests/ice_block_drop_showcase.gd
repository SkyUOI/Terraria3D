extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-ICEBLOCK-ICE-TILE-DROP:
# 01: 3D Snow/Ice voxel diorama with IceBlock/SnowBlock hotbar icons.
# 02: Real CopperPickaxe Ice tile break drops Ice Block (664), inventory tooltip.
# 03: Real Snow tile break drops Snow Block (593), inventory tooltip.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func _voxel_at(cell: Vector3i) -> int:
	var tool = world.Terrain.get_voxel_tool()
	return int(tool.get_voxel(cell))

func _mine(cell: Vector3i, expected_model: int) -> bool:
	for _i in range(4):
		if _voxel_at(cell) != expected_model:
			return false
		if bool(player.HitVoxelWithTool(cell, "CopperPickaxe")):
			return _voxel_at(cell) == 0
		await physics_frame
	return false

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
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var wall_z := base.z - 5
	var origin := Vector3i(base.x - 2, base.y + 2, wall_z)
	var snow: int = world.GetBlockModel("Snow")
	var ice: int = world.GetBlockModel("Ice")
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 1, origin.y - 1, origin.z - 1), Vector3(7, 5, 2))):
			break
		await physics_frame
	# Clear a small 3D cavity for the diorama, then build a 5x3 Snow/Ice wall.
	for x in range(origin.x - 1, origin.x + 6):
		for y in range(origin.y - 1, origin.y + 4):
			for z in range(origin.z - 1, origin.z + 2):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var pattern := [
		[ice, snow, ice, snow, ice],
		[snow, ice, snow, ice, snow],
		[snow, snow, ice, snow, snow],
	]
	for row in range(3):
		for col in range(5):
			tool.set_voxel(Vector3i(origin.x + col, origin.y + row, wall_z), int(pattern[row][col]))
	# Wide ice floor slab in front of the wall.
	for x in range(origin.x, origin.x + 5):
		for z in range(origin.z + 1, origin.z + 5):
			tool.set_voxel(Vector3i(x, origin.y - 1, z), ice)
	tool = null

	var cam := Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	world.add_child(cam)
	var wall_center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 2.0, origin.y + 1.2, wall_z + 0.5))
	cam.global_position = wall_center + Vector3(0.0, 0.5, 4.2)
	cam.look_at(wall_center, Vector3.UP)
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.95, 0.98, 1.0)
	fill.light_energy = 2.2
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = wall_center + Vector3(0.0, 1.2, 2.5)
	player.visible = false

	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.GiveItem("IceBlock", 1)
	player.GiveItem("SnowBlock", 1)
	player.SelectItemById("IceBlock")
	# Large voxel edits need time for VoxelTerrain chunk remeshing before capture.
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(500):
		await physics_frame
	await shot("01_ice_snow_voxel_diorama")

	# Mine one Ice tile and one Snow tile with real CopperPickaxe strikes.
	var ice_cell := Vector3i(origin.x + 2, origin.y + 2, wall_z)
	var snow_cell := Vector3i(origin.x + 0, origin.y + 2, wall_z)
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectItemById("CopperPickaxe")
	var ice_mined := await _mine(ice_cell, ice)
	var snow_mined := await _mine(snow_cell, snow)
	var ice_count: int = int(player.CountInventoryItem("IceBlock"))
	var snow_count: int = int(player.CountInventoryItem("SnowBlock"))
	var drops_ok: bool = ice_mined and snow_mined and ice_count == 1 and snow_count == 1

	# Inventory: slot 0 CopperPickaxe, slot 1 IceBlock, slot 2 SnowBlock.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover("InvSlot_1")
	await shot("02_ice_block_mined_inventory")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var ice_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(str(TranslationServer.translate("Items.ItemName.IceBlock")))

	await _hover("InvSlot_2")
	await shot("03_snow_block_mined_inventory")
	var snow_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(str(TranslationServer.translate("Items.ItemName.SnowBlock")))

	print("Ice block drop showcase complete: ice_mined=%s snow_mined=%s ice=%d snow=%d drops_ok=%s ice_tip=%s snow_tip=%s" % [
		str(ice_mined), str(snow_mined), ice_count, snow_count, str(drops_ok), str(ice_tip_ok), str(snow_tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if drops_ok and ice_tip_ok and snow_tip_ok else 1)
