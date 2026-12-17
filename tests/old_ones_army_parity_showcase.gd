extends SceneTree

# Rendered Vulkan showcase for COM-18 Old One's Army parity closeout:
# 01: New 1.4.8.5 assets — Heavy/Scout/Templar Sling, Royal Guard Harness, NPC 579 sprite,
#     authentic Projectile_681/662/685/682 enemy shots.
# 02: Unconscious Tavernkeep (NPC 579) lying on snow after the random 1/80 spawn roll.
# 03: Talk-to rescue into Tavernkeep NPC 550 with vanilla FirstMeeting dialogue/portrait.
# 04: Heavy Sling sentry backpack carrying a Flameburst tower above the player.
# 05: Right-click relocation sets the carried tower down in front of the player.
# 06: DD2 enemy AI_107/108/111 roster (Goblin, Bomber, Javelin, Skeleton, Wyvern,
#     Drakin, Kobold Walker, Wither Beast, Lightning Bug) around portals + crystal.
# 07: Dark Mage + Ogre cast Projectile 675/683 with DD2 dust bursts around the crystal.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_x := 0
var floor_y := 0
var floor_z := 0
var floor_top := Vector3.ZERO
var stand: Node3D = null
var crystal: Node3D = null
var uncon: Node = null
var placed_enemy: Array = []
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

func terrain_global(local_pos: Vector3) -> Vector3:
	return scene.Terrain.to_global(local_pos)

func make_camera(target: Vector3, offset: Vector3, fov: float = 46.0) -> void:
	if cam == null:
		return
	var viewport_size: Vector2 = root.size
	var aspect: float = viewport_size.x / maxf(viewport_size.y, 1.0)
	var fit: float = maxf(1.0, 1.62 / aspect)
	cam.fov = fov
	cam.global_position = target + offset * fit
	cam.look_at(target, Vector3.UP)
	cam.current = true

func make_icon_panel() -> CanvasLayer:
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
	var grid := GridContainer.new()
	grid.columns = 3
	grid.add_theme_constant_override("h_separation", 22)
	grid.add_theme_constant_override("v_separation", 12)
	panel.add_child(grid)
	var entries := [
		["res://resources/images/Item_6172.png", "Items.ItemName.HeavySling"],
		["res://resources/images/Item_6175.png", "Items.ItemName.ScoutSling"],
		["res://resources/images/Item_6176.png", "Items.ItemName.TemplarSling"],
		["res://resources/images/Item_6177.png", "Items.ItemName.RoyalGuardHarness"],
		["res://resources/images/NPC_579.png", "NPCs.NPCName.BartenderUnconscious"],
		["res://resources/images/Projectile_681.png", "Projectiles.ProjectileName.DD2GoblinBomb"],
		["res://resources/images/Projectile_662.png", "Projectiles.ProjectileName.DD2JavelinHostile"],
		["res://resources/images/Projectile_685.png", "Projectiles.ProjectileName.DD2JavelinHostile"],
		["res://resources/images/Projectile_682.png", "Projectiles.ProjectileName.DD2LightningBugZap"],
	]
	for entry in entries:
		var cell := VBoxContainer.new()
		cell.add_theme_constant_override("separation", 4)
		var box := PanelContainer.new()
		box.custom_minimum_size = Vector2(132, 112)
		var box_style := StyleBoxFlat.new()
		box_style.bg_color = Color(0.15, 0.2, 0.31, 0.96)
		box_style.border_color = Color(0.35, 0.45, 0.65, 0.9)
		box_style.set_border_width_all(2)
		box.add_theme_stylebox_override("panel", box_style)
		cell.add_child(box)
		var icon := TextureRect.new()
		icon.texture = load(str(entry[0]))
		icon.custom_minimum_size = Vector2(126, 100)
		icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		box.add_child(icon)
		var lbl := Label.new()
		var key := str(entry[1])
		var text := str(TranslationServer.translate(key))
		if text == key or text.begins_with("{$") or text.is_empty():
			text = key
		lbl.text = text
		lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		lbl.add_theme_font_size_override("font_size", 16)
		lbl.add_theme_color_override("font_color", Color(0.86, 0.92, 1.0))
		cell.add_child(lbl)
		grid.add_child(cell)
	return layer

func hide_default_npcs_and_enemies() -> void:
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()

func setup_world() -> bool:
	var loaded = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		loaded.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(loaded)
	current_scene = loaded
	scene = loaded
	player = loaded.get_node("Player")
	ui = loaded.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Old One's Army parity showcase timed out waiting for player.")
		return false
	scene.get_node("SpawnManager/SpawnTimer").stop()
	hide_default_npcs_and_enemies()
	player.Health = 100000
	player.HealthMax = 100000
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)

	cam = Camera3D.new()
	cam.fov = 46.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	# Clean grounded snow arena in the sky (same stable setup as COM-21 showcase).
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
	tool.do_box(Vector3i(floor_x - 15, floor_y - 3, floor_z - 10), Vector3i(floor_x + 15, floor_y, floor_z + 14))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 15, floor_y + 1, floor_z - 10), Vector3i(floor_x + 15, floor_y + 20, floor_z + 14))
	await create_timer(2.0).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(-1.0, 0.93, 1.4)
	player.velocity = Vector3.ZERO
	player.rotation_degrees = Vector3(0, 180, 0)
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = true
	return true

