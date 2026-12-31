extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-PLACED-STATION-REMOVAL runtime coverage:
# - WorkBench station survives two CopperPickaxe hits (35+35) and breaks on the third,
#   dropping WorkBench; Picksaw 210 breaks a Furnace in one hit.
# - DemonAltar station is Main.tileHammer only and rejects pickaxe mining.
# - Real camera-ray pickaxe swing targets and removes a placed station.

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

func _pad(world: Node, tool, cell: Vector3i, width: int, height: int = 1) -> void:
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
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.StationId) == station_id and node.VoxelPos == cell:
			return node
	return null

func _station_at(world: Node, cell: Vector3i, station_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.StationId) == station_id and node.VoxelPos == cell:
			return node
	return null

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_placed_station_pickaxe_accumulation_drop_gates_and_ray_removal() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 18, 4)
	_clear_box(tool, origin, 15, -4, 8, 5)
	await _clear_drops()

	# 1. WorkBench tile 18 with CopperPickaxe 35: 35 -> 70 -> 100 (3 hits).
	var bench := origin + Vector3i(-8, 0, 0)
	_pad(world, tool, bench, 2, 1)
	var bench_node := _place_station(world, player, bench, "WorkBench")
	assert_object(bench_node).override_failure_message(
		"WorkBench station should place on 2-wide pad").is_not_null()
	if bench_node == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(player.HitVoxelWithTool(bench, "CopperPickaxe")).override_failure_message(
		"first WorkBench pick hit should be handled").is_true()
	assert_int(int(mining.GetStationDamage(bench, "WorkBench"))).is_equal(35)
	assert_object(_station_at(world, bench, "WorkBench")).is_not_null()
	assert_bool(player.HitVoxelWithTool(bench, "CopperPickaxe")).is_true()
	assert_int(int(mining.GetStationDamage(bench, "WorkBench"))).is_equal(70)
	assert_object(_station_at(world, bench, "WorkBench")).is_not_null()
	assert_bool(player.HitVoxelWithTool(bench, "CopperPickaxe")).override_failure_message(
		"third WorkBench pick hit should break station").is_true()
	assert_object(_station_at(world, bench, "WorkBench")).is_null()
	await get_tree().process_frame
	assert_int(_drop_total("WorkBench")).override_failure_message(
		"broken WorkBench station should drop WorkBench item").is_equal(1)

	# 2. Furnace tile 17 with Picksaw 210: one hit removal + Furnace drop.
	await _clear_drops()
	var furnace := origin + Vector3i(-1, 0, 0)
	_pad(world, tool, furnace, 3, 2)
	var furnace_node := _place_station(world, player, furnace, "Furnace")
	assert_object(furnace_node).override_failure_message(
		"Furnace station should place on 3x2 pad").is_not_null()
	if furnace_node != null:
		assert_bool(player.HitVoxelWithTool(furnace, "Picksaw")).override_failure_message(
			"Picksaw 210 should break Furnace in one hit").is_true()
		assert_object(_station_at(world, furnace, "Furnace")).is_null()
		await get_tree().process_frame
		assert_int(_drop_total("Furnace")).is_equal(1)

	# 3. DemonAltar tile 26 is Main.tileHammer only: pickaxe never mines it.
	await _clear_drops()
	var altar := origin + Vector3i(6, 0, 0)
	_pad(world, tool, altar, 3, 2)
	var altar_node := _place_station(world, player, altar, "DemonAltar")
	assert_object(altar_node).override_failure_message(
		"DemonAltar station should place on 3x2 pad").is_not_null()
	if altar_node != null:
		assert_bool(player.HitVoxelWithTool(altar, "Picksaw")).override_failure_message(
			"DemonAltar must reject pickaxe mining").is_false()
		assert_object(_station_at(world, altar, "DemonAltar")).is_not_null()

	# 4. Real camera-ray pickaxe swing targets and breaks a placed WorkBench.
	await _clear_drops()
	var ray_bench := origin + Vector3i(-8, 0, 4)
	_pad(world, tool, ray_bench, 2, 1)
	var ray_node := _place_station(world, player, ray_bench, "WorkBench")
	assert_object(ray_node).override_failure_message(
		"Ray WorkBench station should place").is_not_null()
	if ray_node != null:
		var target_center: Vector3 = world.Terrain.to_global(Vector3(ray_bench) + Vector3(1.0, 0.5, 0.5))
		var camera: Camera3D = get_tree().root.get_camera_3d()
		assert_object(camera).is_not_null()
		if camera != null:
			player.global_position = target_center + Vector3(0.0, 0.0, 1.5)
			camera.global_position = target_center + Vector3(1.2, 0.9, 2.6)
			camera.look_at(target_center, Vector3.UP)
		player.ClearMainInventory()
		player.GiveItem("Picksaw", 1)
		assert_bool(player.SelectItemById("Picksaw")).is_true()
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_object(_station_at(world, ray_bench, "WorkBench")).override_failure_message(
			"Camera-ray pickaxe swing should remove placed WorkBench station").is_null()
		assert_int(_drop_total("WorkBench")).override_failure_message(
			"Camera-ray station break should drop WorkBench").is_equal(1)

	# 5. Support loss: mining one supporting floor block removes/drops the station.
	await _clear_drops()
	var support_bench := origin + Vector3i(6, 0, 4)
	_pad(world, tool, support_bench, 2, 1)
	var support_node := _place_station(world, player, support_bench, "WorkBench")
	assert_object(support_node).override_failure_message(
		"Support-loss WorkBench should place").is_not_null()
	if support_node != null:
		var support_cell := support_bench + Vector3i.DOWN
		assert_bool(player.HitVoxelWithTool(support_cell, "Picksaw")).override_failure_message(
			"Picksaw should mine WorkBench floor support").is_true()
		assert_object(_station_at(world, support_bench, "WorkBench")).override_failure_message(
			"Station must drop when its floor support is removed").is_null()
		await get_tree().process_frame
		assert_int(_drop_total("WorkBench")).is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)
