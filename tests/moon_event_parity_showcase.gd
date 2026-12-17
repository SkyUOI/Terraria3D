extends SceneTree

# Rendered Vulkan showcase for COM-19 Pumpkin Moon / Frost Moon parity closeout:
# 01: New 1.4.8.5 item icons: 5 placeable boss trophies + 5 Master relics, plus 4 mounts
#     and 6 moon pets.
# 02: Placed Tiles_240 boss trophies (styles 36-40) and Tiles_617 + Extra_198 relics
#     (frames 17-21) on a clean snow arena.
# 03: Auxiliary variant roster: Scarecrow NPC 305-314, Zombie Elf 338-340, Nutcracker
#     348 / spinning 349, Present Mimic 341, Gingerbread 342, Yeti 343, Elf Archer 350,
#     Krampus 351.
# 04: Special AI roster: Splinterling 326, Hellhound 329, Poltergeist 330, Headless
#     Horseman 315, Elf Copter 347, Flocko 352 (authentic sprites/frame sheets).
# 05: Six moon pets (Projectile 896/897/898/324/353/313) orbiting the player.
# 06: Four moon mounts (Extra_113 Witch Broom + Extra_114 trinket, Rudolph_0/1/2
#     Reindeer layers, Extra_167 Spooky Wood, Extra_168 Santank) with the player.
# 07: Pumpkin Moon bosses Mourning Wood + Pumpking (NPC_328 blades) casting with
#     projectile sprites, lights and frozen dust bursts.
# 08: Frost Moon bosses Everscream + Santa-NK1 + Ice Queen casting with projectile
#     sprites, lights and frozen dust bursts.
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
var staged: Array = []

const ICON_IDS := [
	"Item_1855", "Item_1856", "Item_1960", "Item_1961", "Item_1962",
	"Item_4941", "Item_4942", "Item_4943", "Item_4944", "Item_4945",
	"Item_4444", "Item_1914", "Item_4793", "Item_4794", "Item_4812",
	"Item_4813", "Item_4814", "Item_1837", "Item_1798", "Item_1959",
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
	style.border_color = Color(1.0, 0.62, 0.26, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 22
	style.content_margin_right = 22
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var grid := GridContainer.new()
	grid.columns = 5
	grid.add_theme_constant_override("h_separation", 12)
	grid.add_theme_constant_override("v_separation", 12)
	panel.add_child(grid)
	for icon_name in ICON_IDS:
		var box := PanelContainer.new()
		box.custom_minimum_size = Vector2(86, 86)
		var box_style := StyleBoxFlat.new()
		box_style.bg_color = Color(0.15, 0.2, 0.31, 0.96)
		box_style.border_color = Color(0.45, 0.5, 0.68, 0.9)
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
	events = loaded.WorldEvents
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 24000:
		push_error("Moon event parity showcase timed out waiting for player.")
		return false
	scene.get_node("SpawnManager/SpawnTimer").stop()
	hide_default_npcs_and_enemies()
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

	# Clean grounded snow arena in the sky (same stable setup as COM-18 showcase).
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
	tool.do_box(Vector3i(floor_x - 34, floor_y - 3, floor_z - 24), Vector3i(floor_x + 34, floor_y, floor_z + 24))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 34, floor_y + 1, floor_z - 24), Vector3i(floor_x + 34, floor_y + 24, floor_z + 24))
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
	fill.light_color = Color(1.0, 0.92, 0.82)
	fill.light_energy = 3.0
	fill.omni_range = 28.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 6.5, -4.0)
	var cool := OmniLight3D.new()
	cool.name = "ShowcaseCoolLight"
	cool.light_color = Color(0.62, 0.78, 1.0)
	cool.light_energy = 1.4
	cool.omni_range = 24.0
	cool.shadow_enabled = false
	scene.add_child(cool)
	cool.global_position = floor_top + Vector3(-6.0, 4.5, 3.0)
	return true

func clear_staged() -> void:
	for node in staged:
		if is_instance_valid(node):
			node.queue_free()
	staged.clear()
	await process_frame

