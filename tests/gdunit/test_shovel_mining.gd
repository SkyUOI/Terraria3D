extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-GRAVEDIGGER-SHOVEL:
# Vanilla Item 4711 Gravedigger's Shovel (Player.UseShovel) digs a 3x3 area around the
# aimed tile with pickPower 30, stripping grass-family tiles with a PickTile(100) first.
# Dirt/Sand/... take 60 damage per shovel use (two uses to break); sand variants take 30.
# Non-shovel-diggable tiles are skipped; useTime 14 / useAnimation 22.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _place(tool, world: Node, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func _build_wall(tool, world: Node, center: Vector3i, block_id: String) -> void:
	for dx in range(-2, 3):
		for dy in range(-2, 3):
			_place(tool, world, center + Vector3i(dx, dy, 0), block_id)

func _build_floor(tool, world: Node, center: Vector3i, block_id: String, center_block: String = "") -> void:
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			var id := center_block if (dx == 0 and dz == 0 and not center_block.is_empty()) else block_id
			_place(tool, world, center + Vector3i(dx, 0, dz), id)

func _aim_wall(world: Node, center: Vector3i) -> void:
	var camera: Camera3D = get_tree().root.get_camera_3d()
	var player: Node3D = world.get_node("Player")
	assert_object(camera).is_not_null()
	if camera == null:
		return
	# Keep player/camera inside the vanilla tile interaction box (5x3 + body).
	player.global_position = world.Terrain.to_global(
		Vector3(center.x + 0.5, center.y + 0.5, center.z + 3.5))
	var aim: Vector3 = world.Terrain.to_global(Vector3(center.x + 0.5, center.y + 0.5, center.z + 0.5))
	var cam_pos: Vector3 = world.Terrain.to_global(Vector3(center.x + 0.5, center.y + 0.5, center.z + 4.5))
	camera.global_position = cam_pos
	camera.look_at(aim, Vector3.UP)

func _aim_floor(world: Node, center: Vector3i) -> void:
	var camera: Camera3D = get_tree().root.get_camera_3d()
	var player: Node3D = world.get_node("Player")
	assert_object(camera).is_not_null()
	if camera == null:
		return
	player.global_position = world.Terrain.to_global(
		Vector3(center.x + 0.5, center.y + 4.5, center.z + 3.0))
	var aim: Vector3 = world.Terrain.to_global(Vector3(center.x + 0.5, center.y + 1.0, center.z + 0.5))
	var cam_pos: Vector3 = world.Terrain.to_global(Vector3(center.x + 0.5, center.y + 4.5, center.z + 3.0))
	camera.global_position = cam_pos
	camera.look_at(aim, Vector3.UP)

func _select_shovel(player: CharacterBody3D) -> void:
	player.ClearMainInventory()
	player.GiveItem("GravediggerShovel", 1)
	assert_bool(player.SelectItemById("GravediggerShovel")).override_failure_message(
		"Could not select GravediggerShovel").is_true()

