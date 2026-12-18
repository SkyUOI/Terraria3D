extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const NEW_ITEMS := {
	"GrayBrick": 129,
	"RedBrick": 131,
	"CopperBrick": 145,
	"SilverBrick": 143,
	"GoldBrick": 141,
	"TinBrick": 717,
	"TungstenBrick": 718,
	"PlatinumBrick": 719,
	"IronBrick": 3951,
	"LeadBrick": 3953,
	"ObsidianBrick": 192,
	"HellstoneBrick": 214,
	"SnowBrick": 594,
	"IceBrick": 883,
	"SandstoneBrick": 607,
	"PearlstoneBrick": 412,
	"EbonstoneBrick": 609,
	"MudstoneBlock": 414,
	"CobaltBrick": 415,
	"MythrilBrick": 416,
	"AdamantiteBeam": 604,
	"PalladiumColumn": 1589,
	"BubblegumBlock": 1591,
	"TitanstoneBlock": 1593,
	"LunarBrick": 3461,
	"CrystalBlock": 3234,
}

const TILE_IDS := {
	"GrayBrick": 38,
	"RedBrick": 39,
	"CopperBrick": 47,
	"SilverBrick": 46,
	"GoldBrick": 45,
	"TinBrick": 175,
	"TungstenBrick": 176,
	"PlatinumBrick": 177,
	"IronBrick": 472,
	"LeadBrick": 473,
	"ObsidianBrick": 75,
	"HellstoneBrick": 76,
	"SnowBrick": 148,
	"IceBrick": 206,
	"SandstoneBrick": 151,
	"PearlstoneBrick": 118,
	"EbonstoneBrick": 152,
	"MudstoneBlock": 120,
	"CobaltBrick": 121,
	"MythrilBrick": 122,
	"AdamantiteBeam": 150,
	"PalladiumColumn": 248,
	"BubblegumBlock": 249,
	"TitanstoneBlock": 250,
	"LunarBrick": 409,
	"CrystalBlock": 385,
}

const RECIPES := [
	{"result": "GrayBrick", "amount": 1, "ingredients": [["StoneBlock", 2]]},
	{"result": "RedBrick", "amount": 1, "ingredients": [["ClayBlock", 2]]},
	{"result": "CopperBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["CopperOre", 1]]},
	{"result": "SilverBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["SilverOre", 1]]},
	{"result": "GoldBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["GoldOre", 1]]},
	{"result": "TinBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["TinOre", 1]]},
	{"result": "TungstenBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["TungstenOre", 1]]},
	{"result": "PlatinumBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["PlatinumOre", 1]]},
	{"result": "IronBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["IronOre", 1]]},
	{"result": "LeadBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["LeadOre", 1]]},
	{"result": "ObsidianBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["Obsidian", 1]]},
	{"result": "HellstoneBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["Hellstone", 1]]},
	{"result": "SnowBrick", "amount": 1, "ingredients": [["SnowBlock", 2]]},
	{"result": "IceBrick", "amount": 1, "ingredients": [["IceBlock", 2]]},
	{"result": "SandstoneBrick", "amount": 1, "ingredients": [["SandBlock", 1]]},
	{"result": "PearlstoneBrick", "amount": 1, "ingredients": [["PearlstoneBlock", 2]]},
	{"result": "EbonstoneBrick", "amount": 1, "ingredients": [["EbonstoneBlock", 2]]},
	{"result": "MudstoneBlock", "amount": 1, "ingredients": [["StoneBlock", 1], ["MudBlock", 1]]},
	{"result": "CobaltBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["CobaltOre", 1]]},
	{"result": "MythrilBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["MythrilOre", 1]]},
	{"result": "AdamantiteBeam", "amount": 5, "ingredients": [["StoneBlock", 5], ["AdamantiteOre", 1]]},
	{"result": "PalladiumColumn", "amount": 5, "ingredients": [["StoneBlock", 5], ["PalladiumOre", 1]]},
	{"result": "BubblegumBlock", "amount": 5, "ingredients": [["StoneBlock", 5], ["OrichalcumOre", 1]]},
	{"result": "TitanstoneBlock", "amount": 5, "ingredients": [["StoneBlock", 5], ["TitaniumOre", 1]]},
	{"result": "LunarBrick", "amount": 5, "ingredients": [["StoneBlock", 5], ["LunarOre", 1]]},
	{"result": "CrystalBlock", "amount": 5, "ingredients": [["StoneBlock", 5], ["CrystalShard", 1]]},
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


func test_terrain_brick_items_recipes_and_block_mappings() -> void:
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
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(
			"Picksaw should mine " + str(item_id)).is_true()
		assert_int(int(world.GetVoxelModel(cell))).override_failure_message(
			item_id + " block should be removed after mining").is_equal(0)
	await Helper.dispose_world(self, world)
