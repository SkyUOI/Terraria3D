extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-CHEST-SOURCES-MUSHROOM-SHADOW-DUNGEON:
# 01: all five chest-source items in inventory with Treasure Magnet tooltip.
# 02: live MushroomCave structure chest contents (seeded vanilla 1/3 vanity roll).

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

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	await _move_mouse(pos)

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
	player.Health = 400
	player.HealthMax = 400
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame

	var items := ["MushroomHat", "MushroomVest", "MushroomPants", "TreasureMagnet", "SilverBracer"]
	player.ClearMainInventory()
	for item_id in items:
		player.GiveItem(item_id, 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_3", true, false))
	await shot("01_chest_source_items")
	var tip = ui.find_child("Tooltip", true, false)
	var tip_ok: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	var mushroom_chest: Node = null
	for node in get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.get("ChestKey")) == "MushroomCave":
			mushroom_chest = node
			break
	var chest_ok := false
	if mushroom_chest != null:
		var seed := int(world.WorldSeed)
		var expected := bool(world.MushroomChestVanityForTest(seed, 0))
		var actual := int(mushroom_chest.CountItem("MushroomHat"))
		chest_ok = actual == (1 if expected else 0)
		ui.OpenChest(mushroom_chest)
		await process_frame
		await _move_mouse(Vector2(700, 520))
		await shot("02_mushroom_cave_chest")
		print("MushroomCave chest seed=%d expected_vanity=%s hat_count=%d" % [seed, str(expected), actual])
	print("Chest stub loot showcase complete: tooltip=%s chest=%s" % [str(tip_ok), str(chest_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if tip_ok and chest_ok else 1)
