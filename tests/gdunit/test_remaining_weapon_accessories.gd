extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Hammush": 787,
	"TheUndertaker": 800,
	"Umbrella": 946,
	"RottenEgg": 1809,
	"StarAnise": 1913,
	"DyeTradersScimitar": 3349,
	"TaxCollectorsStickOfDoom": 3351,
	"StylistKilLaKillScissorsIWish": 3352,
	"AleThrowingGlove": 3821,
	"WebSlinger": 939,
	"Terragrim": 4144,
	"ZapinatorGray": 4347,
	"ZapinatorOrange": 4348,
	"Gladius": 4463,
	"TragicUmbrella": 4707,
	"CombatWrench": 4818,
	"PrettyMirror": 5577,
	"AcornSlingshot": 5629,
	"TrueCopperShortsword": 5669,
	"HolyWater": 422,
	"UnholyWater": 423,
	"BloodWater": 3477,
	"WhiteString": 3306,
	"RedString": 3293,
	"OrangeString": 3294,
	"YellowString": 3295,
	"LimeString": 3296,
	"GreenString": 3297,
	"TealString": 3298,
	"CyanString": 3299,
	"SkyBlueString": 3300,
	"BlueString": 3301,
	"PurpleString": 3302,
	"VioletString": 3303,
	"PinkString": 3304,
	"BlackString": 3308,
	"TsunamiInABottle": 3201,
	"SharkronBalloon": 3241,
	"BalloonHorseshoeFart": 3250,
	"BalloonHorseshoeHoney": 3251,
	"BalloonHorseshoeSharkron": 3252,
	"VortexMonolith": 3536,
	"NebulaMonolith": 3537,
	"StardustMonolith": 3538,
	"SolarMonolith": 3539,
	"VoidMonolith": 4318,
}

const RECIPES := [
	{"result": "HolyWater", "amount": 10, "ingredients": [["BottledWater", 10], ["PixieDust", 2], ["HallowedSeeds", 1]]},
	{"result": "UnholyWater", "amount": 10, "ingredients": [["BottledWater", 10], ["EbonsandBlock", 1], ["CorruptSeeds", 1]]},
	{"result": "BloodWater", "amount": 10, "ingredients": [["BottledWater", 10], ["CrimsandBlock", 1], ["CrimsonSeeds", 1]]},
	{"result": "WhiteString", "amount": 1, "ingredients": [["Cobweb", 30]]},
	{"result": "RedString", "amount": 1, "ingredients": [["WhiteString", 1], ["RedDye", 1]]},
	{"result": "OrangeString", "amount": 1, "ingredients": [["WhiteString", 1], ["OrangeDye", 1]]},
	{"result": "YellowString", "amount": 1, "ingredients": [["WhiteString", 1], ["YellowDye", 1]]},
	{"result": "LimeString", "amount": 1, "ingredients": [["WhiteString", 1], ["LimeDye", 1]]},
	{"result": "GreenString", "amount": 1, "ingredients": [["WhiteString", 1], ["GreenDye", 1]]},
	{"result": "TealString", "amount": 1, "ingredients": [["WhiteString", 1], ["TealDye", 1]]},
	{"result": "CyanString", "amount": 1, "ingredients": [["WhiteString", 1], ["CyanDye", 1]]},
	{"result": "SkyBlueString", "amount": 1, "ingredients": [["WhiteString", 1], ["SkyBlueDye", 1]]},
	{"result": "BlueString", "amount": 1, "ingredients": [["WhiteString", 1], ["BlueDye", 1]]},
	{"result": "PurpleString", "amount": 1, "ingredients": [["WhiteString", 1], ["PurpleDye", 1]]},
	{"result": "VioletString", "amount": 1, "ingredients": [["WhiteString", 1], ["VioletDye", 1]]},
	{"result": "PinkString", "amount": 1, "ingredients": [["WhiteString", 1], ["PinkDye", 1]]},
	{"result": "BlackString", "amount": 1, "ingredients": [["WhiteString", 1], ["BlackDye", 1]]},
	{"result": "SharkronBalloon", "amount": 1, "ingredients": [["TsunamiInABottle", 1], ["BalloonPufferfish", 1]]},
	{"result": "BalloonHorseshoeFart", "amount": 1, "ingredients": [["FartInABalloon", 1], ["LuckyHorseshoe", 1]]},
	{"result": "BalloonHorseshoeHoney", "amount": 1, "ingredients": [["HoneyBalloon", 1], ["LuckyHorseshoe", 1]]},
	{"result": "BalloonHorseshoeSharkron", "amount": 1, "ingredients": [["SharkronBalloon", 1], ["LuckyHorseshoe", 1]]},
	{"result": "VortexMonolith", "amount": 1, "ingredients": [["FragmentVortex", 15]]},
	{"result": "NebulaMonolith", "amount": 1, "ingredients": [["FragmentNebula", 15]]},
	{"result": "StardustMonolith", "amount": 1, "ingredients": [["FragmentStardust", 15]]},
	{"result": "SolarMonolith", "amount": 1, "ingredients": [["FragmentSolar", 15]]},
	{"result": "VoidMonolith", "amount": 1, "ingredients": [["LunarOre", 25]]},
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


func test_remaining_weapon_accessory_items_and_recipes() -> void:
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
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var expected_amount := int(recipe["amount"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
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
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