func start_old_ones_event() -> bool:
	var stand_cell := Vector3i(floor_x - 2, floor_y + 1, floor_z + 2)
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(stand_cell):
		push_error("Showcase could not place Eternia Crystal Stand.")
		return false
	await process_frame
	for node in get_nodes_in_group("placed_eternia_stand"):
		if is_instance_valid(node) and node.VoxelPos == stand_cell:
			stand = node
			break
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	if not player.TryPlaceEterniaCrystal():
		push_error("Showcase could not place Eternia Crystal.")
		return false
	await process_frame
	await physics_frame
	var crystals := get_nodes_in_group("eternia_crystal")
	crystal = crystals[0] if crystals.size() == 1 else null
	scene.WorldEvents.set_process(false)
	for enemy in get_nodes_in_group("dd2_enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	var idx := 0
	for portal in get_nodes_in_group("dd2_lane_portal"):
		if portal is Node3D:
			portal.global_position = floor_top + Vector3(-4.9 if idx == 0 else 4.9, 0.0, -1.5)
			portal.set_physics_process(false)
		idx += 1
	player.ClearMainInventory()
	player.set_physics_process(false)
	return true

func place_enemy(npc_id: int, pos: Vector3, frame: int = 0) -> Node:
	var e = scene.WorldEvents.SpawnDd2EnemyForTest(npc_id, pos)
	if e == null:
		return null
	e.set_physics_process(false)
	e.global_position = pos
	var sprite = e.get_node_or_null("Hd2dSprite")
	if sprite != null:
		sprite.ShowFrame(frame)
	return e

func run() -> void:
	if not await setup_world():
		quit(1)
		return

	# 01. New vanilla assets grid.
	ui.visible = false
	var grid_layer := make_icon_panel()
	root.add_child(grid_layer)
	await shot("01_com18_new_assets_icons")
	grid_layer.queue_free()
	ui.visible = true
	await process_frame

	# 02. Unconscious Tavernkeep NPC 579 spawned by the post-Brain random encounter.
	scene.MarkBossDefeated("BrainOfCthulhu")
	player.ClearMainInventory()
	ui.RefreshAllHud()
	player.PlayerModel.visible = true
	uncon = scene.SpawnUnconsciousBartenderAt(floor_top + Vector3(-2.6, 0.8, 0.2))
	if uncon == null:
		push_error("Showcase could not spawn NPC 579.")
		scene.queue_free()
		quit(1)
		return
	for _i in range(18):
		await physics_frame
	if is_instance_valid(uncon):
		uncon.set_physics_process(false)
		uncon.global_position = floor_top + Vector3(-2.65, 0.95, 0.15)
		uncon.rotation = Vector3.ZERO
	player.global_position = floor_top + Vector3(-4.75, 0.93, 1.5)
	player.rotation_degrees = Vector3(0, 150, 0)
	player.RefreshAppearance()
	make_camera(floor_top + Vector3(-3.55, 0.9, 0.55), Vector3(0.4, 2.05, -5.6), 42.0)
	await shot("02_tavernkeep_unconscious_npc579")

	# 03. Talk-to rescue turns NPC 579 into Tavernkeep NPC 550 with FirstMeeting dialog.
	player.PlayerModel.visible = false
	cam.current = false
	player.SetThirdPersonView(false)
	player.global_position = floor_top + Vector3(-4.8, 0.93, 2.0)
	uncon.global_position = floor_top + Vector3(-2.4, 0.95, 0.0)
	uncon.get_node("Ai").set_physics_process(false)
	uncon.set_physics_process(false)
	await physics_frame
	await physics_frame
	var player_cam := root.get_camera_3d()
	player_cam.current = true
	player_cam.look_at(uncon.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var talked: bool = bool(ui.TryTalkAt(root.get_visible_rect().size * 0.5))
	if not talked:
		push_error("Showcase could not talk to unconscious Tavernkeep.")
	await shot("03_tavernkeep_rescued_first_meeting")
	ui.HandleEscape()
	await process_frame
	if is_instance_valid(uncon):
		uncon.queue_free()
	await process_frame

	# 04. Heavy Sling sentry backpack carrying a Flameburst tower above the player.
	cam.current = true
	player.PlayerModel.visible = true
	player.SetThirdPersonView(true)
	player.global_position = floor_top + Vector3(-2.2, 0.93, 1.4)
	player.rotation_degrees = Vector3(0, 180, 0)
	player.RefreshAppearance()
	player.ClearMainInventory()
	for acc in ["HeavySling", "ScoutSling", "TemplarSling", "RoyalGuardHarness"]:
		player.GiveItem(acc, 1)
		player.EquipAccessory(acc)
	player.GiveItem("StardustHelmet", 1)
	player.SelectItemById("StardustHelmet")
	player.EquipSelectedArmor("StardustHelmet")
	player.RefreshAppearance()
	var carried_tower = player.SpawnDd2SentryTowerAt("DD2FlameburstTowerT2Popper", 42,
		player.global_position + Vector3(0.25, 0.0, 0.0))
	var placed_tower = player.SpawnDd2SentryTowerAt("DD2BallistraTowerT1Popper", 30,
		floor_top + Vector3(-5.1, 0.0, -0.2))
	if carried_tower != null:
		for _i in range(8):
			await physics_frame
		carried_tower.set_physics_process(false)
		carried_tower.ShowFrame(0)
	if placed_tower != null:
		placed_tower.set_physics_process(false)
		placed_tower.ShowFrame(0)
	make_camera(floor_top + Vector3(-3.25, 1.85, 0.7), Vector3(0.4, 2.2, -8.8), 46.0)
	await process_frame
	await shot("04_sentry_backpack_carry")

	# 05. Right-click relocation sets the carried tower down in front of the player.
	if carried_tower != null and is_instance_valid(carried_tower):
		player.SpecialEquip.TryDropCarriedSentryAt(floor_top + Vector3(-0.9, 0.0, 0.2))
		carried_tower.set_physics_process(false)
		carried_tower.ShowFrame(0)
	await physics_frame
	make_camera(floor_top + Vector3(-2.6, 1.45, 0.5), Vector3(0.4, 2.1, -8.4), 46.0)
	await process_frame
	await shot("05_sentry_relocated")

	# Clear sentries/player model for DD2 enemy and boss showcase shots.
	for node in get_nodes_in_group("dd2_sentry"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	player.PlayerModel.visible = false
	if not await start_old_ones_event():
		scene.queue_free()
		quit(1)
		return
	player.PlayerModel.visible = false

	# 06. DD2 enemy roster around the Eternia Crystal and lanes.
	placed_enemy = []
	var slots := [
		[552, Vector3(-2.7, 0.62, 0.4)],
		[555, Vector3(-1.3, 0.62, -0.8)],
		[561, Vector3(0.2, 0.8, 0.6)],
		[566, Vector3(1.5, 0.62, -0.5)],
		[570, Vector3(2.9, 0.93, 0.5)],
		[572, Vector3(-3.4, 0.62, -1.8)],
		[568, Vector3(3.9, 0.62, -1.1)],
		[558, Vector3(-2.1, 3.15, -1.5)],
		[578, Vector3(2.2, 3.0, -1.7)],
	]
	for slot in slots:
		var pos: Vector3 = floor_top + slot[1]
		var enemy = place_enemy(int(slot[0]), pos, 0)
		if enemy != null:
			placed_enemy.append(enemy)
	# Freeze any spawn dust while visible.
	for dust in get_nodes_in_group("dd2_enemy_dust"):
		if is_instance_valid(dust):
			dust.set_process(false)
	make_camera(floor_top + Vector3(0.3, 1.95, 0.0), Vector3(0.5, 3.2, -12.8), 52.0)
	await process_frame
	await shot("06_dd2_enemy_ai_roster")

	# 07. Dark Mage + Ogre cast with authentic DD2 audio/dust cues.
	for enemy in placed_enemy:
		if is_instance_valid(enemy):
			enemy.queue_free()
	await process_frame
	var dark = scene.SpawnManager.SpawnBossAt("DarkMage", floor_top + Vector3(-2.3, 2.2, 0.2))
	var ogre = scene.SpawnManager.SpawnBossAt("Ogre", floor_top + Vector3(2.4, 1.5, 0.0))
	await physics_frame
	if is_instance_valid(dark) and is_instance_valid(ogre):
		var deadline: int = Engine.get_physics_frames() + 220
		while Engine.get_physics_frames() < deadline:
			if int(dark.Dd2BossAttacks) >= 1 and int(ogre.Dd2BossAttacks) >= 1:
				break
			await physics_frame
		for boss_node in [dark, ogre]:
			if is_instance_valid(boss_node):
				boss_node.set_physics_process(false)
		if is_instance_valid(dark):
			dark.global_position = floor_top + Vector3(-2.0, 2.45, 0.2)
			if dark.MainSprite != null:
				dark.MainSprite.ShowFrame(11)
		if is_instance_valid(ogre):
			ogre.global_position = floor_top + Vector3(2.1, 1.95, 0.0)
			if ogre.MainSprite != null:
				ogre.MainSprite.ShowFrame(11)
	for group in ["boss_projectile", "dd2_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)
	for dust in get_nodes_in_group("dd2_boss_dust"):
		if is_instance_valid(dust):
			dust.set_process(false)
	var boss_bar = ui.find_child("BossHealthBar", true, false)
	if boss_bar is CanvasItem:
		boss_bar.visible = false
	make_camera(floor_top + Vector3(0.2, 2.25, 0.2), Vector3(0.5, 3.0, -11.2), 52.0)
	await shot("07_dd2_bosses_dust_audio")

	print("Old One's Army COM-18 parity showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
