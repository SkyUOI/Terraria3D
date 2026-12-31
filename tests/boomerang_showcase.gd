extends SceneTree

# Rendered Vulkan showcase for MELEE-BOOMERANG-FAMILY: the 12 vanilla boomerang/chakram
# projectile sprites (Projectiles 52, 6, 113, 867, 19, 33, 333, 1000, 272, 106, 301, 1052).
# Run: bash scripts/capture-game.sh boomerang_showcase tests/boomerang_showcase.gd 1536x900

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

func add_boomerang(item_id: String, sprite_id: String, pixel: float, pos: Vector3, color: Color) -> void:
	var b = load("res://src/items/BoomerangProjectile.cs").new()
	b.OwnerPlayer = player
	b.SourceItemId = item_id
	b.SpriteName = "Projectile_" + sprite_id
	b.SpriteFrames = 1
	b.SpriteColumns = 1
	b.SpriteRows = 1
	b.SpritePixelWorldSize = pixel
	b.Color = color
	b.Damage = 1
	b.Velocity = Vector3.ZERO
	world.add_child(b)
	b.global_position = pos
	b.set_physics_process(false)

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
		push_error("Boomerang showcase timed out waiting for player.")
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
	var entries := [
		["WoodenBoomerang", "52", 0.038, Color(0.72, 0.52, 0.28)],
		["EnchantedBoomerang", "6", 0.038, Color(0.45, 0.72, 1.0)],
		["IceBoomerang", "113", 0.038, Color(0.62, 0.9, 1.0)],
		["Shroomerang", "867", 0.038, Color(0.92, 0.48, 0.42)],
		["Flamarang", "19", 0.038, Color(1.0, 0.45, 0.12)],
		["ThornChakram", "33", 0.032, Color(0.45, 0.9, 0.35)],
		["FruitcakeChakram", "333", 0.032, Color(0.9, 0.32, 0.3)],
		["Trimarang", "1000", 0.030, Color(0.95, 0.82, 0.32)],
		["Bananarang", "272", 0.038, Color(1.0, 0.92, 0.35)],
		["LightDisc", "106", 0.042, Color(0.35, 0.85, 1.0)],
		["PaladinsHammer", "301", 0.045, Color(0.7, 0.72, 0.92)],
		["Axearang", "1052", 0.038, Color(0.68, 0.7, 0.74)],
	]
	for i in range(entries.size()):
		var e = entries[i]
		var col := i % 4
		var row := i / 4
		add_boomerang(str(e[0]), str(e[1]), float(e[2]),
			center + right * ((col - 1.5) * 1.85) + up * ((1.0 - row) * 1.55), e[3])
	await physics_frame
	await physics_frame
	await shot("01_boomerang_family")
	print("Boomerang showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
