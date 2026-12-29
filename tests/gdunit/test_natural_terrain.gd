extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const NEW_ITEMS := {
	"AshBlock": 172,
	"EbonsandBlock": 370,
	"IridescentBrick": 413,
	"DemoniteBrick": 577,
	"CandyCaneBlock": 586,
	"GreenCandyCaneBlock": 591,
	"RainbowBrick": 662,
	"Cloud": 751,
	"SlimeBlock": 762,
	"RainCloud": 765,
	"BoneBlock": 766,
	"FrozenSlimeBlock": 767,
	"AsphaltBlock": 775,
	"SunplateBlock": 824,
	"CrimsandBlock": 1246,
	"AmethystGemsparkBlock": 1970,
	"TopazGemsparkBlock": 1971,
	"SapphireGemsparkBlock": 1972,
	"EmeraldGemsparkBlock": 1973,
	"RubyGemsparkBlock": 1974,
	"DiamondGemsparkBlock": 1975,
	"AmberGemsparkBlock": 1976,
	"StoneSlab": 2119,
	"SandstoneSlab": 2120,
	"CopperPlating": 2173,
	"CoralstoneBlock": 2435,
	"TinPlating": 2692,
	"WaterfallBlock": 2693,
	"LavafallBlock": 2694,
	"ConfettiBlock": 2695,
	"ConfettiBlockBlack": 2697,
	"HoneyfallBlock": 2787,
	"Marble": 3081,
	"Granite": 3086,
	"PinkSlimeBlock": 3113,
	"SandFallBlock": 3754,
	"SnowFallBlock": 3755,
	"SnowCloudBlock": 3756,
	"LavaCloud": 5569,
	"StarCloud": 5570,
	"RainbowCloud": 5571,
}

const TILE_IDS := {
	"AshBlock": 57,
	"EbonsandBlock": 112,
	"IridescentBrick": 119,
	"DemoniteBrick": 140,
	"CandyCaneBlock": 145,
	"GreenCandyCaneBlock": 146,
	"RainbowBrick": 160,
	"Cloud": 189,
	"SlimeBlock": 193,
	"RainCloud": 196,
	"BoneBlock": 194,
	"FrozenSlimeBlock": 197,
	"AsphaltBlock": 198,
	"SunplateBlock": 202,
	"CrimsandBlock": 234,
	"AmethystGemsparkBlock": 262,
	"TopazGemsparkBlock": 263,
	"SapphireGemsparkBlock": 264,
	"EmeraldGemsparkBlock": 265,
	"RubyGemsparkBlock": 266,
	"DiamondGemsparkBlock": 267,
	"AmberGemsparkBlock": 268,
	"StoneSlab": 273,
	"SandstoneSlab": 274,
	"CopperPlating": 284,
	"CoralstoneBlock": 315,
	"TinPlating": 325,
	"WaterfallBlock": 326,
	"LavafallBlock": 327,
	"ConfettiBlock": 328,
	"ConfettiBlockBlack": 329,
	"HoneyfallBlock": 345,
	"Marble": 367,
	"Granite": 368,
	"PinkSlimeBlock": 371,
	"SandFallBlock": 458,
	"SnowFallBlock": 459,
	"SnowCloudBlock": 460,
	"LavaCloud": 717,
	"StarCloud": 718,
	"RainbowCloud": 719,
}

