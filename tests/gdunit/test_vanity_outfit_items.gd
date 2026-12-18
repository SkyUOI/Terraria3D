extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Sunglasses": 237,
	"ArchaeologistsJacket": 252,
	"ArchaeologistsPants": 253,
	"GarlandHat": 5099,
	"HallowedCrown": 5660,
	"AncientArmorHat": 3773,
	"AncientArmorShirt": 3774,
	"AncientArmorPants": 3775,
	"MaidHead2": 4132,
	"MaidShirt2": 4133,
	"MaidPants2": 4134,
	"PlaguebringerHelmet": 5045,
	"PlaguebringerChestplate": 5046,
	"PlaguebringerGreaves": 5047,
	"RoninHat": 5048,
	"RoninShirt": 5049,
	"RoninPants": 5050,
	"TimelessTravelerHood": 5051,
	"TimelessTravelerRobe": 5052,
	"TimelessTravelerBottom": 5053,
	"FloretProtectorHelmet": 5054,
	"FloretProtectorChestplate": 5055,
	"FloretProtectorLegs": 5056,
	"CapricornMask": 5057,
	"CapricornChestplate": 5058,
	"CapricornTail": 5060,
	"TVHeadMask": 5061,
	"TVHeadSuit": 5062,
	"TVHeadPants": 5063,
	"WilsonShirt": 5102,
	"WilsonPants": 5103,
	"WillowShirt": 5115,
	"WillowSkirt": 5116,
	"DeadCellsBeheadedBody": 5458,
	"DeadCellsBeheadedLegs": 5459,
	"BlueBikiniBody": 5646,
	"BlueBikiniLegs": 5647,
	"RedSwimsuit": 5648,
	"GreenSwimshorts": 5649,
	"GraySwimshorts": 5650,
}

const RECIPES := [
	{"result": "Sunglasses", "ingredients": [["BlackLens", 2]]},
	{"result": "ArchaeologistsJacket", "ingredients": [["Leather", 15]]},
	{"result": "ArchaeologistsPants", "ingredients": [["Leather", 15]]},
	{"result": "GarlandHat", "ingredients": [["Daybloom", 1], ["Moonglow", 1], ["Blinkroot", 1], ["Waterleaf", 1], ["Deathweed", 1], ["Shiverthorn", 1], ["Fireblossom", 1]]},
	{"result": "HallowedCrown", "ingredients": [["HallowedBar", 12]]},
	{"result": "AncientArmorHat", "ingredients": [["Silk", 15], ["AncientCloth", 5]]},
	{"result": "AncientArmorShirt", "ingredients": [["Silk", 15], ["AncientCloth", 5]]},
	{"result": "AncientArmorPants", "ingredients": [["Silk", 15], ["AncientCloth", 5]]},
	{"result": "MaidHead2", "ingredients": [["Silk", 20], ["PinkThread", 3]]},
	{"result": "MaidShirt2", "ingredients": [["Silk", 20], ["PinkThread", 3]]},
	{"result": "MaidPants2", "ingredients": [["Silk", 20], ["PinkThread", 3]]},
	{"result": "PlaguebringerHelmet", "ingredients": [["Vertebrae", 10], ["Bone", 10]]},
	{"result": "PlaguebringerChestplate", "ingredients": [["Silk", 20], ["Vertebrae", 10], ["BlackDye", 1]]},
	{"result": "PlaguebringerGreaves", "ingredients": [["Silk", 20], ["Vertebrae", 10], ["BlackDye", 1]]},
	{"result": "RoninHat", "ingredients": [["ClayBlock", 10], ["Firefly", 3]]},
	{"result": "RoninShirt", "ingredients": [["Silk", 20], ["Firefly", 3]]},
	{"result": "RoninPants", "ingredients": [["Silk", 20], ["Firefly", 3]]},
	{"result": "TimelessTravelerHood", "ingredients": [["Silk", 10], ["Bone", 10]]},
	{"result": "TimelessTravelerRobe", "ingredients": [["Silk", 20], ["RottenChunk", 10], ["BlackDye", 1]]},
	{"result": "TimelessTravelerBottom", "ingredients": [["Silk", 20], ["RottenChunk", 10], ["BlackDye", 1]]},
	{"result": "FloretProtectorHelmet", "ingredients": [["Glass", 20], ["DirtBlock", 10], ["Daybloom", 1]]},
	{"result": "FloretProtectorChestplate", "ingredients": [["Silk", 20], ["DirtBlock", 15]]},
	{"result": "FloretProtectorLegs", "ingredients": [["Silk", 20], ["DirtBlock", 15]]},
	{"result": "CapricornMask", "ingredients": [["Coral", 15], ["FallenStar", 5]]},
	{"result": "CapricornChestplate", "ingredients": [["Silk", 20], ["FallenStar", 5], ["SilverDye", 1]]},
	{"result": "CapricornTail", "ingredients": [["Silk", 20], ["FallenStar", 5], ["SilverDye", 1]]},
	{"result": "TVHeadMask", "ingredients": [["Glass", 10], ["Wire", 10]]},
	{"result": "TVHeadSuit", "ingredients": [["Silk", 20], ["PurpleDye", 1]]},
	{"result": "TVHeadPants", "ingredients": [["Silk", 20], ["PurpleDye", 1]]},
	{"result": "WilsonShirt", "ingredients": [["Silk", 20]]},
	{"result": "WilsonPants", "ingredients": [["Silk", 20]]},
	{"result": "WillowShirt", "ingredients": [["Silk", 20]]},
	{"result": "WillowSkirt", "ingredients": [["Silk", 20]]},
	{"result": "DeadCellsBeheadedBody", "ingredients": [["AncientCloth", 5], ["Shackle", 1]]},
	{"result": "DeadCellsBeheadedLegs", "ingredients": [["AncientCloth", 5], ["TatteredCloth", 5]]},
	{"result": "BlueBikiniBody", "ingredients": [["Silk", 20]]},
	{"result": "BlueBikiniLegs", "ingredients": [["Silk", 20]]},
	{"result": "RedSwimsuit", "ingredients": [["Silk", 20]]},
	{"result": "GreenSwimshorts", "ingredients": [["Silk", 20]]},
	{"result": "GraySwimshorts", "ingredients": [["Silk", 20]]},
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


func test_vanity_outfit_items_and_recipes() -> void:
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
	await Helper.dispose_world(self, world)
