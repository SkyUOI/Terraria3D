extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-DEADMAN-CLOCK-DETONATOR-SOURCES:
# Dead Man's Sweater is stored in a DeadMansChest in the Desert Pyramid,
# ObsidianClock is generated inside a procedural Underworld ruined house,
# and Detonator is a minable Dungeon wiring device.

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

func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _air_solid(world: Node, cell: Vector3i) -> Array:
	var origin := cell + Vector3i(-1, -1, -1)
	var buf := _gen(world, origin, Vector3i(3, 4, 3))
	return [int(buf.get_voxel(1, 1, 1, 0)), int(buf.get_voxel(1, 0, 1, 0))]

func _count_drops(item_id: String) -> int:
	var total := 0
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop) and str(drop.ItemId) == item_id:
			total += int(drop.Amount)
	return total

func test_deadmans_chest_obsidian_clock_and_detonator_sources() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")

	# 1. DeadMansChest storage chest holds DeadMansSweater and transfers it to inventory.
	var dead_chest: Node = null
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "DeadMansChest":
			dead_chest = node
			break
	assert_object(dead_chest).override_failure_message("Missing DeadMansChest").is_not_null()
	if dead_chest != null:
		assert_bool(dead_chest.VoxelPos == world.DeadMansChestSiteForTest).override_failure_message(
			"DeadMansChest site mismatch").is_true()
		assert_bool(get_tree().get_nodes_in_group("storage_chests").has(dead_chest)).is_true()
		assert_int(int(dead_chest.CountItem("DeadMansSweater"))).is_equal(1)
		var ground := _air_solid(world, dead_chest.VoxelPos)
		assert_int(ground[0]).is_equal(0)
		assert_int(ground[1]).is_greater(0)
		player.ClearMainInventory()
		player.global_position = dead_chest.global_position + Vector3(0, 0.5, 1.0)
		ui.OpenChest(dead_chest)
		await get_tree().process_frame
		var event := InputEventMouseButton.new()
		event.pressed = true
		event.button_index = MOUSE_BUTTON_LEFT
		event.shift_pressed = true
		ui.find_child("ChestSlot_0", true, false).gui_input.emit(event)
		await get_tree().process_frame
		assert_int(player.CountInventoryItem("DeadMansSweater")).is_equal(1)
		ui.SetPlayerInventoryOpen(false)
		await get_tree().process_frame

	# 2. ObsidianClock is generated in a procedural Underworld ruined house.
	var clock: Node3D = null
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and str(node.FurnitureId) == "ObsidianClock":
			clock = node
			break
	assert_object(clock).override_failure_message("Missing ObsidianClock").is_not_null()
	var clock_site: Vector3i = world.ObsidianClockSiteForTest
	assert_bool(clock_site != Vector3i.ZERO).override_failure_message("Missing ObsidianClock site").is_true()
	if clock != null:
		assert_bool(clock.VoxelPos == clock_site).override_failure_message(
			"ObsidianClock VoxelPos mismatch").is_true()
		var origin := clock_site + Vector3i(-1, -1, -1)
		var buf := _gen(world, origin, Vector3i(4, 8, 3))
		for x in range(0, 2):
			for y in range(0, 5):
				assert_int(int(buf.get_voxel(1 + x, 1 + y, 1, 0))).override_failure_message(
					"ObsidianClock footprint cell not air").is_equal(0)
			assert_int(int(buf.get_voxel(1 + x, 0, 1, 0))).override_failure_message(
				"ObsidianClock needs solid floor").is_greater(0)
		var before := _count_drops("ObsidianClock")
		# Vanilla floor furniture needs 100 damage: CopperPickaxe 35 x 3 hits.
		assert_bool(player.HitVoxelWithTool(clock.VoxelPos, "CopperPickaxe")).override_failure_message(
			"First ObsidianClock hit should accumulate damage").is_true()
		assert_bool(player.HitVoxelWithTool(clock.VoxelPos, "CopperPickaxe")).override_failure_message(
			"Second ObsidianClock hit should accumulate damage").is_true()
		await get_tree().process_frame
		assert_int(_count_drops("ObsidianClock") - before).is_equal(0)
		assert_bool(player.HitVoxelWithTool(clock.VoxelPos, "CopperPickaxe")).override_failure_message(
			"Mining ObsidianClock should succeed on the 3rd hit").is_true()
		await get_tree().process_frame
		assert_int(_count_drops("ObsidianClock") - before).is_equal(1)

	# 3. Detonator is a Dungeon wiring device; mining adds the item and records harvest.
	var detonator_site: Vector3i = world.DetonatorSiteForTest
	assert_str(str(world.Wiring.GetDeviceTypeAt(detonator_site))).override_failure_message(
		"Detonator device missing").is_equal("Detonator")
	var dground := _air_solid(world, detonator_site)
	assert_int(dground[0]).is_equal(0)
	assert_int(dground[1]).is_greater(0)
	player.ClearMainInventory()
	# Vanilla Detonator tile 411 has no tileNoFail: CopperPickaxe (35) needs 3 HitTile hits.
	for _i in range(2):
		assert_bool(player.HitVoxelWithTool(detonator_site, "CopperPickaxe")).override_failure_message(
			"Detonator should accumulate HitTile damage before breaking").is_false()
		assert_str(str(world.Wiring.GetDeviceTypeAt(detonator_site))).is_equal("Detonator")
		assert_int(player.CountInventoryItem("Detonator")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(detonator_site, "CopperPickaxe")).override_failure_message(
		"Mining Detonator should succeed on the 3rd CopperPickaxe hit").is_true()
	await get_tree().process_frame
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Detonator")).is_equal(1)
	assert_str(str(world.Wiring.GetDeviceTypeAt(detonator_site))).is_equal("")
	assert_bool(world.IsDetonatorHarvestedForTest(detonator_site)).is_true()
	await Helper.dispose_world(self, world)
