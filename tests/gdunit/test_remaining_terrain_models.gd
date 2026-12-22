extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const NEW_ITEMS := {
	"ChlorophyteBrick": 2792,
	"CrimtaneBrick": 2793,
	"ShroomitePlating": 2794,
	"CrimstoneBrick": 4050,
	"SmoothSandstone": 4051,
	"SolarBrick": 4229,
	"VortexBrick": 4230,
	"NebulaBrick": 4231,
	"StardustBrick": 4232,
	"GoldStarryGlassBlock": 4277,
	"BlueStarryGlassBlock": 4278,
	"AmethystStoneBlock": 4640,
	"TopazStoneBlock": 4641,
	"SapphireStoneBlock": 4642,
	"EmeraldStoneBlock": 4643,
	"RubyStoneBlock": 4644,
	"DiamondStoneBlock": 4645,
	"AmberStoneBlock": 4646,
	"ShimmerBrick": 5398,
	"FallenStarBlock": 5622,
	"HallowedBrick": 5733,
	"GothicBrick": 5922,
	"OfficeBlock": 6065,
	"ForbiddenBlock": 6088,
	"WaterBlock": 6109,
	"LunarBlockSolar": 3573,
	"LunarBlockVortex": 3574,
	"LunarBlockNebula": 3575,
	"LunarBlockStardust": 3576,
	"CrystalPlatform": 3903,
	"LihzahrdPlatform": 3906,
	"FleshPlatform": 3907,
	"FrozenPlatform": 3908,
	"StonePlatform": 4416,
	"AshWoodPlatform": 5204,
	"CloudPlatform": 5544,
	"DemonitePlatform": 5770,
	"SnowPlatform": 5812,
	"PinePlatform": 5852,
}

const TILE_IDS := {
	"ChlorophyteBrick": 346,
	"CrimtaneBrick": 347,
	"ShroomitePlating": 348,
	"CrimstoneBrick": 478,
	"SmoothSandstone": 479,
	"SolarBrick": 500,
	"VortexBrick": 501,
	"NebulaBrick": 502,
	"StardustBrick": 503,
	"GoldStarryGlassBlock": 507,
	"BlueStarryGlassBlock": 508,
	"AmethystStoneBlock": 67,
	"TopazStoneBlock": 66,
	"SapphireStoneBlock": 63,
	"EmeraldStoneBlock": 65,
	"RubyStoneBlock": 64,
	"DiamondStoneBlock": 68,
	"AmberStoneBlock": 566,
	"ShimmerBrick": 667,
	"FallenStarBlock": 722,
	"HallowedBrick": 735,
	"GothicBrick": 737,
	"OfficeBlock": 746,
	"ForbiddenBlock": 747,
	"WaterBlock": 748,
	"LunarBlockSolar": 415,
	"LunarBlockVortex": 416,
	"LunarBlockNebula": 417,
	"LunarBlockStardust": 418,
	"CrystalPlatform": 19,
	"LihzahrdPlatform": 19,
	"FleshPlatform": 19,
	"FrozenPlatform": 19,
	"StonePlatform": 19,
	"AshWoodPlatform": 19,
	"CloudPlatform": 19,
	"DemonitePlatform": 19,
	"SnowPlatform": 19,
	"PinePlatform": 19,
}

const GEM_DROPS := {
	"AmethystStoneBlock": "Amethyst",
	"TopazStoneBlock": "Topaz",
	"SapphireStoneBlock": "Sapphire",
	"EmeraldStoneBlock": "Emerald",
	"RubyStoneBlock": "Ruby",
	"DiamondStoneBlock": "Diamond",
	"AmberStoneBlock": "Amber",
}

