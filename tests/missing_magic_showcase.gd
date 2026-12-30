extends SceneTree

# Rendered Vulkan showcase for MAGIC-WEAPONS-MISSING-EFFECTS:
# Shows the authentic 1.4.6.2 projectile sprites copied from vanilla-resource for the
# catalogued magic weapons plus the Nimbus cloud, Clinger flame wall and Magnet Sphere.
# Run via scripts/capture-game.sh missing_magic_showcase tests/missing_magic_showcase.gd 1536x900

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
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func add_shot(item_id: String, sprite: String, frames: int, columns: int, rows: int, pixel: float, pos: Vector3, color: Color) -> void:
	var p = load("res://src/items/MagicProjectile.cs").new()
	p.OwnerPlayer = player
	p.SourceItemId = item_id
	p.SpriteName = sprite
	p.SpriteFrames = frames
	p.SpriteColumns = columns
	p.SpriteRows = rows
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

func add_hazard(kind: int, item_id: String, sprite: String, frames: int, pixel: float, pos: Vector3, color: Color, scale: Vector3) -> Node:
	var h = load("res://src/items/MagicHazardProjectile.cs").new()
	h.HazardKind = kind
	h.OwnerPlayer = player
	h.SourceItemId = item_id
	h.SpriteName = sprite
	h.SpriteFrames = frames
	h.SpriteColumns = 1
	h.SpriteRows = frames
	h.SpritePixelWorldSize = pixel
	h.SpriteFps = 8.0
	h.Color = color
	h.Damage = 1
	h.LifeSeconds = 100.0
	world.add_child(h)
	h.global_position = pos
	h.scale = scale
	h.set_physics_process(false)
	return h

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Missing magic showcase timed out waiting for player.")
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
	cam.global_position = player.global_position + Vector3(0.0, 2.3, 5.2)
	cam.look_at(player.global_position + Vector3(0.0, 1.9, -8.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 7.8

	# Row 1: classic hardmode magic shots.
	var row1 := [
		["SpaceGun", "Projectile_20", 1, 1, 1, 0.032, Color(0.35, 0.9, 1.0)],
		["DemonScythe", "Projectile_45", 1, 1, 1, 0.028, Color(0.68, 0.28, 0.92)],
		["MagicDagger", "Projectile_93", 1, 1, 1, 0.035, Color(0.78, 0.45, 1.0)],
		["CrystalStorm", "Projectile_94", 1, 1, 1, 0.04, Color(0.86, 0.4, 1.0)],
		["CursedFlames", "Projectile_95", 1, 1, 1, 0.04, Color(0.45, 1.0, 0.25)],
		["UnholyTrident", "Projectile_114", 1, 1, 1, 0.025, Color(1.0, 0.32, 0.22)],
		["FrostStaff", "Projectile_359", 1, 1, 1, 0.038, Color(0.55, 0.9, 1.0)],
	]
	for i in range(row1.size()):
		var e = row1[i]
		add_shot(e[0], e[1], e[2], e[3], e[4], e[5],
			center + right * ((i - 3.0) * 1.15) + up * 1.85, e[6])

	# Row 2: flowers, fangs, shower, hex doll, vile shard and Sky Fracture strip.
	var row2 := [
		["FlowerofFrost", "Projectile_253", 1, 1, 1, 0.04, Color(0.6, 0.9, 1.0)],
		["PoisonStaff", "Projectile_265", 1, 1, 1, 0.035, Color(0.45, 0.92, 0.25)],
		["VenomStaff", "Projectile_355", 1, 1, 1, 0.035, Color(0.66, 0.36, 0.96)],
		["GoldenShower", "Projectile_280", 1, 1, 1, 0.038, Color(1.0, 0.82, 0.2)],
		["ShadowFlameHexDoll", "Projectile_496", 1, 1, 1, 0.03, Color(0.62, 0.22, 0.95)],
		["CrystalVileShard", "Projectile_494", 1, 1, 1, 0.032, Color(0.78, 0.45, 1.0)],
		["SkyFracture", "Projectile_660", 14, 14, 1, 0.03125, Color(1.0, 0.88, 0.42)],
	]
	for i in range(row2.size()):
		var e = row2[i]
		add_shot(e[0], e[1], e[2], e[3], e[4], e[5],
			center + right * ((i - 3.0) * 1.15) + up * 0.62, e[6])

	# Row 3: all seven 1.4.6.2 gem staves.
	var row3 := [
		["AmethystStaff", "Projectile_121", Color(0.78, 0.38, 1.0)],
		["TopazStaff", "Projectile_122", Color(1.0, 0.74, 0.2)],
		["SapphireStaff", "Projectile_123", Color(0.28, 0.58, 1.0)],
		["EmeraldStaff", "Projectile_124", Color(0.25, 0.95, 0.55)],
		["AmberStaff", "Projectile_597", Color(1.0, 0.62, 0.15)],
		["RubyStaff", "Projectile_125", Color(1.0, 0.25, 0.28)],
		["DiamondStaff", "Projectile_126", Color(0.84, 0.95, 1.0)],
	]
	for i in range(row3.size()):
		var e = row3[i]
		add_shot(e[0], e[1], 1, 1, 1, 0.022,
			center + right * ((i - 3.0) * 1.15) + up * -0.62, e[2])

	# Row 4: hazards and sprite-less projectiles (Spectre orb + Inferno fork orb).
	add_hazard(1, "NimbusRod", "Projectile_238", 6, 0.03,
		center + right * -3.45 + up * -1.75, Color(0.35, 0.75, 1.0), Vector3(1.1, 1.1, 1.1))
	add_hazard(2, "ClingerStaff", "", 1, 0.03,
		center + right * -1.15 + up * -2.55, Color(1.0, 0.45, 0.12), Vector3(1.2, 0.62, 1.2))
	add_hazard(3, "MagnetSphere", "Projectile_254", 5, 0.03,
		center + right * 1.15 + up * -1.25, Color(0.72, 0.55, 1.0), Vector3(1.0, 1.0, 1.0))
	add_shot("SpectreStaff", "", 1, 1, 1, 0.03,
		center + right * 3.45 + up * -1.35, Color(0.55, 0.85, 1.0))
	# Inferno Fork has no sprite (1x1 px vanilla particle projectile); draw its smoke orb.
	var inferno = load("res://src/items/MagicProjectile.cs").new()
	inferno.OwnerPlayer = player
	inferno.SourceItemId = "InfernoFork"
	inferno.BoltColor = Color(1.0, 0.38, 0.1)
	inferno.Kind = 2
	inferno.Damage = 1
	inferno.LifeSeconds = 100.0
	inferno.Velocity = Vector3.ZERO
	world.add_child(inferno)
	inferno.global_position = center + right * 2.3 + up * -2.4
	inferno.set_physics_process(false)
	var cloud = add_hazard(1, "NimbusRod", "Projectile_238", 6, 0.03,
		center + right * -2.35 + up * -2.55, Color(0.35, 0.75, 1.0), Vector3(0.85, 0.85, 0.85))
	cloud.set_physics_process(false)

	await physics_frame
	await physics_frame
	await shot("01_missing_magic_weapon_sprites")
	print("Missing magic weapons showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
