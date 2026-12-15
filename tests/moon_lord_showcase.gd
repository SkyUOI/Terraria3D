extends SceneTree

# Rendered Vulkan showcase for the Moon Lord multi-part fight:
# NPC 396 Head (3x3 sheet), NPC 397 Hands, NPC 398 Core, NPC 400 True Eyes,
# and the vanilla combined boss health bar (145000 -> 50000).
# Run via capture-game.sh at 1536x900, 1280x720, 1024x768.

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
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func parts_of(kind: String) -> Array:
	var result := []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.PartKind == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result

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
		push_error("Moon Lord showcase timed out waiting for player.")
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
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	await process_frame

	var ml = scene.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await physics_frame
	await physics_frame
	await physics_frame
	if ml == null:
		push_error("Moon Lord showcase spawn failed.")
		world.queue_free()
		quit(1)
		return

	# Stage the fight high above the forest canopy so trees do not occlude the parts.
	var core_pos: Vector3 = player.global_position + Vector3(0.0, 22.0, -10.5)
	ml.TeleportWithParts(core_pos)
	ml.set_physics_process(false)
	ml.velocity = Vector3.ZERO
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.PartKind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
			part.set_physics_process(false)
	# Keep the classic head/hand silhouette explicit after teleporting for the camera.
	for part in parts_of("MoonLordHead"):
		part.global_position = core_pos + Vector3(0.0, 4.95, 0.0)
	for part in parts_of("MoonLordHandLeft"):
		part.global_position = core_pos + Vector3(-4.9, 1.05, 0.0)
	for part in parts_of("MoonLordHandRight"):
		part.global_position = core_pos + Vector3(4.9, 1.05, 0.0)

	cam.global_position = core_pos + Vector3(0.0, 3.6, 19.5)
	cam.look_at(core_pos + Vector3(0.0, 2.3, 0.0), Vector3.UP)
	await shot("01_moon_lord_full")

	# Down Head + both Hands to expose the Core and spawn the three True Eyes.
	for kind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
		for part in parts_of(kind):
			part.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await process_frame
	var eyes := parts_of("MoonLordTrueEye")
	for eye in eyes:
		eye.set_physics_process(false)
	# Let Entity._PhysicsProcess clear the 0.14s hit tint while the downed parts settle.
	for kind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
		for part in parts_of(kind):
			part.set_physics_process(true)
	for _i in range(12):
		await physics_frame
	for kind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
		for part in parts_of(kind):
			part.set_physics_process(false)
	for part in parts_of("MoonLordHead"):
		part.global_position = core_pos + Vector3(0.0, 4.95, 0.0)
	for part in parts_of("MoonLordHandLeft"):
		part.global_position = core_pos + Vector3(-4.9, 1.05, 0.0)
	for part in parts_of("MoonLordHandRight"):
		part.global_position = core_pos + Vector3(4.9, 1.05, 0.0)
	var eye_offsets := [
		Vector3(-6.2, 4.3, 1.8),
		Vector3(6.2, 4.3, 1.8),
		Vector3(0.0, -3.5, 3.0),
	]
	for i in eyes.size():
		eyes[i].global_position = core_pos + eye_offsets[i % eye_offsets.size()]

	cam.global_position = core_pos + Vector3(0.0, 3.0, 22.0)
	cam.look_at(core_pos + Vector3(0.0, 1.6, 0.0), Vector3.UP)
	await shot("02_moon_lord_core_exposed")

	cam.global_position = core_pos + Vector3(0.4, 3.0, 18.8)
	cam.look_at(core_pos + Vector3(0.0, 2.1, 0.5), Vector3.UP)
	await shot("03_moon_lord_closeup")

	print("Moon Lord showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
