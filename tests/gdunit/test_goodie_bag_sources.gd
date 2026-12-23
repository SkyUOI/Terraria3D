extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-GOODIE-BAG-SOURCES:
# GoodieBag (1774) UseSelectedItem consumes one bag and grants one vanilla OpenGoodieBag
# outcome: UnluckyYarn, BatHook, RottenEgg x10..40, one of 5 paintings, or one of 19
# costume sets (1-3 pieces).

const REWARDS := [
	"UnluckyYarn", "BatHook", "RottenEgg",
	"JackingSkeletron", "BitterHarvest", "BloodMoonCountess", "HallowsEve", "MorbidCuriosity",
	"CatMask", "CatShirt", "CatPants", "CreeperMask", "CreeperShirt", "CreeperPants",
	"GhostMask", "GhostShirt", "LeprechaunHat", "LeprechaunShirt", "LeprechaunPants",
	"PixieShirt", "PixiePants", "PrincessHat", "PrincessDressNew", "PumpkinMask",
	"PumpkinShirt", "PumpkinPants", "RobotMask", "RobotShirt", "RobotPants",
	"UnicornMask", "UnicornShirt", "UnicornPants", "VampireMask", "VampireShirt",
	"VampirePants", "WitchHat", "WitchDress", "WitchBoots", "BrideofFrankensteinMask",
	"BrideofFrankensteinDress", "KarateTortoiseMask", "KarateTortoiseShirt",
	"KarateTortoisePants", "ReaperHood", "ReaperRobe", "FoxMask", "FoxShirt", "FoxPants",
	"CatEars", "SpaceCreatureMask", "SpaceCreatureShirt", "SpaceCreaturePants",
	"WolfMask", "WolfShirt", "WolfPants", "TreasureHunterShirt", "TreasureHunterPants",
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

func test_goodie_bag_consumes_one_and_grants_valid_vanilla_rewards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Two bags in one stack: using once consumes exactly one and grants one reward group.
	player.ClearMainInventory()
	player.GiveItem("GoodieBag", 2)
	assert_bool(player.SelectItemById("GoodieBag")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("GoodieBag"))).override_failure_message(
		"One GoodieBag should remain from stack of 2").is_equal(1)

	var found_egg := false
	var seen_ids := {}
	for _attempt in range(80):
		player.ClearMainInventory()
		player.GiveItem("GoodieBag", 1)
		assert_bool(player.SelectItemById("GoodieBag")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem("GoodieBag"))).override_failure_message(
			"GoodieBag must be consumed on use").is_equal(0)
		var present: Array = []
		for id in REWARDS:
			var count := int(player.CountInventoryItem(str(id)))
			if count > 0:
				present.append(str(id))
				seen_ids[str(id)] = true
				if id == "RottenEgg":
					found_egg = true
					assert_int(count).override_failure_message(
						"RottenEgg amount must be 10..40").is_between(10, 40)
				else:
					assert_int(count).override_failure_message(
						"%s costume/painting/yarn/bat should be x1" % str(id)).is_equal(1)
		assert_int(present.size()).override_failure_message(
			"One GoodieBag must grant 1..3 distinct reward pieces, got %s" % str(present)).is_between(1, 3)
		if found_egg and seen_ids.size() >= 6:
			break
	assert_bool(found_egg).override_failure_message("GoodieBag never rolled RottenEgg in 80 opens").is_true()
	assert_bool(seen_ids.size() >= 2).override_failure_message("GoodieBag rewards showed no variety").is_true()
	await Helper.dispose_world(self, world)
