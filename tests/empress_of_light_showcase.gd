extends SceneTree

# Rendered Vulkan showcase for COM-14 Empress of Light:
# 01: authentic vanilla icons for Prismatic Lacewing, treasure bag and drops
# 02: Empress of Light (NPC_636 2-frame sprite) encounter with boss bar (head 37)
# 03: Sun Dance (Projectile_923 rays) + Prismatic Bolts (Projectile_873)
# 04: phase-2 frame + Everlasting Rainbow (Projectile_872) + Ethereal Lance wall (Projectile_919)
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

const ICON_ROWS := [
	[4961, 4782, 4783, 4784, 4949, 4811],
	[4923, 4952, 4953, 4914, 4715, 5005],
	[4823, 4989, 4778, 5075],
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
	style.border_color = Color(1.0, 0.55, 0.9, 0.95)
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

func freeze_boss_and_projectiles(boss: Node) -> void:
	if boss != null and is_instance_valid(boss):
		boss.set_physics_process(false)
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.set_physics_process(false)

func clear_projectiles() -> void:
	for node in get_nodes_in_group("boss_projectile"):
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
		push_error("Empress showcase timed out waiting for player.")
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
	scene.DayCycleNode.SetMinutes(30.0) # night, calm Empress colors

	# Stock the hotbar with the Empress summon, drops and accessories.
	player.ClearMainInventory()
	for item_id in ["EmpressButterfly", "PiercingStarlight", "FairyQueenMagicItem", "FairyQueenRangedItem",
			"RainbowWhip", "SparkleGuitar", "EmpressBlade", "FairyQueenBossBag", "RainbowWings"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("FairyQueenMagicItem")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	await process_frame

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await physics_frame
	await process_frame

	# 1. Vanilla item icons for Prismatic Lacewing, bag, mask, trophy, relic, pet and drops.
	var grid_layer := build_icon_grid()
	root.add_child(grid_layer)
	await shot("01_empress_items")
	grid_layer.queue_free()
	await process_frame

	cam = Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(2.0, 3.8, -13.5)
	cam.look_at(stage + Vector3(2.6, 3.1, 0.0), Vector3.UP)
	await process_frame

	var boss = scene.SpawnManager.SpawnBossAt("EmpressOfLight", stage + Vector3(3.0, 4.0, 0.0))
	if boss == null:
		push_error("Empress showcase could not spawn EmpressOfLight.")
		world.queue_free()
		quit(1)
		return
	await physics_frame
	await physics_frame
	freeze_boss_and_projectiles(boss)
	boss.global_position = stage + Vector3(3.0, 4.0, 0.0)
	boss.ForceEmpressAttack("Dash")
	boss.MainSprite.ShowFrame(0)
	boss.MainSprite.scale = Vector3.ONE
	# Remove the intro visual aurora so the encounter portrait stays clean.
	await clear_projectiles()
	# Bright daytime sky for clear sprite colors; the boss is frozen so she does not enrage here.
	scene.DayCycleNode.SetMinutes(600.0)
	await process_frame

	# 2. Empress of Light encounter with authentic NPC_636 sprite and boss bar head 37.
	await shot("02_empress_of_light")

	# 3. Prismatic Bolts + Sun Dance rays.
	boss.global_position = stage + Vector3(2.6, 3.8, 0.0)
	boss.set_physics_process(true)
	boss.ForceEmpressAttack("SunDance")
	await physics_frame
	await physics_frame
	boss.ForceEmpressAttack("PrismaticBolts")
	for _i in range(22):
		await physics_frame
	freeze_boss_and_projectiles(boss)
	scene.DayCycleNode.SetMinutes(600.0)
	cam.global_position = stage + Vector3(1.4, 4.4, -16.8)
	cam.look_at(stage + Vector3(2.4, 2.9, 0.0), Vector3.UP)
	await process_frame
	await shot("03_empress_attacks")
	await clear_projectiles()

	# 4. Phase 2 frame with Everlasting Rainbow ring and Ethereal Lance patterns.
	boss.global_position = stage + Vector3(2.2, 4.0, 0.0)
	boss.set_physics_process(true)
	boss.ForceEmpressPhase2(false)
	boss.ForceEmpressAttack("EverlastingRainbow")
	for _i in range(10):
		await physics_frame
	boss.set_physics_process(false)
	boss.ForceEmpressLancePattern(2)
	boss.ForceEmpressLancePattern(4)
	for _i in range(40):
		await physics_frame
	freeze_boss_and_projectiles(boss)
	scene.DayCycleNode.SetMinutes(600.0)
	cam.global_position = stage + Vector3(0.5, 5.2, -17.2)
	cam.look_at(stage + Vector3(0.5, 2.2, 0.0), Vector3.UP)
	await process_frame
	await shot("04_empress_phase2_lances")

	print("Empress of Light showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
