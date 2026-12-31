extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ART-F28-GRID:
# Multi-cell floor furniture and dynamic furniture (doors, hanging banners,
# fishing crates, storage chests, stations) must share full occupancy grids:
# - a candidate footprint cannot overlap another object's non-anchor cells
# - open doors reserve both their swing panel and closed 2x3 footprint
# - failed placements never consume the item.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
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
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 10, 0)
	return [world, player, base]

func _clear_lane(world: Node, b: Vector3i) -> void:
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-4, 6):
		for y in range(-4, 6):
			for z in range(-2, 4):
				tool.set_voxel(b + Vector3i(x, y, z), 0)

func _stone(world: Node, cells: Array) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	for cell in cells:
		tool.set_voxel(cell, stone)

func _place_ok(player, id: String, cell: Vector3i, label: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(id, 1)
	assert_bool(player.SelectItemById(id)).override_failure_message("Select " + id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(label).is_true()
	assert_int(player.CountInventoryItem(id)).override_failure_message(label + " item not consumed").is_equal(0)

func _expect_rejected(player, id: String, cell: Vector3i, label: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(id, 1)
	assert_bool(player.SelectItemById(id)).override_failure_message("Select " + id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(label).is_false()
	assert_int(player.CountInventoryItem(id)).override_failure_message(label + " consumed item on failure").is_equal(1)

func test_multicell_floor_footprint_vs_dynamic_furniture():
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player = holder[1]
	var base: Vector3i = holder[2]
	var floor_before := get_tree().get_nodes_in_group("floor_models").size()
	var doors_before := get_tree().get_nodes_in_group("placed_doors").size()
	var banners_before := get_tree().get_nodes_in_group("hanging_banners").size()
	var crates_before := get_tree().get_nodes_in_group("fishing_crates").size()
	var storage_before := get_tree().get_nodes_in_group("storage_chests").size()

	# Lane 0: a placed AshWoodTable (3x2 footprint) blocks door/banner/crate/chest
	# attempts whose cursor cell is outside the table but whose footprint overlaps.
	var b0 := base + Vector3i(-24, 0, 0)
	_clear_lane(world, b0)
	var supports0: Array = []
	for x in [-1, 0, 1]:
		supports0.append(b0 + Vector3i(x, -1, 0))
	supports0.append(b0 + Vector3i(-2, -1, 0))
	supports0.append(b0 + Vector3i(-2, 3, 0))
	supports0.append(b0 + Vector3i(0, 3, 0))
	for x in [-2, -1]:
		for z in [0, 1]:
			supports0.append(b0 + Vector3i(x, -1, z))
	_stone(world, supports0)
	_place_ok(player, "AshWoodTable", b0, "table baseline placement")
	assert_int(get_tree().get_nodes_in_group("floor_models").size()).is_equal(floor_before + 1)
	_expect_rejected(player, "EbonwoodDoor", b0 + Vector3i(-2, 0, 0), "door must not overlap table second column")
	_expect_rejected(player, "RedBanner", b0 + Vector3i(0, 2, 0), "banner lower cells must not overlap table")
	_expect_rejected(player, "WoodenCrate", b0 + Vector3i(-2, 0, 0), "crate footprint must not overlap table")
	_expect_rejected(player, "IceChest", b0 + Vector3i(-2, 0, 0), "chest footprint must not overlap table")
	assert_int(get_tree().get_nodes_in_group("placed_doors").size()).is_equal(doors_before)
	assert_int(get_tree().get_nodes_in_group("hanging_banners").size()).is_equal(banners_before)
	assert_int(get_tree().get_nodes_in_group("fishing_crates").size()).is_equal(crates_before)
	assert_int(get_tree().get_nodes_in_group("storage_chests").size()).is_equal(storage_before)

	# Lane 1: existing hanging banner blocks a multi-cell floor model in a lower cell.
	var b1 := base + Vector3i(-12, 0, 0)
	_clear_lane(world, b1)
	_stone(world, [b1 + Vector3i(0, 1, 0)])
	_place_ok(player, "RedBanner", b1, "banner baseline placement")
	var table1 := b1 + Vector3i(1, -2, 0)
	_stone(world, [table1 + Vector3i(-1, -1, 0), table1 + Vector3i(0, -1, 0), table1 + Vector3i(1, -1, 0)])
	_expect_rejected(player, "AshWoodTable", table1, "table footprint must not cross banner column")

	# Lane 2: existing crate blocks a table placed with cursor outside the crate.
	var b2 := base + Vector3i(0, 0, 0)
	_clear_lane(world, b2)
	var crate_support: Array = []
	for x in [0, 1]:
		for z in [0, 1]:
			crate_support.append(b2 + Vector3i(x, -1, z))
	_stone(world, crate_support)
	_place_ok(player, "WoodenCrate", b2, "crate baseline placement")
	var table2 := b2 + Vector3i(2, 0, 0)
	_stone(world, [table2 + Vector3i(-1, -1, 0), table2 + Vector3i(0, -1, 0), table2 + Vector3i(1, -1, 0)])
	_expect_rejected(player, "AshWoodTable", table2, "table footprint must not cross crate cells")

	# Lane 3: existing storage chest blocks a table on its second column.
	var b3 := base + Vector3i(12, 0, 0)
	_clear_lane(world, b3)
	var chest_support: Array = []
	for x in [0, 1]:
		for z in [0, 1]:
			chest_support.append(b3 + Vector3i(x, -1, z))
	_stone(world, chest_support)
	_place_ok(player, "IceChest", b3, "chest baseline placement")
	var table3 := b3 + Vector3i(2, 0, 0)
	_stone(world, [table3 + Vector3i(-1, -1, 0), table3 + Vector3i(0, -1, 0), table3 + Vector3i(1, -1, 0)])
	_expect_rejected(player, "AshWoodTable", table3, "table footprint must not cross chest cells")

	# Lane 4: existing door blocks a table; opening the door keeps the closed
	# footprint reserved so a table cannot be placed into the vacated column.
	var b4 := base + Vector3i(24, 0, 0)
	_clear_lane(world, b4)
	_stone(world, [b4 + Vector3i(0, -1, 0), b4 + Vector3i(0, 3, 0)])
	_place_ok(player, "EbonwoodDoor", b4, "door baseline placement")
	var door = get_tree().get_nodes_in_group("placed_doors").back()
	var table4 := b4 + Vector3i(2, 0, 0)
	_stone(world, [table4 + Vector3i(-1, -1, 0), table4 + Vector3i(0, -1, 0), table4 + Vector3i(1, -1, 0)])
	_expect_rejected(player, "AshWoodTable", table4, "table footprint must not cross closed door")
	assert_bool(door.UseDoorFrom(world, door.global_position + Vector3(0.25, 0.75, -0.8))).is_true()
	assert_bool(bool(door.IsOpen)).is_true()
	assert_int(int(door.OpenDirection)).is_equal(1)
	_expect_rejected(player, "AshWoodTable", table4, "table must not use open door vacated column")
	await Helper.dispose_world(self, world)

func test_dynamic_furniture_cross_footprints():
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player = holder[1]
	var base: Vector3i = holder[2]

	# Lane 0: station anchor in door's second column blocks door placement.
	var b0 := base + Vector3i(-24, 0, 0)
	_clear_lane(world, b0)
	_stone(world, [b0 + Vector3i(0, -1, 0), b0 + Vector3i(1, -1, 0)])
	_place_ok(player, "WorkBench", b0, "station baseline placement")
	_stone(world, [b0 + Vector3i(-1, -1, 0), b0 + Vector3i(-1, 3, 0)])
	_expect_rejected(player, "EbonwoodDoor", b0 + Vector3i(-1, 0, 0), "door must not overlap station cell")

	# Lane 1: open door panel blocks a hanging banner; closed footprint also reserved.
	var b1 := base + Vector3i(-12, 0, 0)
	_clear_lane(world, b1)
	_stone(world, [b1 + Vector3i(0, -1, 0), b1 + Vector3i(0, 3, 0)])
	_place_ok(player, "EbonwoodDoor", b1, "open-door banner setup")
	var door1 = get_tree().get_nodes_in_group("placed_doors").back()
	assert_bool(door1.UseDoorFrom(world, door1.global_position + Vector3(0.25, 0.75, -0.8))).is_true()
	assert_bool(bool(door1.IsOpen)).is_true()
	_stone(world, [b1 + Vector3i(-1, 4, 1)])
	_expect_rejected(player, "RedBanner", b1 + Vector3i(-1, 3, 1), "banner must not overlap open door panel")

	# Lane 2: crate footprint overlaps closed door second column from an outside cursor.
	var b2 := base + Vector3i(0, 0, 0)
	_clear_lane(world, b2)
	_stone(world, [b2 + Vector3i(0, -1, 0), b2 + Vector3i(0, 3, 0)])
	_place_ok(player, "EbonwoodDoor", b2, "door/crate setup")
	var crate_support2: Array = []
	for x in [1, 2]:
		for z in [-1, 0]:
			crate_support2.append(b2 + Vector3i(x, -1, z))
	_stone(world, crate_support2)
	_expect_rejected(player, "WoodenCrate", b2 + Vector3i(1, 0, -1), "crate must not overlap door second column")

	# Lane 3: crate overlaps storage chest from a diagonal outside cursor.
	var b3 := base + Vector3i(12, 0, 0)
	_clear_lane(world, b3)
	var chest_support: Array = []
	for x in [0, 1]:
		for z in [0, 1]:
			chest_support.append(b3 + Vector3i(x, -1, z))
	_stone(world, chest_support)
	_place_ok(player, "IceChest", b3, "chest/crate setup")
	for x in [1, 2]:
		for z in [-1, 0]:
			if x == 1 and z == 0:
				continue
			_stone(world, [b3 + Vector3i(x, -1, z)])
	_expect_rejected(player, "WoodenCrate", b3 + Vector3i(1, 0, -1), "crate must not overlap chest cells")

	# Lane 4: hanging banner lower cell blocks a crate footprint.
	var b4 := base + Vector3i(24, 0, 0)
	_clear_lane(world, b4)
	_stone(world, [b4 + Vector3i(0, 3, 0)])
	_place_ok(player, "RedBanner", b4 + Vector3i(0, 2, 0), "banner/crate setup")
	var crate_support4: Array = []
	for x in [-1, 0]:
		for z in [0, 1]:
			crate_support4.append(b4 + Vector3i(x, -1, z))
	_stone(world, crate_support4)
	_expect_rejected(player, "WoodenCrate", b4 + Vector3i(-1, 0, 0), "crate must not overlap banner lower cell")

	# Lane 5: existing crate blocks a door whose second column crosses it.
	var b5 := base + Vector3i(36, 0, 0)
	_clear_lane(world, b5)
	var crate_support5: Array = []
	for x in [0, 1]:
		for z in [0, 1]:
			crate_support5.append(b5 + Vector3i(x, -1, z))
	_stone(world, crate_support5)
	_place_ok(player, "WoodenCrate", b5, "crate/door setup")
	_stone(world, [b5 + Vector3i(-1, -1, 0), b5 + Vector3i(-1, 3, 0)])
	_expect_rejected(player, "EbonwoodDoor", b5 + Vector3i(-1, 0, 0), "door must not overlap crate second column")

	await Helper.dispose_world(self, world)
