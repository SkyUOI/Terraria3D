extends SceneTree

# Rendered Vulkan showcase for COMBAT-WEAPONS-UNIQUE-BEHAVIOR:
# 01: Authentic guided/homing magic projectile sprites (Magic Missile, Rainbow Rod,
#     Flamelash, Spirit Flame, Meteor Staff, Nebula Arcanum, Nebula Blaze).
# 02: Terrarian yoyo hovering at max range while use is held, with its chain ribbon and
#     repeated local-immunity hits on a target.
# 03: Flairon flail extending on its chain, spawning homing Projectile_405 bubbles on hit.
# 04: Independent minion profiles (Raven, Terraprisma, Sharknado, Pirate, Imp, Pygmy,
#     Mini Twin) with their ranged projectile sprites.
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var stage: Vector3
var cam: Camera3D
var game_cam: Camera3D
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

func spawn_dummy(pos: Vector3) -> Node:
	var enemy = world.SpawnManager.SpawnLunarEnemy("VortexHornet", pos, "VortexPillar")
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.Health.MaxHealth = 100000
		enemy.Health.CurrentHealth = 100000
		enemy.global_position = pos
	return enemy

func clear_combat() -> void:
	for group in ["magic_projectile", "summon_minion", "yoyo_projectile", "enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame
	await physics_frame

func add_magic_sprite(item_id: String, sprite: String, frames: int, pixel: float, pos: Vector3, color: Color) -> void:
	var proj = load("res://src/items/MagicProjectile.cs").new()
	proj.OwnerPlayer = player
	proj.SourceItemId = item_id
	proj.SpriteName = sprite
	proj.SpriteFrames = frames
	proj.SpritePixelWorldSize = pixel
	proj.SpriteFps = 12.0
	proj.BoltColor = color
	proj.Kind = 2
	proj.Damage = 1
	proj.LifeSeconds = 100.0
	proj.Velocity = Vector3.ZERO
	proj.set_physics_process(false)
	world.add_child(proj)
	proj.global_position = pos
	proj.set_physics_process(false)

func add_minion(kind: String, base_damage: int, pos: Vector3) -> Node:
	var minion = load("res://src/items/SummonMinion.cs").new()
	minion.OwnerPlayer = player
	minion.MinionKind = kind
	minion.BaseDamage = base_damage
	minion.set_physics_process(false)
	world.add_child(minion)
	minion.global_position = pos
	minion.set_physics_process(false)
	return minion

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
		push_error("Weapon mechanics showcase timed out waiting for player.")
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
	player.Mana = 500
	player.ManaMax = 500
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.0, -1.0)
	player.UseHeldOverrideForTest = false
	player.SetThirdPersonView(true)
	player.RefreshAppearance()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1260.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	stage = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	player.rotation = Vector3.ZERO
	player.set_physics_process(false)
	await physics_frame
	await process_frame
	game_cam = root.get_camera_3d()
	if game_cam != null:
		game_cam.global_rotation = Vector3.ZERO
	await process_frame

	# 1. Guided/homing magic projectile sprites.
	clear_combat()
	player.ClearMainInventory()
	player.GiveItem("MagicMissile", 1)
	player.SelectItemById("MagicMissile")
	player.GiveItem("RainbowRod", 1)
	player.GiveItem("Flamelash", 1)
	player.GiveItem("SpiritFlame", 1)
	player.GiveItem("MeteorStaff", 1)
	player.GiveItem("NebulaArcanum", 1)
	player.GiveItem("NebulaBlaze", 1)
	add_magic_sprite("MagicMissile", "Projectile_16", 1, 0.035, stage + Vector3(-4.8, 2.5, -3.0), Color(0.45, 0.78, 1.0))
	add_magic_sprite("RainbowRod", "Projectile_79", 1, 0.035, stage + Vector3(-2.9, 3.0, -3.5), Color(1.0, 0.62, 0.95))
	add_magic_sprite("Flamelash", "Projectile_34", 8, 0.032, stage + Vector3(-0.9, 2.4, -3.8), Color(1.0, 0.48, 0.18))
	add_magic_sprite("SpiritFlame", "Projectile_659", 6, 0.035, stage + Vector3(1.1, 3.0, -3.5), Color(0.62, 0.92, 1.0))
	add_magic_sprite("MeteorStaff", "Projectile_424", 1, 0.035, stage + Vector3(3.0, 2.5, -3.1), Color(1.0, 0.56, 0.2))
	add_magic_sprite("NebulaArcanum", "Projectile_617", 1, 0.035, stage + Vector3(5.0, 2.1, -2.9), Color(0.68, 0.4, 1.0))
	add_magic_sprite("NebulaBlaze", "Projectile_634", 4, 0.035, stage + Vector3(0.1, 3.6, -3.8), Color(1.0, 0.42, 0.92))
	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 2.7, 8.6)
	cam.look_at(stage + Vector3(0.0, 1.9, -2.4), Vector3.UP)
	await shot("01_guided_and_homing_magic")

	# 2. Terrarian yoyo hovering at max range with chain ribbon, hitting a target.
	clear_combat()
	player.ClearMainInventory()
	player.GiveItem("Terrarian", 1)
	player.SelectItemById("Terrarian")
	player.UseHeldOverrideForTest = true
	spawn_dummy(stage + Vector3(1.1, 1.1, -7.8))
	await physics_frame
	await physics_frame
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	var yoyo: Node = null
	for node in get_nodes_in_group("yoyo_projectile"):
		if is_instance_valid(node):
			yoyo = node
			break
	for _i in range(70):
		await physics_frame
		if yoyo != null and is_instance_valid(yoyo) and bool(yoyo.IsHovering):
			break
	for _i in range(12):
		await physics_frame
	cam.global_position = stage + Vector3(4.4, 2.7, 4.2)
	cam.look_at(stage + Vector3(0.0, 1.6, -4.2), Vector3.UP)
	await shot("02_terrarian_yoyo_chain_hover")
	player.UseHeldOverrideForTest = false
	await process_frame

	# 3. Flairon flail extending on its chain and releasing homing bubbles on hit.
	clear_combat()
	player.ClearMainInventory()
	player.GiveItem("FlaironFlail", 1)
	player.SelectItemById("FlaironFlail")
	player.UseHeldOverrideForTest = true
	spawn_dummy(stage + Vector3(0.0, 1.1, -3.4))
	await physics_frame
	await physics_frame
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	var flail: Node = null
	for node in get_nodes_in_group("yoyo_projectile"):
		if is_instance_valid(node):
			flail = node
			break
	for _i in range(90):
		await physics_frame
		if flail != null and is_instance_valid(flail) and int(flail.FlaironBubblesSpawned) >= 1:
			break
	if flail != null and is_instance_valid(flail):
		flail.set_physics_process(false)
	var bubble_count := 0
	for p in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(p) and str(p.SourceItemId) == "FlaironFlail":
			p.set_physics_process(false)
			bubble_count += 1
	cam.global_position = stage + Vector3(4.8, 2.5, 3.6)
	cam.look_at(stage + Vector3(0.0, 1.4, -2.6), Vector3.UP)
	await shot("03_flairon_flail_and_bubbles")
	player.UseHeldOverrideForTest = false

	# 4. Independent summon minion profiles and ranged projectile sprites.
	clear_combat()
	spawn_dummy(stage + Vector3(0.0, 1.0, -4.6))
	var arena: Vector3 = stage + Vector3(0.0, 1.0, -2.0)
	add_minion("Raven", 55, arena + Vector3(-3.6, 1.4, -2.2))
	add_minion("Terraprisma", 90, arena + Vector3(-1.9, 1.2, -3.0))
	add_minion("Sharknado", 50, arena + Vector3(0.0, 0.4, -2.9))
	add_minion("Pirate", 40, arena + Vector3(2.0, 1.2, -2.6))
	add_minion("Imp", 17, arena + Vector3(-4.0, 2.0, -0.4))
	add_minion("Pygmy", 29, arena + Vector3(4.0, 1.6, -0.8))
	add_minion("MiniTwin", 21, arena + Vector3(3.3, 2.5, -1.9))
	add_magic_sprite("Minion_Imp", "Projectile_376", 1, 0.045, arena + Vector3(-3.3, 2.0, -1.6), Color(1.0, 0.42, 0.12))
	add_magic_sprite("Minion_Pygmy", "Projectile_195", 1, 0.035, arena + Vector3(3.3, 1.5, -2.0), Color(0.55, 0.95, 0.35))
	add_magic_sprite("MiniTwinLaser", "Projectile_389", 1, 0.035, arena + Vector3(2.3, 2.2, -2.9), Color(0.72, 0.86, 1.0))
	await physics_frame
	await physics_frame
	cam.global_position = stage + Vector3(0.0, 2.9, 7.4)
	cam.look_at(stage + Vector3(0.0, 1.7, -2.6), Vector3.UP)
	await shot("04_minion_profiles_and_shots")

	print("Weapon mechanics showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
