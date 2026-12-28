extends SceneTree

# Rendered Vulkan showcase for REMIX-NATURAL-BACKGROUND-WALLS-AND-CONVERSION:
# 01: Remix Corruption sky island exterior with converted LesionBlock terrain/house.
# 02: Inside the sky island Sunplate house showing generated DiscWall converted to
#     vanilla LesionBlockWall (WallID 233) background panels.

const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: VoxelTerrain
var free_cam: Camera3D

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

func _write_remix_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 180) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 70.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func _scan_house_walls(cx: int, cz: int, top: int) -> Dictionary:
	var counts := {}
	for y in range(top + 1, top + 5):
		for z in range(cz - 2, cz + 3):
			for x in range(cx - 2, cx + 3):
				var air := Vector3i(x, y, z)
				for dir in DIRS:
					var solid: Vector3i = air + dir
					var normal: Vector3i = -dir
					if bool(world.Walls.HasWall(solid, normal)):
						var id := str(world.Walls.GetWallId(solid, normal))
						counts[id] = int(counts.get(id, 0)) + 1
	return counts

func run() -> void:
	_write_remix_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.5
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	for _i in range(1200):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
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
	player.visible = false
	world.SetWorldDifficulty("Classic")
	ui.visible = false
	await create_timer(0.8).timeout
	await process_frame

	var cx := 96
	var cz := -96
	var top := int(world.SkyIslandTopY)
	var counts := _scan_house_walls(cx, cz, top)
	var flags_ok: bool = bool(world.NaturalSkyWallsSeededForTest) \
		and bool(world.RemixWallConversionSeededForTest) \
		and str(world.RemixFinishWallIdForXForTest(cx)) == "LesionBlockWall"
	var walls_ok: bool = int(counts.get("LesionBlockWall", 0)) > 20 \
		and int(counts.get("DiscWall", 0)) == 0

	var sky_light := OmniLight3D.new()
	sky_light.light_color = Color(1.0, 0.92, 0.95)
	sky_light.light_energy = 2.2
	sky_light.omni_range = 30.0
	sky_light.shadow_enabled = false
	root.add_child(sky_light)
	sky_light.global_position = terrain.to_global(Vector3(96.0, top + 7.0, -96.0))

	# 01: exterior view of the Remix evil-converted floating island and house.
	await _look_at_site(
		Vector3(105.5, top + 5.5, -88.5),
		Vector3(96.0, top + 1.8, -96.0),
		200)
	free_cam.fov = 62.0
	await shot("01_remix_sky_island_lesion_house_exterior")

	# 02: interior room view showing LesionBlockWall panels lining the house.
	var room_light := OmniLight3D.new()
	room_light.light_color = Color(1.0, 0.88, 1.0)
	room_light.light_energy = 4.5
	room_light.omni_range = 10.0
	room_light.shadow_enabled = false
	root.add_child(room_light)
	room_light.global_position = terrain.to_global(Vector3(cx + 0.5, top + 3.0, cz + 0.5))
	await _look_at_site(
		Vector3(cx + 1.9, top + 2.9, cz + 1.9),
		Vector3(cx - 2.4, top + 2.2, cz - 2.4),
		80)
	free_cam.fov = 86.0
	await shot("02_remix_sky_island_house_lesion_wall_interior")

	var sample_path := ""
	for y in range(top + 1, top + 5):
		for z in range(cz - 2, cz + 3):
			for x in range(cx - 2, cx + 3):
				var air := Vector3i(x, y, z)
				for dir in DIRS:
					var solid: Vector3i = air + dir
					var normal: Vector3i = -dir
					if str(world.Walls.GetWallId(solid, normal)) == "LesionBlockWall":
						sample_path = str(world.Walls.GetWallTexturePathForTest(solid, normal))
	var texture_ok: bool = sample_path.ends_with("Wall_233.png")
	var ok: bool = flags_ok and walls_ok and texture_ok
	print("Remix natural walls showcase complete: ok=%s flags=%s walls=%s texture=%s LesionBlockWall=%d DiscWall=%d" % [
		str(ok), str(flags_ok), str(walls_ok), str(texture_ok),
		int(counts.get("LesionBlockWall", 0)), int(counts.get("DiscWall", 0))])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
