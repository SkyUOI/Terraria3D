extends SceneTree

# Rendered Vulkan showcase for COM-21 Deerclops parity (vanilla 1.4.8.5):
# 01: authentic vanilla item icons (Deer Thing, bag, drops, weapons, pets).
# 02: Classic Deerclops standing on real voxel snow terrain with Extra_245 fade aura.
# 03: Terrain-grounded ForwardSpikes (Projectile_961) + dust/screen shake.
# 04: GroundSlam (20 Projectile_962 ice chunks scanned from real terrain) + dust.
# 05: ShadowHands (6 Projectile_965) around the player.
# 06: Houndius Shootius (Projectile_966) firing Projectile_967 with launch/trail dust.
# 07: Eye Bone Chester pet (Projectile_960 open frame) + Deerclops pet (Projectile_958).
# 08: Eyebrella rain cloud (Projectile_238 3 layers) + local rain streaks.
# 09: Radio Thing monolith (TileID 733 Tiles_733 billboard) + sepia screen shader.
# 10: Weather Pain (Projectile_969) bouncing off solid terrain with dust burst.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_x := 0
var floor_y := 0
var floor_z := 0
var floor_top := Vector3.ZERO
var boss: Node = null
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
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func terrain_global(local_pos: Vector3) -> Vector3:
	return world.Terrain.to_global(local_pos)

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

func make_camera(target: Vector3, offset: Vector3, fov: float = 48.0) -> void:
	if cam == null:
		return
	var viewport_size: Vector2 = root.size
	var aspect: float = viewport_size.x / maxf(viewport_size.y, 1.0)
	var fit: float = maxf(1.0, 1.62 / aspect)
	cam.fov = fov
	cam.global_position = target + offset * fit
	cam.look_at(target, Vector3.UP)

func freeze_projectiles() -> void:
	for group in ["boss_projectile", "magic_projectile", "ranged_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)

func clear_combat(groups: Array = []) -> void:
	var defaults := ["boss_projectile", "magic_projectile", "ranged_projectile",
		"player_sentry", "deerclops_dust", "houndius_dust", "dropped_item"]
	for group in defaults + groups:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func hide_boss_hud_and_feed() -> void:
	var boss_bar = ui.find_child("BossHealthBar", true, false)
	if boss_bar is CanvasItem:
		boss_bar.modulate = Color(1, 1, 1, 0)
	var feed = ui.find_child("WorldStatusFeed", true, false)
	if feed is CanvasItem:
		feed.modulate = Color(1, 1, 1, 0)

func setup_world() -> bool:
	var loaded = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		loaded.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(loaded)
	current_scene = loaded
	scene = loaded
	world = loaded
	player = loaded.get_node("Player")
	ui = loaded.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Deerclops showcase timed out waiting for player.")
		return false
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
	player.ClearMainInventory()
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)

	cam = Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	# Build a clean grounded snow arena in the sky (within initial viewer distance).
	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	floor_x = int(floor(p_local.x))
	floor_y = int(floor(p_local.y)) + 40
	floor_z = int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	# Let VoxelViewer finish streaming around the sky arena before bulk edits.
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	var snow: int = int(world.GetBlockModel("Snow"))
	tool.value = snow
	tool.do_box(Vector3i(floor_x - 15, floor_y - 3, floor_z - 10), Vector3i(floor_x + 15, floor_y, floor_z + 14))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 15, floor_y + 1, floor_z - 10), Vector3i(floor_x + 15, floor_y + 20, floor_z + 14))
	await create_timer(2.0).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 0.8)
	player.rotation_degrees = Vector3.ZERO
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = true
	player.velocity = Vector3.ZERO
	return true

func spawn_boss(offset: Vector3) -> Node:
	var spawn_pos: Vector3 = floor_top + Vector3(offset.x, 2.76, offset.z)
	var created = world.SpawnManager.SpawnBossAt("Deerclops", spawn_pos)
	if created == null:
		return null
	await physics_frame
	# Let EnsureComInitialized run once before tests force fade/attack state.
	await physics_frame
	if is_instance_valid(created):
		created.global_position = spawn_pos
	return created

func fill_hotbar(items: Array) -> void:
	player.ClearMainInventory()
	for item_id in items:
		player.GiveItem(str(item_id), 1)
	if items.size() > 0 and player.SelectItemById(str(items[0])):
		pass
	ui.RefreshAllHud()

