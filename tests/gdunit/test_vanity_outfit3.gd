extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"GhostMask": 1752,
	"PumpkinMask": 1754,
	"RobotMask": 1757,
	"UnicornMask": 1760,
	"VampireMask": 1763,
	"WitchHat": 1766,
	"LeprechaunHat": 1767,
	"PrincessHat": 1772,
	"WitchBoots": 1776,
	"BrideofFrankensteinMask": 1777,
	"KarateTortoiseMask": 1779,
	"FoxMask": 1821,
	"SpaceCreatureMask": 1838,
	"WolfMask": 1841,
	"MrsClauseHat": 1932,
	"SnowHat": 1938,
	"TreeMask": 1940,
	"PeddlersHat": 2222,
	"FishCostumeMask": 2498,
	"TaxCollectorHat": 3242,
	"TheBrideHat": 3478,
	"EngineeringHelmet": 3627,
	"PartyHat": 3732,
	"FlowerBoyHat": 3733,
	"GolfHat": 4135,
	"ChefHat": 4555,
	"UnicornHornHat": 4563,
	"SuperHeroMask": 4652,
	"UndertakerHat": 4685,
	"FuneralHat": 4704,
	"VictorianGothHat": 4708,
	"DrManFlyMask": 4738,
	"ButcherMask": 4740,
	"MushroomHat": 4779,
	"BadgersHat": 5004,
	"WeldingMask": 5596,
}

const RECIPES := [
	{"result": "SuperHeroMask", "amount": 1, "ingredients": [["Silk", 20], ["GreenThread", 3]]},
	{"result": "WeldingMask", "amount": 1, "ingredients": [["IronBar", 10], ["MythrilBar", 5]]},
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


func test_vanity_outfit3_items_and_recipes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for item_id in ITEMS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ITEMS[item_id]))).override_failure_message(
			"Missing icon for " + str(item_id)).is_true()
		var name_key := "Items.ItemName." + str(item_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing vanilla item name for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered vanity item missing from inventory: " + str(item_id)).is_equal(1)
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var expected_amount := int(recipe["amount"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(expected_amount)
		for entry in ingredients:
			assert_int(int(player.CountInventoryItem(str(entry[0])))).override_failure_message(
				result_id + " should consume " + str(entry[0])).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var qty := int(entry[1]) - (1 if idx == ingredients.size() - 1 else 0)
			if qty > 0: player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
