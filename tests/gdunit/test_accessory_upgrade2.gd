extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"HighTestFishingLine": 2373,
	"AnglerEarring": 2374,
	"TackleBox": 2375,
	"LavaFishingHook": 4881,
	"BlackBelt": 963,
	"Tabi": 977,
	"YoYoGlove": 3334,
	"StrungCounterweight": 5547,
	"MagicString": 5540,
	"BrickLayer": 2214,
	"ExtendoGrip": 2215,
	"PaintSprayer": 2216,
	"PortableCementMixer": 2217,
	"TreasureMagnet": 5010,
	"PortableStool": 4341,
	"AncientChisel": 4056,
	"FishermansGuide": 3120,
	"WeatherRadio": 3037,
	"Sextant": 3096,
	"SharkToothNecklace": 3212,
	"MobiusStrip": 6158,
	"SharpBarb": 6160,
	"PoisonBarb": 6165,
	"TimerCrit": 6170,
	"FlyingCarpet": 934,
	"HandWarmer": 1921,
	"AnglerTackleBag": 3721,
	"LavaproofTackleBag": 5064,
	"MasterNinjaGear": 984,
	"YoyoBag": 3366,
	"MagicYoyoBag": 5541,
	"ArchitectGizmoPack": 3061,
	"HandOfCreation": 5126,
	"FishFinder": 3036,
	"StingerNecklace": 4007,
	"OuroborosRing": 6162,
	"SweetBarb": 6184,
	"CatalystBand": 6185,
	"MysticArtsSash": 6189,
}

const RECIPES := [
	{"result": "AnglerTackleBag", "amount": 1, "ingredients": [["HighTestFishingLine", 1], ["TackleBox", 1], ["AnglerEarring", 1]]},
	{"result": "LavaproofTackleBag", "amount": 1, "ingredients": [["AnglerTackleBag", 1], ["LavaFishingHook", 1]]},
	{"result": "MasterNinjaGear", "amount": 1, "ingredients": [["TigerClimbingGear", 1], ["Tabi", 1], ["BlackBelt", 1]]},
	{"result": "YoyoBag", "amount": 1, "ingredients": [["YoYoGlove", 1], ["StrungCounterweight", 1]]},
	{"result": "MagicYoyoBag", "amount": 1, "ingredients": [["MagicString", 1], ["YoyoBag", 1]]},
	{"result": "ArchitectGizmoPack", "amount": 1, "ingredients": [["BrickLayer", 1], ["ExtendoGrip", 1], ["PaintSprayer", 1], ["PortableCementMixer", 1]]},
	{"result": "HandOfCreation", "amount": 1, "ingredients": [["ArchitectGizmoPack", 1], ["AncientChisel", 1], ["TreasureMagnet", 1], ["PortableStool", 1]]},
	{"result": "FishFinder", "amount": 1, "ingredients": [["FishermansGuide", 1], ["WeatherRadio", 1], ["Sextant", 1]]},
	{"result": "StingerNecklace", "amount": 1, "ingredients": [["SharkToothNecklace", 1], ["HoneyComb", 1]]},
	{"result": "OuroborosRing", "amount": 1, "ingredients": [["SnakeBand", 1], ["MobiusStrip", 1]]},
	{"result": "SweetBarb", "amount": 1, "ingredients": [["PoisonBarb", 1], ["HoneyComb", 1]]},
	{"result": "CatalystBand", "amount": 1, "ingredients": [["PoisonBarb", 1], ["PhilosophersStone", 1]]},
	{"result": "MysticArtsSash", "amount": 1, "ingredients": [["ManaRegenerationBand", 1], ["BlackBelt", 1]]},
]

const SECOND_WAVE := [
	{"result": "LavaproofTackleBag", "ingredients": [["AnglerTackleBag", 1], ["LavaFishingHook", 1]]},
	{"result": "MagicYoyoBag", "ingredients": [["MagicString", 1], ["YoyoBag", 1]]},
	{"result": "HandOfCreation", "ingredients": [["ArchitectGizmoPack", 1], ["AncientChisel", 1], ["TreasureMagnet", 1], ["PortableStool", 1]]},
	{"result": "CatalystBand", "ingredients": [["PoisonBarb", 1], ["PhilosophersStone", 1]]},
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


func test_accessory_upgrade2_items_recipes_and_equip() -> void:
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
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).is_equal(1)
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
	for recipe in SECOND_WAVE:
		player.ClearMainInventory()
		for entry in recipe["ingredients"]:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(str(recipe["result"]))).override_failure_message(
			str(recipe["result"]) + " secondary craft").is_true()
		assert_int(int(player.CountInventoryItem(str(recipe["result"])))).is_equal(1)
	for acc in ["AnglerTackleBag", "MasterNinjaGear", "YoyoBag", "ArchitectGizmoPack", "HandOfCreation", "FishFinder", "MysticArtsSash", "OuroborosRing", "StingerNecklace"]:
		player.ClearMainInventory()
		player.GiveItem(str(acc), 1)
		assert_bool(player.EquipAccessory(str(acc))).override_failure_message(
			str(acc) + " should equip as accessory").is_true()
		player.SpecialEquip.ClearAccessoriesForTest()
	await Helper.dispose_world(self, world)


const LARGE_GEMS := {
	"LargeAmethyst": 1522, "LargeTopaz": 1523, "LargeSapphire": 1524,
	"LargeEmerald": 1525, "LargeRuby": 1526, "LargeDiamond": 1527,
	"LargeAmber": 3643,
}
const LARGE_GEM_RECIPES := [
	{"result": "LargeAmethyst", "ingredient": "Amethyst"},
	{"result": "LargeTopaz", "ingredient": "Topaz"},
	{"result": "LargeSapphire", "ingredient": "Sapphire"},
	{"result": "LargeEmerald", "ingredient": "Emerald"},
	{"result": "LargeRuby", "ingredient": "Ruby"},
	{"result": "LargeDiamond", "ingredient": "Diamond"},
	{"result": "LargeAmber", "ingredient": "Amber"},
]


func test_large_gem_items_and_recipes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for item_id in LARGE_GEMS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(LARGE_GEMS[item_id]))).override_failure_message(
			"Missing icon for " + str(item_id)).is_true()
		var name_key := "Items.ItemName." + str(item_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing vanilla item name for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)
	for recipe in LARGE_GEM_RECIPES:
		var result_id := str(recipe["result"])
		var ing := str(recipe["ingredient"])
		player.ClearMainInventory()
		player.GiveItem(ing, 15)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).is_equal(1)
		assert_int(int(player.CountInventoryItem(ing))).is_equal(0)
		player.ClearMainInventory()
		player.GiveItem(ing, 14)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
