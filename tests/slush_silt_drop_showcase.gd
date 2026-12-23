extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-SLUSH-SILT-DROP:
# 01: SlushBlock (tile 224) and SiltBlock (tile 123) voxel diorama with Snow/Stone context.
# 02: Real CopperPickaxe mining drops SlushBlock x1 and SiltBlock x1; Slush Block tooltip.
# 03: Silt Block tooltip with vanilla Item_424 icon in the live inventory.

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

func _voxel(cell: Vector3i) -> int:
	var tool = world.Terrain.get_voxel_tool()
	var value := int(tool.get_voxel(cell))
	tool = null
	return value

func _mine(cell: Vector3i, expected_model: int) -> bool:
	for _i in range(10):
		if _voxel(cell) == 0:
			return true
		if _voxel(cell) != expected_model:
			return false
		if bool(player.HitVoxelWithTool(cell, "CopperPickaxe")) and _voxel(cell) == 0:
			return true
		await physics_frame
	return false

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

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
	var origin := Vector3i(base.x - 3, base.y + 2, base.z - 5)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 1, origin.y - 1, origin.z - 1), Vector3(7, 5, 4))):
			break
		await physics_frame
	for x in range(origin.x - 1, origin.x + 6):
		for y in range(origin.y - 1, origin.y + 4):
			for z in range(origin.z - 1, origin.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var cells := [
		[origin + Vector3i(0, 1, 0), "Snow"],
		[origin + Vector3i(2, 1, 0), "SlushBlock"],
		[origin + Vector3i(4, 1, 0), "SiltBlock"],
		[origin + Vector3i(6, 1, 0), "Stone"],
	]
	for entry in cells:
		tool.set_voxel(entry[0], int(world.GetBlockModel(str(entry[1]))))
	tool = null

	var cam := Camera3D.new()
	cam.fov = 44.0
	cam.near = 0.05
	world.add_child(cam)
	var row_center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 3.5, origin.y + 1.5, origin.z + 0.5))
	cam.global_position = row_center + Vector3(0.0, 0.35, 4.4)
	cam.look_at(row_center, Vector3.UP)
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.2
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = row_center + Vector3(0.0, 0.8, 2.4)
	player.visible = false

	# Wait for real VoxelTerrain remesh of the edited diorama.
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(500):
		await physics_frame
	await create_timer(1.5).timeout
	for _i in range(20):
		await process_frame
	await shot("01_slush_silt_voxel_diorama")

	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	var selected_ok: bool = bool(player.SelectItemById("CopperPickaxe"))
	var slush_model := int(world.GetBlockModel("SlushBlock"))
	var silt_model := int(world.GetBlockModel("SiltBlock"))
	var slush_mined := await _mine(cells[1][0], slush_model)
	var silt_mined := await _mine(cells[2][0], silt_model)
	var drops_ok := slush_mined and silt_mined \
		and int(player.CountInventoryItem("SlushBlock")) == 1 \
		and int(player.CountInventoryItem("SiltBlock")) == 1 \
		and int(player.CountInventoryItem("SnowBlock")) == 0

	# 02: inventory with Slush Block tooltip.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.RefreshAllHud()
	await _hover("InvSlot_1")
	await shot("02_slush_block_tooltip")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var slush_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.SlushBlock"))

	# 03: Silt Block tooltip.
	await _hover("InvSlot_2")
	await shot("03_silt_block_tooltip")
	var silt_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.SiltBlock"))

	print("Slush/Silt showcase complete: selected=%s drops=%s slush_tip=%s silt_tip=%s" % [
		str(selected_ok), str(drops_ok), str(slush_tip_ok), str(silt_tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if selected_ok and drops_ok and slush_tip_ok and silt_tip_ok else 1)
