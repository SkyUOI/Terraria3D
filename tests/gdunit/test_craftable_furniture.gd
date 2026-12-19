extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"BorealWoodTable": 677,
	"BoneChair": 808,
	"LivingWoodTable": 829,
	"BorealWoodSofa": 858,
	"GlassChair": 1703,
	"HoneyChair": 1707,
	"SteampunkChair": 1708,
	"GlassTable": 1713,
	"BanquetTable": 1714,
	"HoneyTable": 1717,
	"SteampunkTable": 1718,
	"GlassBed": 1719,
	"HoneyBed": 1721,
	"SteampunkBed": 1722,
	"PumpkinChair": 1792,
	"PumpkinTable": 1794,
	"SpookyChair": 1814,
	"SpookyTable": 1816,
	"CactusBed": 2066,
	"FleshBed": 2067,
	"FrozenBed": 2068,
	"LihzahrdBed": 2069,
	"SkywareBed": 2070,
	"SpookyBed": 2071,
	"GlassBathtub": 2075,
	"LivingWoodBathtub": 2126,
	"BoneBathtub": 2128,
	"LivingWoodBed": 2139,
	"BoneBed": 2140,
	"HeavyWorkBench": 2172,
	"GlassClock": 2239,
	"FrozenTable": 2248,
	"FrozenChair": 2288,
	"PalmWoodBathtub": 2519,
	"PalmWoodBed": 2520,
	"PalmWoodChair": 2524,
	"PalmWoodSofa": 2527,
	"PalmWoodDresser": 2529,
	"PalmWoodTable": 2532,
	"MushroomBathtub": 2537,
	"MushroomBed": 2538,
	"MushroomDresser": 2545,
	"MushroomTable": 2550,
	"BorealWoodBathtub": 2552,
	"BorealWoodBed": 2553,
	"BorealWoodChair": 2557,
	"BorealWoodDresser": 2562,
	"SlimeBathtub": 2567,
	"SlimeBed": 2568,
	"SlimeChair": 2572,
	"SlimeDresser": 2577,
	"SlimeSofa": 2582,
	"SlimeTable": 2583,
	"EbonwoodClock": 2593,
	"FleshSofa": 2634,
	"FrozenSofa": 2635,
	"LivingWoodSofa": 2636,
	"PumpkinDresser": 2637,
	"SteampunkDresser": 2638,
	"GlassDresser": 2639,
	"FleshDresser": 2640,
	"PumpkinBathtub": 2661,
	"PumpkinBed": 2669,
	"CactusTable": 2743,
	"MartianBathtub": 2810,
	"MartianBed": 2811,
	"MartianHoverChair": 2812,
	"MartianDresser": 2816,
	"MartianSofa": 2823,
	"MartianTable": 2824,
	"GlassSink": 2842,
	"SteampunkSink": 2845,
	"GraniteClock": 3128,
	"MeteoriteDresser": 3132,
	"MarbleDresser": 3133,
	"GraniteDresser": 3134,
	"MeteoriteSofa": 3150,
	"MarbleSofa": 3151,
	"GraniteSofa": 3152,
	"MeteoriteTable": 3153,
	"MarbleTable": 3154,
	"GraniteTable": 3155,
	"MeteoriteBathtub": 3159,
	"MarbleBathtub": 3160,
	"GraniteBathtub": 3161,
	"MeteoriteBed": 3162,
	"MarbleBed": 3163,
	"GraniteBed": 3164,
	"MeteoriteChair": 3174,
	"MarbleChair": 3175,
	"GraniteChair": 3176,
	"CrystalBed": 3897,
	"FrozenDresser": 3913,
	"LivingWoodDresser": 3914,
	"SpiderBathtub": 3931,
	"SpiderBed": 3932,
	"SpiderDresser": 3934,
	"SpiderChair": 3937,
	"SpiderSofa": 3947,
	"SpiderTable": 3948,
	"PicnicTable": 4064,
	"AshWoodBathtub": 5190,
	"AshWoodBed": 5191,
	"AshWoodDresser": 5193,
	"AshWoodChair": 5196,
	"AshWoodSofa": 5206,
	"AshWoodTable": 5207,
}

