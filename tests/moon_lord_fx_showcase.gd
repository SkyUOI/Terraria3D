extends SceneTree

# Rendered Vulkan showcase for COM-05 Moon Lord attack fidelity:
# authentic Projectile_452/454/456/462 sprites, Moon Leech Clot + Moon Bite (Buff_145)
# HUD icon, and the hand/True Eye Phantasmal Sphere patterns.
# Run via capture-game.sh at 1536x900, 1280x900 and 1024x768.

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

func stage_sprite(origin: Vector3, sprite_name: String, frames: int, pixel: float,
		fps: float, radius: float, color: Color, damage: int) -> Node:
	var proj = scene.SpawnManager.SpawnHostileProjectile(
		origin, Vector3.ZERO, color, damage, radius, 99.0, player,
		sprite_name, frames, pixel, fps, true, "", null)
	if proj != null:
		proj.set_physics_process(false)
		proj.global_position = origin
	return proj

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
		push_error("Moon Lord FX showcase timed out waiting for player.")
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
		push_error("Moon Lord FX showcase spawn failed.")
		world.queue_free()
		quit(1)
		return

	var core_pos: Vector3 = player.global_position + Vector3(0.0, 22.0, -10.5)
	ml.TeleportWithParts(core_pos)
	ml.set_physics_process(false)
	ml.velocity = Vector3.ZERO
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)
	for part in parts_of("MoonLordHead"):
		part.global_position = core_pos + Vector3(0.0, 4.95, 0.0)
	for part in parts_of("MoonLordHandLeft"):
		part.global_position = core_pos + Vector3(-4.9, 1.05, 0.0)
	for part in parts_of("MoonLordHandRight"):
		part.global_position = core_pos + Vector3(4.9, 1.05, 0.0)

	# 1. Moon Leech Clot (Projectile_456) in flight beside the Moon Lord, with the
	# Moon Bite (Buff_145) debuff icon and 8s timer visible on the HUD.
	player.ApplyBuff("MoonBite", 8.0)
	var head = parts_of("MoonLordHead")[0] if parts_of("MoonLordHead").size() > 0 else null
	var leech = scene.SpawnManager.SpawnMoonLeechClot(
		core_pos + Vector3(-2.6, 2.4, 4.4), Vector3(1.2, 0.2, 3.0), ml, head, player)
	if leech != null:
		leech.set_physics_process(false)
		leech.global_position = core_pos + Vector3(-2.6, 2.4, 4.4)
	cam.global_position = core_pos + Vector3(0.0, 3.7, 16.0)
	cam.look_at(core_pos + Vector3(0.0, 2.8, 0.0), Vector3.UP)
	await shot("01_moon_leech_moonbite")
	if leech != null and is_instance_valid(leech):
		leech.queue_free()
	player.RemoveBuff("MoonBite")
	await process_frame

	# 2. Authentic Phantasmal Sphere (454), Eye (452) and Bolt (462) patterns staged
	# around the Moon Lord, matching the hand/True Eye volleys.
	var sphere_color := Color(0.65, 0.45, 1.0)
	var eye_color := Color(1.0, 0.55, 0.85)
	var bolt_color := Color(0.55, 0.85, 1.0)
	var sphere_offsets := [
		Vector3(-4.1, 4.8, 3.3), Vector3(0.0, 5.5, 4.0), Vector3(4.1, 4.8, 3.3),
	]
	for off in sphere_offsets:
		stage_sprite(core_pos + off, "Projectile_454", 2, 0.03, 6.0, 0.5, sphere_color, 40)
	var eye_offsets := [
		Vector3(-6.6, 2.0, 2.8), Vector3(-2.3, 0.9, 4.5), Vector3(2.3, 0.9, 4.5), Vector3(6.6, 2.0, 2.8),
	]
	for off in eye_offsets:
		stage_sprite(core_pos + off, "Projectile_452", 1, 0.041, 8.0, 0.28, eye_color, 35)
	var bolt_offsets := [
		Vector3(-3.0, 7.7, 4.4), Vector3(3.0, 7.7, 4.4), Vector3(0.0, 1.2, 5.4),
	]
	for off in bolt_offsets:
		stage_sprite(core_pos + off, "Projectile_462", 5, 0.028, 12.0, 0.24, bolt_color, 35)
	cam.global_position = core_pos + Vector3(0.0, 3.9, 16.6)
	cam.look_at(core_pos + Vector3(0.0, 3.0, 0.0), Vector3.UP)
	await shot("02_phantasmal_patterns")

	cam.global_position = core_pos + Vector3(0.0, 4.6, 11.8)
	cam.look_at(core_pos + Vector3(0.0, 3.5, 0.5), Vector3.UP)
	await shot("03_phantasmal_closeup")

	print("Moon Lord FX showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
