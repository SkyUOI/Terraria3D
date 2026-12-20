extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const NEW_ITEMS := {
	"EbonwoodPlatform": 631,
	"RichMahoganyPlatform": 632,
	"PearlwoodPlatform": 633,
	"BonePlatform": 634,
	"ShadewoodPlatform": 913,
	"BlueBrickPlatform": 1384,
	"PinkBrickPlatform": 1385,
	"GreenBrickPlatform": 1386,
	"MetalShelf": 1387,
	"BrassShelf": 1388,
	"WoodShelf": 1389,
	"DungeonShelf": 1418,
	"ObsidianPlatform": 1457,
	"GlassPlatform": 1702,
	"PumpkinPlatform": 1796,
	"SpookyPlatform": 1818,
	"PalmWoodPlatform": 2518,
	"MushroomPlatform": 2549,
	"BorealWoodPlatform": 2566,
	"SlimePlatform": 2581,
	"SteampunkPlatform": 2627,
	"SkywarePlatform": 2628,
	"LivingWoodPlatform": 2629,
	"HoneyPlatform": 2630,
	"CactusPlatform": 2744,
	"MartianPlatform": 2822,
	"MeteoritePlatform": 3144,
	"GranitePlatform": 3146,
	"MarblePlatform": 3145,
	"SpiderPlatform": 3945,
	"LesionPlatform": 3957,
	"MarbleBlock": 3066,
	"GraniteBlock": 3087,
	"SpiderBlock": 4139,
}

const TILE_IDS := {
	"EbonwoodPlatform": 19,
	"RichMahoganyPlatform": 19,
	"PearlwoodPlatform": 19,
	"BonePlatform": 19,
	"ShadewoodPlatform": 19,
	"BlueBrickPlatform": 19,
	"PinkBrickPlatform": 19,
	"GreenBrickPlatform": 19,
	"MetalShelf": 19,
	"BrassShelf": 19,
	"WoodShelf": 19,
	"DungeonShelf": 19,
	"ObsidianPlatform": 19,
	"GlassPlatform": 19,
	"PumpkinPlatform": 19,
	"SpookyPlatform": 19,
	"PalmWoodPlatform": 19,
	"MushroomPlatform": 19,
	"BorealWoodPlatform": 19,
	"SlimePlatform": 19,
	"SteampunkPlatform": 19,
	"SkywarePlatform": 19,
	"LivingWoodPlatform": 19,
	"HoneyPlatform": 19,
	"CactusPlatform": 19,
	"MartianPlatform": 19,
	"MeteoritePlatform": 19,
	"GranitePlatform": 19,
	"MarblePlatform": 19,
	"SpiderPlatform": 19,
	"LesionPlatform": 19,
	"MarbleBlock": 357,
	"GraniteBlock": 369,
	"SpiderBlock": 498,
}

