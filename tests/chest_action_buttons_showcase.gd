extends SceneTree

# Rendered Vulkan showcase for UI-CHEST-ACTION-BUTTONS-VANILLA-SCALE-HOVER:
# 01: IceChest open with Loot All / Deposit All / Quick Stack at vanilla 0.75 scale.
# 02: Loot All hovered, eased to 1.0 scale with gold MouseText.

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
	await process_frame
	await process_frame
	await create_timer(0.4).timeout

	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
			tool.set_voxel(anchor + Vector3i(x, -1, z), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectItemById("IceChest")
	var placed: bool = player.PlaceSelectedBlockAt(anchor)
	var chest: Node3D = get_nodes_in_group("storage_chests").back() if placed else null
	if chest != null:
		chest.AddItem("Wood", 18, 0)
		chest.AddItem("IronBar", 4, 0)
		player.global_position = chest.global_position + Vector3(0, 0.5, 2.0)
		var camera := Camera3D.new()
		world.add_child(camera)
		camera.global_position = chest.global_position + Vector3(0.9, 1.1, 3.1)
		camera.look_at(chest.global_position + Vector3.UP * 0.4)
		camera.make_current()
		await process_frame
		await process_frame
		ui.OpenChest(chest)
		await process_frame
		await create_timer(0.4).timeout
	var opened: bool = chest != null and ui.PlayerInventoryOpen
	var default_ok := opened
	if opened:
		for i in range(3):
			var btn := ui.find_child("ChestAction%d" % i, true, false) as Button
			if btn == null or not btn.scale.is_equal_approx(Vector2(0.75, 0.75)) \
				or int(btn.get_theme_font_size("font_size")) != 19:
				default_ok = false
	await shot("01_chest_actions_default_075")
	var hover_ok := false
	if opened:
		var loot := ui.find_child("ChestAction0", true, false) as Button
		loot.emit_signal("mouse_entered")
		for _i in range(24):
			await process_frame
		var scale := float(ui.ChestActionScaleForTest(0))
		hover_ok = loot != null and scale >= 0.95 and loot.scale.is_equal_approx(Vector2(scale, scale)) \
			and loot.get_theme_color("font_hover_color").is_equal_approx(Color(1.0, 231.0 / 255.0, 69.0 / 255.0, 1.0))
	await shot("02_chest_actions_hover_100")
	print("Chest action buttons showcase complete: placed=%s open=%s default=%s hover=%s" % [
		str(placed), str(opened), str(default_ok), str(hover_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if placed and opened and default_ok and hover_ok else 1)
