extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for CHEST-RANDOM-CAVE-SITES:
# Vanilla worldgen scatters deterministic surface chests (maxTilesX * 0.005 = 32 on
# Medium), CaveChestCount 35..40 branch B/C chests, CaveHouseCount cabin chests,
# UnderworldChestCount 10..15 Shadow Chests (shuffled hellChestItem cycle) and
# GenVars.maxOceanCaveTreasure ocean-cave Water Chests (uniform 1/5 primary).
# Uses only vanilla chest pools and real placeable/grounded chest nodes.

const SURFACE_POOL := [
	"Spear", "Blowpipe", "WoodenBoomerang", "Aglet", "ClimbingClaws", "Umbrella",
	"CordageGuide", "WandOfSparking", "Radar", "PortableStool", "PoisonBarb",
]
const CAVE_POOL := [
	"BandOfRegeneration", "MagicMirror", "CloudInABottle", "HermesBoots",
	"Mace", "ShoeSpikes", "FlareGun",
]
const HELL_POOL := ["DarkLance", "Sunfury", "FlowerofFire", "Flamelash", "HellwingBow"]
const OCEAN_POOL := ["WaterWalkingBoots", "BreathingReed", "Trident", "Flipper", "FloatingTube"]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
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

func _assert_chest_grounded(world: Node, chest, label: String, full_footprint: bool = true) -> void:
	var vp: Vector3i = chest.VoxelPos
	var probe := _gen(world, vp - Vector3i(0, 1, 0), Vector3i(2, 3, 2))
	var extent := 2 if full_footprint else 1
	var progress = world.get_node("WorldProgress")
	for dz in extent:
		for dx in extent:
			var m0 := int(probe.get_voxel(dx, 0, dz))
			var m1 := int(probe.get_voxel(dx, 1, dz))
			var m2 := int(probe.get_voxel(dx, 2, dz))
			assert_int(m0).override_failure_message(
				"%s support %s at %s" % [label, str(progress.GetBlockIdForModel(m0)), str(vp + Vector3i(dx, -1, dz))]).is_greater(0)
			assert_int(m1).override_failure_message(
				"%s lower %s at %s" % [label, str(progress.GetBlockIdForModel(m1)), str(vp + Vector3i(dx, 0, dz))]).is_equal(0)
			assert_int(m2).override_failure_message(
				"%s upper %s at %s (surface=%d vp=%s)" % [label, str(progress.GetBlockIdForModel(m2)),
				str(vp + Vector3i(dx, 1, dz)), int(progress.GetSurfaceHeightAt(vp.x + dx, vp.z + dz)), str(vp)]).is_equal(0)

func _picked_from(chest, pool: Array) -> String:
	for item_id in pool:
		if int(chest.CountItem(str(item_id))) > 0:
			return str(item_id)
	return ""

func _key_index(key: String, prefix: String) -> int:
	var tail := key.trim_prefix(prefix)
	var colon := tail.find(":")
	if colon >= 0:
		tail = tail.substr(0, colon)
	return int(tail)

