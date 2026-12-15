extends SceneTree

# Rendered Vulkan showcase for COM-15 Queen Slime (NPC 657):
# 01: authentic vanilla icons for Gelatin Crystal, treasure bag, drops and armor
# 02: Queen Slime ground phase (NPC_657 24-frame sheet) encounter with boss bar head 38
# 03: Gel Ring (Projectile_926) + Crystal/Bouncy/Heavenly Slime minions (NPC_658/659/660)
# 04: phase 2 winged Queen Slime (Extra_185 wings + Extra_186 gem) with 10-shot Gel Ring
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

const ICON_ROWS := [
	[4988, 4957, 4958, 4959, 4950, 4960],
	[4986, 4982, 4983, 4984, 4758, 4987],
	[4981, 4980],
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
	style.border_color = Color(0.86, 0.52, 0.96, 0.95)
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

func freeze_actors(boss: Node, freeze_minions: bool = true) -> void:
	if boss != null and is_instance_valid(boss):
		boss.set_physics_process(false)
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.set_physics_process(false)
	if freeze_minions:
		for node in get_nodes_in_group("boss_minion"):
			if is_instance_valid(node):
				node.set_physics_process(false)

func clear_projectiles() -> void:
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

func clear_minions() -> void:
	for node in get_nodes_in_group("boss_minion"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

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
		push_error("Queen Slime showcase timed out waiting for player.")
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

	player.ClearMainInventory()
	for item_id in ["QueenSlimeCrystal", "CrystalNinjaHelmet", "CrystalNinjaChestplate", "CrystalNinjaLeggings",
			"Smolstar", "VolatileGelatin", "QueenSlimeMountSaddle", "QueenSlimeHook", "GelBalloon"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("Smolstar")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	await process_frame

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await physics_frame
	await process_frame

	# 1. Vanilla item icons.
	var grid_layer := build_icon_grid()
	root.add_child(grid_layer)
	await shot("01_queen_slime_items")
	grid_layer.queue_free()
	await process_frame

	cam = Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(1.2, 3.4, -12.2)
	cam.look_at(stage + Vector3(1.6, 2.0, 0.0), Vector3.UP)
	await process_frame

	var boss = scene.SpawnManager.SpawnBossAt("QueenSlime", stage + Vector3(2.0, 1.35, 0.0))
	if boss == null:
		push_error("Queen Slime showcase could not spawn QueenSlime.")
		world.queue_free()
		quit(1)
		return
	await physics_frame
	await physics_frame
	boss.ForceQueenSlimeAttack("Idle")
	await physics_frame
	freeze_actors(boss)
	boss.MainSprite.ShowFrame(0)

	# 2. Ground-phase Queen Slime encounter with authentic NPC_657 sprite and boss bar.
	await shot("02_queen_slime")

	# 3. Gel Ring + the three royal slime minions.
	await clear_projectiles()
	await clear_minions()
	boss.set_physics_process(true)
	boss.ForceQueenSlimeAttack("GelRing")
	var m_crystal = scene.SpawnManager.SpawnQueenSlimeMinion(boss, "Crystal", stage + Vector3(-2.3, 0.95, -1.2))
	var m_bouncy = scene.SpawnManager.SpawnQueenSlimeMinion(boss, "Bouncy", stage + Vector3(4.7, 1.75, -1.2))
	var m_heavenly = scene.SpawnManager.SpawnQueenSlimeMinion(boss, "Heavenly", stage + Vector3(2.9, 3.4, -2.1))
	for m in [m_crystal, m_bouncy, m_heavenly]:
		if m != null and is_instance_valid(m):
			m.set_physics_process(false)
	for _i in range(80):
		await physics_frame
	freeze_actors(boss)
	cam.global_position = stage + Vector3(1.0, 3.9, -14.6)
	cam.look_at(stage + Vector3(1.1, 2.2, 0.0), Vector3.UP)
	await process_frame
	await shot("03_queen_slime_attacks")

	# 4. Phase 2 winged Queen Slime (Extra_185 wings + Extra_186 gem) with phase-2 Gel Ring.
	await clear_projectiles()
	await clear_minions()
	boss.set_physics_process(true)
	boss.ForceQueenSlimePhase2()
	boss.ForceQueenSlimeAttack("GelRing")
	for _i in range(64):
		await physics_frame
	freeze_actors(boss)
	cam.global_position = stage + Vector3(1.0, 5.6, -15.0)
	cam.look_at(stage + Vector3(1.4, 4.0, 0.0), Vector3.UP)
	await process_frame
	await shot("04_queen_slime_phase2")

	print("Queen Slime showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
