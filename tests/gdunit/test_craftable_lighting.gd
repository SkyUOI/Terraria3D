extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Candle": 105,
	"CopperChandelier": 106,
	"SilverChandelier": 107,
	"GoldChandelier": 108,
	"WaterCandle": 148,
	"TikiTorch": 342,
	"ChineseLantern": 344,
	"SkullLantern": 347,
	"TinChandelier": 710,
	"TungstenChandelier": 711,
	"PlatinumChandelier": 712,
	"PlatinumCandle": 713,
	"HangingJackOLantern": 1808,
	"JackOLantern": 1813,
	"HeartLantern": 1859,
	"HoneyLantern": 2035,
	"EbonwoodChandelier": 2056,
	"FleshChandelier": 2057,
	"HoneyChandelier": 2058,
	"PearlwoodChandelier": 2061,
	"LihzahrdChandelier": 2062,
	"SpookyChandelier": 2064,
	"GlassChandelier": 2065,
	"FleshLamp": 2084,
	"SpookyLamp": 2091,
	"LivingWoodLamp": 2131,
	"PalmWoodCandle": 2523,
	"PalmWoodChandelier": 2525,
	"PalmWoodLantern": 2530,
	"PalmWoodLamp": 2533,
	"MushroomCandle": 2542,
	"MushroomChandelier": 2543,
	"MushroomLantern": 2546,
	"MushroomLamp": 2547,
	"BorealWoodCandle": 2556,
	"BorealWoodChandelier": 2558,
	"BorealWoodLamp": 2563,
	"BorealWoodLantern": 2564,
	"SlimeCandle": 2571,
	"SlimeChandelier": 2573,
	"SlimeLamp": 2578,
	"SlimeLantern": 2579,
	"PumpkinLantern": 2641,
	"SteampunkChandelier": 2655,
	"PumpkinCandelabra": 2668,
	"MartianChandelier": 2813,
	"MartianHoverCandle": 2818,
	"MartianLantern": 2820,
	"MartianTableLamp": 2825,
	"PeaceCandle": 3117,
	"MeteoriteLamp": 3135,
	"MarbleLamp": 3136,
	"GraniteLamp": 3137,
	"MeteoriteLantern": 3138,
	"MarbleLantern": 3139,
	"GraniteLantern": 3140,
	"MeteoriteCandle": 3171,
	"MarbleCandle": 3172,
	"GraniteCandle": 3173,
	"MeteoriteChandelier": 3177,
	"MarbleChandelier": 3178,
	"GraniteChandelier": 3179,
	"CrystalCandle": 3890,
	"CrystalLantern": 3891,
	"CrystalLamp": 3892,
	"CrystalChandelier": 3894,
	"SpiderCandle": 3936,
	"SpiderChandelier": 3938,
	"SpiderLamp": 3942,
	"SpiderLantern": 3943,
	"AshWoodCandle": 5195,
	"AshWoodChandelier": 5197,
	"AshWoodLamp": 5201,
	"AshWoodLantern": 5202,
	"ShadowCandle": 5322,
}

