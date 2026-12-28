extends SceneTree

# Rendered Vulkan showcase for MINING-FALLING-FLUID-SPLASH-DUST:
# Four falling Sand blocks pass through Water/Lava/Honey/Shimmer cells and emit the
# authentic vanilla 10-puff Dust bursts (DustID 33/35/152/308) on entry.
# Run via bash scripts/capture-game.sh fluid_splash_dust_1280x720 tests/fluid_splash_dust_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, settle_seconds: float = 0.04) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(2):
		await process_frame
	if settle_seconds > 0.0:
		await create_timer(settle_seconds).timeout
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
	ui.visible = false
	await create_timer(0.5).timeout
	await process_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := Vector3i(base.x - 3, base.y + 2, base.z - 5)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 3, origin.y - 2, origin.z - 3), Vector3(14, 12, 6))):
			break
		await physics_frame
	for x in range(origin.x - 3, origin.x + 11):
		for y in range(origin.y - 2, origin.y + 10):
			for z in range(origin.z - 3, origin.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	var fluid_types := [1, 2, 3, 4]
	var cols: Array[Vector3i] = []
	for i in range(4):
		var col := origin + Vector3i(i * 2, 0, 0)
		cols.append(col)
		tool.set_voxel(col, stone)
		world.FluidSystem.SetSimulationCell(col + Vector3i(0, 4, 0), int(fluid_types[i]), 8)
	tool = null
	player.ClearMainInventory()
	player.GiveItem("SandBlock", 4)
	player.SelectItemById("SandBlock")
	for col in cols:
		player.PlaceSelectedBlockAt(col + Vector3i(0, 7, 0))
	var system: Node = world.get_node("FallingBlockSystem")
	system.set_physics_process(false)

	var cam := Camera3D.new()
	cam.fov = 42.0
	cam.near = 0.05
	world.add_child(cam)
	var center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 3.0, origin.y + 4.3, origin.z + 0.5))
	cam.global_position = center + Vector3(0.0, 0.5, 4.4)
	cam.look_at(center, Vector3.UP)
	var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if follow_cam != null:
		follow_cam.current = false
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 12.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(0.0, 1.0, 3.0)
	player.visible = false
	for _i in range(20):
		await process_frame

	var guard := 0
	while guard < 180 and get_nodes_in_group("fluid_splash_dust").size() < 4:
		player.AdvanceFallingBlocksForTest(1)
		guard += 1
	var bursts := get_nodes_in_group("fluid_splash_dust")
	var ids := []
	for node in bursts:
		if is_instance_valid(node):
			ids.append(int(node.DustId))
	var ok: bool = bursts.size() >= 4 and ids.has(33) and ids.has(35) and ids.has(152) and ids.has(308)
	await shot("01_four_fluid_splash_dust")
	print("FLUID_SPLASH_DUST_SHOWCASE=%s bursts=%d ids=%s ticks=%d" % [
		str(ok), bursts.size(), str(ids), guard])
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0 if ok else 1)
