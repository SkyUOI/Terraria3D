extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const NEW_ITEMS := {
	"SiltBlock": 424,
	"GreenThread": 255,
	"UltrabrightTorch": 2274,
	"RedStucco": 611,
	"YellowStucco": 612,
	"GreenStucco": 613,
	"GrayStucco": 614,
	"LivingFireBlock": 2701,
	"LivingCursedFireBlock": 2751,
	"LivingDemonFireBlock": 2752,
	"LivingFrostFireBlock": 2753,
	"LivingIchorBlock": 2754,
	"LivingUltrabrightFireBlock": 2755,
	"ActiveStoneBlock": 511,
	"InactiveStoneBlock": 512,
	"CorruptSandstone": 3276,
	"CrimsonSandstone": 3277,
	"HallowSandstone": 3339,
	"LesionBlock": 3955,
	"TeamBlockRed": 3621,
	"TeamBlockPink": 3636,
	"TeamBlockWhite": 3637,
	"PineTreeBlock": 1872,
}

const TILE_IDS := {
	"SiltBlock": 123,
	"RedStucco": 153,
	"YellowStucco": 154,
	"GreenStucco": 155,
	"GrayStucco": 156,
	"LivingFireBlock": 336,
	"LivingCursedFireBlock": 340,
	"LivingDemonFireBlock": 341,
	"LivingFrostFireBlock": 342,
	"LivingIchorBlock": 343,
	"LivingUltrabrightFireBlock": 344,
	"ActiveStoneBlock": 130,
	"InactiveStoneBlock": 131,
	"CorruptSandstone": 400,
	"CrimsonSandstone": 401,
	"HallowSandstone": 403,
	"LesionBlock": 474,
	"TeamBlockRed": 426,
	"TeamBlockPink": 433,
	"TeamBlockWhite": 434,
	"PineTreeBlock": 170,
}

const RECIPES := [
	{"result": "RedStucco", "amount": 10, "ingredients": [["SiltBlock", 1], ["ClayBlock", 10]]},
	{"result": "YellowStucco", "amount": 10, "ingredients": [["SiltBlock", 1], ["SandBlock", 10]]},
	{"result": "GreenStucco", "amount": 10, "ingredients": [["SiltBlock", 1], ["StoneBlock", 10], ["GreenThread", 1]]},
	{"result": "GrayStucco", "amount": 10, "ingredients": [["SiltBlock", 1], ["StoneBlock", 10]]},
	{"result": "LivingCursedFireBlock", "amount": 20, "ingredients": [["LivingFireBlock", 20], ["CursedFlame", 1]]},
	{"result": "LivingDemonFireBlock", "amount": 20, "ingredients": [["LivingFireBlock", 20], ["DemonTorch", 1]]},
	{"result": "LivingFrostFireBlock", "amount": 20, "ingredients": [["LivingFireBlock", 20], ["IceBlock", 10]]},
	{"result": "LivingIchorBlock", "amount": 20, "ingredients": [["LivingFireBlock", 20], ["Ichor", 1]]},
	{"result": "LivingUltrabrightFireBlock", "amount": 20, "ingredients": [["LivingFireBlock", 20], ["UltrabrightTorch", 2]]},
	{"result": "ActiveStoneBlock", "amount": 1, "ingredients": [["StoneBlock", 1], ["Wire", 1]]},
	{"result": "InactiveStoneBlock", "amount": 1, "ingredients": [["StoneWall", 4], ["Wire", 1]]},
	{"result": "LesionBlock", "amount": 1, "ingredients": [["EbonstoneBlock", 2]]},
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


func _supported_air_cell(world: Node, player: CharacterBody3D, offset: Vector3i) -> Vector3i:
	# Falling blocks such as SiltBlock stay in place only when the cell below is solid.
	var base := Vector3i((player.global_position / 0.5).floor())
	var x := base.x + offset.x
	var z := base.z + offset.z
	for y in range(base.y + 30, base.y - 30, -1):
		var cell := Vector3i(x, y, z)
		if int(world.GetVoxelModel(cell)) == 0 \
				and int(world.GetVoxelModel(cell + Vector3i.DOWN)) > 0:
			return cell
	return _air_cell(world, player, offset)


func test_special_terrain_items_recipes_and_block_mappings() -> void:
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
		if TILE_IDS.has(str(item_id)):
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
	for item_id in TILE_IDS:
		var offset := Vector3i(-10 - (idx % 8) * 2, 0, -4 - (idx / 8) * 2)
		var cell := _supported_air_cell(world, player, offset) if str(item_id) == "SiltBlock" \
			else _air_cell(world, player, offset)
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
