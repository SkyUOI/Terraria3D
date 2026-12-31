extends SceneTree

# Rendered Vulkan showcase for MELEE-SPEAR-FAMILY: the 20 vanilla spear / jousting-lance
# projectile sprites (Projectiles 46,47,49,64,66,97,105,130,153,212,215,218,222,
# 367,368,730,877,878,879,1103).
# Run: bash scripts/capture-game.sh spear_showcase tests/spear_showcase.gd 1536x900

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

func add_spear(sprite_id: String, pixel: float, pos: Vector3, forward: Vector3, color: Color) -> Node:
	var spear = load("res://src/items/SpearProjectile.cs").new()
	spear.StaticDisplay = true
	spear.SpriteName = "Projectile_" + sprite_id
	spear.SpritePixelWorldSize = pixel
	spear.Forward = forward
	spear.Color = color
	spear.DustColor = color
	world.add_child(spear)
	spear.global_position = pos
	return spear

func clear_display() -> void:
	for node in get_nodes_in_group("spear_display"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_nodes_in_group("spear_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_nodes_in_group("spear_secondary_projectile"):
		if is_instance_valid(node):
			node.queue_free()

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
		push_error("Spear showcase timed out waiting for player.")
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
	# Place the showcase grid high in the open sky so terrain never obscures sprites.
	cam.global_position = player.global_position + Vector3(0.0, 18.0, 2.0)
	cam.look_at(cam.global_position + Vector3(0.0, 6.4, -10.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 11.9 - right * 1.25
	# item, projectile sprite, pixel scale, color
	var entries := [
		["DarkLance", "46", 0.034375, Color(0.7, 0.4, 0.95)],
		["Trident", "47", 0.034375, Color(0.95, 0.82, 0.35)],
		["Spear", "49", 0.0375, Color(0.85, 0.82, 0.72)],
		["MythrilHalberd", "64", 0.0390625, Color(0.45, 0.9, 0.82)],
		["AdamantiteGlaive", "66", 0.0396875, Color(0.95, 0.42, 0.42)],
		["CobaltNaginata", "97", 0.034375, Color(0.4, 0.7, 1.0)],
		["Gungnir", "105", 0.040625, Color(0.65, 0.85, 1.0)],
		["MushroomSpear", "130", 0.0375, Color(0.55, 0.6, 0.95)],
		["TheRottedFork", "153", 0.034375, Color(0.72, 0.45, 0.9)],
		["PalladiumPike", "212", 0.035, Color(1.0, 0.62, 0.32)],
		["OrichalcumHalberd", "215", 0.0396875, Color(0.95, 0.5, 1.0)],
		["TitaniumTrident", "218", 0.04, Color(0.82, 0.88, 0.95)],
		["ChlorophytePartisan", "222", 0.040625, Color(0.45, 0.95, 0.4)],
		["ObsidianSwordfish", "367", 0.034375, Color(0.58, 0.35, 0.75)],
		["Swordfish", "368", 0.03125, Color(0.45, 0.68, 0.95)],
		["ThunderSpear", "730", 0.03125, Color(0.45, 0.78, 1.0)],
		["JoustingLance", "877", 0.03125, Color(0.82, 0.82, 0.88)],
		["ShadowJoustingLance", "878", 0.03125, Color(0.68, 0.48, 0.98)],
		["HallowJoustingLance", "879", 0.03125, Color(0.98, 0.82, 0.48)],
		["SlimeSpear", "1103", 0.0375, Color(0.38, 0.68, 1.0)],
	]
	var forward_dir := (right * 0.94 + up * 0.34).normalized()
	var cols := 4
	for i in range(entries.size()):
		var e = entries[i]
		var col := i % cols
		var row := i / cols
		var pos := center + right * ((col - 1.5) * 4.95) + up * ((2.0 - row) * 2.05)
		add_spear(str(e[1]), float(e[2]), pos, forward_dir, e[3])
	await physics_frame
	await physics_frame
	await shot("01_spear_family")
	# Child projectile sprite showcase (131, 228, 732, 1107, 1108, 1109).
	clear_display()
	await physics_frame
	var child_entries := [
		["131", 1, 0.055, Color(0.55, 0.6, 0.95)],
		["228", 5, 0.035, Color(0.45, 0.95, 0.4)],
		["732", 4, 0.034, Color(0.45, 0.78, 1.0)],
		["1107", 1, 0.06, Color(1.0, 0.52, 0.18)],
		["1108", 1, 0.06, Color(1.0, 0.52, 0.18)],
		["1109", 1, 0.06, Color(1.0, 0.52, 0.18)],
	]
	var child_center := cam.global_position + fwd * 8.0
	for i in range(child_entries.size()):
		var ce = child_entries[i]
		var child = load("res://src/items/SpearSecondaryProjectile.cs").new()
		child.SourceProjectileId = int(str(ce[0]))
		child.SpriteName = "Projectile_" + str(ce[0])
		child.SpriteFrames = int(ce[1])
		child.SpritePixelWorldSize = float(ce[2])
		child.SpriteFps = 8.0
		child.Color = ce[3]
		child.Velocity = Vector3.ZERO
		child.LifeSeconds = 999.0
		child.TileCollide = false
		child.Damage = 1
		world.add_child(child)
		child.global_position = child_center + right * ((i - 2.5) * 2.1)
		child.set_physics_process(false)
	await physics_frame
	await physics_frame
	await shot("02_spear_child_projectiles")
	print("Spear showcase complete.")
	clear_display()
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