func test_random_surface_cave_cabin_underworld_and_ocean_cave_chests() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var seed := int(world.WorldSeed)
	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if not is_instance_valid(node):
			continue
		var key := str(node.ChestKey)
		assert_bool(chests.has(key)).override_failure_message(
			"Duplicate placed chest key " + key).is_false()
		chests[key] = node

	# 1. SurfaceChests: vanilla maxTilesX * 0.005 = 32 total on Medium; Surface1..3 are
	# the existing fixed stand-ins, Surface4..32 are deterministic seeded scatter sites.
	var surface_keys: Array = []
	for key in chests.keys():
		if str(key).begins_with("Surface") and str(key).substr(7).is_valid_int():
			surface_keys.append(str(key))
	assert_int(surface_keys.size()).override_failure_message(
		"Medium world must generate 32 surface chests, got %d" % surface_keys.size()).is_equal(32)
	for key in surface_keys:
		var chest = chests[key]
		var index := _key_index(str(key), "Surface") - 1
		var expected := str(world.RandomSurfaceChestPrimaryForTest(seed, index))
		var picked := _picked_from(chest, SURFACE_POOL)
		assert_bool(SURFACE_POOL.has(expected)).override_failure_message(
			"%s helper primary %s not in vanilla surface pool" % [str(key), expected]).is_true()
		assert_str(picked).override_failure_message(
			"%s primary %s != seed helper %s" % [str(key), picked, expected]).is_equal(expected)
		_assert_chest_grounded(world, chest, str(key), index >= 3)

	# 2. CaveChestCount 35..40: random underground/cavern branch B/C chests.
	var cave_keys: Array = []
	for key in chests.keys():
		if str(key).begins_with("CaveGold"):
			cave_keys.append(str(key))
	assert_int(cave_keys.size()).override_failure_message(
		"CaveChestCount must be in vanilla 35..40, got %d" % cave_keys.size()).is_between(35, 40)
	for key in cave_keys:
		var chest = chests[key]
		var index := _key_index(str(key), "CaveGold") - 1
		var picked := _picked_from(chest, CAVE_POOL)
		assert_bool(CAVE_POOL.has(picked)).override_failure_message(
			"%s primary %s not in vanilla branch B/C pool" % [str(key), picked]).is_true()
		var expected_b := str(world.RandomCaveChestPrimaryForTest(seed, index, false))
		var expected_c := str(world.RandomCaveChestPrimaryForTest(seed, index, true))
		assert_bool(picked == expected_b or picked == expected_c).override_failure_message(
			"%s runtime primary %s must match branch helper B=%s C=%s" % [
				str(key), picked, expected_b, expected_c]).is_true()
		_assert_chest_grounded(world, chest, str(key))

	# 3. CaveHouse chests: one grounded chest inside each generated underground cabin.
	# Compressed hashed cabin shells are bounded/clipped and skipped where a fixed structure
	# or ocean strip overwrites them, so the intact count is below vanilla CaveHouseCount 35..40.
	var cabin_keys: Array = []
	for key in chests.keys():
		if str(key).begins_with("Cabin"):
			cabin_keys.append(str(key))
	assert_int(cabin_keys.size()).override_failure_message(
		"Compressed hashed underground cabins must place chests, got %d" % cabin_keys.size()).is_between(20, 46)
	for key in cabin_keys:
		var chest = chests[key]
		var index := _key_index(str(key), "Cabin")
		var picked := _picked_from(chest, CAVE_POOL)
		assert_bool(CAVE_POOL.has(picked)).override_failure_message(
			"%s cabin primary %s not in vanilla branch B/C pool" % [str(key), picked]).is_true()
		var expected_b := str(world.CabinChestPrimaryForTest(seed, index, false))
		var expected_c := str(world.CabinChestPrimaryForTest(seed, index, true))
		assert_bool(picked == expected_b or picked == expected_c).override_failure_message(
			"%s runtime primary %s must match cabin helper B=%s C=%s" % [
				str(key), picked, expected_b, expected_c]).is_true()
		_assert_chest_grounded(world, chest, str(key))

	# 4. UnderworldChestCount 10..15: Shadow Chests cycling the shuffled 5-item hellChestItem.
	var hell_keys: Array = []
	var hell_primaries := {}
	for key in chests.keys():
		if str(key).begins_with("HellChest"):
			hell_keys.append(str(key))
	assert_int(hell_keys.size()).override_failure_message(
		"UnderworldChestCount must be in vanilla 10..15, got %d" % hell_keys.size()).is_between(10, 15)
	for key in hell_keys:
		var chest = chests[key]
		var index := _key_index(str(key), "HellChest") - 1
		var expected := str(world.RandomUnderworldChestPrimaryForTest(seed, index))
		var picked := _picked_from(chest, HELL_POOL)
		assert_str(picked).override_failure_message(
			"%s primary %s != shuffled hellChestItem helper %s" % [str(key), picked, expected]).is_equal(expected)
		hell_primaries[picked] = true
		assert_int(chest.CountItem("Hellstone")).is_equal(20)
		assert_int(chest.CountItem("HealingPotion")).is_equal(4)
		assert_int(chest.CountItem("GoldCoin")).is_equal(10)
		_assert_chest_grounded(world, chest, str(key))
	assert_int(hell_primaries.size()).override_failure_message(
		"10..15 Underworld chests must cover all 5 vanilla Shadow Chest primaries").is_equal(5)

	# 5. Underwater ocean-cave treasure chests: two Water Chests using the uniform 1/5 list.
	for entry in [["OceanCaveW:OceanWest", 0], ["OceanCaveE:OceanEast", 1]]:
		var key: String = entry[0]
		var index: int = entry[1]
		assert_bool(chests.has(key)).override_failure_message("Missing ocean-cave treasure chest " + key).is_true()
		if not chests.has(key):
			continue
		var chest = chests[key]
		assert_bool(chest.is_in_group("storage_chests")).is_true()
		var expected := str(world.RandomOceanCaveChestPrimaryForTest(seed, index))
		var picked := _picked_from(chest, OCEAN_POOL)
		assert_str(picked).override_failure_message(
			"%s primary %s != vanilla 1/5 ocean-cave helper %s" % [key, picked, expected]).is_equal(expected)
		_assert_chest_grounded(world, chest, key)

	await Helper.dispose_world(self, world)
