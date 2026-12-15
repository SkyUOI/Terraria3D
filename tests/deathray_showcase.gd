extends SceneTree

# Rendered Vulkan showcase for COM-12 Phantasmal Deathray:
# 01: Moon Lord Head continuous 75-damage Projectile_455/Extra_21/Extra_22 deathray
# 02: True Eye of Cthulhu thinner 0.4x scale 50-damage deathray
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func parts_of(kind: String) -> Array:
	var result := []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.PartKind == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result

func freeze_parts() -> void:
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)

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
		push_error("Deathray showcase timed out waiting for player.")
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

	# Stage both combatants in the sky so the continuous beam sweep reads clearly.
	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await physics_frame
	await process_frame

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 4.9, 14.5)
	cam.look_at(stage + Vector3(0.0, 3.8, -2.0), Vector3.UP)
	await process_frame

	var ml = scene.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await physics_frame
	await physics_frame
	if ml == null:
		push_error("Deathray showcase failed to spawn Moon Lord.")
		world.queue_free()
		quit(1)
		return
	var core_pos: Vector3 = stage + Vector3(0.0, 2.8, -3.5)
	ml.TeleportWithParts(core_pos)
	ml.set_physics_process(false)
	ml.velocity = Vector3.ZERO
	await physics_frame
	freeze_parts()

	# 1. Head Phantasmal Deathray sweeping across the player (freeze around tick 76).
	var heads := parts_of("MoonLordHead")
	if heads.is_empty():
		push_error("Deathray showcase missing Moon Lord Head.")
		world.queue_free()
		quit(1)
		return
	var head = heads[0]
	head.global_position = core_pos + Vector3(0.0, 4.95, 0.0)
	var head_beam = head.ForceSpawnDeathray()
	if head_beam == null:
		push_error("Deathray showcase failed to spawn Head Deathray.")
		world.queue_free()
		quit(1)
		return
	var deadline: int = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < deadline and float(head_beam.AgeTicks) < 76.0:
		await physics_frame
	head_beam.set_physics_process(false)
	await shot("01_head_deathray")
	if is_instance_valid(head_beam):
		head_beam.queue_free()
	await process_frame

	# 2. Downed Head spawns a True Eye; stage its thinner 0.4x scale deathray.
	for k in ["MoonLordHandLeft", "MoonLordHandRight"]:
		var arr := parts_of(k)
		if not arr.is_empty():
			arr[0].global_position = core_pos + Vector3(-4.9 if k == "MoonLordHandLeft" else 4.9, 1.05, 0.0)
	head.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await physics_frame
	await physics_frame
	await process_frame
	var eyes := parts_of("MoonLordTrueEye")
	if eyes.is_empty():
		push_error("Deathray showcase failed to spawn True Eye.")
		world.queue_free()
		quit(1)
		return
	var eye = eyes[0]
	eye.global_position = stage + Vector3(-3.6, 5.2, -2.4)
	freeze_parts()
	eye.set_physics_process(false)
	var eye_beam = eye.ForceSpawnDeathray()
	if eye_beam == null:
		push_error("Deathray showcase failed to spawn True Eye Deathray.")
		world.queue_free()
		quit(1)
		return
	# Let the True Eye beam sweep while the part stays staged in place.
	eye.set_physics_process(false)
	eye_beam.set_physics_process(true)
	deadline = Engine.get_physics_frames() + 300
	while Engine.get_physics_frames() < deadline and float(eye_beam.AgeTicks) < 78.0:
		# Keep the beam origin pinned to the staged True Eye while its physics runs.
		eye.global_position = stage + Vector3(-3.6, 5.2, -2.4)
		await physics_frame
	eye.global_position = stage + Vector3(-3.6, 5.2, -2.4)
	eye_beam.set_physics_process(true)
	eye_beam.set_physics_process(false)
	await shot("02_true_eye_deathray")

	print("Deathray showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
