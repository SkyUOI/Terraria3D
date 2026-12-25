extends SceneTree

# Rendered Vulkan showcase for ITEM-REGISTRY-DUPLICATE-ALIAS-AND-SURFACE-WAND-FIX:
# 01: Surface1 chest generated from seed 4 with the real Wand of Sparking (ItemID 3069)
#     and its localized tooltip in the vanilla chest UI.
# 02: Inventory showing BandOfRegeneration/CloudInABottle/WandOfSparking/LeatherWhip
#     resolving their explicit item definitions and model-backed icons.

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

func _write_seed4_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 4,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)

func _move_mouse(pos: Vector2) -> void:
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	Input.warp_mouse(pos)
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	root.push_input(motion, true)
	await process_frame
	await process_frame

func run() -> void:
	_write_seed4_world_file()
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
	ui.visible = true
	await create_timer(0.8).timeout

	var surface1: Node = null
	for node in get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "Surface1":
			surface1 = node
			break
	var wand_count: int = int(surface1.CountItem("WandOfSparking")) if surface1 != null else -1
	var broken_count: int = int(surface1.CountItem("WandofSparking")) if surface1 != null else -1
	var chest_open := false
	if surface1 != null:
		ui.OpenChest(surface1)
		await process_frame
		await process_frame
		var slot := ui.find_child("ChestSlot_0", true, false) as Control
		if slot != null:
			await _move_mouse(slot.get_global_rect().get_center())
		await shot("01_surface1_wand_of_sparking_chest")
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		chest_open = tooltip != null and tooltip.visible and tooltip.is_visible_in_tree()
		ui.SetPlayerInventoryOpen(false)
		await process_frame

	player.ClearMainInventory()
	for item_id in ["BandOfRegeneration", "CloudInABottle", "WandOfSparking", "LeatherWhip"]:
		player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var inv_slot := ui.find_child("InvSlot_2", true, false) as Control
	if inv_slot != null:
		await _move_mouse(inv_slot.get_global_rect().get_center())
	await shot("02_alias_items_inventory")
	var inv_tip := ui.find_child("Tooltip", true, false) as Control
	var inv_tooltip_ok: bool = inv_tip != null and inv_tip.visible and inv_tip.is_visible_in_tree()
	var ok: bool = surface1 != null and wand_count == 1 and broken_count == 0 and chest_open and inv_tooltip_ok
	print("Item registry alias showcase complete: ok=%s wand=%d broken=%d chest_tip=%s inv_tip=%s" % [
		str(ok), wand_count, broken_count, str(chest_open), str(inv_tooltip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
