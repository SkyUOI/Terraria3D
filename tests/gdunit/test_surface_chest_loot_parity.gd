extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-SURFACE-CHEST-PRIMARY-SOURCES:
# Three surface wooden chests (Surface1/2/3) sit in open air cells above solid ground,
# each holding exactly one primary from the vanilla WorldGen.AddBuriedChest 11-item
# surface pool (Spear/Blowpipe/Umbrella and the 8 already-obtainable peers), matching
# the shared seed helper. Secondary vanilla loot rolls are intentionally not modeled.

const POOL := [
	"Spear", "Blowpipe", "WoodenBoomerang", "Aglet", "ClimbingClaws", "Umbrella",
	"CordageGuide", "WandOfSparking", "Radar", "PortableStool", "PoisonBarb",
]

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

func test_surface_chests_grounded_and_draw_vanilla_primary_pool() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			chests[str(node.ChestKey)] = node
	var seed := int(world.WorldSeed)
	for i in 3:
		var key := "Surface%d" % (i + 1)
		assert_bool(chests.has(key)).override_failure_message("Missing surface chest " + key).is_true()
		if not chests.has(key):
			continue
		var chest = chests[key]
		var vp: Vector3i = chest.VoxelPos
		assert_int(int(world.GetVoxelModel(vp))).override_failure_message(
			"%s chest cell %s must be air" % [key, str(vp)]).is_equal(0)
		assert_int(int(world.GetVoxelModel(vp + Vector3i(0, -1, 0)))).override_failure_message(
			"%s chest must sit above solid ground at %s" % [key, str(vp)]).is_greater(0)
		var found: Array = []
		for item_id in POOL:
			if int(chest.CountItem(str(item_id))) > 0:
				found.append(str(item_id))
		assert_int(found.size()).override_failure_message(
			"%s should contain exactly one vanilla primary, has %s" % [key, str(found)]).is_equal(1)
		if found.size() == 1:
			var expected := str(world.SurfaceChestPrimaryForTest(seed, i))
			assert_str(str(found[0])).override_failure_message(
				"%s primary %s != seed helper %s" % [key, str(found[0]), expected]).is_equal(expected)
			assert_bool(POOL.has(expected)).is_true()
	# Helper exposes all three former stub sources for selectable seeds.
	assert_str(str(world.SurfaceChestPrimaryForTest(8, 0))).is_equal("Spear")
	assert_str(str(world.SurfaceChestPrimaryForTest(5, 0))).is_equal("Blowpipe")
	assert_str(str(world.SurfaceChestPrimaryForTest(0, 0))).is_equal("Umbrella")
	await Helper.dispose_world(self, world)
