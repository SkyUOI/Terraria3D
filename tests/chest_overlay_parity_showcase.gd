extends SceneTree

# Rendered Vulkan showcase for UI-CHEST-OVERLAY-VANILLA-PARITY:
# 01_chest_overlay: vanilla ChestUI grid (73,258) 39.26 slots, title at (504,258),
# Loot All / Deposit All / Quick Stack at x=506 y centers 298/324/350.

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
	await create_timer(0.3).timeout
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
	await create_timer(1.2).timeout

	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	for x in 2:
		for z in 2:
			tool.set_voxel(anchor + Vector3i(x, -1, z), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectItemById("IceChest")
	var placed: bool = player.PlaceSelectedBlockAt(anchor)
	var chest = get_nodes_in_group("storage_chests").back() if not get_nodes_in_group("storage_chests").is_empty() else null
	if chest != null:
		chest.AddItem("CopperPickaxe", 1, 0)
		chest.AddItem("Torch", 24, 0)
		chest.AddItem("LesserHealingPotion", 3, 0)
		chest.AddItem("Wood", 40, 0)
		ui.OpenChest(chest)
		await process_frame
		await process_frame
	await shot("01_chest_overlay")
	print("Chest overlay parity showcase complete: placed=%s chest=%s" % [str(placed), str(chest != null)])
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if placed and chest != null else 1)
