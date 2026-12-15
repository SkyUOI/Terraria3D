extends SceneTree

# Vulkan showcase for the new Plantera bulb and 3D crafting stations
# (Mythril Anvil, Orichalcum Anvil, Lunar Crafting Station, Demon Altar).

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Crafting prop showcase timed out.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")

	cam = Camera3D.new()
	cam.fov = 55.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	await process_frame

	# Place the two hardmode anvils and the Lunar Crafting Station in front of the player.
	var base := Vector3i((player.global_position / 0.5).floor())
	var place_specs := [
		["MythrilAnvil", Vector3i(-2, 1, -1)],
		["OrichalcumAnvil", Vector3i(0, 1, -1)],
		["LunarCraftingStation", Vector3i(2, 1, -1)],
	]
	for spec in place_specs:
		player.GiveItem(spec[0], 1)
		player.SelectItemById(spec[0])
		player.PlaceSelectedBlockAt(base + spec[1])
	await physics_frame
	for station in get_nodes_in_group("placed_station"):
		if station.StationId == "DemonAltar":
			station.global_position = player.global_position + Vector3(-3.0, 0.1, -4.4)
			break
	scene.MarkBossDefeated("TheDestroyer")
	scene.MarkBossDefeated("TheTwins")
	scene.MarkBossDefeated("SkeletronPrime")
	scene.RefreshPlanteraBulbs()
	await process_frame
	var bulbs := get_nodes_in_group("plantera_bulb")
	if bulbs.size() > 0:
		bulbs[0].global_position = player.global_position + Vector3(4.4, 0.1, -3.0)
	cam.global_position = player.global_position + Vector3(0.0, 2.2, 5.4)
	cam.look_at(player.global_position + Vector3(0.0, 0.6, -2.2), Vector3.UP)
	await shot("01_plantera_bulb_and_crafting_stations")

	print("Crafting prop showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
