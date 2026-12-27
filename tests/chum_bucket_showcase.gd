extends SceneTree

# Rendered Vulkan showcase for FISHING-CHUM-BUCKET-THROW-AND-BONUS:
# 01: Three Chum Buckets floating on the Forest starter pond with Chum Bucket selected in HUD.
# 02: Close-up of the floating Projectile_820 Chum Bucket sprite at the waterline.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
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

func _write_world_file() -> void:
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
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _ensure_cam() -> void:
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.name = "ChumBucketShowcaseCamera"
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true

func _frame_camera(local_cam: Vector3, local_target: Vector3, fov: float, wait_frames: int = 180) -> void:
	_ensure_cam()
	free_cam.fov = fov
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func run() -> void:
	_write_world_file()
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
	var settled := player.is_on_floor()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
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
	ui.visible = true
	await create_timer(0.8).timeout
	await process_frame

	var pond_world: Vector3 = world.StarterPondWorldCenter
	var pond_local: Vector3 = terrain.to_local(pond_world)
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 20)
	player.GiveItem("ChumBucket", 5)
	assert(player.SelectItemById("ChumBucket"))
	var offsets := [Vector3(-0.85, 0.25, 0.35), Vector3(0.0, 0.25, -0.15), Vector3(0.85, 0.25, 0.30)]
	var chums: Array = []
	for off in offsets:
		var c = player.ThrowChumBucketForTest(pond_world + off, Vector3.ZERO)
		if c != null:
			chums.append(c)
	for _i in range(240):
		await physics_frame
		var ready := true
		for c in chums:
			if not bool(c.InWater):
				ready = false
		if ready:
			break
	var active := 0
	for c in chums:
		if is_instance_valid(c) and bool(c.ActiveForFishing):
			active += 1
	var ok_base := settled and active == 3 and chums.size() == 3
	# Keep the selected hotbar slice near the pond so HUD shows the fishing/chum loadout.
	player.global_position = terrain.to_global(pond_local + Vector3(-5.0, 1.0, 6.0))

	# 01: Wide pond view with three floating chum buckets.
	await _frame_camera(pond_local + Vector3(-5.4, 4.6, 7.2), pond_local + Vector3(0.0, 0.75, 0.0), 52.0, 200)
	await shot("01_chum_buckets_floating_in_pond")

	# 02: Close-up of one floating Chum Bucket sprite at the waterline.
	var focus_local: Vector3 = terrain.to_local(pond_world + offsets[2])
	await _frame_camera(focus_local + Vector3(2.2, 1.5, 2.6),
		focus_local + Vector3(0.0, 0.25, 0.0), 46.0, 60)
	await shot("02_chum_bucket_closeup")

	var ok: bool = ok_base and active == 3
	print("Chum bucket showcase complete: ok=%s settled=%s active=%d pond_world=%s pond_local=%s" % [
		str(ok), str(settled), active, str(pond_world), str(pond_local)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