const RECIPES := [
	{"result": "AshBlock", "amount": 1, "ingredients": [["Wood", 5]]},
	{"result": "IridescentBrick", "amount": 1, "ingredients": [["StoneBlock", 1], ["AshBlock", 1]]},
	{"result": "DemoniteBrick", "amount": 5, "ingredients": [["DemoniteOre", 1], ["EbonstoneBlock", 5]]},
	{"result": "SlimeBlock", "amount": 1, "ingredients": [["Gel", 1]]},
	{"result": "RainCloud", "amount": 1, "ingredients": [["Cloud", 1]]},
	{"result": "FrozenSlimeBlock", "amount": 1, "ingredients": [["SlimeBlock", 1], ["IceBlock", 1]]},
	{"result": "AsphaltBlock", "amount": 1, "ingredients": [["StoneBlock", 2], ["Gel", 1]]},
	{"result": "SunplateBlock", "amount": 25, "ingredients": [["StoneBlock", 25], ["FallenStar", 1]]},
	{"result": "AmethystGemsparkBlock", "amount": 20, "ingredients": [["Glass", 20], ["Amethyst", 1]]},
	{"result": "TopazGemsparkBlock", "amount": 20, "ingredients": [["Glass", 20], ["Topaz", 1]]},
	{"result": "SapphireGemsparkBlock", "amount": 20, "ingredients": [["Glass", 20], ["Sapphire", 1]]},
	{"result": "EmeraldGemsparkBlock", "amount": 20, "ingredients": [["Glass", 20], ["Emerald", 1]]},
	{"result": "RubyGemsparkBlock", "amount": 20, "ingredients": [["Glass", 20], ["Ruby", 1]]},
	{"result": "DiamondGemsparkBlock", "amount": 20, "ingredients": [["Glass", 20], ["Diamond", 1]]},
	{"result": "AmberGemsparkBlock", "amount": 20, "ingredients": [["Glass", 20], ["Amber", 1]]},
	{"result": "StoneSlab", "amount": 1, "ingredients": [["StoneBlock", 1]]},
	{"result": "SandstoneSlab", "amount": 1, "ingredients": [["SandBlock", 1]]},
	{"result": "CopperPlating", "amount": 5, "ingredients": [["StoneBlock", 5], ["CopperOre", 1]]},
	{"result": "CoralstoneBlock", "amount": 5, "ingredients": [["StoneBlock", 5], ["Coral", 1]]},
	{"result": "TinPlating", "amount": 5, "ingredients": [["StoneBlock", 5], ["TinOre", 1]]},
	{"result": "WaterfallBlock", "amount": 1, "ingredients": [["Glass", 1]]},
	{"result": "LavafallBlock", "amount": 1, "ingredients": [["Glass", 1]]},
	{"result": "ConfettiBlock", "amount": 1, "ingredients": [["Confetti", 1], ["Glass", 1]]},
	{"result": "ConfettiBlockBlack", "amount": 1, "ingredients": [["Confetti", 1], ["Glass", 1]]},
	{"result": "HoneyfallBlock", "amount": 1, "ingredients": [["Glass", 1]]},
	{"result": "PinkSlimeBlock", "amount": 1, "ingredients": [["PinkGel", 1]]},
	{"result": "SandFallBlock", "amount": 1, "ingredients": [["Glass", 1], ["SandBlock", 1]]},
	{"result": "SnowFallBlock", "amount": 1, "ingredients": [["Glass", 1], ["SnowBlock", 1]]},
	{"result": "SnowCloudBlock", "amount": 1, "ingredients": [["Cloud", 1]]},
	{"result": "LavaCloud", "amount": 1, "ingredients": [["Cloud", 1]]},
	{"result": "StarCloud", "amount": 10, "ingredients": [["Cloud", 10], ["FallenStar", 1]]},
	{"result": "RainbowCloud", "amount": 10, "ingredients": [["Cloud", 10], ["RainbowBrick", 1]]},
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


func test_natural_terrain_items_recipes_and_block_mappings() -> void:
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

	var idx := 0
	for item_id in NEW_ITEMS:
		var cell := _air_cell(world, player, Vector3i(-10 - (idx % 8) * 2, 0, -4 - (idx / 8) * 2))
		idx += 1
		# Falling blocks (Ebonsand/Crimsand TileIDs 112/234) correctly start falling
		# immediately when placed over air; put a stone floor below each probe cell so
		# this placement/drop/mining audit tests the placed block identity itself.
		world.SetVoxelForTest(cell + Vector3i.DOWN, "Stone")
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_bool(player.SelectItemById(str(item_id))).override_failure_message(
			"Select failed " + str(item_id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"PlaceSelectedBlockAt failed for " + str(item_id)).is_true()
		assert_str(str(world.GetVoxelBlockId(cell))).override_failure_message(
			item_id + " placed wrong block").is_equal(str(item_id))
		# WorldGen.KillTile_GetItemDrops case 194: BoneBlock drops Bone (154), not Bone Block.
		var expected_drop := "Bone" if str(item_id) == "BoneBlock" else str(item_id)
		assert_str(str(world.GetBlockDropItemId(str(item_id)))).override_failure_message(
			"Drop mapping wrong for " + str(item_id)).is_equal(expected_drop)
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(
			"Picksaw should mine " + str(item_id)).is_true()
		assert_int(int(world.GetVoxelModel(cell))).override_failure_message(
			item_id + " block should be removed after mining").is_equal(0)
	await Helper.dispose_world(self, world)
