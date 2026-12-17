extends SceneTree

# Rendered Vulkan showcase for COM-20 invasion parity closeout:
# 01: Martian Madness ground/air formation incl. Martian Officer 383 protected by
#     the newly deployed Force Bubble NPC_384 (NPC_384.png 1-frame translucent shield)
#     with the live Martian Madness HUD progress bar.
# 02: Pirate Invasion roster (212-216, 252, 662 Pirate's Curse) with authentic sprites.
# 03: Martian Saucer NPC_395/392 with 393 turrets / 394 cannons firing 447/448/449/450,
#     authentic Item_12/Item_39 cues, Dust.png HitEffect/attack dust and HUD boss bar.
# 04: Flying Dutchman NPC_491 with four NPC_492 cannon ports firing cannonballs,
#     Projectile 240 Item_14 cues and vanilla Dust.png smoke/fire puffs with Pirate HUD.
# 05: Bestiary panel with vanilla search/filter/sort/page controls and authentic sprites
#     for every registry entry, selecting Force Bubble 384 (vanilla NPC name, 1000 Life,
#     20 Defense, 0 contact damage) over the live Pirate Invasion HUD.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var events
var floor_x := 0
var floor_y := 0
var floor_z := 0
var floor_top := Vector3.ZERO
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

func make_camera(target: Vector3, offset: Vector3, fov: float = 50.0) -> void:
	var viewport_size: Vector2 = root.size
	var aspect: float = viewport_size.x / maxf(viewport_size.y, 1.0)
	var fit: float = maxf(1.0, 1.62 / aspect)
	cam.fov = fov
	cam.global_position = target + offset * fit
	cam.look_at(target, Vector3.UP)
	cam.current = true

func setup_world() -> bool:
	var loaded = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		loaded.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(loaded)
	current_scene = loaded
	scene = loaded
	player = loaded.get_node("Player")
	ui = loaded.get_node("MainGameUI")
	events = loaded.WorldEvents
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 24000:
		push_error("COM-20 showcase timed out waiting for player.")
		return false
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for group in ["placed_chest", "placed_furniture", "placed_station", "placed_lights", "placed_torch"]:
		for prop in get_nodes_in_group(group):
			prop.visible = false
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(1200.0)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	ui.visible = true

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	# Clean grounded snow arena in the sky (same stable setup as COM-22 showcase).
	var terrain = scene.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	floor_x = int(floor(p_local.x))
	floor_y = int(floor(p_local.y)) + 40
	floor_z = int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	var snow: int = int(scene.GetBlockModel("Snow"))
	tool.value = snow
	tool.do_box(Vector3i(floor_x - 38, floor_y - 3, floor_z - 24), Vector3i(floor_x + 38, floor_y, floor_z + 24))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 38, floor_y + 1, floor_z - 24), Vector3i(floor_x + 38, floor_y + 24, floor_z + 24))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 2.6)
	player.velocity = Vector3.ZERO
	player.rotation_degrees = Vector3(0, 180, 0)
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = false
	player.set_physics_process(false)
	player.ClearMainInventory()

	var fill := OmniLight3D.new()
	fill.name = "ShowcaseFillLight"
	fill.light_color = Color(1.0, 0.9, 0.88)
	fill.light_energy = 3.0
	fill.omni_range = 30.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -4.0)
	var cool := OmniLight3D.new()
	cool.name = "ShowcaseCoolLight"
	cool.light_color = Color(0.7, 0.82, 1.0)
	cool.light_energy = 1.5
	cool.omni_range = 26.0
	cool.shadow_enabled = false
	scene.add_child(cool)
	cool.global_position = floor_top + Vector3(-7.0, 5.0, 3.0)
	return true

func freeze_groups(groups: Array, freeze_process: bool = false) -> void:
	for group in groups:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)
				if freeze_process:
					node.set_process(false)