const RECIPES := [
	{"result": "EbonwoodPlatform", "amount": 2, "ingredients": [["Ebonwood", 1]]},
	{"result": "RichMahoganyPlatform", "amount": 2, "ingredients": [["RichMahogany", 1]]},
	{"result": "PearlwoodPlatform", "amount": 2, "ingredients": [["Pearlwood", 1]]},
	{"result": "BonePlatform", "amount": 2, "ingredients": [["Bone", 1]]},
	{"result": "ShadewoodPlatform", "amount": 2, "ingredients": [["Shadewood", 1]]},
	{"result": "BlueBrickPlatform", "amount": 2, "ingredients": [["BlueBrick", 1]]},
	{"result": "PinkBrickPlatform", "amount": 2, "ingredients": [["PinkBrick", 1]]},
	{"result": "GreenBrickPlatform", "amount": 2, "ingredients": [["GreenBrick", 1]]},
	{"result": "MetalShelf", "amount": 2, "ingredients": [["TinBrick", 1]]},
	{"result": "BrassShelf", "amount": 2, "ingredients": [["CopperBrick", 1]]},
	{"result": "WoodShelf", "amount": 2, "ingredients": [["Wood", 1]]},
	{"result": "DungeonShelf", "amount": 2, "ingredients": [["Wood", 1]]},
	{"result": "ObsidianPlatform", "amount": 2, "ingredients": [["ObsidianBrick", 1]]},
	{"result": "GlassPlatform", "amount": 2, "ingredients": [["Glass", 1]]},
	{"result": "PumpkinPlatform", "amount": 2, "ingredients": [["Pumpkin", 1]]},
	{"result": "SpookyPlatform", "amount": 2, "ingredients": [["SpookyWood", 1]]},
	{"result": "PalmWoodPlatform", "amount": 2, "ingredients": [["PalmWood", 1]]},
	{"result": "MushroomPlatform", "amount": 2, "ingredients": [["GlowingMushroom", 1]]},
	{"result": "BorealWoodPlatform", "amount": 2, "ingredients": [["BorealWood", 1]]},
	{"result": "SlimePlatform", "amount": 2, "ingredients": [["SlimeBlock", 1]]},
	{"result": "SteampunkPlatform", "amount": 2, "ingredients": [["Cog", 1]]},
	{"result": "SkywarePlatform", "amount": 2, "ingredients": [["SunplateBlock", 1]]},
	{"result": "LivingWoodPlatform", "amount": 2, "ingredients": [["Wood", 1]]},
	{"result": "HoneyPlatform", "amount": 2, "ingredients": [["HoneyBlock", 1]]},
	{"result": "CactusPlatform", "amount": 2, "ingredients": [["Cactus", 1]]},
	{"result": "MartianPlatform", "amount": 2, "ingredients": [["MartianConduitPlating", 1]]},
	{"result": "MeteoritePlatform", "amount": 2, "ingredients": [["MeteoriteBrick", 1]]},
	{"result": "GranitePlatform", "amount": 2, "ingredients": [["GraniteBlock", 1]]},
	{"result": "MarblePlatform", "amount": 2, "ingredients": [["MarbleBlock", 1]]},
	{"result": "SpiderPlatform", "amount": 2, "ingredients": [["SpiderBlock", 1]]},
	{"result": "LesionPlatform", "amount": 2, "ingredients": [["LesionBlock", 1]]},
	{"result": "MarbleBlock", "amount": 1, "ingredients": [["Marble", 1]]},
	{"result": "GraniteBlock", "amount": 1, "ingredients": [["Granite", 1]]},
	{"result": "SpiderBlock", "amount": 10, "ingredients": [["Cobweb", 10], ["SpiderFang", 1]]},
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


func _air_cell(world: Node, player: CharacterBody3D, offset: Vector3i) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for dy in range(4, 30):
		var cell := base + offset + Vector3i(0, dy, 0)
		if int(world.GetVoxelModel(cell)) == 0: return cell
	return base + offset + Vector3i(0, 15, 0)


func test_platform_items_recipes_and_block_mappings() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for item_id in NEW_ITEMS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(NEW_ITEMS[item_id]))).override_failure_message(
			"Missing icon for " + str(item_id)).is_true()
		var name_key := "Items.ItemName." + str(item_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing vanilla item name for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)
		assert_int(int(world.GetBlockModel(str(item_id)))).override_failure_message(
			"Missing voxel model for " + str(item_id)).is_greater(0)
		assert_bool(ResourceLoader.exists("res://resources/images/Tiles_%d.png" % int(TILE_IDS[item_id]))).override_failure_message(
			"Missing tile atlas for " + str(item_id)).is_true()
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

	var idx := 0
	for item_id in NEW_ITEMS:
		var cell := _air_cell(world, player, Vector3i(-10 - (idx % 8) * 2, 0, -4 - (idx / 8) * 2))
		idx += 1
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_bool(player.SelectItemById(str(item_id))).override_failure_message(
			"Select failed " + str(item_id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"PlaceSelectedBlockAt failed for " + str(item_id)).is_true()
		assert_str(str(world.GetVoxelBlockId(cell))).override_failure_message(
			item_id + " placed wrong block").is_equal(str(item_id))
		assert_str(str(world.GetBlockDropItemId(str(item_id)))).override_failure_message(
			"Drop mapping wrong for " + str(item_id)).is_equal(str(item_id))
		var is_platform := str(item_id).ends_with("Platform") or str(item_id) in ["MetalShelf", "BrassShelf", "WoodShelf", "DungeonShelf"]
		if is_platform:
			player.GiveItem("WoodenHammer", 1)
			assert_bool(player.SelectItemById("WoodenHammer")).override_failure_message(
				"Could not select hammer for " + str(item_id)).is_true()
			assert_bool(player.HammerVoxelAt(cell)).override_failure_message(
				"HammerVoxelAt should slope platform " + str(item_id)).is_true()
			assert_int(int(world.GetVoxelShape(cell))).override_failure_message(
				"Platform shape should change for " + str(item_id)).is_not_equal(0)
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(
			"Picksaw should mine " + str(item_id)).is_true()
		assert_int(int(world.GetVoxelModel(cell))).override_failure_message(
			item_id + " block should be removed after mining").is_equal(0)
	await Helper.dispose_world(self, world)
