extends SceneTree

# Rendered Vulkan showcase for COM-18D3 Old One's Army polish:
# 01: War Table (Tiles_464) + War Table Banner (Tiles_465), Strategist buff, hotbar icons.
# 02: Tome of Infinite Wisdom tornado (Projectile 704), Phantom Phoenix (706), Ghastly Glaive ghast (700).
# 03: Valhalla Knight third-person set, Brand of the Inferno guard, Strategist/Ballista Panic buff icons.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var custom_cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func find_air_above_solid(world: Node, center: Vector3i) -> Vector3i:
	for radius in range(1, 10):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(center.y + 5, center.y - 12, -1):
					var solid_cell := Vector3i(center.x + dx, y, center.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(air_cell) == 0 and bool(world.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							return air_cell
	return center + Vector3i(2, 2, 0)

func find_near_station_cell(world: Node, center: Vector3i, blocked: Array) -> Vector3i:
	for dx in range(-4, 5):
		for dz in range(-4, 5):
			if dx == 0 and dz == 0:
				continue
			for dy in range(-2, 3):
				var cell := center + Vector3i(dx, dy, dz)
				if blocked.has(cell):
					continue
				if world.GetVoxelModel(cell) != 0:
					continue
				if world.GetVoxelModel(cell + Vector3i(0, -1, 0)) != 0:
					return cell
	return center

func setup_world(tier: int = 1) -> Node3D:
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
	if tier >= 2:
		var progress = scene.get_node_or_null("WorldProgress")
		if progress != null:
			progress.ApplyHardmodeNow()
		scene.MarkBossDefeated("TheDestroyer")
	if tier >= 3:
		scene.MarkBossDefeated("Golem")
	var center := Vector3i((player.global_position / 0.5).floor())
	var stand_cell := find_air_above_solid(scene, center)
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(stand_cell):
		push_error("Showcase could not place stand.")
		return null
	await process_frame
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
	var idx := 0
	for portal in get_nodes_in_group("dd2_lane_portal"):
		if portal is Node3D:
			portal.global_position = stand.global_position + Vector3(-8.0 if idx == 0 else 8.0, 0.0, -2.6)
			portal.set_physics_process(false)
		idx += 1
	for drop in get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop) and str(drop.ItemId) == "DD2EnergyCrystal":
			drop.queue_free()
	player.set_physics_process(false)
	return stand

func place_war_furniture(stand: Node3D) -> Array:
	var stand_cell := Vector3i((stand.global_position / 0.5).floor())
	var blocked := [stand_cell]
	player.ClearMainInventory()
	player.GiveItem("WarTable", 1)
	player.SelectItemById("WarTable")
	var table_cell := find_near_station_cell(scene, stand_cell, blocked)
	player.PlaceSelectedBlockAt(table_cell)
	blocked.append(table_cell)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("WarTableBanner", 1)
	player.SelectItemById("WarTableBanner")
	var banner_cell := find_near_station_cell(scene, stand_cell, blocked)
	player.PlaceSelectedBlockAt(banner_cell)
	await process_frame
	var table: Node3D = null
	var banner: Node3D = null
	for node in get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and node.VoxelPos == table_cell and str(node.StationId) == "WarTable":
			table = node
		elif is_instance_valid(node) and node.VoxelPos == banner_cell and str(node.StationId) == "WarTableBanner":
			banner = node
	if table != null:
		table.global_position = stand.global_position + Vector3(-3.45, 0.0, 0.35)
	if banner != null:
		banner.global_position = stand.global_position + Vector3(-1.25, 0.0, -0.55)
	return [table, banner]

func ground_y(x: float, z: float, fallback: float) -> float:
	var space := player.get_world_3d().direct_space_state
	var q := PhysicsRayQueryParameters3D.create(Vector3(x, fallback + 8.0, z), Vector3(x, fallback - 12.0, z))
	q.exclude = [player.get_rid()]
	var hit := space.intersect_ray(q)
	return hit.position.y if hit.has("position") else fallback

func make_camera(target: Vector3, position_offset: Vector3, fov: float = 55.0) -> void:
	if custom_cam == null:
		custom_cam = Camera3D.new()
		custom_cam.near = 0.05
		root.add_child(custom_cam)
	custom_cam.fov = fov
	custom_cam.current = true
	custom_cam.global_position = target + position_offset
	custom_cam.look_at(target, Vector3.UP)

func give_hotbar_items(items: Array) -> void:
	player.ClearMainInventory()
	for item_id in items:
		player.GiveItem(str(item_id), 1)
	if items.size() > 0:
		player.SelectItemById(str(items[0]))

func run() -> void:
	# 1. War Table + War Table Banner + Strategist buff.
	var stand := await setup_world(1)
	if stand == null:
		quit(1)
		return
	await place_war_furniture(stand)
	player.global_position = stand.global_position + Vector3(-3.45, 0.0, 1.4)
	player.TryUseWarTableNearby(4.0)
	give_hotbar_items(["WarTable", "WarTableBanner", "BookStaff", "DD2PhoenixBow",
		"MonkStaffT1", "MonkStaffT2", "DD2SquireDemonSword"])
	player.PlayerModel.visible = false
	for _i in range(10):
		await process_frame
	make_camera(stand.global_position + Vector3(-1.35, 1.35, 0.0), Vector3(0.3, 2.5, -8.6), 56.0)
	await shot("01_war_table_banner_strategist")
	scene.queue_free()
	await create_timer(0.3).timeout

	# 2. Tome tornado + Phantom Phoenix + Ghastly Glaive ghast.
	stand = await setup_world(1)
	if stand == null:
		quit(1)
		return
	player.Mana = 200
	player.ClearMainInventory()
	player.GiveItem("BookStaff", 1)
	player.SelectItemById("BookStaff")
	var cam := root.get_camera_3d()
	cam.rotation = Vector3(deg_to_rad(-12.0), 0.0, 0.0)
	for _i in range(40):
		await physics_frame
		if float(player.UseCooldownRemaining) <= 0.0:
			break
	player.UseAlternateItem()
	await process_frame
	var tornado: Node3D = null
	for node in get_nodes_in_group("dd2_tornado"):
		if is_instance_valid(node):
			tornado = node
			break
	if tornado != null:
		tornado.set_physics_process(false)
		tornado.global_position = stand.global_position + Vector3(-2.9, 0.0, -0.6)
	# Phantom Phoenix third shot -> Projectile_706 phoenix.
	player.ClearMainInventory()
	player.GiveItem("WoodenArrow", 10)
	player.GiveItem("DD2PhoenixBow", 1)
	player.SelectItemById("DD2PhoenixBow")
	for _i in range(3):
		player.UseSelectedItem()
		await process_frame
	var phoenix: Node3D = null
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SpriteName) == "Projectile_706":
			phoenix = node
			break
	if phoenix != null:
		phoenix.set_physics_process(false)
		phoenix.global_position = stand.global_position + Vector3(0.9, 3.7, -0.9)
	for arrow in get_nodes_in_group("arrow_projectile"):
		if is_instance_valid(arrow):
			arrow.queue_free()
	# Ghastly Glaive melee hit -> Projectile_700 ghast.
	player.ClearMainInventory()
	player.GiveItem("MonkStaffT2", 1)
	player.SelectItemById("MonkStaffT2")
	cam = root.get_camera_3d()
	var hit_point: Vector3 = cam.global_position - cam.global_basis.z * 2.2
	var dummy = scene.WorldEvents.SpawnDd2EnemyForTest(571, hit_point)
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = hit_point
		await physics_frame
		await physics_frame
		player.UseSelectedItem()
		await process_frame
	var ghast: Node3D = null
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SpriteName) == "Projectile_700":
			ghast = node
			break
	if ghast != null:
		ghast.set_physics_process(false)
		ghast.global_position = stand.global_position + Vector3(2.45, 2.15, 0.5)
	if dummy != null and is_instance_valid(dummy):
		dummy.queue_free()
	player.ApplyBuff("WarTable", 1800.0)
	give_hotbar_items(["BookStaff", "DD2PhoenixBow", "MonkStaffT2", "MonkStaffT1", "DD2SquireDemonSword"])
	player.PlayerModel.visible = false
	player.global_position = stand.global_position + Vector3(-0.8, 0.0, 2.2)
	for _i in range(8):
		await process_frame
	make_camera(stand.global_position + Vector3(0.0, 2.75, 0.0), Vector3(-0.2, 2.2, -10.2), 60.0)
	await shot("02_tome_tornado_phoenix_ghast")
	scene.queue_free()
	await create_timer(0.3).timeout

	# 3. Valhalla Knight third-person set + Brand guard + 348/205 buff icons + hotbar gear.
	stand = await setup_world(3)
	if stand == null:
		quit(1)
		return
	await place_war_furniture(stand)
	player.ClearMainInventory()
	for piece in ["SquireAltHead", "SquireAltShirt", "SquireAltPants"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	player.GiveItem("SquireShield", 1)
	player.EquipAccessory("SquireShield")
	player.RefreshAppearance()
	player.ClearMainInventory()
	for item_id in ["DD2SquireDemonSword", "MonkStaffT1", "MonkStaffT2", "BookStaff",
			"DD2PhoenixBow", "WarTable", "WarTableBanner"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("DD2SquireDemonSword")
	player.ApplyBuff("WarTable", 1800.0)
	player.ApplyBuff("BallistaPanic", 5.0)
	player.TryTogglingShield(true)
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = true
	var px := stand.global_position.x + 1.55
	var pz := stand.global_position.z - 1.25
	player.global_position = Vector3(px, ground_y(px, pz, stand.global_position.y) + 0.05, pz)
	player.rotation = Vector3.ZERO
	player.PlayerModel.rotation = Vector3.ZERO
	player.RefreshAppearance()
	for _i in range(8):
		await process_frame
	make_camera(stand.global_position + Vector3(-0.15, 1.35, 0.0), Vector3(0.2, 1.95, -7.4), 55.0)
	await shot("03_valhalla_knight_guard_and_buffs")

	print("Old One's Army D3 showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
