extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"SmokeBomb": 1168,
	"StickyDynamite": 2896,
	"BouncyDynamite": 3547,
	"ScarabBomb": 4423,
	"WetBomb": 4824,
	"LavaBomb": 4825,
	"HoneyBomb": 4826,
	"DryBomb": 4827,
	"DirtBomb": 4908,
	"DirtStickyBomb": 4909,
	"FreezeBomb": 5542,
	"SuperBomb": 5594,
	"SuperStickyBomb": 5595,
	"RecallPotion": 2350,
	"GenderChangePotion": 2756,
	"WormholePotion": 2997,
}

const RECIPES := [
	{"result": "StickyDynamite", "amount": 1, "ingredients": [["Dynamite", 1], ["Gel", 1]]},
	{"result": "BouncyDynamite", "amount": 1, "ingredients": [["Dynamite", 1], ["PinkGel", 1]]},
	{"result": "ScarabBomb", "amount": 1, "ingredients": [["Bomb", 1], ["FossilOre", 1]]},
	{"result": "DirtBomb", "amount": 1, "ingredients": [["Bomb", 1], ["DirtBlock", 25]]},
	{"result": "DirtStickyBomb", "amount": 1, "ingredients": [["DirtBomb", 1], ["Gel", 1]]},
	{"result": "SuperBomb", "amount": 5, "ingredients": [["Bomb", 5], ["CobaltBar", 1]]},
	{"result": "SuperStickyBomb", "amount": 1, "ingredients": [["SuperBomb", 1], ["Gel", 1]]},
	{"result": "RecallPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["SpecularFish", 1], ["Daybloom", 1]]},
	{"result": "GenderChangePotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Daybloom", 1], ["Moonglow", 1], ["Blinkroot", 1], ["Waterleaf", 1], ["Deathweed", 1], ["Shiverthorn", 1], ["Fireblossom", 1]]},
	{"result": "WormholePotion", "amount": 3, "ingredients": [["BottledWater", 3], ["SpecularFish", 1], ["Blinkroot", 1]]},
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


func test_explosives_potions_items_and_recipes() -> void:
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
