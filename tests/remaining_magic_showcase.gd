extends SceneTree

# Rendered Vulkan showcase for MAGIC-WEAPONS-REMAINING-FOUR:
# Magical Harp notes (76-78), Shadowbeam Staff beam, Soul Drain field (476),
# Toxic Flask (510) and its shattering gas clouds (511-513).
# Run: bash scripts/capture-game.sh remaining_magic_showcase tests/remaining_magic_showcase.gd 1536x900

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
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

func add_shot(item_id: String, sprite: String, pixel: float, pos: Vector3, color: Color) -> Node:
	var p = load("res://src/items/MagicProjectile.cs").new()
	p.OwnerPlayer = player
	p.SourceItemId = item_id
	p.SpriteName = sprite
	p.SpriteFrames = 1
	p.SpriteColumns = 1
	p.SpriteRows = 1
	p.SpritePixelWorldSize = pixel
	p.SpriteFps = 10.0
	p.BoltColor = color
	p.Kind = 2
	p.Damage = 1
	p.LifeSeconds = 100.0
	p.Velocity = Vector3.ZERO
	world.add_child(p)
	p.global_position = pos
	p.set_physics_process(false)
	return p

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	for _i in range(1800):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 55000:
		push_error("Remaining magic showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 5000
	player.ManaMax = 5000
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.0, -1.0)
	player.UseHeldOverrideForTest = false
	player.SetThirdPersonView(true)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await physics_frame
	await physics_frame
	var cam: Camera3D = root.get_camera_3d()
	cam.global_position = player.global_position + Vector3(0.0, 2.3, 5.4)
	cam.look_at(player.global_position + Vector3(0.0, 2.0, -8.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 7.8

	# Magical Harp notes (all three colored note sprites).
	add_shot("MagicalHarp", "Projectile_76", 0.075, center + right * -3.2 + up * 1.56, Color(1.0, 0.45, 0.9))
	add_shot("MagicalHarp", "Projectile_77", 0.075, center + right * -1.6 + up * 1.56, Color(1.0, 0.55, 0.85))
	add_shot("MagicalHarp", "Projectile_78", 0.075, center + right * 0.0 + up * 1.56, Color(0.7, 0.65, 1.0))

	# Shadowbeam Staff ricocheting beam (real MagicBeamProjectile trace).
	var beam = load("res://src/items/MagicBeamProjectile.cs").new()
	beam.OwnerPlayer = player
	beam.SourceItemId = "ShadowbeamStaff"
	beam.Damage = 1
	beam.Direction = right
	beam.MaxDistance = 4.4
	beam.VisualDuration = 30.0
	beam.Color = Color(0.72, 0.35, 1.0)
	world.add_child(beam)
	beam.global_position = center + right * -2.2 + up * 0.1
	await physics_frame
	await physics_frame

	# Soul Drain purple field sigil (Projectile 476; vanilla 10px mask drawn via particles).
	var soul = load("res://src/items/MagicProjectile.cs").new()
	soul.OwnerPlayer = player
	soul.SourceItemId = "SoulDrain"
	soul.BoltColor = Color(0.72, 0.35, 1.0)
	soul.InitialScale = 3.5
	soul.Kind = 2
	soul.Damage = 1
	soul.LifeSeconds = 100.0
	soul.Velocity = Vector3.ZERO
	world.add_child(soul)
	soul.global_position = center + right * 1.5 + up * 0.2
	soul.set_physics_process(false)
	# Toxic Flask and its three gas-cloud sprites.
	add_shot("ToxicFlask", "Projectile_510", 0.06, center + right * 2.8 + up * -1.5, Color(0.55, 0.95, 0.3))
	add_shot("ToxicFlaskCloud", "Projectile_511", 0.055, center + right * 3.9 + up * -1.1, Color(0.55, 0.95, 0.3))
	add_shot("ToxicFlaskCloud", "Projectile_512", 0.055, center + right * 3.4 + up * -2.2, Color(0.55, 0.95, 0.3))
	add_shot("ToxicFlaskCloud", "Projectile_513", 0.06, center + right * 2.1 + up * -2.4, Color(0.55, 0.95, 0.3))

	await physics_frame
	await physics_frame
	await shot("01_remaining_magic_weapons")
	print("Remaining magic weapons showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
