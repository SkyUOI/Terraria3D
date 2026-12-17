extends SceneTree

# Rendered Vulkan showcase for COM-22:
# 01: Blood Moon fishing drop icons + Betsy's Egg (vanilla Item_*.png)
# 02: Blood Moon fishing enemy roster (NPC 618, 620, 586, 587, 619)
# 03: Blood Eel full chain (NPC 621 head + 15 NPC_622 body + NPC_623 tail segments)
# 04: Dreadnautilus AI_117 Projectile_814 barrage with three Blood Squid helpers
# 05: Betsy's Egg / Itsy Betsy pet (Projectile_901 12-frame sheet) with the player
# 06: Flying Dragon Projectile_684 arc and Aerial Bane 6x Projectile_710 arrows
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

const ICON_IDS := [
	"Item_4608", "Item_4273", "Item_4381", "Item_4325",
	"Item_3213", "Item_4270", "Item_4317", "Item_4272",
	"Item_4269", "Item_4054", "Item_4271", "Item_4817",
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
	style.border_color = Color(0.92, 0.24, 0.30, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 22
	style.content_margin_right = 22
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var grid := GridContainer.new()
	grid.columns = 4
	grid.add_theme_constant_override("h_separation", 14)
	grid.add_theme_constant_override("v_separation", 14)
	panel.add_child(grid)
	for icon_name in ICON_IDS:
		var box := PanelContainer.new()
		box.custom_minimum_size = Vector2(86, 86)
		var box_style := StyleBoxFlat.new()
		box_style.bg_color = Color(0.15, 0.2, 0.31, 0.96)
		box_style.border_color = Color(0.5, 0.45, 0.58, 0.9)
		box_style.set_border_width_all(2)
		box.add_theme_stylebox_override("panel", box_style)
		grid.add_child(box)
		var icon := TextureRect.new()
		icon.texture = load("res://resources/images/%s.png" % str(icon_name))
		icon.custom_minimum_size = Vector2(78, 78)
		icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		box.add_child(icon)
	return layer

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
		push_error("COM-22 showcase timed out waiting for player.")
		return false
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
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
	if events.IsBloodMoon:
		events.EndBloodMoon()
	ui.visible = false

	cam = Camera3D.new()
	cam.fov = 46.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	# Clean grounded snow arena in the sky (same stable setup as COM-18/COM-19 showcases).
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
	fill.light_color = Color(1.0, 0.86, 0.84)
	fill.light_energy = 3.0
	fill.omni_range = 30.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -4.0)
	var cool := OmniLight3D.new()
	cool.name = "ShowcaseCoolLight"
	cool.light_color = Color(0.66, 0.78, 1.0)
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
	for group in ["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust",
			"magic_projectile", "magic_projectile_trail", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame

func stage_enemy(npc_id: int, pos: Vector3, frame: int = 0) -> Node:
	var enemy = events.SpawnBloodMoonFishingEnemyForTest(npc_id, pos)
	if enemy == null:
		return null
	enemy.set_physics_process(false)
	enemy.global_position = pos
	var sprite = enemy.get_node_or_null("Hd2dSprite")
	if sprite != null and sprite.has_method("ShowFrame"):
		sprite.call("ShowFrame", frame)
	return enemy

func run() -> void:
	if not await setup_world():
		quit(1)
		return

	# 01. Blood Moon fishing drops + Betsy's Egg icons.
	var grid_layer := make_icon_panel()
	root.add_child(grid_layer)
	await shot("01_com22_drop_and_pet_icons")
	grid_layer.queue_free()
	await process_frame

	# 02. Blood Moon fishing enemy roster: Dreadnautilus, Hemogoblin Shark, Zombie
	# Merman, Wandering Eye Fish and Blood Squid in authentic sprite/stat order.
	stage_enemy(618, floor_top + Vector3(8.0, 4.20, -2.0), 0)
	stage_enemy(620, floor_top + Vector3(3.8, 1.65, -1.0), 0)
	stage_enemy(586, floor_top + Vector3(1.2, 1.15, -1.0), 0)
	stage_enemy(587, floor_top + Vector3(-1.8, 2.55, -1.0), 1)
	stage_enemy(619, floor_top + Vector3(-5.2, 3.20, -1.2), 1)
	await process_frame
	make_camera(floor_top + Vector3(0.0, 2.55, 0.0), Vector3(0.0, 5.5, -18.5), 48.0)
	await shot("02_com22_blood_moon_fishing_roster")
	await clear_combat_groups()

	# 03. Blood Eel full chain: head NPC_621 + 15 NPC_622 body + tail NPC_623 segments
	# laid across the arena (AI_006 worm-style follow trail).
	var eel = stage_enemy(621, floor_top + Vector3(-4.2, 1.0, -4.5), 0)
	if eel != null:
		eel.rotation = Vector3(0.0, PI * 0.5, 0.0)
	await process_frame
	make_camera(floor_top + Vector3(0.0, 2.1, -2.5), Vector3(0.0, 3.2, -12.0), 46.0)
	await shot("03_com22_blood_eel_full_chain")
	await clear_combat_groups()

	# 04. Dreadnautilus barrage: 5-10 Projectile_814 blood shots from its mouth, plus
	# three summoned Blood Squid (NPC 619) helpers and frozen blood dust bursts.
	var dread = events.SpawnBloodMoonFishingEnemyForTest(618, floor_top + Vector3(0.0, 4.3, -4.4))
	var squids := [
		events.SpawnBloodMoonFishingEnemyForTest(619, floor_top + Vector3(-5.8, 3.6, -4.0)),
		events.SpawnBloodMoonFishingEnemyForTest(619, floor_top + Vector3(5.8, 3.5, -4.0)),
		events.SpawnBloodMoonFishingEnemyForTest(619, floor_top + Vector3(0.0, 2.25, -6.0)),
	]
	for node in squids:
		if is_instance_valid(node):
			node.set_physics_process(false)
			var sprite = node.get_node_or_null("Hd2dSprite")
			if sprite != null and sprite.has_method("ShowFrame"):
				sprite.call("ShowFrame", 2)
	if is_instance_valid(dread):
		dread.ForceDreadnautilusAttackForTest("Barrage")
		for _i in range(130):
			await physics_frame
			if int(dread.BloodShotsFiredCount) >= 5:
				break
		dread.set_physics_process(false)
		var sprite = dread.get_node_or_null("Hd2dSprite")
		if sprite != null and sprite.has_method("ShowFrame"):
			sprite.call("ShowFrame", 0)
	# Fan the actual fired Projectile_814 blood shots in front of its mouth so the
	# frozen showcase frame reads clearly (all are authentic host-tracked shots).
	var shot_index := 0
	var shot_total := get_nodes_in_group("blood_moon_projectile").size()
	for node in get_nodes_in_group("blood_moon_projectile"):
		if is_instance_valid(node):
			node.set_physics_process(false)
			var lane := 0.0 if shot_total <= 1 else float(shot_index) / float(shot_total - 1) - 0.5
			var angle := lane * 2.2
			node.global_position = floor_top + Vector3(
				sin(angle) * 4.6,
				4.35 + cos(angle * 2.4) * 1.15,
				-6.4 - cos(angle) * 0.7)
			shot_index += 1
	freeze_groups(["blood_moon_projectile"])
	freeze_groups(["blood_moon_enemy_dust"], true)
	make_camera(floor_top + Vector3(0.0, 3.4, -2.4), Vector3(0.0, 3.8, -18.0), 50.0)
	await shot("04_com22_dreadnautilus_barrage_and_squids")
	await clear_combat_groups()

	# 05. Betsy's Egg pet (Projectile_901 12-frame sheet) hovering beside the player.
	player.PlayerModel.visible = true
	player.RefreshAppearance()
	player.ClearMainInventory()
	player.GiveItem("DD2BetsyPetItem", 1)
	player.SpecialEquip.set_physics_process(true)
	await physics_frame
	await physics_frame
	player.SpecialEquip.set_physics_process(false)
	var pet = player.SpecialEquip.get_node_or_null("BetsyPet") as Node3D
	if pet != null:
		pet.visible = true
		pet.global_position = floor_top + Vector3(-2.3, 2.15, 1.2)
		if pet.has_method("ShowFrame"):
			pet.call("ShowFrame", 2)
	player.global_position = floor_top + Vector3(0.0, 0.93, 1.9)
	player.rotation_degrees = Vector3(0, 180, 0)
	player.RefreshAppearance()
	make_camera(floor_top + Vector3(-0.4, 1.7, 0.6), Vector3(0.0, 2.6, -10.8), 48.0)
	await shot("05_com22_betsy_pet_itsy_betsy")
	player.ClearMainInventory()
	player.SpecialEquip.set_physics_process(true)
	await physics_frame
	await physics_frame

	# 06. Betsy weapon specials: Flying Dragon Projectile_684 arc + Aerial Bane 6x
	# Projectile_710 arrows (frozen in a fan for the showcase shot).
	player.ClearMainInventory()
	player.GiveItem("DD2SquireBetsySword", 1)
	player.SelectItemById("DD2SquireBetsySword")
	player.UseSelectedItem()
	var slash: Node = null
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.get("SpriteName")) == "Projectile_684":
			slash = node
			break
	if slash != null:
		slash.set_physics_process(false)
		slash.global_position = floor_top + Vector3(-4.6, 2.75, -3.0)
		var sprite = slash.get_node_or_null("ProjectileSprite")
		if sprite != null and sprite.has_method("ShowFrame"):
			sprite.call("ShowFrame", 0)
	player.GiveItem("WoodenArrow", 10)
	player.GiveItem("DD2BetsyBow", 1)
	player.SelectItemById("DD2BetsyBow")
	player.UseSelectedItem()
	var arrow_index := 0
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.get("SpriteName")) == "Projectile_710":
			node.set_physics_process(false)
			node.global_position = floor_top + Vector3(0.6 + arrow_index * 1.15, 3.1 + (0.35 if arrow_index in [0, 5] else 0.15), -3.2 + (arrow_index % 2) * 0.12)
			arrow_index += 1
	make_camera(floor_top + Vector3(1.0, 2.8, -2.6), Vector3(0.0, 2.8, -16.5), 48.0)
	await shot("06_com22_betsy_weapon_specials")
	await clear_combat_groups()

	print("COM-22 parity showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
