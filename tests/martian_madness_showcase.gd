extends SceneTree

# Rendered Vulkan showcase for COM-20A Martian Madness:
# 01: authentic vanilla item icons for all Martian drops/weapons/vanity items.
# 02: Martian Madness invasion HUD (CLEARED 34% + Extra_10), Martian Saucer with
#     NPC_393 turrets / NPC_394 cannons firing 447/448/449/450, all Martian enemies
#     (incl. engineer-deployed 387, combined 390 Scutlix Gunner and 520 Walker).
# 03: enraged Martian Saucer (Expert/Master phase 2) deathray 447 + scrap 450,
#     Martian Probe NPC_399 and selected Martian weapons.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var events
var cam: Camera3D
var stage: Vector3

const ICON_ROWS := [
	[2749, 2769, 2771, 2795, 2796, 2797, 2798, 2800],
	[2880, 2882, 6173, 2860, 3358, 4939, 4815, 2803],
	[2804, 2805, 2806, 2807, 2808],
]

const HOTBAR_ITEMS := [
	"XenoStaff", "LaserMachinegun", "ElectrosphereLauncher", "Xenopopper",
	"InfluxWaver", "ChargedBlasterCannon", "CosmicCarKey", "BrainScrambler",
	"LaserDrill", "ArcSurge",
]

func _initialize() -> void:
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

func build_icon_grid() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.03, 0.045, 0.075, 0.94)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.08, 0.11, 0.16, 0.97)
	style.border_color = Color(0.62, 0.78, 0.95, 0.95)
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
			icon.custom_minimum_size = Vector2(66, 66)
			icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
			row.add_child(icon)
		rows.add_child(row)
	return layer

func setup_world() -> Vector3:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	if world != null and is_instance_valid(world):
		world.queue_free()
		await create_timer(0.25).timeout
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	events = scene.WorldEvents
	events.AutoWeatherEnabled = false
	events.set_process(false)
	player = scene.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.PlayerModel.visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(1200.0)
	if events.IsBloodMoon:
		events.EndBloodMoon()
	events.SetRain(false)
	stage = player.global_position + Vector3(0.0, 18.0, -10.0)
	player.global_position = stage + Vector3(0.0, -2.5, 7.0)
	player.ClearMainInventory()
	for item_id in HOTBAR_ITEMS:
		player.GiveItem(item_id, 1)
	await process_frame
	cam = Camera3D.new()
	cam.fov = 64.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 4.4, fit_camera_z(-18.2))
	cam.look_at(stage + Vector3(0.0, 3.3, -2.0), Vector3.UP)
	await process_frame
	return stage

func fit_camera_z(base_z: float) -> float:
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	return base_z * maxf(1.0, 1.70 / aspect)

func freeze_group(group: String) -> void:
	for node in get_nodes_in_group(group):
		if is_instance_valid(node):
			node.set_physics_process(false)

func spawn_enemy(npc_id: int, pos: Vector3) -> Node3D:
	var enemy = events.SpawnMartianEnemyForTest(npc_id, pos)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = pos
	return enemy

