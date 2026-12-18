extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"HighVelocityBullet": 1302,
	"VenomBullet": 1342,
	"PartyBullet": 1349,
	"NanoBullet": 1350,
	"ExplodingBullet": 1351,
	"GoldenBullet": 1352,
	"BoneArrow": 3003,
	"ShimmerArrow": 5348,
	"Nail": 3108,
	"Seed": 283,
	"Flare": 931,
	"BlueFlare": 1614,
	"SpelunkerFlare": 5377,
	"CursedFlare": 5378,
	"RainbowFlare": 5379,
	"ShimmerFlare": 5380,
	"RocketII": 772,
	"RocketIII": 773,
	"RocketIV": 774,
	"ClusterRocketI": 4445,
	"ClusterRocketII": 4446,
	"WetRocket": 4447,
	"LavaRocket": 4448,
	"HoneyRocket": 4449,
	"DryRocket": 4459,
	"MiniNukeI": 4457,
	"MiniNukeII": 4458,
	"Javelin": 3094,
	"EmptyBullet": 1432,
	"Cog": 1344,
	"Confetti": 1345,
	"Nanites": 1346,
	"ExplosivePowder": 1347,
	"GoldDust": 1348,
}

const RECIPES := [
	{"result": "HighVelocityBullet", "amount": 50, "ingredients": [["EmptyBullet", 50], ["Cog", 1]]},
	{"result": "VenomBullet", "amount": 50, "ingredients": [["EmptyBullet", 50], ["VialofVenom", 1]]},
	{"result": "PartyBullet", "amount": 50, "ingredients": [["EmptyBullet", 50], ["Confetti", 1]]},
	{"result": "NanoBullet", "amount": 50, "ingredients": [["EmptyBullet", 50], ["Nanites", 1]]},
	{"result": "ExplodingBullet", "amount": 50, "ingredients": [["EmptyBullet", 50], ["ExplosivePowder", 1]]},
	{"result": "GoldenBullet", "amount": 50, "ingredients": [["EmptyBullet", 50], ["GoldDust", 1]]},
	{"result": "SpelunkerFlare", "amount": 1, "ingredients": [["Flare", 1], ["SpelunkerGlowstick", 1]]},
	{"result": "CursedFlare", "amount": 33, "ingredients": [["Flare", 33], ["CursedFlame", 1]]},
	{"result": "MiniNukeI", "amount": 100, "ingredients": [["RocketIII", 100], ["ShroomiteBar", 1]]},
	{"result": "MiniNukeII", "amount": 100, "ingredients": [["RocketIV", 100], ["ShroomiteBar", 1]]},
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


func test_ammo_flare_items_and_recipes() -> void:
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
