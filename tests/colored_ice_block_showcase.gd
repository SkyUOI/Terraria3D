extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-COLORED-ICE-BLOCKS:
# 01: Ice converted by Blue/Purple/Red Clentaminator solutions into
#     Pink (Hallowed 164) / Purple (Corrupt 163) / Red (Flesh 200) ice cubes.
# 02: Real CopperPickaxe mining drops Purple/Pink/Red Ice Block items in inventory.
# 03: Red Ice Block tooltip; all three colored ice icons shown in hotbar/inventory.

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
	var wall_z := base.z - 4
	var origin := Vector3i(base.x - 2, base.y + 2, wall_z)
	var ice: int = world.GetBlockModel("Ice")
	var purple: int = world.GetBlockModel("PurpleIceBlock")
	var pink: int = world.GetBlockModel("PinkIceBlock")
	var red: int = world.GetBlockModel("RedIceBlock")
	var purple_cell := origin
	var pink_cell := origin + Vector3i(2, 0, 0)
	var red_cell := origin + Vector3i(4, 0, 0)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 1, origin.y - 1, origin.z - 1), Vector3(8, 5, 2))):
			break
		await physics_frame
	# Clear a small stage and place three Ice tiles (tile 161).
	for x in range(origin.x - 1, origin.x + 7):
		for y in range(origin.y - 1, origin.y + 4):
			for z in range(origin.z - 1, origin.z + 2):
				tool.set_voxel(Vector3i(x, y, z), 0)
	for cell in [purple_cell, pink_cell, red_cell]:
		tool.set_voxel(cell, ice)
	# Convert with vanilla WorldPlan tables: Corruption -> 163, Hallow -> 164, Crimson -> 200.
	var progress = world.get_node("WorldProgress")
	var purple_conv: int = int(progress.ConvertArea(purple_cell, 0, "Purple", 1))
	var pink_conv: int = int(progress.ConvertArea(pink_cell, 0, "Hallow", 1))
	var red_conv: int = int(progress.ConvertArea(red_cell, 0, "Red", 1))
	var tool2 = world.Terrain.get_voxel_tool()
	var convert_ok: bool = purple_conv == 1 and pink_conv == 1 and red_conv == 1 \
		and int(tool2.get_voxel(purple_cell)) == purple \
		and int(tool2.get_voxel(pink_cell)) == pink \
		and int(tool2.get_voxel(red_cell)) == red
	tool = null
	tool2 = null

	var cam := Camera3D.new()
	cam.fov = 44.0
	cam.near = 0.05
	world.add_child(cam)
	var row_center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 2.0, origin.y + 0.5, wall_z + 0.5))
	cam.global_position = row_center + Vector3(0.0, 0.35, 3.3)
	cam.look_at(row_center, Vector3.UP)
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 9.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = row_center + Vector3(0.0, 0.8, 2.0)
	player.visible = false

	player.ClearMainInventory()
	player.GiveItem("PurpleIceBlock", 1)
	player.GiveItem("PinkIceBlock", 1)
	player.GiveItem("RedIceBlock", 1)
	player.SelectItemById("PinkIceBlock")
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(500):
		await physics_frame
	await shot("01_colored_ice_converted_diorama")

	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectItemById("CopperPickaxe")
	var purple_mined := await _mine(purple_cell, purple)
	var pink_mined := await _mine(pink_cell, pink)
	var red_mined := await _mine(red_cell, red)
	var purple_count: int = int(player.CountInventoryItem("PurpleIceBlock"))
	var pink_count: int = int(player.CountInventoryItem("PinkIceBlock"))
	var red_count: int = int(player.CountInventoryItem("RedIceBlock"))
	var drops_ok: bool = purple_mined and pink_mined and red_mined \
		and purple_count == 1 and pink_count == 1 and red_count == 1

	# Inventory: slot 0 CopperPickaxe, slot 1 Purple, slot 2 Pink, slot 3 Red.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.RefreshAllHud()
	await _hover("InvSlot_1")
	await shot("02_colored_ice_mined_inventory")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var purple_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(str(TranslationServer.translate("Items.ItemName.PurpleIceBlock")))
	await _hover("InvSlot_3")
	await shot("03_red_ice_block_tooltip")
	var red_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(str(TranslationServer.translate("Items.ItemName.RedIceBlock")))

	print("Colored ice block showcase complete: convert=%s mined=%s/%s/%s counts=%d/%d/%d drops=%s purple_tip=%s red_tip=%s" % [
		str(convert_ok), str(purple_mined), str(pink_mined), str(red_mined),
		purple_count, pink_count, red_count, str(drops_ok), str(purple_tip_ok), str(red_tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if convert_ok and drops_ok and purple_tip_ok and red_tip_ok else 1)
