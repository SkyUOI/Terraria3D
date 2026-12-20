extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"EbonwoodChest": 625,
	"RichMahoganyChest": 626,
	"PearlwoodChest": 627,
	"EbonwoodDoor": 650,
	"RichMahoganyDoor": 651,
	"PearlwoodDoor": 652,
	"IceChest": 681,
	"CactusDoor": 816,
	"FleshDoor": 817,
	"MushroomDoor": 818,
	"LivingWoodDoor": 819,
	"BoneDoor": 820,
	"LivingWoodChest": 831,
	"SkywareDoor": 837,
	"SkywareChest": 838,
	"ShadewoodDoor": 912,
	"ShadewoodChest": 914,
	"LihzahrdDoor": 1137,
	"LeadDoor": 1139,
	"IronDoor": 1140,
	"LihzahrdChest": 1142,
	"GlassDoor": 1709,
	"HoneyDoor": 1711,
	"SteampunkDoor": 1712,
	"PumpkinDoor": 1793,
	"SpookyDoor": 1815,
	"FrozenDoor": 2044,
	"HoneyChest": 2249,
	"SteampunkChest": 2250,
	"PalmWoodChest": 2526,
	"PalmWoodDoor": 2528,
	"MushroomChest": 2544,
	"BorealWoodChest": 2559,
	"BorealWoodDoor": 2561,
	"SlimeChest": 2574,
	"SlimeDoor": 2576,
	"GreenDungeonChest": 2612,
	"PinkDungeonChest": 2613,
	"BlueDungeonChest": 2614,
	"BoneChest": 2615,
	"CactusChest": 2616,
	"FleshChest": 2617,
	"ObsidianChest": 2618,
	"PumpkinChest": 2619,
	"SpookyChest": 2620,
	"GlassChest": 2748,
	"MartianChest": 2814,
	"MartianDoor": 2815,
	"GraniteChest": 3125,
	"MeteoriteDoor": 3129,
	"MarbleDoor": 3130,
	"GraniteDoor": 3131,
	"MeteoriteChest": 3180,
	"MarbleChest": 3181,
	"Trapdoor": 3239,
	"TallGate": 3240,
	"CrystalChest": 3884,
	"SpiderChest": 3939,
	"SpiderDoor": 3941,
	"AshWoodChest": 5198,
	"AshWoodDoor": 5200,
}

