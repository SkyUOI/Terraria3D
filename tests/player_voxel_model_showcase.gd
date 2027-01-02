extends SceneTree

# Rendered Vulkan showcase for character.blend 3D voxel player model:
# 01_default_front_3q: default vanilla-tinted colors, front 3/4 view (checks facing, feet baseline, lighting)
# 02_default_third_person_back: actual in-game third-person camera behind player
# 03_custom_dyed_front_3q: distinct custom colors on all 7 channels (multi-tone shading check)
# 04_armor_red_dye: RedDye applied over clothing/boots (skin & eyes unchanged)
# 05_sitting_pose: seated pose (checks legs bend forward, not backward)
# 06_walking_stride: mid-stride walk animation (symmetric arm/leg swing)

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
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

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 25000:
		push_error("Timed out waiting for player floor.")
		world.queue_free()
		quit(1)
		return

	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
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
	player.rotation = Vector3.ZERO
	player.SetThirdPersonView(true)
	player.ClearEquippedGear()
	player.RefreshAppearance()
	await process_frame
	await process_frame

	var ppos: Vector3 = player.global_position
	var player_cam := player.get_node("FollowPlayer") as Camera3D

	# 02: actual third-person camera behind player
	player_cam.current = true
	await shot("02_default_third_person_back")

	# External showcase camera for sunlit front 3/4 angles (sun shines on front at noon-side)
	world.DayCycleNode.SetMinutes(900.0)
	cam = Camera3D.new()
	cam.fov = 38.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	# Player faces Godot -Z, so front 3/4 camera sits at -Z and slight +X.
	cam.global_position = ppos + Vector3(1.15, 0.55, -2.95)
	cam.look_at(ppos + Vector3(0.0, 0.12, 0.0), Vector3.UP)
	await shot("01_default_front_3q")

	# 03: distinct custom colors on all 7 channels
	player.SetCharacterStyleColorsForTest(
		"d93838", "22aaee", "c88a64", "e0b830", "405070", "6e36a8", "2d9c5a")
	await shot("03_custom_dyed_front_3q")

	# 04: RedDye applied over clothing/boots
	player.ClearMainInventory()
	player.GiveItem("RedDye", 1)
	player.SelectItemById("RedDye")
	player.UseSelectedItem()
	await shot("04_armor_red_dye")

	# 05: Sitting pose from side 3/4 angle so leg forward/back direction is obvious
	# Disable _Process briefly so UpdateThirdPersonWalkAnim doesn't reset the synthetic pose.
	player.ClearAppliedDye()
	player.SetCharacterStyleColorsForTest(
		"8f4d29", "2e5c9e", "fac79e", "5ca88f", "806b57", "3d5ca3", "5c3824")
	player.set_process(false)
	player.ApplyVoxelPoseForTest(0.0, false, true)
	cam.global_position = ppos + Vector3(2.45, 0.45, -1.35)
	cam.look_at(ppos + Vector3(0.0, 0.05, 0.0), Vector3.UP)
	await shot("05_sitting_pose")

	# 06: Walking stride from side 3/4 angle
	player.ApplyVoxelPoseForTest(PI * 0.5, true, false)
	await shot("06_walking_stride")

	player.ApplyVoxelPoseForTest(0.0, false, false)
	player.set_process(true)
	cam.queue_free()
	world.queue_free()
	await create_timer(0.25).timeout
	print("Player voxel model showcase passed!")
	quit(0)
