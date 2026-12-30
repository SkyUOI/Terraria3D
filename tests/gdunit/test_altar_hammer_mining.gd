extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-ALTAR-HAMMER-ACCUMULATION runtime coverage:
# Tile 26 DemonAltar/CrimsonAltar are hammer-only stations; Pwnhammer 80
# accumulates 80 -> 160 over two hits (stage-3 crack overlay, TTL decay),
# Hardmode + hammer power >= 80 gates apply, and CrimsonAltar places via the
# station path rather than floor furniture.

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
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _pad(world: Node, tool, cell: Vector3i, width: int, height: int) -> void:
	var left := -int((width - 1) / 2.0)
	for dx in range(left, left + width):
		tool.set_voxel(cell + Vector3i(dx, -2, 0), int(world.GetBlockModel("Stone")))
		tool.set_voxel(cell + Vector3i(dx, -1, 0), int(world.GetBlockModel("Stone")))
		for dy in range(0, height):
			tool.set_voxel(cell + Vector3i(dx, dy, 0), 0)

func _place_station(world: Node, player: CharacterBody3D, cell: Vector3i, station_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(station_id, 1)
	if not player.SelectItemById(station_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and str(node.StationId) == station_id \
				and node.VoxelPos == cell:
			return node
	return null

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func test_demon_and_crimson_altars_hammer_accumulation_and_gates() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 18, 4)
	_clear_box(tool, base, 20, -4, 8, 8)
	var demon_cell := base
	var crimson_cell := base + Vector3i(8, 0, 0)
	var weak_cell := base + Vector3i(16, 0, 0)
	for cell in [demon_cell, crimson_cell, weak_cell]:
		_pad(world, tool, cell, 3, 2)

	var demon := _place_station(world, player, demon_cell, "DemonAltar")
	var crimson := _place_station(world, player, crimson_cell, "CrimsonAltar")
	assert_object(demon).override_failure_message("DemonAltar should place as station").is_not_null()
	assert_object(crimson).override_failure_message("CrimsonAltar should place as station").is_not_null()
	if demon == null or crimson == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(crimson.is_in_group("floor_models")).is_false()
	assert_bool(crimson.is_in_group("placed_furniture")).is_false()
	var crimson_model = crimson.get_node_or_null("StationModel")
	assert_bool(crimson_model is MeshInstance3D).override_failure_message(
		"CrimsonAltar station should render the baked pixel-art mesh").is_true()
	if crimson_model is MeshInstance3D and crimson_model.mesh != null:
		assert_str(str(crimson_model.mesh.resource_name)).is_equal("CrimsonAltar")
	# Vanilla tile 26: CrimsonAltar provides DemonAltar recipe adjacency too.
	var saved_player_pos: Vector3 = player.global_position
	player.global_position = crimson.global_position + Vector3(2.0, 0.0, 0.0)
	assert_bool(player.HasNearbyStation("CrimsonAltar")).is_true()
	assert_bool(player.HasNearbyStation("DemonAltar")).is_true()
	player.global_position = saved_player_pos
	assert_bool(world.IsHardmode).is_false()
	assert_int(int(world.AltarSmashCount)).is_equal(0)

	# 1. Pre-Hardmode Pwnhammer hit hurts the player and accumulates no damage.
	_select(player, "Pwnhammer")
	player.InvincibilityTime = 0.0
	player.Health = 100
	var hp_before := int(player.Health)
	assert_bool(player.HammerVoxelAt(demon_cell)).override_failure_message(
		"Pre-Hardmode altar hammer hit must fail").is_false()
	assert_int(int(player.Health)).is_less(hp_before)
	assert_int(int(mining.GetStationDamage(demon_cell, "DemonAltar"))).is_equal(0)
	assert_bool(not demon.is_queued_for_deletion()).is_true()
	assert_int(int(world.AltarSmashCount)).is_equal(0)
	player.Health = 100000

	# 2. Hardmode + Pwnhammer 80: 80 -> 160 across two hits, stage-3 cracks, then smash.
	world.SetHardmodeForTest(true)
	assert_bool(player.HammerVoxelAt(demon_cell)).override_failure_message(
		"First Pwnhammer hit should be accepted").is_true()
	assert_int(int(mining.GetStationDamage(demon_cell, "DemonAltar"))).is_equal(80)
	assert_int(int(mining.GetStationTimeToLive(demon_cell, "DemonAltar"))).is_equal(59)
	assert_bool(bool(mining.HasStationCrackOverlay(demon_cell, "DemonAltar"))).is_true()
	assert_int(int(mining.GetStationCrackStage(demon_cell, "DemonAltar"))).is_equal(3)
	assert_bool(not demon.is_queued_for_deletion()).is_true()
	assert_int(int(world.AltarSmashCount)).is_equal(0)
	assert_bool(player.HammerVoxelAt(demon_cell)).override_failure_message(
		"Second Pwnhammer hit should smash DemonAltar").is_true()
	assert_bool(demon.is_queued_for_deletion()).is_true()
	assert_int(int(mining.GetStationDamage(demon_cell, "DemonAltar"))).is_equal(0)
	assert_bool(bool(mining.HasStationCrackOverlay(demon_cell, "DemonAltar"))).is_false()
	assert_int(int(world.AltarSmashCount)).is_equal(1)
	assert_bool(world.IsDemonAltarBroken(demon_cell)).is_true()
	assert_bool(str(world.LastAltarOreBlockId) != "").is_true()
	assert_bool(int(world.GetBlockModel(world.LastAltarOreBlockId)) > 0).is_true()

	# 3. CrimsonAltar uses the same station hammer path; pickaxe still rejects it.
	await get_tree().process_frame
	assert_bool(not crimson.is_queued_for_deletion()).is_true()
	assert_bool(player.HitVoxelWithTool(crimson_cell, "Picksaw")).override_failure_message(
		"CrimsonAltar must reject pickaxes").is_false()
	assert_bool(not crimson.is_queued_for_deletion()).is_true()
	assert_int(int(mining.GetStationDamage(crimson_cell, "CrimsonAltar"))).is_equal(0)
	assert_bool(player.HammerVoxelAt(crimson_cell)).is_true()
	assert_int(int(mining.GetStationDamage(crimson_cell, "CrimsonAltar"))).is_equal(80)
	assert_bool(bool(mining.HasStationCrackOverlay(crimson_cell, "CrimsonAltar"))).is_true()
	assert_int(int(world.AltarSmashCount)).is_equal(1)
	assert_bool(player.HammerVoxelAt(crimson_cell)).is_true()
	assert_bool(crimson.is_queued_for_deletion()).is_true()
	assert_int(int(world.AltarSmashCount)).is_equal(2)
	assert_bool(world.IsDemonAltarBroken(crimson_cell)).is_true()

	# 4. Hardmode with hammer power below 80 still hurts and accumulates nothing.
	await get_tree().process_frame
	var weak := _place_station(world, player, weak_cell, "DemonAltar")
	assert_object(weak).override_failure_message("Second DemonAltar should place").is_not_null()
	if weak != null:
		_select(player, "CopperHammer")
		player.Health = 100
		player.InvincibilityTime = 0.0
		var weak_hp := int(player.Health)
		assert_bool(player.HammerVoxelAt(weak_cell)).override_failure_message(
			"CopperHammer must not damage a tile 26 altar").is_false()
		assert_int(int(player.Health)).is_less(weak_hp)
		assert_int(int(mining.GetStationDamage(weak_cell, "DemonAltar"))).is_equal(0)
		assert_bool(not weak.is_queued_for_deletion()).is_true()
		assert_int(int(world.AltarSmashCount)).is_equal(2)

	tool = null
	await Helper.dispose_world(self, world)
