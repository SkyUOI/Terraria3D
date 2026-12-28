extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const NEW_ITEMS := {
	"Sandstone": 3271,
	"FleshBlock": 763,
	"LihzahrdBrick": 1101,
	"ShimmerBlock": 5349,
	"PearlsandBlock": 408,
	"BlueBrick": 134,
	"GreenBrick": 137,
	"PinkBrick": 139,
}

# item id -> [block id, break drop item id]
const MAPPINGS := {
	"Sandstone": ["Sandstone", "Sandstone"],
	"FleshBlock": ["FleshBlock", "FleshBlock"],
	"LihzahrdBrick": ["LihzahrdBrick", "LihzahrdBrick"],
	"ShimmerBlock": ["ShimmerBlock", "ShimmerBlock"],
	"PearlsandBlock": ["Pearlsand", "PearlsandBlock"],
	"BlueBrick": ["BlueDungeonBrick", "BlueBrick"],
	"GreenBrick": ["GreenDungeonBrick", "GreenBrick"],
	"PinkBrick": ["PinkDungeonBrick", "PinkBrick"],
	"EbonstoneBlock": ["Ebonstone", "EbonstoneBlock"],
	"CrimstoneBlock": ["Crimstone", "CrimstoneBlock"],
	"PearlstoneBlock": ["Pearlstone", "PearlstoneBlock"],
}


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
	for dy in range(4, 26):
		var cell := base + offset + Vector3i(0, dy, 0)
		if int(world.GetVoxelModel(cell)) == 0: return cell
	return base + offset + Vector3i(0, 12, 0)


func test_placeable_terrain_items_recipes_and_block_mappings() -> void:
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

	# Sandstone: 1 Sand + 1 Stone @ Solidifier (mapped Furnace). Flesh Block: 2 Crimstone @ Meat Grinder (mapped Furnace).
	for recipe in [
		{"result": "Sandstone", "ingredients": [["SandBlock", 1], ["StoneBlock", 1]]},
		{"result": "FleshBlock", "ingredients": [["CrimstoneBlock", 2]]},
	]:
		var result_id := str(recipe["result"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).is_equal(1)
		for entry in ingredients:
			assert_int(int(player.CountInventoryItem(str(entry[0])))).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var qty := int(entry[1]) - (1 if idx == ingredients.size() - 1 else 0)
			if qty > 0: player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()

	# All mappings: place item -> voxel block id, then break block -> correct drop item id.
	var idx := 0
	for item_id in MAPPINGS:
		var expected: Array = MAPPINGS[item_id]
		var cell := _air_cell(world, player, Vector3i(-4 - idx, 0, -4))
		idx += 1
		# Falling terrain (Pearlsand) needs solid support below in this placement mapping check.
		if str(expected[0]) == "Pearlsand":
			world.SetVoxelForTest(cell + Vector3i.DOWN, "Stone")
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_bool(player.SelectItemById(str(item_id))).override_failure_message(
			"Select failed " + str(item_id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"PlaceSelectedBlockAt failed for " + str(item_id)).is_true()
		assert_str(str(world.GetVoxelBlockId(cell))).override_failure_message(
			item_id + " placed wrong block").is_equal(str(expected[0]))
		assert_str(str(world.GetBlockDropItemId(str(expected[0])))).override_failure_message(
			"Drop mapping wrong for " + str(item_id)).is_equal(str(expected[1]))
		# LihzahrdBrick (tile 226) takes pickPower/4 = 52 per Picksaw hit (2 hits);
		# other terrain blocks break in one hit.
		var mined_picksaw := false
		for _hit in range(4):
			if bool(player.HitVoxelWithTool(cell, "Picksaw")):
				mined_picksaw = true
				break
		assert_bool(mined_picksaw).override_failure_message(
			"Picksaw should mine " + str(item_id)).is_true()
		assert_int(int(world.GetVoxelModel(cell))).override_failure_message(
			item_id + " block should be removed after mining").is_equal(0)
		if str(expected[0]) == "Pearlsand":
			world.SetVoxelForTest(cell + Vector3i.DOWN, "Air")
	await Helper.dispose_world(self, world)