const RECIPES := [
	{"result": "BorealWoodTable", "amount": 1, "ingredients": [["BorealWood", 8]]},
	{"result": "BoneChair", "amount": 1, "ingredients": [["Bone", 4]]},
	{"result": "LivingWoodTable", "amount": 1, "ingredients": [["Wood", 8]]},
	{"result": "BorealWoodSofa", "amount": 1, "ingredients": [["BorealWood", 5], ["Silk", 2]]},
	{"result": "GlassChair", "amount": 1, "ingredients": [["Glass", 4]]},
	{"result": "HoneyChair", "amount": 1, "ingredients": [["HoneyBlock", 4]]},
	{"result": "SteampunkChair", "amount": 1, "ingredients": [["Cog", 4]]},
	{"result": "GlassTable", "amount": 1, "ingredients": [["Glass", 8]]},
	{"result": "BanquetTable", "amount": 1, "ingredients": [["Wood", 8]]},
	{"result": "HoneyTable", "amount": 1, "ingredients": [["HoneyBlock", 8]]},
	{"result": "SteampunkTable", "amount": 1, "ingredients": [["Cog", 8]]},
	{"result": "GlassBed", "amount": 1, "ingredients": [["Glass", 15], ["Silk", 5]]},
	{"result": "HoneyBed", "amount": 1, "ingredients": [["HoneyBlock", 15], ["Silk", 5]]},
	{"result": "SteampunkBed", "amount": 1, "ingredients": [["Cog", 15], ["Silk", 5]]},
	{"result": "PumpkinChair", "amount": 1, "ingredients": [["Pumpkin", 4]]},
	{"result": "PumpkinTable", "amount": 1, "ingredients": [["Pumpkin", 8]]},
	{"result": "SpookyChair", "amount": 1, "ingredients": [["SpookyWood", 4]]},
	{"result": "SpookyTable", "amount": 1, "ingredients": [["SpookyWood", 8]]},
	{"result": "CactusBed", "amount": 1, "ingredients": [["Cactus", 15], ["Silk", 5]]},
	{"result": "FleshBed", "amount": 1, "ingredients": [["FleshBlock", 15], ["Silk", 5]]},
	{"result": "FrozenBed", "amount": 1, "ingredients": [["IceBlock", 15], ["Silk", 5]]},
	{"result": "LihzahrdBed", "amount": 1, "ingredients": [["LihzahrdBrick", 15], ["Silk", 5]]},
	{"result": "SkywareBed", "amount": 1, "ingredients": [["SunplateBlock", 15], ["Silk", 5]]},
	{"result": "SpookyBed", "amount": 1, "ingredients": [["SpookyWood", 15], ["Silk", 5]]},
	{"result": "GlassBathtub", "amount": 1, "ingredients": [["Glass", 14]]},
	{"result": "LivingWoodBathtub", "amount": 1, "ingredients": [["Wood", 14]]},
	{"result": "BoneBathtub", "amount": 1, "ingredients": [["Bone", 14]]},
	{"result": "LivingWoodBed", "amount": 1, "ingredients": [["Wood", 15], ["Silk", 5]]},
	{"result": "BoneBed", "amount": 1, "ingredients": [["Bone", 15], ["Silk", 5]]},
	{"result": "HeavyWorkBench", "amount": 1, "ingredients": [["Wood", 12], ["IronBar", 8]]},
	{"result": "GlassClock", "amount": 1, "ingredients": [["IronBar", 3], ["Glass", 16]]},
	{"result": "FrozenTable", "amount": 1, "ingredients": [["IceBlock", 8]]},
	{"result": "FrozenChair", "amount": 1, "ingredients": [["IceBlock", 4]]},
	{"result": "PalmWoodBathtub", "amount": 1, "ingredients": [["PalmWood", 14]]},
	{"result": "PalmWoodBed", "amount": 1, "ingredients": [["PalmWood", 15], ["Silk", 5]]},
	{"result": "PalmWoodChair", "amount": 1, "ingredients": [["PalmWood", 4]]},
	{"result": "PalmWoodSofa", "amount": 1, "ingredients": [["PalmWood", 5], ["Silk", 2]]},
	{"result": "PalmWoodDresser", "amount": 1, "ingredients": [["PalmWood", 16]]},
	{"result": "PalmWoodTable", "amount": 1, "ingredients": [["PalmWood", 8]]},
	{"result": "MushroomBathtub", "amount": 1, "ingredients": [["GlowingMushroom", 14]]},
	{"result": "MushroomBed", "amount": 1, "ingredients": [["GlowingMushroom", 15], ["Silk", 5]]},
	{"result": "MushroomDresser", "amount": 1, "ingredients": [["GlowingMushroom", 16]]},
	{"result": "MushroomTable", "amount": 1, "ingredients": [["GlowingMushroom", 8]]},
	{"result": "BorealWoodBathtub", "amount": 1, "ingredients": [["BorealWood", 14]]},
	{"result": "BorealWoodBed", "amount": 1, "ingredients": [["BorealWood", 15], ["Silk", 5]]},
	{"result": "BorealWoodChair", "amount": 1, "ingredients": [["BorealWood", 4]]},
	{"result": "BorealWoodDresser", "amount": 1, "ingredients": [["BorealWood", 16]]},
	{"result": "SlimeBathtub", "amount": 1, "ingredients": [["SlimeBlock", 14]]},
	{"result": "SlimeBed", "amount": 1, "ingredients": [["SlimeBlock", 15], ["Silk", 5]]},
	{"result": "SlimeChair", "amount": 1, "ingredients": [["SlimeBlock", 4]]},
	{"result": "SlimeDresser", "amount": 1, "ingredients": [["SlimeBlock", 16]]},
	{"result": "SlimeSofa", "amount": 1, "ingredients": [["SlimeBlock", 5], ["Silk", 2]]},
	{"result": "SlimeTable", "amount": 1, "ingredients": [["SlimeBlock", 8]]},
	{"result": "EbonwoodClock", "amount": 1, "ingredients": [["IronBar", 3], ["Glass", 6], ["Ebonwood", 10]]},
	{"result": "FleshSofa", "amount": 1, "ingredients": [["FleshBlock", 5], ["Silk", 2]]},
	{"result": "FrozenSofa", "amount": 1, "ingredients": [["IceBlock", 5], ["Silk", 2]]},
	{"result": "LivingWoodSofa", "amount": 1, "ingredients": [["Wood", 5], ["Silk", 2]]},
	{"result": "PumpkinDresser", "amount": 1, "ingredients": [["Pumpkin", 16]]},
	{"result": "SteampunkDresser", "amount": 1, "ingredients": [["Cog", 16]]},
	{"result": "GlassDresser", "amount": 1, "ingredients": [["Glass", 16]]},
	{"result": "FleshDresser", "amount": 1, "ingredients": [["FleshBlock", 16]]},
	{"result": "PumpkinBathtub", "amount": 1, "ingredients": [["Pumpkin", 14]]},
	{"result": "PumpkinBed", "amount": 1, "ingredients": [["Pumpkin", 15], ["Silk", 5]]},
	{"result": "CactusTable", "amount": 1, "ingredients": [["Cactus", 8]]},
	{"result": "MartianBathtub", "amount": 1, "ingredients": [["MartianConduitPlating", 14]]},
	{"result": "MartianBed", "amount": 1, "ingredients": [["MartianConduitPlating", 15], ["Silk", 5]]},
	{"result": "MartianHoverChair", "amount": 1, "ingredients": [["MartianConduitPlating", 4]]},
	{"result": "MartianDresser", "amount": 1, "ingredients": [["MartianConduitPlating", 16]]},
	{"result": "MartianSofa", "amount": 1, "ingredients": [["MartianConduitPlating", 5], ["Silk", 2]]},
	{"result": "MartianTable", "amount": 1, "ingredients": [["MartianConduitPlating", 8]]},
	{"result": "GlassSink", "amount": 1, "ingredients": [["Glass", 6], ["WaterBucket", 1]]},
	{"result": "SteampunkSink", "amount": 1, "ingredients": [["Cog", 6], ["WaterBucket", 1]]},
	{"result": "GraniteClock", "amount": 1, "ingredients": [["IronBar", 3], ["Glass", 6], ["GraniteBlock", 10]]},
	{"result": "MeteoriteDresser", "amount": 1, "ingredients": [["MeteoriteBrick", 16]]},
	{"result": "MarbleDresser", "amount": 1, "ingredients": [["MarbleBlock", 16]]},
	{"result": "GraniteDresser", "amount": 1, "ingredients": [["GraniteBlock", 16]]},
	{"result": "MeteoriteSofa", "amount": 1, "ingredients": [["MeteoriteBrick", 5], ["Silk", 2]]},
	{"result": "MarbleSofa", "amount": 1, "ingredients": [["MarbleBlock", 5], ["Silk", 2]]},
	{"result": "GraniteSofa", "amount": 1, "ingredients": [["GraniteBlock", 5], ["Silk", 2]]},
	{"result": "MeteoriteTable", "amount": 1, "ingredients": [["MeteoriteBrick", 8]]},
	{"result": "MarbleTable", "amount": 1, "ingredients": [["MarbleBlock", 8]]},
	{"result": "GraniteTable", "amount": 1, "ingredients": [["GraniteBlock", 8]]},
	{"result": "MeteoriteBathtub", "amount": 1, "ingredients": [["MeteoriteBrick", 14]]},
	{"result": "MarbleBathtub", "amount": 1, "ingredients": [["MarbleBlock", 14]]},
	{"result": "GraniteBathtub", "amount": 1, "ingredients": [["GraniteBlock", 14]]},
	{"result": "MeteoriteBed", "amount": 1, "ingredients": [["MeteoriteBrick", 15], ["Silk", 5]]},
	{"result": "MarbleBed", "amount": 1, "ingredients": [["MarbleBlock", 15], ["Silk", 5]]},
	{"result": "GraniteBed", "amount": 1, "ingredients": [["GraniteBlock", 15], ["Silk", 5]]},
	{"result": "MeteoriteChair", "amount": 1, "ingredients": [["MeteoriteBrick", 4]]},
	{"result": "MarbleChair", "amount": 1, "ingredients": [["MarbleBlock", 4]]},
	{"result": "GraniteChair", "amount": 1, "ingredients": [["GraniteBlock", 4]]},
	{"result": "CrystalBed", "amount": 1, "ingredients": [["CrystalBlock", 40], ["Silk", 5]]},
	{"result": "FrozenDresser", "amount": 1, "ingredients": [["IceBlock", 16]]},
	{"result": "LivingWoodDresser", "amount": 1, "ingredients": [["Wood", 16]]},
	{"result": "SpiderBathtub", "amount": 1, "ingredients": [["SpiderBlock", 14]]},
	{"result": "SpiderBed", "amount": 1, "ingredients": [["SpiderBlock", 15], ["Silk", 5]]},
	{"result": "SpiderDresser", "amount": 1, "ingredients": [["SpiderBlock", 16]]},
	{"result": "SpiderChair", "amount": 1, "ingredients": [["SpiderBlock", 4]]},
	{"result": "SpiderSofa", "amount": 1, "ingredients": [["SpiderBlock", 5], ["Silk", 2]]},
	{"result": "SpiderTable", "amount": 1, "ingredients": [["SpiderBlock", 8]]},
	{"result": "PicnicTable", "amount": 1, "ingredients": [["Wood", 12]]},
	{"result": "AshWoodBathtub", "amount": 1, "ingredients": [["AshWood", 14]]},
	{"result": "AshWoodBed", "amount": 1, "ingredients": [["AshWood", 15], ["Silk", 5]]},
	{"result": "AshWoodDresser", "amount": 1, "ingredients": [["AshWood", 16]]},
	{"result": "AshWoodChair", "amount": 1, "ingredients": [["AshWood", 4]]},
	{"result": "AshWoodSofa", "amount": 1, "ingredients": [["AshWood", 5], ["Silk", 2]]},
	{"result": "AshWoodTable", "amount": 1, "ingredients": [["AshWood", 8]]},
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


func test_craftable_furniture_items_and_recipes() -> void:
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