const RECIPES := [
	{"result": "EbonwoodChest", "amount": 1, "ingredients": [["Ebonwood", 8], ["IronBar", 2]]},
	{"result": "RichMahoganyChest", "amount": 1, "ingredients": [["RichMahogany", 8], ["IronBar", 2]]},
	{"result": "PearlwoodChest", "amount": 1, "ingredients": [["Pearlwood", 8], ["IronBar", 2]]},
	{"result": "EbonwoodDoor", "amount": 1, "ingredients": [["Ebonwood", 6]]},
	{"result": "RichMahoganyDoor", "amount": 1, "ingredients": [["RichMahogany", 6]]},
	{"result": "PearlwoodDoor", "amount": 1, "ingredients": [["Pearlwood", 6]]},
	{"result": "IceChest", "amount": 1, "ingredients": [["IceBlock", 8], ["IronBar", 2]]},
	{"result": "CactusDoor", "amount": 1, "ingredients": [["Cactus", 6]]},
	{"result": "FleshDoor", "amount": 1, "ingredients": [["FleshBlock", 6]]},
	{"result": "MushroomDoor", "amount": 1, "ingredients": [["GlowingMushroom", 6]]},
	{"result": "LivingWoodDoor", "amount": 1, "ingredients": [["Wood", 6]]},
	{"result": "BoneDoor", "amount": 1, "ingredients": [["Bone", 6]]},
	{"result": "LivingWoodChest", "amount": 1, "ingredients": [["Wood", 8], ["IronBar", 2]]},
	{"result": "SkywareDoor", "amount": 1, "ingredients": [["SunplateBlock", 6]]},
	{"result": "SkywareChest", "amount": 1, "ingredients": [["SunplateBlock", 8], ["IronBar", 2]]},
	{"result": "ShadewoodDoor", "amount": 1, "ingredients": [["Shadewood", 6]]},
	{"result": "ShadewoodChest", "amount": 1, "ingredients": [["Shadewood", 8], ["IronBar", 2]]},
	{"result": "LihzahrdDoor", "amount": 1, "ingredients": [["LihzahrdBrick", 6]]},
	{"result": "LeadDoor", "amount": 1, "ingredients": [["LeadBar", 4]]},
	{"result": "IronDoor", "amount": 1, "ingredients": [["IronBar", 4]]},
	{"result": "LihzahrdChest", "amount": 1, "ingredients": [["LihzahrdBrick", 8], ["IronBar", 2]]},
	{"result": "GlassDoor", "amount": 1, "ingredients": [["Glass", 6]]},
	{"result": "HoneyDoor", "amount": 1, "ingredients": [["HoneyBlock", 6]]},
	{"result": "SteampunkDoor", "amount": 1, "ingredients": [["Cog", 6]]},
	{"result": "PumpkinDoor", "amount": 1, "ingredients": [["Pumpkin", 6]]},
	{"result": "SpookyDoor", "amount": 1, "ingredients": [["SpookyWood", 6]]},
	{"result": "FrozenDoor", "amount": 1, "ingredients": [["IceBlock", 6]]},
	{"result": "HoneyChest", "amount": 1, "ingredients": [["HoneyBlock", 8], ["IronBar", 2]]},
	{"result": "SteampunkChest", "amount": 1, "ingredients": [["Cog", 8], ["IronBar", 2]]},
	{"result": "PalmWoodChest", "amount": 1, "ingredients": [["PalmWood", 8], ["IronBar", 2]]},
	{"result": "PalmWoodDoor", "amount": 1, "ingredients": [["PalmWood", 6]]},
	{"result": "MushroomChest", "amount": 1, "ingredients": [["GlowingMushroom", 8], ["IronBar", 2]]},
	{"result": "BorealWoodChest", "amount": 1, "ingredients": [["BorealWood", 8], ["IronBar", 2]]},
	{"result": "BorealWoodDoor", "amount": 1, "ingredients": [["BorealWood", 6]]},
	{"result": "SlimeChest", "amount": 1, "ingredients": [["SlimeBlock", 8], ["IronBar", 2]]},
	{"result": "SlimeDoor", "amount": 1, "ingredients": [["SlimeBlock", 6]]},
	{"result": "GreenDungeonChest", "amount": 1, "ingredients": [["GreenBrick", 8], ["IronBar", 2]]},
	{"result": "PinkDungeonChest", "amount": 1, "ingredients": [["PinkBrick", 8], ["IronBar", 2]]},
	{"result": "BlueDungeonChest", "amount": 1, "ingredients": [["BlueBrick", 8], ["IronBar", 2]]},
	{"result": "BoneChest", "amount": 1, "ingredients": [["Bone", 8], ["IronBar", 2]]},
	{"result": "CactusChest", "amount": 1, "ingredients": [["Cactus", 8], ["IronBar", 2]]},
	{"result": "FleshChest", "amount": 1, "ingredients": [["FleshBlock", 8], ["IronBar", 2]]},
	{"result": "ObsidianChest", "amount": 1, "ingredients": [["Obsidian", 6], ["Hellstone", 2], ["IronBar", 2]]},
	{"result": "PumpkinChest", "amount": 1, "ingredients": [["Pumpkin", 8], ["IronBar", 2]]},
	{"result": "SpookyChest", "amount": 1, "ingredients": [["SpookyWood", 8], ["IronBar", 2]]},
	{"result": "GlassChest", "amount": 1, "ingredients": [["Glass", 8], ["IronBar", 2]]},
	{"result": "MartianChest", "amount": 1, "ingredients": [["MartianConduitPlating", 8], ["IronBar", 2]]},
	{"result": "MartianDoor", "amount": 1, "ingredients": [["MartianConduitPlating", 6]]},
	{"result": "GraniteChest", "amount": 1, "ingredients": [["GraniteBlock", 8], ["IronBar", 2]]},
	{"result": "MeteoriteDoor", "amount": 1, "ingredients": [["MeteoriteBrick", 6]]},
	{"result": "MarbleDoor", "amount": 1, "ingredients": [["MarbleBlock", 6]]},
	{"result": "GraniteDoor", "amount": 1, "ingredients": [["GraniteBlock", 6]]},
	{"result": "MeteoriteChest", "amount": 1, "ingredients": [["MeteoriteBrick", 8], ["IronBar", 2]]},
	{"result": "MarbleChest", "amount": 1, "ingredients": [["MarbleBlock", 8], ["IronBar", 2]]},
	{"result": "Trapdoor", "amount": 1, "ingredients": [["Wood", 8], ["IronBar", 4]]},
	{"result": "TallGate", "amount": 1, "ingredients": [["Wood", 12], ["IronBar", 4]]},
	{"result": "CrystalChest", "amount": 1, "ingredients": [["CrystalBlock", 20], ["IronBar", 2]]},
	{"result": "SpiderChest", "amount": 1, "ingredients": [["SpiderBlock", 8], ["IronBar", 2]]},
	{"result": "SpiderDoor", "amount": 1, "ingredients": [["SpiderBlock", 6]]},
	{"result": "AshWoodChest", "amount": 1, "ingredients": [["AshWood", 8], ["IronBar", 2]]},
	{"result": "AshWoodDoor", "amount": 1, "ingredients": [["AshWood", 6]]},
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


func test_door_chest_items_and_recipes() -> void:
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