func clear_combat_visuals() -> void:
	for group in ["moon_projectile", "moon_boss_dust", "moon_enemy_dust", "moon_event_enemy",
			"moon_event_boss", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame

func stage_enemy(npc_id: int, pos: Vector3, frame: int = 0) -> Node:
	var enemy = events.SpawnMoonEventEnemyForTest(npc_id, pos)
	if enemy == null:
		return null
	enemy.set_physics_process(false)
	enemy.global_position = pos
	var sprite = enemy.get_node_or_null("Hd2dSprite")
	if sprite != null:
		sprite.ShowFrame(frame)
	staged.append(enemy)
	return enemy

func freeze_groups(groups: Array, freeze_process: bool = false) -> void:
	for group in groups:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)
				if freeze_process:
					node.set_process(false)

func stage_moon_event(kind: String, wave: int = 15, points: int = 425) -> void:
	if events.MoonEventActive:
		events.ForceStopMoonEventForTest()
	if kind == "PumpkinMoon":
		events.StartPumpkinMoon()
	else:
		events.StartFrostMoon()
	events.set_process(false)
	for _i in range(wave - 1):
		events.CompleteMoonEventWaveForTest()
	events.SetMoonEventWaveForTest(wave)
	events.AddMoonEventPointsForTest(points)

func place_trophy(item_id: String, cell: Vector3i) -> Node:
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and str(node.ItemId) == item_id:
			return node
	return null

