extends SceneTree

# Rendered Vulkan showcase for COM-16 Deerclops (NPC 668):
# 01: authentic vanilla icons for Deer Thing, treasure bag, drops and weapons
# 02: Classic Deerclops encounter (5x5 column-major NPC_668 sheet) with boss bar head 39
# 03: ForwardSpikes (Projectile_961 rotated ground ice spikes)
# 04: GroundSlam (20 Projectile_962 ice chunks arcing from the ground)
# 05: ShadowHands (6 Projectile_965 dark hands with violet afterimages)
# 06: Houndius Shootius sentry (Projectile_966 base/orb/pupil) firing Projectile_967
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

const ICON_ROWS := [
	[5120, 5111, 5108, 5109, 5110, 5090],
	[5100, 5098, 5101, 5113, 5117, 5118],
	[5119, 5095],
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
	style.border_color = Color(0.62, 0.82, 1.0, 0.95)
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

func freeze_projectiles() -> void:
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.set_physics_process(false)
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node):
			node.set_physics_process(false)
	for node in get_nodes_in_group("player_sentry"):
		if is_instance_valid(node):
			node.set_physics_process(false)

func clear_projectiles() -> void:
	for group in ["boss_projectile", "magic_projectile", "ranged_projectile"]:
		for node in get_nodes_in_group(group):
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
		push_error("Deerclops showcase timed out waiting for player.")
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
	for item_id in ["DeerThing", "BoneHelm", "Eyebrella", "DizzyHat", "DontStarveShaderItem",
			"PewMaticHorn", "WeatherPain", "HoundiusShootius", "LucyTheAxe"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("WeatherPain")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await physics_frame
	await process_frame

	# 1. Vanilla item icons.
	var grid_layer := build_icon_grid()
	root.add_child(grid_layer)
	await shot("01_deerclops_items")
	grid_layer.queue_free()
	await process_frame

	cam = Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.4, 3.7, -12.2)
	cam.look_at(stage + Vector3(0.8, 2.9, 0.0), Vector3.UP)
	await process_frame

	var boss = scene.SpawnManager.SpawnBossAt("Deerclops", stage + Vector3(-2.4, 2.76, 0.0))
	if boss == null:
		push_error("Deerclops showcase could not spawn Deerclops.")
		world.queue_free()
		quit(1)
		return
	boss.set_physics_process(false)
	await physics_frame
	boss.MainSprite.ShowFrame(0)

	# 2. Classic encounter with authentic NPC_668 sprite and boss health bar.
	await shot("02_deerclops")

	# 3. ForwardSpikes (Projectile_961) - wait for the last groups while spikes are alive.
	boss.set_physics_process(true)
	boss.ForceDeerclopsAttack("ForwardSpikes")
	for _i in range(62):
		await physics_frame
	boss.set_physics_process(false)
	freeze_projectiles()
	cam.global_position = stage + Vector3(0.5, 3.9, -13.8)
	cam.look_at(stage + Vector3(1.4, 2.7, 0.0), Vector3.UP)
	await process_frame
	await shot("03_deerclops_ice_spikes")

	# 4. GroundSlam (20 Projectile_962 chunks).
	await clear_projectiles()
	boss.set_physics_process(true)
	boss.global_position = stage + Vector3(-4.4, 2.76, 0.0)
	boss.ForceDeerclopsAttack("GroundSlam")
	for _i in range(54):
		await physics_frame
	boss.set_physics_process(false)
	freeze_projectiles()
	cam.global_position = stage + Vector3(1.5, 4.6, -15.6)
	cam.look_at(stage + Vector3(1.8, 3.2, 0.0), Vector3.UP)
	await process_frame
	await shot("04_deerclops_ice_chunks")

	# 5. ShadowHands (6 Projectile_965) around the player.
	await clear_projectiles()
	boss.set_physics_process(true)
	boss.global_position = stage + Vector3(-4.6, 2.76, 0.0)
	boss.ForceDeerclopsAttack("ShadowHands")
	for _i in range(40):
		await physics_frame
	boss.set_physics_process(false)
	freeze_projectiles()
	cam.global_position = stage + Vector3(0.0, 4.0, -15.0)
	cam.look_at(stage + Vector3(0.0, 2.6, 0.0), Vector3.UP)
	await process_frame
	await shot("05_deerclops_shadow_hands")

	# 6. Houndius Shootius sentry firing Projectile_967 at the idle boss.
	await clear_projectiles()
	boss.global_position = stage + Vector3(2.4, 2.76, 0.0)
	boss.MainSprite.ShowFrame(0)
	boss.set_physics_process(false)
	var sentry = player.SpawnPlayerSentryAt("HoundiusShootius", 24, stage + Vector3(-3.6, 0.0, 0.0))
	if sentry != null:
		sentry.set_physics_process(true)
		var deadline: int = Engine.get_physics_frames() + 190
		var saw_blast := false
		while Engine.get_physics_frames() < deadline and not saw_blast:
			for node in get_nodes_in_group("magic_projectile"):
				if is_instance_valid(node) and str(node.SpriteName) == "Projectile_967":
					saw_blast = true
					break
			if not saw_blast:
				await physics_frame
		if saw_blast:
			for _i in range(7):
				await physics_frame
		freeze_projectiles()
	cam.global_position = stage + Vector3(-0.2, 3.5, -12.8)
	cam.look_at(stage + Vector3(-0.2, 2.2, 0.0), Vector3.UP)
	await process_frame
	await shot("06_deerclops_houndius")

	# 7/8. Vanilla Eyebrella and Dizzy's Rare Gecko Chester hats + Radio Thing screen filter.
	await clear_projectiles()
	for node in get_nodes_in_group("player_sentry"):
		if is_instance_valid(node):
			node.queue_free()
	player.ClearMainInventory()
	var close_cam_pos: Vector3 = stage + Vector3(0.0, 1.5, -4.8)
	cam.global_position = close_cam_pos
	cam.look_at(stage + Vector3(0.0, 1.15, 0.0), Vector3.UP)
	player.GiveItem("Eyebrella", 1)
	player.GiveItem("DizzyHat", 1)
	player.GiveItem("DontStarveShaderItem", 1)
	player.EquipSelectedArmor("Eyebrella")
	player.RefreshAppearance()
	await physics_frame
	await process_frame
	await shot("07_deerclops_eyebrella")
	player.EquipSelectedArmor("DizzyHat")
	player.EquipAccessory("DontStarveShaderItem")
	player.RefreshAppearance()
	for _i in range(3):
		await physics_frame
	await process_frame
	await shot("08_deerclops_dizzyhat_radio")

	print("Deerclops showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
