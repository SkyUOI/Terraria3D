extends SceneTree

# Rendered Vulkan showcase for COM-17 Old One's Army Tier 3 - Betsy (NPC 551):
# 01: vanilla icons for Eternia Crystal, Betsy bag/drops, Defender Medal and weapons
# 02: Classic Betsy encounter (NPC_551 11-frame sheet, boss bar head 34)
# 03: FlameBreath (attached Projectile_687 flame strip)
# 04: FireballVolley (Projectile_686 fireballs)
# 05: FlyingCircle state (frame 3 wings pose)
# 06: Summon Wyverns (Betsy + Etherian Wyverns NPC_560)
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

const ICON_ROWS := [
	[3828, 3860, 3866, 3863, 4948, 4817],
	[3817, 3883, 3827, 3859, 3870, 3858],
]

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

func build_icon_grid() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.04, 0.055, 0.09, 0.93)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.09, 0.12, 0.18, 0.97)
	style.border_color = Color(1.0, 0.72, 0.32, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 22
	style.content_margin_right = 22
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 10)
	panel.add_child(rows)
	for row_ids in ICON_ROWS:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 10)
		for vanilla_id in row_ids:
			var icon := TextureRect.new()
			icon.texture = load("res://resources/images/Item_%d.png" % int(vanilla_id))
			icon.custom_minimum_size = Vector2(84, 84)
			icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
			row.add_child(icon)
		rows.add_child(row)
	return layer

func freeze_all() -> void:
	for group in ["boss", "boss_minion", "boss_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)


func wait_spread_wings(boss) -> void:
	for _i in range(16):
		if int(boss.BetsyWingFrame) < 5:
			return
		await physics_frame

func clear_projectiles_and_minions() -> void:
	for group in ["boss_projectile", "boss_minion"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame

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
		push_error("Betsy showcase timed out waiting for player.")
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
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.ClearMainInventory()
	for item_id in ["DD2ElderCrystal", "BetsyWings", "DD2SquireBetsySword", "DD2BetsyBow",
			"ApprenticeStaffT3", "MonkStaffT3"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("DD2SquireBetsySword")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await physics_frame
	await process_frame

	# 1. Vanilla item icons.
	var grid_layer := build_icon_grid()
	root.add_child(grid_layer)
	await shot("01_betsy_items")
	grid_layer.queue_free()
	await process_frame

	cam = Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 3.0, -13.5)
	cam.look_at(stage + Vector3(0.0, 2.2, 0.0), Vector3.UP)
	await process_frame

	var boss = scene.SpawnManager.SpawnBossAt("Betsy", stage + Vector3(0.0, 2.5, 0.0))
	if boss == null:
		push_error("Betsy showcase could not spawn Betsy.")
		world.queue_free()
		quit(1)
		return
	boss.set_physics_process(true)
	await physics_frame
	await physics_frame
	boss.set_physics_process(false)
	boss.MainSprite.ShowFrame(0)

	# 2. Classic Betsy encounter.
	await shot("02_betsy")

	var deadline: int = 0
	# 3. FlameBreath: place Betsy at her vanilla flank point and capture the flame stream.
	await clear_projectiles_and_minions()
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	boss = scene.SpawnManager.SpawnBossAt("Betsy", stage + Vector3(-18.75, 8.9, 0.0))
	await physics_frame
	boss.ForceBetsyAttack("FlameBreath")
	deadline = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and int(boss.BetsyFlameBreathsSpawned) < 1:
		await physics_frame
	for _i in range(24):
		await physics_frame
	await wait_spread_wings(boss)
	freeze_all()
	var mid: Vector3 = (boss.global_position + player.global_position) * 0.5
	cam.global_position = mid + Vector3(0.0, 4.2, -22.0)
	cam.look_at(mid + Vector3(0.0, 1.8, 0.0), Vector3.UP)
	await process_frame
	await shot("03_betsy_flame_breath")

	# 4. FireballVolley: capture Betsy and her stream of Projectile_686 fireballs.
	await clear_projectiles_and_minions()
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	boss = scene.SpawnManager.SpawnBossAt("Betsy", stage + Vector3(-10.0, 4.0, 0.0))
	await physics_frame
	boss.ForceBetsyAttack("FireballVolley")
	deadline = Engine.get_physics_frames() + 190
	while Engine.get_physics_frames() < deadline and int(boss.BetsyFireballsSpawned) < 4:
		await physics_frame
	await wait_spread_wings(boss)
	freeze_all()
	cam.global_position = boss.global_position + Vector3(13.0, 3.5, -10.0)
	cam.look_at(boss.global_position + Vector3(4.0, 0.5, 0.0), Vector3.UP)
	await process_frame
	await shot("04_betsy_fireballs")

	# 5. FlyingCircle state (frame 3).
	await clear_projectiles_and_minions()
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	boss = scene.SpawnManager.SpawnBossAt("Betsy", stage + Vector3(-4.0, 0.85, -2.0))
	await physics_frame
	boss.ForceBetsyAttack("Circle")
	for _i in range(30):
		await physics_frame
	await wait_spread_wings(boss)
	freeze_all()
	var circle_mid: Vector3 = (boss.global_position + player.global_position) * 0.5
	cam.global_position = circle_mid + Vector3(0.0, 4.6, -21.0)
	cam.look_at(circle_mid + Vector3(0.0, 1.4, 0.0), Vector3.UP)
	await process_frame
	await shot("05_betsy_flying_circle")

	# 6. Summon Wyverns: 3 Etherian Wyverns (NPC_560) around Betsy/player.
	await clear_projectiles_and_minions()
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	boss = scene.SpawnManager.SpawnBossAt("Betsy", stage + Vector3(-3.0, 4.0, -2.0))
	await physics_frame
	boss.ForceBetsyAttack("Summon")
	deadline = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < deadline and int(boss.BetsyWyvernsSpawned) < 3:
		await physics_frame
	for _i in range(12):
		await physics_frame
	await wait_spread_wings(boss)
	freeze_all()
	cam.global_position = stage + Vector3(0.0, 4.8, -23.0)
	cam.look_at(stage + Vector3(0.0, 2.4, 0.0), Vector3.UP)
	await process_frame
	await shot("06_betsy_wyverns")

	print("Betsy showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
