extends SceneTree

# Rendered Vulkan showcase for COM-18B Old One's Army T1/T2:
# 01: Tier 1 Wave 5 - Dark Mage + lane portals + DD2 enemies + Eternia Crystal + HUD
# 02: Tier 2 Wave 7 - Ogre + lane portals + DD2 enemies + Eternia Crystal + HUD
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var custom_cam: Camera3D

func _initialize() -> void:
	call_deferred("run_all")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func find_air_above_solid(center_offset: Vector3i) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor()) + center_offset
	for radius in range(1, 9):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(base.y + 4, base.y - 12, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if scene.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if scene.GetVoxelModel(air_cell) == 0 and bool(scene.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							return air_cell
	return base + Vector3i(0, 2, 0)

func setup_world(tier: int = 1) -> Node:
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
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.ClearMainInventory()
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	var stand_cell := find_air_above_solid(Vector3i(0, 0, 0))
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(stand_cell):
		push_error("Showcase could not place stand.")
		return null
	await process_frame
	if tier >= 2:
		var progress = scene.get_node_or_null("WorldProgress")
		if progress != null:
			progress.ApplyHardmodeNow()
		scene.MarkBossDefeated("TheDestroyer")
	if tier >= 3:
		scene.MarkBossDefeated("Golem")
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await process_frame
	await physics_frame
	var stand: Node3D = null
	for node in get_nodes_in_group("placed_eternia_stand"):
		if is_instance_valid(node) and node.VoxelPos == stand_cell:
			stand = node
			break
	if stand == null:
		push_error("Showcase stand missing.")
		return null
	# Bring the portals close to the stand for a compact readable composition.
	var idx := 0
	for portal in get_nodes_in_group("dd2_lane_portal"):
		if portal is Node3D:
			portal.global_position = stand.global_position + Vector3(-4.0 if idx == 0 else 4.0, 0.0, -0.5)
		idx += 1
	player.set_physics_process(false)
	player.global_position = stand.global_position + Vector3(-1.4, 0.9, 1.8)
	player.PlayerModel.visible = false
	return stand

func advance_wave(events) -> void:
	var next_wave: int = int(events.OldOnesArmyWave) + 1
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	events.SkipOldOnesArmyWaveDelayForTest()
	for _i in range(12):
		await process_frame
		if int(events.OldOnesArmyWave) == next_wave and not bool(events.OldOnesArmyBetweenWaves):
			break

func make_camera(stand_pos: Vector3, height: float, distance: float, fov: float) -> void:
	if custom_cam == null:
		custom_cam = Camera3D.new()
		custom_cam.fov = fov
		custom_cam.near = 0.05
		root.add_child(custom_cam)
	custom_cam.fov = fov
	custom_cam.current = true
	custom_cam.global_position = stand_pos + Vector3(0.7, height, -distance)
	custom_cam.look_at(stand_pos + Vector3(0.1, height - 0.15, 0.0), Vector3.UP)

func run_all() -> void:
	# Tier 1: Dark Mage wave 5.
	var stand := await setup_world()
	if stand == null:
		quit(1)
		return
	var events = scene.WorldEvents
	for _i in range(4):
		await advance_wave(events)
	events.AddOldOnesArmyKillsForTest(75)
	await process_frame
	# Let the wave spawn some enemies near the portals.
	for _i in range(150):
		await physics_frame
		if get_nodes_in_group("dd2_enemy").size() >= 4:
			break
	var dark_mage: Node3D = null
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "DarkMage":
			dark_mage = node
			node.set_physics_process(false)
			node.global_position = stand.global_position + Vector3(1.7, 3.0, -0.5)
			node.MainSprite.ShowFrame(2)
	var enemies := get_nodes_in_group("dd2_enemy")
	var slots := [Vector3(-2.4, 0.9, -0.9), Vector3(3.0, 0.9, -0.7), Vector3(-3.0, 0.9, -2.0), Vector3(1.4, 0.9, 1.0)]
	for i in range(min(enemies.size(), slots.size())):
		var e = enemies[i]
		if e is Node3D:
			e.set_physics_process(false)
			var s = e.get_node_or_null("Hd2dSprite")
			if s != null:
				s.BottomOffsetY = -int(0.0)
			e.global_position = stand.global_position + slots[i]
	for node in get_nodes_in_group("dd2_lane_portal"):
		if node is Node3D:
			node.set_physics_process(false)
	player.PlayerModel.visible = false
	make_camera(stand.global_position, 3.1, 8.4, 66.0)
	for _i in range(8):
		await physics_frame
	await shot("01_tier1_dark_mage_wave")
	scene.queue_free()
	await create_timer(0.3).timeout

	# Tier 2: Ogre wave 7.
	stand = await setup_world(2)
	if stand == null:
		quit(1)
		return
	events = scene.WorldEvents
	for _i in range(6):
		await advance_wave(events)
	events.AddOldOnesArmyKillsForTest(25)
	await process_frame
	for _i in range(150):
		await physics_frame
		if get_nodes_in_group("dd2_enemy").size() >= 4:
			break
	var ogre: Node3D = null
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Ogre":
			ogre = node
			node.set_physics_process(false)
			node.global_position = stand.global_position + Vector3(-1.9, 2.0, -0.6)
			node.MainSprite.ShowFrame(2)
	enemies = get_nodes_in_group("dd2_enemy")
	for i in range(min(enemies.size(), slots.size())):
		var e = enemies[i]
		if e is Node3D:
			e.set_physics_process(false)
			e.global_position = stand.global_position + slots[i]
	for node in get_nodes_in_group("dd2_lane_portal"):
		if node is Node3D:
			node.set_physics_process(false)
	player.PlayerModel.visible = false
	make_camera(stand.global_position, 3.2, 8.6, 66.0)
	for _i in range(8):
		await physics_frame
	await shot("02_tier2_ogre_wave")
	scene.queue_free()
	await create_timer(0.3).timeout

	# Tier 3: wave 7 with Betsy + T3 lane enemies.
	stand = await setup_world(3)
	if stand == null:
		quit(1)
		return
	events = scene.WorldEvents
	for _i in range(6):
		await advance_wave(events)
	await process_frame
	await physics_frame
	for _i in range(120):
		await physics_frame
		if get_nodes_in_group("dd2_enemy").size() >= 3:
			break
	for node in get_nodes_in_group("boss"):
		if not is_instance_valid(node):
			continue
		if str(node.TypeId) == "Betsy":
			node.set_physics_process(false)
			node.global_position = stand.global_position + Vector3(0.4, 4.5, -1.0)
			node.MainSprite.ShowFrame(0)
		elif str(node.TypeId) in ["DarkMageT3", "OgreT3"]:
			node.queue_free()
	await process_frame
	enemies = get_nodes_in_group("dd2_enemy")
	for i in range(min(enemies.size(), slots.size())):
		var e = enemies[i]
		if e is Node3D:
			e.set_physics_process(false)
			e.global_position = stand.global_position + slots[i]
	for node in get_nodes_in_group("dd2_lane_portal"):
		if node is Node3D:
			node.set_physics_process(false)
	player.PlayerModel.visible = false
	make_camera(stand.global_position, 3.3, 9.4, 68.0)
	for _i in range(8):
		await physics_frame
	await shot("03_tier3_betsy_wave")

	print("Old One's Army waves showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
