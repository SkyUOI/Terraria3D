extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-CHEST-SOURCES-MUSHROOM-SHADOW-DUNGEON:
# Vanilla WorldGen.AddBuriedChest secondary gates:
# - Glowing Mushroom chest style 32: 1/3 all three MushroomHat/Vest/Pants.
# - Underworld Shadow Chest (flag8): 1/5 TreasureMagnet.
# - Dungeon chests (flag9&&!flag10): 1/4 SilverBracer.
# TreasureMagnet adds vanilla Item.treasureGrabRange (150 px) to live pickup radius.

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


func test_mushroom_shadow_dungeon_chests_and_treasure_magnet_range() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			chests[str(node.ChestKey)] = node
	for key in ["MushroomCave", "ShadowHell", "Dungeon", "DungeonPink", "DungeonGreen"]:
		assert_bool(chests.has(key)).override_failure_message("Missing chest " + key).is_true()
	if not (chests.has("MushroomCave") and chests.has("ShadowHell") and chests.has("Dungeon") \
		and chests.has("DungeonPink") and chests.has("DungeonGreen")):
		await Helper.dispose_world(self, world)
		return

	var seed := int(world.WorldSeed)
	var mushroom_chest = chests["MushroomCave"]
	var mushroom_expected := bool(world.MushroomChestVanityForTest(seed, 0))
	for item_id in ["MushroomHat", "MushroomVest", "MushroomPants"]:
		assert_int(int(mushroom_chest.CountItem(str(item_id)))).override_failure_message(
			"%s count should match seeded Glowing Mushroom 1/3 gate (%s)" % [str(item_id), str(mushroom_expected)]
		).is_equal(1 if mushroom_expected else 0)
	assert_int(int(mushroom_chest.CountItem("GlowingMushroom"))).is_equal(25)

	var shadow_chest = chests["ShadowHell"]
	var magnet_expected := bool(world.ShadowChestTreasureMagnetForTest(seed, 0))
	assert_int(int(shadow_chest.CountItem("TreasureMagnet"))).override_failure_message(
		"ShadowHell TreasureMagnet count should match seeded 1/5 gate (%s)" % str(magnet_expected)
	).is_equal(1 if magnet_expected else 0)
	assert_int(int(shadow_chest.CountItem("Hellstone"))).is_equal(20)

	for wing in range(3):
		var key: String = ["Dungeon", "DungeonPink", "DungeonGreen"][wing]
		var chest = chests[key]
		var bracer_expected := bool(world.DungeonChestSilverBracerForTest(seed, wing))
		assert_int(int(chest.CountItem("SilverBracer"))).override_failure_message(
			"%s SilverBracer count should match seeded 1/4 gate (%s)" % [key, str(bracer_expected)]
		).is_equal(1 if bracer_expected else 0)

	# Treasure Magnet (5010) / Hand of Creation (5126): +150 px = 4.6875 m live pickup range.
	player.SpecialEquip.ClearAccessoriesForTest()
	var base_drop = world.SpawnManager.SpawnDroppedItem("Gel", 1, player.global_position + Vector3(1.0, 1.0, 0.0))
	assert_object(base_drop).is_not_null()
	if base_drop != null:
		var base_radius := float(base_drop.PickupRadius)
		assert_bool(absf(float(base_drop.EffectivePickupRadius) - base_radius) < 0.001).is_true()
		player.GiveItem("TreasureMagnet", 1)
		assert_bool(player.EquipAccessory("TreasureMagnet")).is_true()
		var expected_radius := base_radius + 150.0 * 0.03125
		assert_bool(absf(float(base_drop.EffectivePickupRadius) - expected_radius) < 0.001).override_failure_message(
			"TreasureMagnet should add 150px grab range: expected %.3f got %.3f" % [
				expected_radius, float(base_drop.EffectivePickupRadius)]).is_true()
		player.GiveItem("HandOfCreation", 1)
		assert_bool(player.EquipAccessory("HandOfCreation")).is_true()
		assert_bool(absf(float(base_drop.EffectivePickupRadius) - expected_radius) < 0.001).override_failure_message(
			"TreasureMagnet + HandOfCreation should still apply vanilla treasureGrabRange once").is_true()
		base_drop.queue_free()
	player.SpecialEquip.ClearAccessoriesForTest()
	await Helper.dispose_world(self, world)
