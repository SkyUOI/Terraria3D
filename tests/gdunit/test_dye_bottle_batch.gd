extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# ITEM-STUB-DYE-BOTTLES runtime regression:
# - Newly iconed armor dyes apply through the real selected-item path and tint the player.
# - Representative newly iconed dye recipes craft/short-reject through CraftingSystem.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor").is_true()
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
	var cycle = world.DayCycleNode
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_dye_bottles_apply_craft_and_reject():
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]

	# 8 representative newly iconed armor dyes apply to the equipped appearance.
	player.ClearEquippedGear()
	player.ClearAppliedDye()
	for dye_id in ["RedandBlackDye", "BrightRedDye", "RainbowDye", "SolarDye",
			"PinkGelDye", "FogboundDye", "BloodbathDye", "LokisDye"]:
		player.ClearMainInventory()
		player.GiveItem(str(dye_id), 1)
		assert_bool(player.SelectItemById(str(dye_id))).override_failure_message(
			"Select " + str(dye_id)).is_true()
		player.UseSelectedItem()
		assert_str(str(player.AppliedDyeId)).override_failure_message(
			"Apply " + str(dye_id)).is_equal(str(dye_id))
		assert_int(player.CountInventoryItem(str(dye_id))).override_failure_message(
			"Consume " + str(dye_id)).is_equal(0)
	player.ClearAppliedDye()
	assert_str(str(player.AppliedDyeId)).is_empty()

	# Recipe-backed dyes craft through the real crafting system and reject short ingredients.
	var cases := [
		["BrightRedDye", [["RedDye", 1], ["SilverDye", 1]]],
		["BlackAndWhiteDye", [["SilverDye", 1], ["BlackDye", 1]]],
		["FlameDye", [["RedDye", 1], ["OrangeDye", 1], ["YellowDye", 1]]],
		["IntenseRainbowDye", [["RainbowDye", 2]]],
	]
	for entry in cases:
		var result_id: String = str(entry[0])
		var ingredients: Array = entry[1]
		player.ClearMainInventory()
		for ing in ingredients:
			player.GiveItem(str(ing[0]), int(ing[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " should craft").is_true()
		assert_int(player.CountInventoryItem(result_id)).override_failure_message(
			result_id + " result count").is_equal(1)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var ing = ingredients[idx]
			var qty: int = int(ing[1]) - (1 if idx == ingredients.size() - 1 else 0)
			if qty > 0:
				player.GiveItem(str(ing[0]), qty)
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " should reject short ingredients").is_false()

	await Helper.dispose_world(self, world)