func clear_combat_groups() -> void:
	for group in ["martian_enemy", "martian_force_bubble", "martian_probe", "martian_projectile",
			"martian_enemy_dust", "martian_boss", "martian_boss_dust", "martian_saucer_part",
			"pirate_enemy", "pirate_projectile", "pirate_enemy_dust", "pirate_boss",
			"pirate_boss_dust", "pirate_ship_cannon", "boss", "boss_part", "boss_projectile",
			"magic_projectile", "magic_projectile_trail", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame

func pose_sprite(node: Node, frame: int = 0) -> void:
	var sprite = node.get_node_or_null("Hd2dSprite")
	if sprite != null:
		if sprite.has_method("ShowFrame"):
			sprite.call("ShowFrame", frame)
		sprite.set_process(false)

func stage_martian(npc_id: int, pos: Vector3, frame: int = 0) -> Node3D:
	var enemy = events.SpawnMartianEnemyForTest(npc_id, pos)
	if enemy == null:
		return null
	enemy.set_physics_process(false)
	enemy.global_position = pos
	pose_sprite(enemy, frame)
	if npc_id == 383:
		# Deterministic first AI tick for the staged showcase Officer (vanilla deploys 384 in AI).
		enemy.AdvanceForceBubbleRespawnForTest(0.05)
	return enemy

func set_invasion_hud(kind: String, progress_ratio: float) -> void:
	if events.ActiveInvasion != "":
		events.CancelInvasion()
	if kind == "martian":
		events.StartMartianMadness()
		events.set_process(false)
		var kills := int(events.MartianInvasionSizeStart * progress_ratio)
		for _i in range(kills):
			events.NotifyMartianEnemyKilled(385)
	else:
		events.StartPirateInvasion()
		events.set_process(false)
		var kills := int(events.PirateInvasionSizeStart * progress_ratio)
		for _i in range(kills):
			events.NotifyPirateEnemyKilled(212)

func stage_pirate(npc_id: int, pos: Vector3, frame: int = 0) -> Node3D:
	var enemy = events.SpawnPirateEnemyForTest(npc_id, pos)
	if enemy == null:
		return null
	enemy.set_physics_process(false)
	enemy.global_position = pos
	pose_sprite(enemy, frame)
	return enemy

func run() -> void:
	if not await setup_world():
		quit(1)
		return

	# 01. Martian formation with Officer 383 Force Bubble 384 center stage.
	set_invasion_hud("martian", 0.34)
	make_camera(floor_top + Vector3(0.4, 1.8, -1.2), Vector3(0.0, 2.4, -13.2), 50.0)
	var officer = stage_martian(383, floor_top + Vector3(-1.5, 0.65, -1.0), 0)
	stage_martian(390, floor_top + Vector3(-7.0, 0.95, -1.6), 0)
	stage_martian(391, floor_top + Vector3(-4.8, 0.7, 0.4), 0)
	stage_martian(385, floor_top + Vector3(-3.2, 0.62, -0.6), 0)
	stage_martian(382, floor_top + Vector3(0.2, 0.62, 0.0), 0)
	stage_martian(381, floor_top + Vector3(1.9, 0.62, -0.8), 0)
	stage_martian(386, floor_top + Vector3(3.6, 0.62, 0.2), 0)
	var turret = stage_martian(387, floor_top + Vector3(5.2, 0.85, -0.8), 0)
	if turret != null:
		turret.DamageImmune = false
	stage_martian(389, floor_top + Vector3(6.8, 0.62, 0.0), 0)
	stage_martian(520, floor_top + Vector3(8.6, 1.75, -2.0), 0)
	stage_martian(388, floor_top + Vector3(-5.2, 3.7, -3.0), 0)
	stage_martian(388, floor_top + Vector3(4.6, 4.0, -3.2), 0)
	var probe = events.SpawnMartianProbeForTest(floor_top + Vector3(-0.2, 4.4, -3.6))
	if probe != null:
		probe.set_physics_process(false)
		probe.global_position = floor_top + Vector3(-0.2, 4.4, -3.6)
		pose_sprite(probe, 0)
	await physics_frame
	if officer != null:
		officer.global_position = floor_top + Vector3(-1.5, 0.65, -1.0)
	freeze_groups(["martian_enemy", "martian_probe"])
	if officer != null:
		var force_bubble = officer.get("ForceBubble")
		if force_bubble != null and is_instance_valid(force_bubble):
			force_bubble.TakeDamage(25, Vector3.ZERO, 0.0, 0)
	await process_frame
	freeze_groups(["martian_enemy_dust"], true)
	for _i in range(12):
		await physics_frame
	freeze_groups(["martian_force_bubble"])
	await shot("01_com20_martian_formation_force_bubble")
	await clear_combat_groups()

	# 02. Pirate Invasion roster: 212-216, Parrot 252, Pirate's Curse 662.
	set_invasion_hud("pirate", 0.35)
	make_camera(floor_top + Vector3(0.0, 1.7, -0.8), Vector3(0.0, 2.2, -12.2), 50.0)
	stage_pirate(212, floor_top + Vector3(-6.2, 0.65, -0.6), 0)
	stage_pirate(213, floor_top + Vector3(-4.4, 0.65, 0.4), 0)
	var deadeye = stage_pirate(214, floor_top + Vector3(-2.6, 0.65, -0.8), 0)
	stage_pirate(215, floor_top + Vector3(-0.6, 0.65, 0.2), 0)
	var captain = stage_pirate(216, floor_top + Vector3(1.8, 0.65, -0.6), 0)
	stage_pirate(252, floor_top + Vector3(4.2, 3.5, -2.4), 0)
	var ghost = stage_pirate(662, floor_top + Vector3(5.8, 1.4, 0.0), 0)
	if deadeye != null:
		deadeye.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	if captain != null:
		pose_sprite(captain, 10)
		captain.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	if ghost != null:
		ghost.rotation = Vector3(0.0, -0.5, 0.0)
	await process_frame
	freeze_groups(["pirate_enemy"])
	freeze_groups(["pirate_enemy_dust"], true)
	await shot("02_com20_pirate_invasion_roster")
	await clear_combat_groups()

	# 03. Martian Saucer phase 1 attacks + turrets/cannons + vanilla dust bursts.
	set_invasion_hud("martian", 0.34)
	make_camera(floor_top + Vector3(0.0, 4.2, -3.2), Vector3(0.0, 2.4, -16.2), 52.0)
	var saucer = events.SpawnMartianSaucerForTest(floor_top + Vector3(0.0, 6.4, -5.0))
	await physics_frame
	if saucer != null:
		saucer.set_physics_process(false)
		saucer.ForceMartianSaucerAttack("Deathray")
		await physics_frame
		saucer.ForceMartianSaucerAttack("Turret")
		await physics_frame
		saucer.ForceMartianSaucerAttack("Cannon")
		await physics_frame
		for _i in range(4):
			saucer.ForceMartianSaucerAttack("Scrap")
			await physics_frame
		saucer.set_physics_process(false)
	var escort = stage_martian(383, floor_top + Vector3(-7.2, 0.65, 0.0), 0)
	var doomed_grunt = stage_martian(385, floor_top + Vector3(6.6, 0.62, -0.4), 0)
	stage_martian(389, floor_top + Vector3(8.2, 0.62, 0.6), 0)
	await physics_frame
	if escort != null:
		escort.global_position = floor_top + Vector3(-7.2, 0.65, 0.0)
	freeze_groups(["martian_enemy"])
	if escort != null:
		var escort_bubble = escort.get("ForceBubble")
		if escort_bubble != null and is_instance_valid(escort_bubble):
			escort_bubble.TakeDamage(25, Vector3.ZERO, 0.0, 0)
	if doomed_grunt != null:
		doomed_grunt.Health.Kill()
	await process_frame
	freeze_groups(["martian_boss_dust", "martian_enemy_dust"], true)
	for _i in range(12):
		await physics_frame
	freeze_groups(["martian_saucer_part", "martian_projectile", "martian_force_bubble"])
	await shot("03_com20_martian_saucer_attacks_dust")
	await clear_combat_groups()

	# 04. Flying Dutchman with four cannons, cannonballs and vanilla Projectile 240 dust.
	set_invasion_hud("pirate", 0.35)
	make_camera(floor_top + Vector3(0.0, 7.5, -4.6), Vector3(0.0, 2.5, -31.0), 50.0)
	var ship = events.SpawnPirateShipForTest(floor_top + Vector3(0.0, 5.9, -4.6))
	for _i in range(4):
		await process_frame
		await physics_frame
	if ship != null:
		ship.ForcePirateShipAttack("Cannonball")
		await physics_frame
		ship.set_physics_process(false)
	stage_pirate(212, floor_top + Vector3(-7.4, 0.65, 0.0), 0)
	stage_pirate(215, floor_top + Vector3(7.4, 0.65, 0.0), 0)
	await process_frame
	freeze_groups(["pirate_boss_dust", "pirate_enemy_dust"], true)
	var shot_balls: Array = []
	for node in get_nodes_in_group("pirate_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.set_physics_process(false)
			shot_balls.append(node)
	shot_balls.sort_custom(func(a, b): return a.global_position.x < b.global_position.x)
	for i in range(mini(shot_balls.size(), 4)):
		var ball = shot_balls[i]
		var lane := float(i) - float(shot_balls.size() - 1) * 0.5
		ball.global_position = Vector3(lane * 2.3, floor_top.y + 4.8 - absf(lane) * 0.5,
			floor_top.z - 8.5 - absf(lane) * 0.2)
	for _i in range(12):
		await physics_frame
	freeze_groups(["pirate_ship_cannon", "pirate_projectile", "pirate_boss", "boss", "pirate_enemy"])
	await shot("04_com20_flying_dutchman_cannons_dust")
	await clear_combat_groups()

	# 05. Bestiary UI: vanilla search/filter/sort/pagination, Force Bubble 384 selected.
	await clear_combat_groups()
	player.PlayerModel.visible = false
	ui.visible = true
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book_btn = ui.find_child("BestiaryButton", true, false)
	if book_btn != null:
		book_btn.emit_signal("pressed")
	await process_frame
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		var query := str(TranslationServer.translate("NPCs.NPCName.ForceBubble"))
		search.text = query
		search.emit_signal("text_changed", query)
	await process_frame
	await process_frame
	var bubble_entry = ui.find_child("Entry_ForceBubble", true, false)
	if bubble_entry != null:
		bubble_entry.emit_signal("pressed")
	make_camera(floor_top + Vector3(0.0, 1.4, 0.0), Vector3(0.0, 2.0, -13.0), 50.0)
	await shot("05_com20_bestiary_force_bubble")
	ui.SetPlayerInventoryOpen(false)

	print("COM-20 invasion parity showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
