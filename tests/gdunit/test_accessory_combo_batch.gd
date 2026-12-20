extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"SilverWatch": 16,
	"GoldWatch": 17,
	"TinWatch": 707,
	"TungstenWatch": 708,
	"PlatinumWatch": 709,
	"GPS": 395,
	"WingsSolar": 3468,
	"WingsVortex": 3469,
	"WingsNebula": 3470,
	"WingsStardust": 3471,
	"Magiluminescence": 5107,
	"JellyfishDivingGear": 1860,
	"ArcticDivingGear": 1861,
	"FartInABalloon": 1863,
	"BlueHorseshoeBalloon": 1250,
	"WhiteHorseshoeBalloon": 1251,
	"YellowHorseshoeBalloon": 1252,
	"HorseshoeBundle": 5331,
	"MagicCuffs": 1595,
	"CoinRing": 3034,
	"GreedyRing": 3035,
	"StarCloak": 532,
	"CrossNecklace": 554,
	"PhilosophersStone": 535,
	"CharmofMyths": 860,
	"StarVeil": 862,
	"BeeCloak": 1247,
	"PanicNecklace": 1290,
	"SweetheartNecklace": 1578,
	"HarpyCharm": 6166,
	"Pyroclast": 6178,
	"ArmletOfRuin": 6179,
	"WickedClaws": 6182,
	"TwilightGrasp": 6163,
	"CrossedHeartNecklace": 6187,
	"DruidicSerpentCloak": 6186,
	"SeraphNecklace": 6180,
	"PhoenixQuiver": 6181,
	"ArcaneFlower": 3991,
	"MoltenCharm": 4038,
	"CelestialMagnet": 2219,
	"CelestialEmblem": 2220,
	"CelestialCuffs": 2221,
}

const RECIPES := [
	{"result": "SilverWatch", "amount": 1, "ingredients": [["SilverBar", 10], ["Chain", 1]]},
	{"result": "GoldWatch", "amount": 1, "ingredients": [["GoldBar", 10], ["Chain", 1]]},
	{"result": "TinWatch", "amount": 1, "ingredients": [["TinBar", 10], ["Chain", 1]]},
	{"result": "TungstenWatch", "amount": 1, "ingredients": [["TungstenBar", 10], ["Chain", 1]]},
	{"result": "PlatinumWatch", "amount": 1, "ingredients": [["PlatinumBar", 10], ["Chain", 1]]},
	{"result": "GPS", "amount": 1, "ingredients": [["GoldWatch", 1], ["DepthMeter", 1], ["Compass", 1]]},
	{"result": "WingsSolar", "amount": 1, "ingredients": [["FragmentSolar", 14], ["LunarBar", 10]]},
	{"result": "WingsVortex", "amount": 1, "ingredients": [["FragmentVortex", 14], ["LunarBar", 10]]},
	{"result": "WingsNebula", "amount": 1, "ingredients": [["FragmentNebula", 14], ["LunarBar", 10]]},
	{"result": "WingsStardust", "amount": 1, "ingredients": [["FragmentStardust", 14], ["LunarBar", 10]]},
	{"result": "Magiluminescence", "amount": 1, "ingredients": [["DemoniteBar", 12], ["Topaz", 5]]},
	{"result": "JellyfishDivingGear", "amount": 1, "ingredients": [["DivingGear", 1], ["JellyfishNecklace", 1]]},
	{"result": "ArcticDivingGear", "amount": 1, "ingredients": [["JellyfishDivingGear", 1], ["IceSkates", 1]]},
	{"result": "FartInABalloon", "amount": 1, "ingredients": [["FartinaJar", 1], ["ShinyRedBalloon", 1]]},
	{"result": "BlueHorseshoeBalloon", "amount": 1, "ingredients": [["CloudinaBalloon", 1], ["LuckyHorseshoe", 1]]},
	{"result": "WhiteHorseshoeBalloon", "amount": 1, "ingredients": [["BlizzardinaBalloon", 1], ["LuckyHorseshoe", 1]]},
	{"result": "YellowHorseshoeBalloon", "amount": 1, "ingredients": [["SandstorminaBalloon", 1], ["LuckyHorseshoe", 1]]},
	{"result": "HorseshoeBundle", "amount": 1, "ingredients": [["BundleofBalloons", 1], ["LuckyHorseshoe", 1]]},
	{"result": "MagicCuffs", "amount": 1, "ingredients": [["BandofStarpower", 1], ["Shackle", 1]]},
	{"result": "CoinRing", "amount": 1, "ingredients": [["GoldRing", 1], ["LuckyCoin", 1]]},
	{"result": "GreedyRing", "amount": 1, "ingredients": [["CoinRing", 1], ["DiscountCard", 1]]},
	{"result": "CharmofMyths", "amount": 1, "ingredients": [["BandOfRegeneration", 1], ["PhilosophersStone", 1]]},
	{"result": "StarVeil", "amount": 1, "ingredients": [["StarCloak", 1], ["CrossNecklace", 1]]},
	{"result": "BeeCloak", "amount": 1, "ingredients": [["HoneyComb", 1], ["StarCloak", 1]]},
	{"result": "SweetheartNecklace", "amount": 1, "ingredients": [["HoneyComb", 1], ["PanicNecklace", 1]]},
	{"result": "HarpyCharm", "amount": 1, "ingredients": [["Amber", 3], ["Feather", 7], ["SilverBar", 5]]},
	{"result": "Pyroclast", "amount": 1, "ingredients": [["SnappingStone", 1], ["MagmaStone", 1]]},
	{"result": "ArmletOfRuin", "amount": 1, "ingredients": [["SnappingStone", 1], ["WickedArmlet", 1]]},
	{"result": "WickedClaws", "amount": 1, "ingredients": [["WickedArmlet", 1], ["FeralClaws", 1]]},
	{"result": "TwilightGrasp", "amount": 1, "ingredients": [["SilverBracer", 1], ["WickedArmlet", 1]]},
	{"result": "CrossedHeartNecklace", "amount": 1, "ingredients": [["PanicNecklace", 1], ["CrossNecklace", 1]]},
	{"result": "DruidicSerpentCloak", "amount": 1, "ingredients": [["SnakeBand", 1], ["StarCloak", 1]]},
	{"result": "SeraphNecklace", "amount": 1, "ingredients": [["HarpyCharm", 1], ["CrossNecklace", 1]]},
	{"result": "PhoenixQuiver", "amount": 1, "ingredients": [["HarpyCharm", 1], ["MoltenQuiver", 1]]},
	{"result": "ArcaneFlower", "amount": 1, "ingredients": [["ManaFlower", 1], ["PutridScent", 1]]},
	{"result": "MoltenCharm", "amount": 1, "ingredients": [["LavaCharm", 1], ["ObsidianSkull", 1]]},
	{"result": "CelestialEmblem", "amount": 1, "ingredients": [["CelestialMagnet", 1], ["AvengerEmblem", 1]]},
	{"result": "CelestialCuffs", "amount": 1, "ingredients": [["CelestialMagnet", 1], ["MagicCuffs", 1]]},
]