func collect_projectile(sprite_name: String) -> Array:
	var out: Array = []
	for node in get_nodes_in_group("martian_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			out.append(node)
	return out

func prepare_martian_event(points_killed: int) -> void:
	events.StartMartianMadness()
	events.set_process(false)
	for _i in range(points_killed):
		events.NotifyMartianEnemyKilled(385)
	await process_frame

func spawn_ground_enemies() -> void:
	spawn_enemy(390, stage + Vector3(-6.6, 0.25, -0.4))
	spawn_enemy(385, stage + Vector3(-4.9, 0.25, 1.1))
	spawn_enemy(382, stage + Vector3(-3.4, 0.25, 0.3))
	spawn_enemy(381, stage + Vector3(-1.7, 0.25, 1.5))
	spawn_enemy(383, stage + Vector3(0.4, 0.25, 0.8))
	var engineer = spawn_enemy(386, stage + Vector3(2.3, 0.25, 0.2))
	if engineer != null:
		engineer.ForceDeployTurretForTest()
	spawn_enemy(387, stage + Vector3(3.7, 0.25, 0.4))
	spawn_enemy(389, stage + Vector3(4.9, 0.25, 1.1))
	spawn_enemy(520, stage + Vector3(6.9, 0.25, -1.4))
	spawn_enemy(388, stage + Vector3(-4.4, 3.9, -2.4))
	spawn_enemy(388, stage + Vector3(4.2, 4.4, -2.7))

func run() -> void:
	var landed := await setup_world()
	# 1. Vanilla item icons grid.
	var grid := build_icon_grid()
	root.add_child(grid)
	await shot("01_martian_items")
	grid.queue_free()
	await process_frame

	# 2. Martian Madness invasion + Martian Saucer normal phase battle.
	landed = await setup_world()
	prepare_martian_event(68)
	var boss = events.SpawnMartianSaucerForTest(stage + Vector3(0.6, 4.8, -5.2))
	await physics_frame
	if boss != null:
		boss.set_physics_process(false)
		boss.ForceMartianSaucerAttack("Deathray")
		await physics_frame
		boss.ForceMartianSaucerAttack("Turret")
		await physics_frame
		boss.ForceMartianSaucerAttack("Cannon")
		await physics_frame
		boss.ForceMartianSaucerAttack("Scrap")
		await physics_frame
		boss.set_physics_process(false)
	freeze_group("martian_saucer_part")
	freeze_group("martian_projectile")
	spawn_ground_enemies()
	freeze_group("martian_enemy")
	player.SelectItemById("XenoStaff")
	cam.fov = 64.0
	cam.global_position = stage + Vector3(0.0, 4.6, fit_camera_z(-18.6))
	cam.look_at(stage + Vector3(0.0, 3.5, -2.0), Vector3.UP)
	for _i in range(14):
		await process_frame
	await shot("02_martian_invasion_saucer")

	# 3. Enraged Saucer phase 2 + Martian Probe + selected Martian weapons.
	landed = await setup_world()
	prepare_martian_event(134)
	var enraged = events.SpawnMartianSaucerForTest(stage + Vector3(0.0, 5.1, -4.8))
	await physics_frame
	if enraged != null:
		enraged.ForceMartianSaucerEnragedForTest()
		await physics_frame
		enraged.set_physics_process(false)
		enraged.ForceMartianSaucerAttack("EnragedDeathray")
		await physics_frame
		for _i in range(4):
			enraged.ForceMartianSaucerAttack("Scrap")
		await physics_frame
		enraged.set_physics_process(false)
	freeze_group("martian_saucer_part")
	freeze_group("martian_projectile")
	var scrap_nodes := collect_projectile("Projectile_450")
	var fan := [Vector3(-5.2, 5.0, -3.5), Vector3(4.6, 5.3, -3.2), Vector3(-4.0, 2.6, -2.4), Vector3(3.4, 2.4, -2.2)]
	for i in range(mini(scrap_nodes.size(), fan.size())):
		scrap_nodes[i].global_position = stage + fan[i]
	var probe = events.SpawnMartianProbeForTest(stage + Vector3(-6.2, 4.9, -4.2))
	if probe != null:
		probe.set_physics_process(false)
		probe.global_position = stage + Vector3(-6.2, 4.9, -4.2)
		spawn_enemy(390, stage + Vector3(-5.0, 0.25, -0.2))
	spawn_enemy(385, stage + Vector3(-2.6, 0.25, 1.2))
	spawn_enemy(386, stage + Vector3(0.4, 0.25, 0.8))
	spawn_enemy(387, stage + Vector3(1.8, 0.25, 1.0))
	spawn_enemy(520, stage + Vector3(4.8, 0.25, -0.8))
	spawn_enemy(388, stage + Vector3(3.6, 4.0, -2.4))
	freeze_group("martian_enemy")
	player.SelectItemById("InfluxWaver")
	cam.fov = 64.0
	cam.global_position = stage + Vector3(0.0, 4.6, fit_camera_z(-18.4))
	cam.look_at(stage + Vector3(0.0, 3.5, -2.0), Vector3.UP)
	for _i in range(14):
		await process_frame
	await shot("03_martian_saucer_enraged_probe")

	print("Martian Madness showcase complete.")
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
