extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-DUNGEON-BIOME-CHEST-WEAPONS:
# Vanilla DungeonGlobalBiomeChests places 5 dungeon biome chests with the biome weapons:
# JungleChest -> PiranhaGun, Corruption/Crimson -> Scourge/VampireKnives,
# HallowedChest -> RainbowGun, FrozenChest -> StaffoftheFrostHydra,
# DungeonDesertChest -> StormTigerStaff.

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

func test_dungeon_vaults_contain_vanilla_biome_chests_and_weapons() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress: Node = world.get_node("WorldProgress")
	var evil := str(progress.PlanEvil)
	assert_bool(evil == "Corruption" or evil == "Crimson").override_failure_message(
		"Unexpected world evil " + evil).is_true()

	var expected := {
		"JungleChest": "PiranhaGun",
		"HallowedChest": "RainbowGun",
		"FrozenChest": "StaffoftheFrostHydra",
		"DungeonDesertChest": "StormTigerStaff",
	}
	if evil == "Crimson":
		expected["CrimsonChest"] = "VampireKnives"
	else:
		expected["CorruptionChest"] = "ScourgeoftheCorruptor"

	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			chests[str(node.ChestKey)] = node
	# Terrain chunks stream asynchronously around the player; wait for the distant
	# dungeon vault floor chunks before probing the chest support voxels.
	for _i in range(600):
		var ready := true
		for key in expected:
			var chest = chests.get(key)
			if chest == null:
				continue
			for dx in 2:
				for dz in 2:
					if int(world.GetVoxelModel(chest.VoxelPos + Vector3i(dx, -1, dz))) == 0:
						ready = false
		if ready:
			break
		await get_tree().process_frame
	for key in expected:
		assert_bool(chests.has(key)).override_failure_message("Missing dungeon biome chest " + str(key)).is_true()
	if not chests.has("JungleChest"):
		await Helper.dispose_world(self, world)
		return

	for key in expected:
		var chest = chests.get(key)
		if chest == null:
			continue
		var weapon: String = str(expected[key])
		assert_bool(chest.is_in_group("storage_chests")).override_failure_message(
			"%s must be an openable storage chest" % str(key)).is_true()
		assert_int(chest.CountItem(weapon)).override_failure_message(
			"%s should contain one %s (got %d)" % [str(key), weapon, int(chest.CountItem(weapon))]).is_equal(1)
		# Chest footprint (2x2) must stand on solid vault floor blocks.
		for dx in 2:
			for dz in 2:
				var below: Vector3i = chest.VoxelPos + Vector3i(dx, -1, dz)
				assert_int(world.GetVoxelModel(below)).override_failure_message(
					"%s unsupported at %s" % [str(key), str(below)]).is_greater(0)

	# Only one evil biome chest exists in a world.
	if evil == "Crimson":
		assert_bool(chests.has("CorruptionChest")).is_false()
	else:
		assert_bool(chests.has("CrimsonChest")).is_false()
	await Helper.dispose_world(self, world)
