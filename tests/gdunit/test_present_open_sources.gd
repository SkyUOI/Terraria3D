extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-PRESENT-OPEN-SOURCES:
# Present (1869) UseSelectedItem consumes one and grants one vanilla OpenPresent outcome:
# singleton gifts, RedRyder+MusketBall, 5 costume sets (1-3 pieces), 3 holiday foods,
# Eggnog x1..3, StarAnise x20..40, or 20..49 of Pine/CandyCane/GreenCandyCane blocks.

const REWARDS := [
	"SnowGlobe", "Coal", "DogWhistle", "RedRyder", "MusketBall", "CandyCaneSword",
	"CnadyCanePickaxe", "CandyCaneHook", "FruitcakeChakram", "HandWarmer", "Toolbox",
	"ReindeerAntlers", "Holly", "MrsClauseHat", "MrsClauseShirt", "MrsClauseHeels",
	"ParkaHood", "ParkaCoat", "ParkaPants", "TreeMask", "TreeShirt", "TreeTrunks",
	"SnowHat", "UglySweater", "ChristmasPudding", "SugarCookie", "GingerbreadCookie",
	"Eggnog", "StarAnise", "PineTreeBlock", "CandyCaneBlock", "GreenCandyCaneBlock",
]
const BLOCKS := ["PineTreeBlock", "CandyCaneBlock", "GreenCandyCaneBlock"]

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

func test_present_consumes_one_and_grants_valid_vanilla_rewards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	player.ClearMainInventory()
	player.GiveItem("Present", 2)
	assert_bool(player.SelectItemById("Present")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Present"))).override_failure_message(
		"One Present should remain from stack of 2").is_equal(1)

	var saw_block := false
	var seen_ids := {}
	for _attempt in range(80):
		player.ClearMainInventory()
		player.GiveItem("Present", 1)
		assert_bool(player.SelectItemById("Present")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem("Present"))).override_failure_message(
			"Present must be consumed on use").is_equal(0)
		var present: Array = []
		for id in REWARDS:
			var count := int(player.CountInventoryItem(str(id)))
			if count > 0:
				present.append(str(id))
				seen_ids[str(id)] = true
				if id in BLOCKS:
					saw_block = true
					assert_int(count).override_failure_message(
						"%s amount must be 20..49" % str(id)).is_between(20, 49)
				elif id == "StarAnise":
					assert_int(count).override_failure_message(
						"StarAnise amount must be 20..40").is_between(20, 40)
				elif id == "Eggnog":
					assert_int(count).override_failure_message(
						"Eggnog amount must be 1..3").is_between(1, 3)
				elif id == "MusketBall":
					assert_int(count).override_failure_message(
						"MusketBall amount must be 30..60").is_between(30, 60)
				else:
					assert_int(count).override_failure_message(
						"%s must be x1" % str(id)).is_equal(1)
		assert_int(present.size()).override_failure_message(
			"One Present must grant 1..3 distinct reward pieces, got %s" % str(present)).is_between(1, 3)
		assert_bool(present.has("Present")).is_false()
		if saw_block and seen_ids.size() >= 5:
			break
	assert_bool(saw_block).override_failure_message("Present never rolled a block reward in 80 opens").is_true()
	assert_bool(seen_ids.size() >= 2).override_failure_message("Present rewards showed no variety").is_true()
	await Helper.dispose_world(self, world)
