extends SceneTree

# Rendered Vulkan showcase for COM-18D Old One's Army sentries / Defender Medal shop / wave HUD:
# 01: Tavernkeep shop with Defender Medal currency (Defender's Forge + T1 tower stock) and T1/T2/T3 stock.
# 02: Flameburst + Ballista T2 towers defending the Eternia Crystal, enemies, wave progress HUD, Defender's Forge.
# 03: Lightning Aura + Explosive Trap T2 towers, Defender's Forge (Tiles_463) and wave HUD.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var custom_cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func find_npc(type_id: String) -> CharacterBody3D:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func park_all_far() -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
		npc.global_position = far
		npc.HomePosition = far
		npc.HasMovedIn = false

func close_ui() -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func talk_to(type_id: String) -> CharacterBody3D:
	var npc := find_npc(type_id)
	if npc == null:
		return null
	for other in get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 10.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.velocity = Vector3.ZERO
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	npc.HomePosition = npc.global_position
	npc.HasMovedIn = true
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	if custom_cam != null:
		custom_cam.current = false
	var camera := root.get_camera_3d()
	camera.current = true
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	if not ui.TryTalkAt(root.get_visible_rect().size * 0.5):
		return null
	return npc

func emit_named(node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return true

func find_air_above_solid(world: Node, center_cell: Vector3i, skip_cell: Vector3i) -> Vector3i:
	for radius in range(1, 6):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(center_cell.y + 3, center_cell.y - 6, -1):
					var solid_cell := Vector3i(center_cell.x + dx, y, center_cell.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(air_cell) == 0 and air_cell != skip_cell:
							return air_cell
	return center_cell

func make_camera(target: Vector3, height: float, distance: float, fov: float, x_offset: float = 0.7) -> void:
	if custom_cam == null:
		custom_cam = Camera3D.new()
		custom_cam.fov = fov
		custom_cam.near = 0.05
		root.add_child(custom_cam)
	custom_cam.fov = fov
	custom_cam.current = true
	custom_cam.global_position = target + Vector3(x_offset, height, -distance)
	custom_cam.look_at(target + Vector3(0.1, height - 0.35, 0.0), Vector3.UP)

func setup_event_world(tier: int = 1) -> Node:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	scene.get_node("SpawnManager/SpawnTimer").stop()
	park_all_far()
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.ClearMainInventory()
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	var center := Vector3i((player.global_position / 0.5).floor())
	var stand_cell := find_air_above_solid(scene, center, center)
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
	else:
		# Tavernkeep T2/T3 goods are already visible in the shop shot; event remains T1.
		pass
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
	# Clear remaining inventory + equip Stardust Helmet for a second sentry slot.
	player.ClearMainInventory()
	player.GiveItem("StardustHelmet", 1)
	player.EquipSelectedArmor("StardustHelmet")
	player.ClearMainInventory()
	# Move portals near the stand for a compact readable composition.
	var idx := 0
	for portal in get_nodes_in_group("dd2_lane_portal"):
		if portal is Node3D:
			portal.global_position = stand.global_position + Vector3(-4.8 if idx == 0 else 4.8, 0.0, -1.2)
			portal.set_physics_process(false)
		idx += 1
	# Place Defender's Forge; for the showcase composition move it to a visible front spot.
	var forge_cell := find_air_above_solid(scene, stand_cell, stand_cell)
	player.GiveItem("DefendersForge", 1)
	player.SelectItemById("DefendersForge")
	player.PlaceSelectedBlockAt(forge_cell)
	await process_frame
	var forge_node: Node3D = null
	for node in get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "DefendersForge":
			forge_node = node
			break
	if forge_node != null:
		forge_node.set_meta("showcase_forge", true)
	player.ClearMainInventory()
	player.set_physics_process(false)
	player.global_position = stand.global_position + Vector3(-1.2, 1.1, 2.2)
	player.PlayerModel.visible = false
	return stand

func position_forge(stand: Node3D, offset: Vector3) -> void:
	for node in get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "DefendersForge" and node.has_meta("showcase_forge"):
			node.global_position = stand.global_position + offset
			return

func dress_enemies(stand: Node3D, slots: Array) -> void:
	var enemies := get_nodes_in_group("dd2_enemy")
	for i in range(min(enemies.size(), slots.size())):
		var e = enemies[i]
		if e is Node3D:
			e.set_physics_process(false)
			e.global_position = stand.global_position + slots[i]
	# Allow the wave HUD to fade in, then increase progress a little for a visible bar.
	var events = scene.WorldEvents
	events.AddOldOnesArmyKillsForTest(min(24, int(events.OldOnesArmyRequiredKills) - 1))
	events.set_process(false)
	for _i in range(12):
		await process_frame

func spawn_towers(stand: Node3D, entries: Array) -> void:
	for entry in entries:
		var pos: Vector3 = stand.global_position + entry[1]
		var tower = player.SpawnDd2SentryTowerAt(str(entry[0]), int(entry[2]), pos)
		if tower != null:
			tower.set_physics_process(false)

func run() -> void:
	# 1. Tavernkeep Defender Medal shop with T1/T2/T3 stock unlocked.
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	scene.get_node("SpawnManager/SpawnTimer").stop()
	park_all_far()
	player.Health = 100000
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.MarkBossDefeated("BrainOfCthulhu")
	scene.MarkBossDefeated("TheDestroyer")
	var progress = scene.get_node_or_null("WorldProgress")
	if progress != null:
		progress.ApplyHardmodeNow()
	scene.MarkBossDefeated("Golem")
	scene.TrySpawnTavernkeep()
	await process_frame
	await physics_frame
	park_all_far()
	custom_cam = Camera3D.new()
	custom_cam.fov = 42.0
	custom_cam.near = 0.05
	root.add_child(custom_cam)
	player.ClearMainInventory()
	player.GiveItem("DefenderMedal", 25)
	player.GiveItem("DD2FlameburstTowerT1Popper", 1)
	player.GiveItem("DefendersForge", 1)
	player.SelectHotbarSlot(9)
	var tavern := await talk_to("Tavernkeep")
	if tavern != null:
		if await emit_named("Shop"):
			await create_timer(0.15).timeout
			player.PlayerModel.visible = false
			custom_cam.fov = 44.0
			custom_cam.current = true
			custom_cam.global_position = tavern.global_position + Vector3(1.4, 2.15, -5.0)
			custom_cam.look_at(tavern.global_position + Vector3.UP * 1.05, Vector3.UP)
			for _i in range(6):
				await process_frame
			await shot("01_tavernkeep_defender_medal_shop")
	await close_ui()
	scene.queue_free()
	await create_timer(0.3).timeout

	# 2. Flameburst + Ballista T2 towers, enemies, wave progress HUD, Defender's Forge.
	var stand := await setup_event_world(1)
	if stand == null:
		quit(1)
		return
	var events = scene.WorldEvents
	for _i in range(12):
		await physics_frame
		if get_nodes_in_group("dd2_enemy").size() >= 3:
			break
	spawn_towers(stand, [
		["DD2FlameburstTowerT2Popper", Vector3(-3.3, 0.0, -0.8), 42],
		["DD2BallistraTowerT2Popper", Vector3(3.4, 0.0, -0.9), 74],
	])
	position_forge(stand, Vector3(-1.9, 0.0, 1.5))
	await dress_enemies(stand, [
		Vector3(-1.6, 0.85, -1.6), Vector3(1.7, 0.85, -1.5), Vector3(0.3, 0.85, 0.7), Vector3(2.5, 0.85, 0.5),
	])
	make_camera(stand.global_position + Vector3(0.0, 0.0, 0.35), 3.0, 9.3, 64.0)
	await shot("02_flameburst_ballista_wave_hud")
	scene.queue_free()
	await create_timer(0.3).timeout

	# 3. Lightning Aura + Explosive Trap T2 towers with Defender's Forge and wave HUD.
	stand = await setup_event_world(1)
	if stand == null:
		quit(1)
		return
	events = scene.WorldEvents
	for _i in range(12):
		await physics_frame
		if get_nodes_in_group("dd2_enemy").size() >= 3:
			break
	spawn_towers(stand, [
		["DD2LightningAuraT2Popper", Vector3(-2.9, 0.0, -0.5), 11],
		["DD2ExplosiveTrapT2Popper", Vector3(2.9, 0.0, -0.6), 59],
	])
	position_forge(stand, Vector3(1.9, 0.0, 1.5))
	await dress_enemies(stand, [
		Vector3(-1.7, 0.85, -1.1), Vector3(1.3, 0.85, -1.2), Vector3(-0.4, 0.85, 0.7), Vector3(2.6, 0.85, 0.7),
	])
	make_camera(stand.global_position + Vector3(0.0, 0.0, 0.35), 3.0, 9.3, 64.0)
	await shot("03_lightning_aura_trap_and_forge")

	# 4. Tier-3 Valhalla Knight armor paper-doll on the player with T1/T2 weapon drops in hotbar.
	player.ClearMainInventory()
	for piece in ["SquireAltHead", "SquireAltShirt", "SquireAltPants"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	for item_id in ["DD2SquireDemonSword", "BookStaff", "DD2PhoenixBow",
			"MonkStaffT1", "MonkStaffT2", "DD2PetDragon", "DD2PetGhost",
			"DD2PetGato", "BossMaskDarkMage", "BossMaskOgre"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("DD2SquireDemonSword")
	player.RefreshAppearance()
	player.PlayerModel.visible = true
	player.global_position = stand.global_position + Vector3(1.75, 1.1, 2.15)
	player.rotation = Vector3(0.0, 0.0, 0.0)
	player.PlayerModel.rotation = Vector3(0.0, 0.0, 0.0)
	make_camera(stand.global_position + Vector3(0.0, 0.0, 0.45), 2.35, 6.4, 58.0, 0.25)
	for _i in range(8):
		await process_frame
	await shot("04_valhalla_knight_armor_and_weapons")

	print("Old One's Army sentries showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