func run() -> void:
	if not await setup_world():
		quit(1)
		return

	# 1. Vanilla item icons.
	var grid_layer := build_icon_grid()
	root.add_child(grid_layer)
	await shot("01_deerclops_items")
	grid_layer.queue_free()
	await process_frame

	# 2. Grounded Classic Deerclops + Extra_245 fade aura + boss health bar.
	player.global_position = floor_top + Vector3(-4.2, 0.93, 1.3)
	boss = await spawn_boss(Vector3(1.0, 0.0, 0.0))
	if boss == null:
		push_error("Deerclops showcase could not spawn Deerclops.")
		world.queue_free()
		quit(1)
		return
	boss.ForceDeerclopsAttack("Idle")
	boss.ForceDeerclopsFadeCharge(30.0)
	await physics_frame
	await physics_frame
	boss.global_position = floor_top + Vector3(1.0, 2.76, 0.0)
	boss.set_physics_process(false)
	if boss.MainSprite != null:
		boss.MainSprite.ShowFrame(0)
	fill_hotbar(["DeerThing", "PewMaticHorn", "WeatherPain", "HoundiusShootius",
		"Eyebrella", "DontStarveShaderItem", "BoneHelm", "LucyTheAxe"])
	make_camera(floor_top + Vector3(0.8, 2.55, 0.6), Vector3(0.4, 3.7, -12.2), 48.0)
	await process_frame
	await shot("02_deerclops_terrain_extra_245_aura")

	# 3. ForwardSpikes terrain-grounded ice spikes + dust + scream/shake.
	await clear_combat()
	player.global_position = floor_top + Vector3(0.0, 0.93, 0.8)
	player.rotation_degrees = Vector3.ZERO
	boss.visible = true
	boss.global_position = floor_top + Vector3(2.8, 2.76, -0.2)
	boss.set_physics_process(true)
	boss.ForceDeerclopsAttack("ForwardSpikes")
	var deadline: int = Engine.get_physics_frames() + 110
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsSpikesSpawned) < 20:
		await physics_frame
	boss.set_physics_process(false)
	freeze_projectiles()
	make_camera(floor_top + Vector3(1.3, 2.7, 0.4), Vector3(0.2, 3.8, -13.2), 48.0)
	await process_frame
	await shot("03_deerclops_ice_spikes")

	# 4. GroundSlam (20 Projectile_962 chunks scanned from real terrain).
	await clear_combat()
	player.global_position = floor_top + Vector3(0.0, 0.93, 1.0)
	boss.global_position = floor_top + Vector3(-1.2, 2.76, 0.0)
	boss.set_physics_process(true)
	boss.ForceDeerclopsAttack("GroundSlam")
	deadline = Engine.get_physics_frames() + 110
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsChunksSpawned) < 20:
		await physics_frame
	boss.set_physics_process(false)
	freeze_projectiles()
	make_camera(floor_top + Vector3(0.0, 3.0, 0.0), Vector3(0.6, 4.0, -14.8), 48.0)
	await process_frame
	await shot("04_deerclops_ice_chunks")

	# 5. ShadowHands (6 Projectile_965) around player.
	await clear_combat()
	player.global_position = floor_top + Vector3(0.0, 0.93, 0.8)
	boss.global_position = floor_top + Vector3(3.4, 2.76, 0.0)
	boss.set_physics_process(true)
	boss.ForceDeerclopsAttack("ShadowHands")
	deadline = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsShadowHandsSpawned) < 6:
		await physics_frame
	for _i in range(10):
		await physics_frame
	boss.set_physics_process(false)
	freeze_projectiles()
	make_camera(floor_top + Vector3(1.2, 2.7, 0.8), Vector3(0.0, 4.0, -14.0), 48.0)
	await process_frame
	await shot("05_deerclops_shadow_hands")

	# 6. Houndius Shootius firing Projectile_967 with launch/trail dust.
	await clear_combat()
	boss.global_position = floor_top + Vector3(2.5, 2.76, -0.6)
	boss.set_physics_process(false)
	if boss.MainSprite != null:
		boss.MainSprite.ShowFrame(0)
	fill_hotbar(["HoundiusShootius", "BoneHelm", "PewMaticHorn", "WeatherPain"])
	var sentry = player.SpawnPlayerSentryAt("HoundiusShootius", 24, floor_top + Vector3(-3.2, 0.0, 0.8))
	if sentry != null:
		deadline = Engine.get_physics_frames() + 190
		var saw_blast := false
		while Engine.get_physics_frames() < deadline and not saw_blast:
			for node in get_nodes_in_group("magic_projectile"):
				if is_instance_valid(node) and str(node.SpriteName) == "Projectile_967":
					saw_blast = true
					break
			if not saw_blast:
				await physics_frame
		if saw_blast:
			for _i in range(6):
				await physics_frame
		sentry.set_physics_process(false)
		freeze_projectiles()
	make_camera(floor_top + Vector3(0.2, 2.6, 0.2), Vector3(0.2, 3.8, -13.4), 48.0)
	await process_frame
	await shot("06_deerclops_houndius")

	# 7. Chester (Eye Bone / Projectile_960 open) + Deerclops pet (Projectile_958).
	await clear_combat()
	boss.visible = false
	boss.set_physics_process(false)
	hide_boss_hud_and_feed()
	player.global_position = floor_top + Vector3(0.0, 0.93, 1.2)
	player.rotation_degrees = Vector3(0, -25, 0)
	player.RefreshAppearance()
	player.ClearMainInventory()
	player.GiveItem("ChesterPetItem", 1)
	player.GiveItem("DeerclopsPetItem", 1)
	player.SelectItemById("ChesterPetItem")
	ui.RefreshAllHud()
	for _i in range(45):
		await physics_frame
	player.SpecialEquip.ToggleChesterOpen()
	for _i in range(18):
		await physics_frame
	# Freeze the companion orbit for deterministic staging at all resolutions.
	player.SpecialEquip.set_physics_process(false)
	var chester_node = player.SpecialEquip.get_node_or_null("ChesterPet")
	if chester_node != null:
		chester_node.global_position = player.global_position + Vector3(-1.9, 0.35, 0.5)
		chester_node.ShowFrame(14)
	var deer_pet_node = player.SpecialEquip.get_node_or_null("DeerclopsPet")
	if deer_pet_node != null:
		deer_pet_node.global_position = player.global_position + Vector3(1.55, 1.1, 0.8)
		deer_pet_node.rotation = Vector3.ZERO
		deer_pet_node.ShowFrame(14)
	make_camera(floor_top + Vector3(0.0, 2.0, 1.4), Vector3(0.3, 1.6, -6.4), 50.0)
	await process_frame
	await shot("07_deerclops_pets_chester")

	# 8. Eyebrella rain cloud + local rain streaks.
	player.SpecialEquip.set_physics_process(true)
	player.ClearMainInventory()
	player.GiveItem("Eyebrella", 1)
	player.EquipSelectedArmor("Eyebrella")
	player.RefreshAppearance()
	for _i in range(55):
		await physics_frame
	make_camera(floor_top + Vector3(0.0, 2.55, 1.2), Vector3(0.2, 1.6, -6.4), 50.0)
	await process_frame
	await shot("08_deerclops_eyebrella_cloud_rain")

	# 9. Radio Thing monolith (TileID 733) + sepia screen shader.
	player.ClearMainInventory()
	player.GiveItem("DizzyHat", 1)
	player.EquipSelectedArmor("DizzyHat")
	player.RefreshAppearance()
	player.ClearMainInventory()
	player.GiveItem("DontStarveShaderItem", 1)
	player.SelectItemById("DontStarveShaderItem")
	var radio_cell := Vector3i(floor_x + 2, floor_y + 1, floor_z + 1)
	player.PlaceSelectedBlockAt(radio_cell)
	player.SpecialEquip.RefreshRadioThingMonolithsNow()
	ui.RefreshAllHud()
	for _i in range(8):
		await physics_frame
	var monolith_world: Vector3 = terrain_global(Vector3(radio_cell.x + 0.5, radio_cell.y, radio_cell.z + 0.5))
	make_camera(Vector3((floor_top.x + monolith_world.x) * 0.5, floor_top.y + 1.65, floor_top.z + 0.9),
		Vector3(0.2, 1.8, -8.6), 50.0)
	await process_frame
	await shot("09_radio_thing_monolith_sepia")

	# Remove the monolith/sepia before Weather Pain shot.
	var wtool = world.Terrain.get_voxel_tool()
	wtool.set_voxel(radio_cell, 0)
	player.SpecialEquip.RefreshRadioThingMonolithsNow()
	await physics_frame
	await physics_frame

	# 10. Weather Pain bounce off solid terrain wall with dust.
	player.global_position = floor_top + Vector3(0.0, 0.93, 1.0)
	player.rotation_degrees = Vector3.ZERO
	player.ManaMax = 200
	player.Mana = 200
	fill_hotbar(["WeatherPain", "DontStarveShaderItem", "Eyebrella", "DizzyHat"])
	var stone: int = int(world.GetBlockModel("Stone"))
	for dx in range(-1, 2):
		for dy in range(2, 5):
			wtool.set_voxel(Vector3i(floor_x + dx, floor_y + dy, floor_z - 4), stone)
	player.UseSelectedItem()
	await process_frame
	var tornado = null
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SpriteName) == "Projectile_969":
			tornado = node
			break
	if tornado != null:
		deadline = Engine.get_physics_frames() + 160
		while Engine.get_physics_frames() < deadline and int(tornado.TerrainBounceCount) < 1:
			await physics_frame
		for _i in range(4):
			await physics_frame
		tornado.set_physics_process(false)
		freeze_projectiles()
	make_camera(floor_top + Vector3(0.0, 2.2, -0.8), Vector3(8.6, 2.8, -3.2), 50.0)
	await process_frame
	await shot("10_deerclops_weather_pain_bounce")

	print("Deerclops COM-21 showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