func run() -> void:
	if not await setup_world():
		quit(1)
		return

	# 01. New vanilla icons: trophies/relics + moon mounts/pets.
	var grid_layer := make_icon_panel()
	root.add_child(grid_layer)
	await shot("01_com19_new_assets_icons")
	grid_layer.queue_free()
	await process_frame

	# 02. Place all five boss trophies and all five Master relics in two rows.
	var trophy_ids := [
		"MourningWoodTrophy", "PumpkingTrophy", "IceQueenTrophy", "SantaNK1Trophy", "EverscreamTrophy",
	]
	var relic_ids := [
		"MourningWoodMasterTrophy", "PumpkingMasterTrophy", "IceQueenMasterTrophy",
		"SantankMasterTrophy", "EverscreamMasterTrophy",
	]
	var x_offsets := [-8, -4, 0, 4, 8]
	for i in range(5):
		place_trophy(str(trophy_ids[i]), Vector3i(floor_x + int(x_offsets[i]), floor_y + 1, floor_z + 4))
		place_trophy(str(relic_ids[i]), Vector3i(floor_x + int(x_offsets[i]), floor_y + 1, floor_z - 4))
	await process_frame
	make_camera(floor_top + Vector3(0.0, 1.15, -0.5), Vector3(0.0, 6.6, -13.0), 46.0)
	await shot("02_com19_placed_trophies_relics")
	for node in get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	player.ClearMainInventory()

	# 03. Auxiliary variants roster: ten Scarecrows in one back row (305-314), three
	# Zombie Elves (338-340) and both Nutcracker phases (348 / spinning 349) in front.
	var variant_rows := []
	for i in range(10):
		variant_rows.append([305 + i, Vector3(-13.5 + i * 3.0, 0.62, 5.0)])
	var front_variants := [
		[338, Vector3(-9.0, 0.62, -4.0)], [339, Vector3(-4.5, 0.62, -4.0)],
		[340, Vector3(0.0, 0.62, -4.0)], [348, Vector3(4.5, 0.75, -4.0)],
		[349, Vector3(9.0, 0.75, -4.0)],
	]
	for entry in front_variants:
		variant_rows.append(entry)
	for entry in variant_rows:
		stage_enemy(int(entry[0]), floor_top + Vector3(entry[1].x, entry[1].y, entry[1].z), 0)
	await process_frame
	make_camera(floor_top + Vector3(0.0, 1.1, 0.0), Vector3(0.0, 7.0, -18.0), 50.0)
	await shot("03_com19_auxiliary_variants_roster")
	await clear_staged()

	# 04. Special AI roster: ground row (Splinterling, Hellhound, Present Mimic,
	# Gingerbread Man, Yeti, Elf Archer, Krampus) + airborne row (Headless Horseman,
	# Poltergeist, Elf Copter, Flocko).
	var ai_rows := [
		[351, Vector3(-13.0, 2.10, 3.5)], [343, Vector3(-8.7, 1.45, 3.5)],
		[326, Vector3(-4.3, 0.95, 3.5)], [329, Vector3(0.0, 0.75, 3.5)],
		[341, Vector3(4.3, 0.80, 3.5)], [342, Vector3(8.7, 0.75, 3.5)],
		[350, Vector3(13.0, 0.80, 3.5)],
		[315, Vector3(-10.8, 5.20, -3.0)], [330, Vector3(-3.6, 5.30, -3.0)],
		[347, Vector3(3.6, 4.80, -3.0)], [352, Vector3(10.8, 5.50, -3.0)],
	]
	for entry in ai_rows:
		stage_enemy(int(entry[0]), floor_top + Vector3(entry[1].x, entry[1].y, entry[1].z), 2)
	await process_frame
	make_camera(floor_top + Vector3(0.0, 2.8, -0.5), Vector3(0.0, 5.0, -19.5), 50.0)
	await shot("04_com19_attack_ai_roster")
	await clear_staged()

	# 05. Six moon pets orbiting the player.
	player.PlayerModel.visible = true
	player.RefreshAppearance()
	var pet_items := [
		"PumpkingPetItem", "EverscreamPetItem", "IceQueenPetItem",
		"CursedSapling", "BabyGrinchMischiefWhistle", "SpiderEgg",
	]
	for item_id in pet_items:
		player.GiveItem(item_id, 1)
	player.SpecialEquip.set_physics_process(true)
	await physics_frame
	await physics_frame
	player.SpecialEquip.set_physics_process(false)
	var pet_nodes := [
		["PumpkingPet", Vector3(-4.6, 1.55, 0.4), 0],
		["EverscreamPet", Vector3(-2.7, 1.85, 0.2), 2],
		["IceQueenPet", Vector3(-0.9, 2.15, 0.1), 4],
		["CursedSaplingPet", Vector3(0.9, 1.45, 0.1), 1],
		["BabyGrinchPet", Vector3(2.7, 1.55, 0.2), 3],
		["SpiderEggPet", Vector3(4.5, 1.05, 0.4), 5],
	]
	for entry in pet_nodes:
		var node: Node = player.SpecialEquip.get_node_or_null(str(entry[0]))
		if node is Node3D:
			var node3d: Node3D = node
			node3d.visible = true
			node3d.global_position = floor_top + entry[1]
			if node.has_method("ShowFrame"):
				node.call("ShowFrame", int(entry[2]))
	player.global_position = floor_top + Vector3(0.0, 0.93, 1.9)
	player.rotation_degrees = Vector3(0, 180, 0)
	player.RefreshAppearance()
	make_camera(floor_top + Vector3(0.0, 1.55, 0.4), Vector3(0.0, 2.7, -11.8), 50.0)
	await shot("05_com19_moon_pets")
	player.ClearMainInventory()
	player.SpecialEquip.set_physics_process(true)
	await physics_frame
	await physics_frame

	# 06. Four moon mounts composed in one roster shot using the controller's real nodes.
	# Move the player first so child mount nodes keep their final local transforms when
	# staged, then pause the companion updater and place all authentic layers in a row.
	player.global_position = floor_top + Vector3(-6.0, 0.93, 1.45)
	player.rotation_degrees = Vector3(0, 180, 0)
	player.PlayerModel.visible = true
	player.RefreshAppearance()
	player.GiveItem("WitchBroom", 1)
	player.SelectItemById("WitchBroom")
	player.ToggleMount()
	player.SpecialEquip.set_physics_process(true)
	await physics_frame
	await physics_frame
	player.SpecialEquip.set_physics_process(false)
	var broom: Node3D = player.SpecialEquip.get_node_or_null("WitchBroomMount") as Node3D
	var trinket: Node3D = player.SpecialEquip.get_node_or_null("WitchBroomTrinket") as Node3D
	var r0: Node3D = player.SpecialEquip.get_node_or_null("ReindeerMount") as Node3D
	var r1: Node3D = player.SpecialEquip.get_node_or_null("ReindeerMountFront") as Node3D
	var r2: Node3D = player.SpecialEquip.get_node_or_null("ReindeerMountNose") as Node3D
	var spooky: Node3D = player.SpecialEquip.get_node_or_null("SpookyWoodMount") as Node3D
	var santank: Node3D = player.SpecialEquip.get_node_or_null("SantankMount") as Node3D
	if broom != null:
		broom.visible = true
		broom.global_position = floor_top + Vector3(-6.0, 0.62, 0.4)
	if trinket != null:
		trinket.visible = true
		trinket.global_position = floor_top + Vector3(-5.2, 0.95, 0.45)
	for layer in [r0, r1, r2]:
		var layer3d: Node3D = layer
		if layer3d != null:
			layer3d.visible = true
			layer3d.global_position = floor_top + Vector3(-2.0, 1.36, 0.4)
	if spooky != null:
		spooky.visible = true
		spooky.global_position = floor_top + Vector3(2.0, 1.20, 0.4)
	if santank != null:
		santank.visible = true
		santank.global_position = floor_top + Vector3(6.0, 0.80, 0.4)
	make_camera(floor_top + Vector3(0.0, 1.55, 0.5), Vector3(0.0, 3.0, -14.0), 50.0)
	await shot("06_com19_moon_mounts")
	player.ToggleMount()
	player.SpecialEquip.set_physics_process(true)
	player.ClearMainInventory()
	await physics_frame
	await physics_frame
	player.PlayerModel.visible = false

	# 07. Pumpkin Moon boss parity: Mourning Wood + Pumpking arms, lights, projectiles + dust.
	stage_moon_event("PumpkinMoon", 15, 425)
	var wood = events.SpawnMoonEventBossForTest("MourningWood", floor_top + Vector3(-4.8, 3.0, -4.0))
	var pumpking = events.SpawnMoonEventBossForTest("Pumpking", floor_top + Vector3(4.4, 3.1, -4.2))
	await physics_frame
	if is_instance_valid(wood):
		wood.ForceMoonEventAttack("Volley")
	if is_instance_valid(pumpking):
		pumpking.ForceMoonEventAttack("Volley")
	for _i in range(10):
		await physics_frame
	for boss in [wood, pumpking]:
		if is_instance_valid(boss):
			boss.set_physics_process(false)
	if is_instance_valid(wood):
		wood.global_position = floor_top + Vector3(-4.8, 3.0, -4.0)
		if wood.MainSprite != null:
			wood.MainSprite.ShowFrame(0)
	if is_instance_valid(pumpking):
		pumpking.global_position = floor_top + Vector3(4.4, 3.1, -4.2)
		if pumpking.MainSprite != null:
			pumpking.MainSprite.ShowFrame(0)
	freeze_groups(["moon_projectile"])
	freeze_groups(["moon_boss_dust"], true)
	make_camera(floor_top + Vector3(0.0, 3.2, -2.2), Vector3(0.0, 4.0, -18.5), 52.0)
	await shot("07_com19_pumpkin_moon_bosses")
	for boss in [wood, pumpking]:
		if is_instance_valid(boss):
			boss.queue_free()
	await clear_combat_visuals()

	# 08. Frost Moon boss parity: Everscream + Santa-NK1 + Ice Queen, lights, projectiles + dust.
	stage_moon_event("FrostMoon", 15, 425)
	var ever = events.SpawnMoonEventBossForTest("Everscream", floor_top + Vector3(5.6, 3.3, -4.2))
	var santa = events.SpawnMoonEventBossForTest("SantaNK1", floor_top + Vector3(0.0, 3.1, -4.0))
	var ice = events.SpawnMoonEventBossForTest("IceQueen", floor_top + Vector3(-5.6, 3.4, -4.2))
	await physics_frame
	if is_instance_valid(ever):
		ever.ForceMoonEventAttack("Volley")
	if is_instance_valid(santa):
		santa.ForceMoonEventAttack("MachineGun")
	if is_instance_valid(ice):
		ice.ForceMoonEventAttack("Icicle")
	for _i in range(10):
		await physics_frame
	for boss in [ever, santa, ice]:
		if is_instance_valid(boss):
			boss.set_physics_process(false)
	if is_instance_valid(ever):
		ever.global_position = floor_top + Vector3(5.6, 3.3, -4.2)
		if ever.MainSprite != null:
			ever.MainSprite.ShowFrame(0)
	if is_instance_valid(santa):
		santa.global_position = floor_top + Vector3(0.0, 3.1, -4.0)
		if santa.MainSprite != null:
			santa.MainSprite.ShowFrame(0)
	if is_instance_valid(ice):
		ice.global_position = floor_top + Vector3(-5.6, 3.4, -4.2)
		if ice.MainSprite != null:
			ice.MainSprite.ShowFrame(0)
	freeze_groups(["moon_projectile"])
	freeze_groups(["moon_boss_dust"], true)
	make_camera(floor_top + Vector3(0.0, 3.3, -2.2), Vector3(0.0, 4.2, -19.5), 52.0)
	await shot("08_com19_frost_moon_bosses")

	print("Moon event COM-19 parity showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