const RECIPES := [
	{"result": "Candle", "amount": 1, "ingredients": [["GoldBar", 1], ["Torch", 1]]},
	{"result": "CopperChandelier", "amount": 1, "ingredients": [["CopperBar", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "SilverChandelier", "amount": 1, "ingredients": [["SilverBar", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "GoldChandelier", "amount": 1, "ingredients": [["GoldBar", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "WaterCandle", "amount": 1, "ingredients": [["Candle", 1]]},
	{"result": "TikiTorch", "amount": 1, "ingredients": [["Torch", 1], ["Wood", 3]]},
	{"result": "ChineseLantern", "amount": 1, "ingredients": [["Silk", 5], ["Torch", 1]]},
	{"result": "SkullLantern", "amount": 1, "ingredients": [["Bone", 10], ["Torch", 1]]},
	{"result": "TinChandelier", "amount": 1, "ingredients": [["TinBar", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "TungstenChandelier", "amount": 1, "ingredients": [["TungstenBar", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "PlatinumChandelier", "amount": 1, "ingredients": [["PlatinumBar", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "PlatinumCandle", "amount": 1, "ingredients": [["PlatinumBar", 1], ["Torch", 1]]},
	{"result": "HangingJackOLantern", "amount": 1, "ingredients": [["Pumpkin", 4], ["Torch", 1]]},
	{"result": "JackOLantern", "amount": 1, "ingredients": [["Pumpkin", 6], ["Torch", 1]]},
	{"result": "HeartLantern", "amount": 1, "ingredients": [["LifeCrystal", 1], ["Chain", 4]]},
	{"result": "HoneyLantern", "amount": 1, "ingredients": [["HoneyBlock", 6], ["Torch", 1]]},
	{"result": "EbonwoodChandelier", "amount": 1, "ingredients": [["Ebonwood", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "FleshChandelier", "amount": 1, "ingredients": [["FleshBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "HoneyChandelier", "amount": 1, "ingredients": [["HoneyBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "PearlwoodChandelier", "amount": 1, "ingredients": [["Pearlwood", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "LihzahrdChandelier", "amount": 1, "ingredients": [["LihzahrdBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "SpookyChandelier", "amount": 1, "ingredients": [["SpookyWood", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "GlassChandelier", "amount": 1, "ingredients": [["Glass", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "FleshLamp", "amount": 1, "ingredients": [["Torch", 1], ["FleshBlock", 3]]},
	{"result": "SpookyLamp", "amount": 1, "ingredients": [["Torch", 1], ["SpookyWood", 3]]},
	{"result": "LivingWoodLamp", "amount": 1, "ingredients": [["Torch", 1], ["Wood", 3]]},
	{"result": "PalmWoodCandle", "amount": 1, "ingredients": [["PalmWood", 4], ["Torch", 1]]},
	{"result": "PalmWoodChandelier", "amount": 1, "ingredients": [["PalmWood", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "PalmWoodLantern", "amount": 1, "ingredients": [["PalmWood", 6], ["Torch", 1]]},
	{"result": "PalmWoodLamp", "amount": 1, "ingredients": [["Torch", 1], ["PalmWood", 3]]},
	{"result": "MushroomCandle", "amount": 1, "ingredients": [["GlowingMushroom", 4], ["Torch", 1]]},
	{"result": "MushroomChandelier", "amount": 1, "ingredients": [["GlowingMushroom", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "MushroomLantern", "amount": 1, "ingredients": [["GlowingMushroom", 6], ["Torch", 1]]},
	{"result": "MushroomLamp", "amount": 1, "ingredients": [["Torch", 1], ["GlowingMushroom", 3]]},
	{"result": "BorealWoodCandle", "amount": 1, "ingredients": [["BorealWood", 4], ["IceTorch", 1]]},
	{"result": "BorealWoodChandelier", "amount": 1, "ingredients": [["BorealWood", 4], ["IceTorch", 4], ["Chain", 1]]},
	{"result": "BorealWoodLamp", "amount": 1, "ingredients": [["IceTorch", 1], ["BorealWood", 3]]},
	{"result": "BorealWoodLantern", "amount": 1, "ingredients": [["BorealWood", 6], ["IceTorch", 1]]},
	{"result": "SlimeCandle", "amount": 1, "ingredients": [["SlimeBlock", 4], ["Torch", 1]]},
	{"result": "SlimeChandelier", "amount": 1, "ingredients": [["SlimeBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "SlimeLamp", "amount": 1, "ingredients": [["Torch", 1], ["SlimeBlock", 3]]},
	{"result": "SlimeLantern", "amount": 1, "ingredients": [["SlimeBlock", 6], ["Torch", 1]]},
	{"result": "PumpkinLantern", "amount": 1, "ingredients": [["Pumpkin", 6], ["Torch", 1]]},
	{"result": "SteampunkChandelier", "amount": 1, "ingredients": [["Cog", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "PumpkinCandelabra", "amount": 1, "ingredients": [["Pumpkin", 5], ["Torch", 3]]},
	{"result": "MartianChandelier", "amount": 1, "ingredients": [["MartianConduitPlating", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "MartianHoverCandle", "amount": 1, "ingredients": [["MartianConduitPlating", 4], ["Torch", 1]]},
	{"result": "MartianLantern", "amount": 1, "ingredients": [["MartianConduitPlating", 6], ["Torch", 1]]},
	{"result": "MartianTableLamp", "amount": 1, "ingredients": [["MartianConduitPlating", 5], ["Torch", 3]]},
	{"result": "PeaceCandle", "amount": 1, "ingredients": [["GoldBar", 2], ["PinkTorch", 1]]},
	{"result": "MeteoriteLamp", "amount": 1, "ingredients": [["Torch", 1], ["MeteoriteBrick", 3]]},
	{"result": "MarbleLamp", "amount": 1, "ingredients": [["Torch", 1], ["MarbleBlock", 3]]},
	{"result": "GraniteLamp", "amount": 1, "ingredients": [["Torch", 1], ["GraniteBlock", 3]]},
	{"result": "MeteoriteLantern", "amount": 1, "ingredients": [["MeteoriteBrick", 6], ["Torch", 1]]},
	{"result": "MarbleLantern", "amount": 1, "ingredients": [["MarbleBlock", 6], ["Torch", 1]]},
	{"result": "GraniteLantern", "amount": 1, "ingredients": [["GraniteBlock", 6], ["Torch", 1]]},
	{"result": "MeteoriteCandle", "amount": 1, "ingredients": [["MeteoriteBrick", 4], ["Torch", 1]]},
	{"result": "MarbleCandle", "amount": 1, "ingredients": [["MarbleBlock", 4], ["Torch", 1]]},
	{"result": "GraniteCandle", "amount": 1, "ingredients": [["GraniteBlock", 4], ["Torch", 1]]},
	{"result": "MeteoriteChandelier", "amount": 1, "ingredients": [["MeteoriteBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "MarbleChandelier", "amount": 1, "ingredients": [["MarbleBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "GraniteChandelier", "amount": 1, "ingredients": [["GraniteBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "CrystalCandle", "amount": 1, "ingredients": [["CrystalBlock", 8], ["Torch", 1]]},
	{"result": "CrystalLantern", "amount": 1, "ingredients": [["CrystalBlock", 15], ["Torch", 1]]},
	{"result": "CrystalLamp", "amount": 1, "ingredients": [["Torch", 1], ["CrystalBlock", 6]]},
	{"result": "CrystalChandelier", "amount": 1, "ingredients": [["CrystalBlock", 10], ["Torch", 4], ["Chain", 1]]},
	{"result": "SpiderCandle", "amount": 1, "ingredients": [["SpiderBlock", 4], ["Torch", 1]]},
	{"result": "SpiderChandelier", "amount": 1, "ingredients": [["SpiderBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "SpiderLamp", "amount": 1, "ingredients": [["Torch", 1], ["SpiderBlock", 3]]},
	{"result": "SpiderLantern", "amount": 1, "ingredients": [["SpiderBlock", 6], ["Torch", 1]]},
	{"result": "AshWoodCandle", "amount": 1, "ingredients": [["AshWood", 4], ["Torch", 1]]},
	{"result": "AshWoodChandelier", "amount": 1, "ingredients": [["AshWood", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "AshWoodLamp", "amount": 1, "ingredients": [["Torch", 1], ["AshWood", 3]]},
	{"result": "AshWoodLantern", "amount": 1, "ingredients": [["AshWood", 6], ["Torch", 1]]},
	{"result": "ShadowCandle", "amount": 1, "ingredients": [["DemoniteBar", 3], ["Torch", 1]]},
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


func test_craftable_lighting_items_and_recipes() -> void:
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