const RECIPES := [
	{"result": "ChlorophyteBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["ChlorophyteOre", 1]]},
	{"result": "CrimtaneBrick", "amount": 5, "ingredients": [["CrimtaneOre", 1], ["CrimstoneBlock", 5]]},
	{"result": "ShroomitePlating", "amount": 25, "ingredients": [["StoneBlock", 25], ["ShroomiteBar", 1]]},
	{"result": "CrimstoneBrick", "amount": 1, "ingredients": [["CrimstoneBlock", 2]]},
	{"result": "SmoothSandstone", "amount": 1, "ingredients": [["Sandstone", 1]]},
	{"result": "SolarBrick", "amount": 10, "ingredients": [["StoneBlock", 10], ["FragmentSolar", 1]]},
	{"result": "VortexBrick", "amount": 10, "ingredients": [["StoneBlock", 10], ["FragmentVortex", 1]]},
	{"result": "NebulaBrick", "amount": 10, "ingredients": [["StoneBlock", 10], ["FragmentNebula", 1]]},
	{"result": "StardustBrick", "amount": 10, "ingredients": [["StoneBlock", 10], ["FragmentStardust", 1]]},
	{"result": "GoldStarryGlassBlock", "amount": 10, "ingredients": [["Glass", 10], ["FallenStar", 1]]},
	{"result": "BlueStarryGlassBlock", "amount": 10, "ingredients": [["Glass", 10], ["FallenStar", 1]]},
	{"result": "AmethystStoneBlock", "amount": 1, "ingredients": [["Amethyst", 1], ["StoneBlock", 1]]},
	{"result": "TopazStoneBlock", "amount": 1, "ingredients": [["Topaz", 1], ["StoneBlock", 1]]},
	{"result": "SapphireStoneBlock", "amount": 1, "ingredients": [["Sapphire", 1], ["StoneBlock", 1]]},
	{"result": "EmeraldStoneBlock", "amount": 1, "ingredients": [["Emerald", 1], ["StoneBlock", 1]]},
	{"result": "RubyStoneBlock", "amount": 1, "ingredients": [["Ruby", 1], ["StoneBlock", 1]]},
	{"result": "DiamondStoneBlock", "amount": 1, "ingredients": [["Diamond", 1], ["StoneBlock", 1]]},
	{"result": "AmberStoneBlock", "amount": 1, "ingredients": [["Amber", 1], ["StoneBlock", 1]]},
	{"result": "ShimmerBrick", "amount": 1, "ingredients": [["ShimmerBlock", 1], ["StoneBlock", 1]]},
	{"result": "FallenStarBlock", "amount": 25, "ingredients": [["StoneBlock", 25], ["FallenStar", 1]]},
	{"result": "HallowedBrick", "amount": 25, "ingredients": [["PearlstoneBlock", 25], ["HallowedBar", 1]]},
	{"result": "GothicBrick", "amount": 20, "ingredients": [["StoneBlock", 20], ["Cobweb", 5], ["Bone", 5]]},
	{"result": "OfficeBlock", "amount": 10, "ingredients": [["Wood", 10], ["Gel", 5]]},
	{"result": "ForbiddenBlock", "amount": 150, "ingredients": [["StoneBlock", 150], ["AncientBattleArmorMaterial", 1]]},
	{"result": "WaterBlock", "amount": 1, "ingredients": [["Glass", 1]]},
	{"result": "LunarBlockSolar", "amount": 5, "ingredients": [["FragmentSolar", 1], ["StoneBlock", 5]]},
	{"result": "LunarBlockVortex", "amount": 5, "ingredients": [["FragmentVortex", 1], ["StoneBlock", 5]]},
	{"result": "LunarBlockNebula", "amount": 5, "ingredients": [["FragmentNebula", 1], ["StoneBlock", 5]]},
	{"result": "LunarBlockStardust", "amount": 5, "ingredients": [["FragmentStardust", 1], ["StoneBlock", 5]]},
	{"result": "CrystalPlatform", "amount": 2, "ingredients": [["CrystalBlock", 1]]},
	{"result": "LihzahrdPlatform", "amount": 2, "ingredients": [["LihzahrdBrick", 1]]},
	{"result": "FleshPlatform", "amount": 2, "ingredients": [["FleshBlock", 1]]},
	{"result": "FrozenPlatform", "amount": 2, "ingredients": [["IceBlock", 1]]},
	{"result": "StonePlatform", "amount": 2, "ingredients": [["GrayBrick", 1]]},
	{"result": "AshWoodPlatform", "amount": 2, "ingredients": [["AshWood", 1]]},
	{"result": "CloudPlatform", "amount": 2, "ingredients": [["Cloud", 1]]},
	{"result": "DemonitePlatform", "amount": 2, "ingredients": [["DemoniteBrick", 1]]},
	{"result": "SnowPlatform", "amount": 2, "ingredients": [["SnowBlock", 1]]},
	{"result": "PinePlatform", "amount": 2, "ingredients": [["PineTreeBlock", 1]]},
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


func test_remaining_terrain_model_items_recipes_and_blocks() -> void:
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
		# Vanilla WorldGen.KillTile tiles 63-68+566 drop gem items, not the stone block item.
		var expected_drop: String = str(item_id)
		if GEM_DROPS.has(item_id):
			expected_drop = str(GEM_DROPS[item_id])
		assert_str(str(world.GetBlockDropItemId(str(item_id)))).override_failure_message(
			"Drop mapping wrong for " + str(item_id)).is_equal(expected_drop)
		var is_platform := str(item_id).ends_with("Platform")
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