const SECOND_WAVE_RECIPES := [
	{"result": "GreedyRing", "ingredients": [["CoinRing", 1], ["DiscountCard", 1]]},
	{"result": "ArcticDivingGear", "ingredients": [["JellyfishDivingGear", 1], ["IceSkates", 1]]},
	{"result": "SeraphNecklace", "ingredients": [["HarpyCharm", 1], ["CrossNecklace", 1]]},
	{"result": "PhoenixQuiver", "ingredients": [["HarpyCharm", 1], ["MoltenQuiver", 1]]},
	{"result": "CelestialCuffs", "ingredients": [["CelestialMagnet", 1], ["MagicCuffs", 1]]},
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


func test_accessory_combo_items_recipes_equipment_and_stats() -> void:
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
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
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
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	for recipe in SECOND_WAVE_RECIPES:
		var result2 := str(recipe["result"])
		player.ClearMainInventory()
		for entry in recipe["ingredients"]:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result2)).override_failure_message(
			result2 + " second-wave recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result2))).is_equal(1)

	# Equipment stats: Magic Cuffs / Celestial Cuffs +2 defense, Charm of Myths +2 life regen.
	player.ClearMainInventory()
	player.GiveItem("MagicCuffs", 1)
	var base_defense := int(player.EffectiveDefense)
	assert_bool(player.EquipAccessory("MagicCuffs")).override_failure_message("MagicCuffs equip").is_true()
	assert_int(int(player.EffectiveDefense)).override_failure_message("MagicCuffs defense").is_equal(base_defense + 2)
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()
	player.GiveItem("CharmofMyths", 1)
	assert_bool(player.EquipAccessory("CharmofMyths")).override_failure_message("CharmofMyths equip").is_true()
	player.SpecialEquip.ClearAccessoriesForTest()
	var wings := ["WingsSolar", "WingsVortex", "WingsNebula", "WingsStardust", "GPS", "SilverWatch", "HarpyCharm", "DruidicSerpentCloak"]
	for item_id in wings:
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			str(item_id) + " should equip as accessory").is_true()
		player.SpecialEquip.ClearAccessoriesForTest()
	await Helper.dispose_world(self, world)
