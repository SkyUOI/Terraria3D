extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-VANILLA-DUNGEON-ENTRANCES-3D:
# Captures all three vanilla Terraria 1.4.5.8 Dungeon entrance styles in 3D:
# 01/02: Legacy fortified Keep + Colonnade Porch + Old Man + Stairs (Blue)
# 03/04: 3-tier Gothic Tower + Campfire Brazier Turrets + Wrought Iron Fences + Skeletron Mosaic (Green, dusk)
# 05/06: Overgrown Pantheon Dome + 6 Pillar Trees + Moon Lord Mosaic Apse + Interior Vault (Pink)

var output := OS.get_environment("SCREENSHOT_DIR")
var free_cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _spawn_dungeon_scene(style_idx: int, color_idx: int, window_idx: int, minutes: float, dome_trees: int = -1) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = load("res://src/main.tscn").instantiate()
	world.SetDungeonEntranceOverridesForTest(style_idx, color_idx, window_idx, dome_trees)
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 72
	viewer.view_distance_vertical_ratio = 0.85
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var terrain: VoxelTerrain = world.get_node("Terrarin")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(minutes)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.visible = false
	ui.visible = false
	return [world, player, terrain]

func _dispose_scene(world: Node) -> void:
	world.ResetDungeonEntranceOverridesForTest()
	if free_cam != null and is_instance_valid(free_cam):
		free_cam.queue_free()
		free_cam = null
	world.queue_free()
	for _i in range(8):
		await process_frame

func _focus_and_shoot(world: Node, player: CharacterBody3D, terrain: VoxelTerrain,
		anchor_v: Vector3, cam_v: Vector3, target_v: Vector3, file_name: String, wait_frames: int) -> void:
	player.global_position = terrain.to_global(anchor_v)
	if free_cam == null or not is_instance_valid(free_cam):
		free_cam = Camera3D.new()
		free_cam.fov = 70.0
		free_cam.near = 0.08
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(cam_v)
	free_cam.look_at(terrain.to_global(target_v), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(18):
		await physics_frame
	await shot(file_name)

func run() -> void:
	# 1. Legacy Dungeon Entrance (Blue, Regular stained glass, daytime)
	var h1 := await _spawn_dungeon_scene(0, 0, 0, 620.0)
	var w1: Node = h1[0]
	var p1: CharacterBody3D = h1[1]
	var t1: VoxelTerrain = h1[2]
	var ds1: Vector2i = w1.get_node("WorldProgress").DungeonSite
	var cx1: float = float(ds1.x)
	var cz1: float = float(ds1.y)
	var top1: float = float(w1.DungeonTopY)
	print("Legacy: style=%s color=%s site=(%d,%d) top=%d" % [
		str(w1.PrimaryDungeonEntranceStyleForTest), str(w1.PrimaryDungeonColorForTest), ds1.x, ds1.y, int(top1)])
	await _focus_and_shoot(w1, p1, t1,
		Vector3(cx1 - 20, top1 + 8, cz1),
		Vector3(cx1 - 54, top1 + 25, cz1 + 40),
		Vector3(cx1 - 14, top1 + 11, cz1),
		"01_legacy_exterior", 200)
	await _focus_and_shoot(w1, p1, t1,
		Vector3(cx1 - 18, top1 + 5, cz1),
		Vector3(cx1 - 33, top1 + 6.0, cz1 + 5.0),
		Vector3(cx1 + 4, top1 + 8.5, cz1 - 2.0),
		"02_legacy_colonnade_interior", 50)
	await _dispose_scene(w1)

	# 2. Tower Dungeon Entrance (Green, full-scale 15x18 Skeletron Mosaic, golden late afternoon)
	var h2 := await _spawn_dungeon_scene(2, 1, 1, 1060.0)
	var w2: Node = h2[0]
	var p2: CharacterBody3D = h2[1]
	var t2: VoxelTerrain = h2[2]
	var ds2: Vector2i = w2.get_node("WorldProgress").DungeonSite
	var cx2: float = float(ds2.x)
	var cz2: float = float(ds2.y)
	var top2: float = float(w2.DungeonTopY)
	print("Tower: style=%s color=%s window=%s" % [
		str(w2.PrimaryDungeonEntranceStyleForTest), str(w2.PrimaryDungeonColorForTest), str(w2.PrimaryDungeonWindowStyleForTest)])
	await _focus_and_shoot(w2, p2, t2,
		Vector3(cx2, top2 + 26, cz2),
		Vector3(cx2 - 22, top2 + 36, cz2 + 56),
		Vector3(cx2, top2 + 30, cz2),
		"03_tower_skeletron_exterior", 200)
	await _focus_and_shoot(w2, p2, t2,
		Vector3(cx2, top2 + 20, cz2),
		Vector3(cx2 - 5.0, top2 + 5.0, cz2 + 8.5),
		Vector3(cx2, top2 + 38.0, cz2 - 6.0),
		"04_tower_interior_atrium", 50)
	await _dispose_scene(w2)

	# 3. Dome Dungeon Entrance (Pink, full-scale 15x17 Moon Lord Mosaic, Pillar Trees enabled, daytime)
	var h3 := await _spawn_dungeon_scene(1, 2, 2, 620.0, 1)
	var w3: Node = h3[0]
	var p3: CharacterBody3D = h3[1]
	var t3: VoxelTerrain = h3[2]
	var ds3: Vector2i = w3.get_node("WorldProgress").DungeonSite
	var cx3: float = float(ds3.x)
	var cz3: float = float(ds3.y)
	var top3: float = float(w3.DungeonTopY)
	print("Dome: style=%s color=%s window=%s" % [
		str(w3.PrimaryDungeonEntranceStyleForTest), str(w3.PrimaryDungeonColorForTest), str(w3.PrimaryDungeonWindowStyleForTest)])
	await _focus_and_shoot(w3, p3, t3,
		Vector3(cx3, top3 + 12, cz3),
		Vector3(cx3 - 38, top3 + 26, cz3 + 38),
		Vector3(cx3, top3 + 12, cz3),
		"05_dome_exterior", 200)
	await _focus_and_shoot(w3, p3, t3,
		Vector3(cx3, top3 + 8, cz3),
		Vector3(cx3 - 1.5, top3 + 5.5, cz3 + 12.0),
		Vector3(cx3, top3 + 11.0, cz3 - 17.0),
		"06_dome_moonlord_apse_interior", 50)
	await _dispose_scene(w3)

	print("passed")
	quit(0)
