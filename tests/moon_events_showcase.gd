extends SceneTree

# Rendered Vulkan showcase for COM-19 Pumpkin Moon / Frost Moon:
# 01: authentic vanilla item icons for summon items, materials, drops and weapons.
# 02: Pumpkin Moon wave 15 HUD, Mourning Wood + Pumpking (with NPC_328 blades) and pumpkin enemies/hazards.
# 03: Frost Moon wave 15 HUD, Everscream + Santa-NK1 + Ice Queen and frost enemies/hazards.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var events
var cam: Camera3D

const ICON_ROWS := [
	[1844, 1958, 1725, 1508, 1225, 225, 547, 1729],
	[1782, 1783, 1784, 1785, 1826, 1835, 1836, 1829],
	[1801, 1802, 4680, 1798, 1928, 1930, 1931, 1946],
	[1947, 1910, 1929, 1914, 1959, 1871, 1916, 1857],
	[1855, 1856, 1960, 1961, 1962, 4941, 4942, 4943],
]

func _initialize() -> void:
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
	style.border_color = Color(1.0, 0.55, 0.22, 0.95)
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
			icon.custom_minimum_size = Vector2(62, 62)
			icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
			row.add_child(icon)
		rows.add_child(row)
	return layer

func setup_world() -> Vector3:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	events = world.WorldEvents
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	var stage: Vector3 = player.global_position + Vector3(0.0, 18.0, -10.0)
	player.global_position = stage + Vector3(0.0, -2.5, 7.0)
	player.PlayerModel.visible = false
	return stage

func prepare_event(kind: String, wave: int, shot_points: int) -> void:
	if kind == "PumpkinMoon":
		events.StartPumpkinMoon()
	else:
		events.StartFrostMoon()
	events.set_process(false)
	player.ClearMainInventory()
	var summon_id := "PumpkinMoonMedallion" if kind == "PumpkinMoon" else "NaughtyPresent"
	player.GiveItem(summon_id, 1)
	player.SelectItemById(summon_id)
	for _i in range(wave - 1):
		events.CompleteMoonEventWaveForTest()
	events.SetMoonEventWaveForTest(wave)
	events.AddMoonEventPointsForTest(shot_points)

func spawn_enemy(npc_id: int, pos: Vector3) -> Node3D:
	var enemy = events.SpawnMoonEventEnemyForTest(npc_id, pos)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = pos
	return enemy

func freeze_moon_projectiles() -> void:
	for proj in get_nodes_in_group("moon_projectile"):
		if is_instance_valid(proj):
			proj.set_physics_process(false)

func fit_camera_z(base_z: float) -> float:
	# Pull the camera back on narrower (4:3) viewports so all five bosses stay in frame.
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	var pullback := maxf(1.0, 1.70 / aspect)
	return base_z * pullback

func run() -> void:
	var stage := await setup_world()
	# 1. Vanilla item icons grid.
	var grid := build_icon_grid()
	root.add_child(grid)
	await shot("01_moon_event_items")
	grid.queue_free()
	await process_frame

	# 2. Pumpkin Moon wave 15 composition.
	prepare_event("PumpkinMoon", 15, 425)
	var pumpking = events.SpawnMoonEventBossForTest("Pumpking", stage + Vector3(1.8, 5.8, -5.2))
	var wood = events.SpawnMoonEventBossForTest("MourningWood", stage + Vector3(-7.6, 3.1, -7.0))
	await physics_frame
	if pumpking != null:
		pumpking.ForceMoonEventAttack("Volley")
	if wood != null:
		wood.ForceMoonEventAttack("Volley")
	for _i in range(3):
		await physics_frame
	if pumpking != null:
		pumpking.set_physics_process(false)
		pumpking.global_position = stage + Vector3(1.8, 5.8, -5.2)
	if wood != null:
		wood.set_physics_process(false)
		wood.global_position = stage + Vector3(-7.6, 3.1, -7.0)
	freeze_moon_projectiles()
	spawn_enemy(305, stage + Vector3(-2.8, 0.4, 1.2))
	spawn_enemy(305, stage + Vector3(4.6, 0.4, 1.6))
	spawn_enemy(326, stage + Vector3(5.4, 0.4, -1.0))
	spawn_enemy(329, stage + Vector3(-4.8, 0.5, 1.7))
	spawn_enemy(330, stage + Vector3(3.4, 3.2, -0.6))
	spawn_enemy(315, stage + Vector3(-2.0, 1.0, -1.0))
	cam.fov = 64.0
	cam.global_position = stage + Vector3(0.0, 4.4, fit_camera_z(-18.2))
	cam.look_at(stage + Vector3(0.0, 3.3, -2.0), Vector3.UP)
	for _i in range(12):
		await process_frame
	await shot("02_pumpkin_moon_wave15")
	scene.queue_free()
	await create_timer(0.3).timeout

	# 3. Frost Moon wave 15 composition.
	stage = await setup_world()
	prepare_event("FrostMoon", 15, 425)
	var ever = events.SpawnMoonEventBossForTest("Everscream", stage + Vector3(7.2, 3.2, -5.0))
	var santa = events.SpawnMoonEventBossForTest("SantaNK1", stage + Vector3(0.4, 2.9, -3.8))
	var ice = events.SpawnMoonEventBossForTest("IceQueen", stage + Vector3(-7.8, 2.9, -5.2))
	await physics_frame
	if ever != null:
		ever.ForceMoonEventAttack("Volley")
	if santa != null:
		santa.ForceMoonEventAttack("MachineGun")
	if ice != null:
		ice.ForceMoonEventAttack("Icicle")
	for _i in range(3):
		await physics_frame
	if ever != null:
		ever.set_physics_process(false)
		ever.global_position = stage + Vector3(7.2, 3.2, -5.0)
	if santa != null:
		santa.set_physics_process(false)
		santa.global_position = stage + Vector3(0.4, 2.9, -3.8)
	if ice != null:
		ice.set_physics_process(false)
		ice.global_position = stage + Vector3(-7.8, 2.9, -5.2)
	freeze_moon_projectiles()
	spawn_enemy(338, stage + Vector3(-3.2, 0.4, 1.4))
	spawn_enemy(343, stage + Vector3(3.8, 0.5, 1.5))
	spawn_enemy(341, stage + Vector3(-4.9, 0.4, -0.5))
	spawn_enemy(347, stage + Vector3(-2.2, 3.3, -0.8))
	spawn_enemy(348, stage + Vector3(1.8, 0.5, 1.7))
	spawn_enemy(350, stage + Vector3(4.9, 0.4, 0.0))
	spawn_enemy(351, stage + Vector3(0.8, 0.4, 1.2))
	spawn_enemy(352, stage + Vector3(2.8, 3.1, -0.5))
	cam.fov = 64.0
	cam.global_position = stage + Vector3(0.0, 4.4, fit_camera_z(-18.4))
	cam.look_at(stage + Vector3(0.0, 3.3, -2.0), Vector3.UP)
	for _i in range(12):
		await process_frame
	await shot("03_frost_moon_wave15")

	print("Moon events showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