func _use_shovel(player: CharacterBody3D) -> void:
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func test_gravedigger_shovel_vanilla_3x3_dig_grass_strip_and_timing() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 22, -4)
	_clear_box(tool, center, 8, -8, 8, 9)

	# 1. Dirt wall: first shovel use deals 60 to the 3x3 face, second use breaks all 9.
	_build_wall(tool, world, center, "Dirt")
	_select_shovel(player)
	_aim_wall(world, center)
	_use_shovel(player)
	assert_float(player.UseCooldownRemaining).override_failure_message(
		"Shovel useTime should be 14 ticks / 60").is_equal_approx(14.0 / 60.0, 0.005)
	assert_float(player.LastSwingDuration).override_failure_message(
		"Shovel useAnimation should be 22 ticks / 60").is_equal_approx(22.0 / 60.0, 0.005)
	await get_tree().process_frame
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			var cell := center + Vector3i(dx, dy, 0)
			assert_str(_id_at(world, tool, cell)).override_failure_message(
				"first shovel use must not break Dirt at " + str(cell)).is_equal("Dirt")
			assert_int(int(mining.GetBlockDamage(cell))).override_failure_message(
				"vanilla Dirt shovel damage must be 60 at " + str(cell)).is_equal(60)
	# Outer ring of the 5x5 wall is outside the 3x3 shovel area.
	assert_str(_id_at(world, tool, center + Vector3i(2, 0, 0))).is_equal("Dirt")
	assert_int(int(mining.GetBlockDamage(center + Vector3i(2, 0, 0)))).is_equal(0)
	_aim_wall(world, center)
	_use_shovel(player)
	await get_tree().process_frame
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			assert_str(_id_at(world, tool, center + Vector3i(dx, dy, 0))).override_failure_message(
				"second shovel use should break Dirt at " + str(dx) + "," + str(dy)).is_equal("Air")
	assert_str(_id_at(world, tool, center + Vector3i(2, 0, 0))).is_equal("Dirt")
	assert_int(_drop_total("DirtBlock")).override_failure_message(
		"breaking 9 Dirt cells with shovel should spawn 9 DirtBlock drops").is_equal(9)
	player.CollectAllWorldDropsForTest()
	await get_tree().process_frame

	# 2. Grass wall: UseShovel runs PickTile(100) first (Grass -> Dirt) then PickTile(30),
	#    so all 9 cells become damaged Dirt (60), not Air; a second use breaks them.
	_clear_box(tool, center, 4, -4, 4, 4)
	_build_wall(tool, world, center, "Grass")
	_select_shovel(player)
	_aim_wall(world, center)
	_use_shovel(player)
	await get_tree().process_frame
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			var cell := center + Vector3i(dx, dy, 0)
			assert_str(_id_at(world, tool, cell)).override_failure_message(
				"shovel must strip Grass to Dirt at " + str(cell)).is_equal("Dirt")
			assert_int(int(mining.GetBlockDamage(cell))).override_failure_message(
				"stripped Dirt should have 60 shovel damage at " + str(cell)).is_equal(60)
	assert_str(_id_at(world, tool, center + Vector3i(2, 0, 0))).is_equal("Grass")
	assert_int(int(mining.GetBlockDamage(center + Vector3i(2, 0, 0)))).is_equal(0)
	_aim_wall(world, center)
	_use_shovel(player)
	await get_tree().process_frame
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			assert_str(_id_at(world, tool, center + Vector3i(dx, dy, 0))).is_equal("Air")
	assert_str(_id_at(world, tool, center + Vector3i(2, 0, 0))).is_equal("Grass")
	assert_int(_drop_total("DirtBlock")).override_failure_message(
		"breaking stripped Dirt should drop DirtBlock").is_equal(9)
	player.CollectAllWorldDropsForTest()
	await get_tree().process_frame

	# 3. Floor plane (normal Up -> X/Z 3x3): center Stone is skipped as non-shovel-diggable;
	#    surrounding Dirt cells still receive 60 damage on the first use.
	_clear_box(tool, center, 4, -4, 4, 4)
	var floor_center := center + Vector3i(0, -2, 0)
	_build_floor(tool, world, floor_center, "Dirt", "Stone")
	_select_shovel(player)
	_aim_floor(world, floor_center)
	_use_shovel(player)
	await get_tree().process_frame
	assert_str(_id_at(world, tool, floor_center)).override_failure_message(
		"Stone must not be dug by the shovel").is_equal("Stone")
	assert_int(int(mining.GetBlockDamage(floor_center))).is_equal(0)
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			if dx == 0 and dz == 0:
				continue
			var cell := floor_center + Vector3i(dx, 0, dz)
			assert_str(_id_at(world, tool, cell)).override_failure_message(
				"floor plane shovel use should hit Dirt at " + str(cell)).is_equal("Dirt")
			assert_int(int(mining.GetBlockDamage(cell))).override_failure_message(
				"floor plane Dirt should have 60 damage at " + str(cell)).is_equal(60)
	assert_int(int(mining.GetBlockDamage(floor_center + Vector3i(2, 0, 0)))).is_equal(0)

	# 4. Tile 112 EbonsandBlock is in CanBeDugByShovel but not one of GetPickaxeDamage's
	#    +pickPower tiles, so a shovel hit deals 30 damage (not 60) and takes four hits.
	_clear_box(tool, center, 6, -4, 12, 6)
	_build_wall(tool, world, center, "EbonsandBlock")
	_select_shovel(player)
	_aim_wall(world, center)
	_use_shovel(player)
	await get_tree().process_frame
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			var cell := center + Vector3i(dx, dy, 0)
			assert_str(_id_at(world, tool, cell)).is_equal("EbonsandBlock")
			assert_int(int(mining.GetBlockDamage(cell))).override_failure_message(
				"EbonsandBlock shovel damage must be 30 at " + str(cell)).is_equal(30)

	tool = null
	await Helper.dispose_world(self, world)
