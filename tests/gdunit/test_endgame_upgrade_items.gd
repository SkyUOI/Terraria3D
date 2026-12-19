extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Trimarang": 5298,
	"Chik": 3283,
	"LightningStrike": 6155,
	"VelociraptorMountItem": 5510,
	"DrillContainmentUnit": 2768,
	"HealingPotion": 188,
	"ManaPotion": 189,
	"SuperHealingPotion": 3544,
	"SuperManaPotion": 2209,
	"LightKey": 3092,
	"NightKey": 3091,
	"MinecartPowerup": 5289,
	"ChestLock": 5328,
}

const RECIPES := [
	{"result": "Trimarang", "amount": 1, "ingredients": [["EnchantedBoomerang", 1], ["Shroomerang", 1], ["IceBoomerang", 1]]},
	{"result": "Chik", "amount": 1, "ingredients": [["WoodYoyo", 1], ["CrystalShard", 15], ["SoulofLight", 10]]},
	{"result": "LightningStrike", "amount": 1, "ingredients": [["ThunderStaff", 1], ["AdamantiteBar", 24], ["SoulofNight", 20]]},
	{"result": "VelociraptorMountItem", "amount": 1, "ingredients": [["FossilOre", 20], ["Amber", 5], ["FallenStar", 5]]},
	{"result": "DrillContainmentUnit", "amount": 1, "ingredients": [["LunarBar", 40], ["ChlorophyteBar", 40], ["ShroomiteBar", 40], ["SpectreBar", 40], ["HellstoneBar", 40], ["MeteoriteBar", 40]]},
	{"result": "HealingPotion", "amount": 1, "ingredients": [["LesserHealingPotion", 2], ["GlowingMushroom", 1]]},
	{"result": "ManaPotion", "amount": 1, "ingredients": [["LesserManaPotion", 2], ["GlowingMushroom", 1]]},
	{"result": "SuperHealingPotion", "amount": 4, "ingredients": [["GreaterHealingPotion", 4], ["FragmentNebula", 1], ["FragmentSolar", 1], ["FragmentStardust", 1], ["FragmentVortex", 1]]},
	{"result": "SuperManaPotion", "amount": 8, "ingredients": [["GreaterManaPotion", 8], ["FallenStar", 2], ["Ectoplasm", 1]]},
	{"result": "LightKey", "amount": 1, "ingredients": [["SoulofLight", 15]]},
	{"result": "NightKey", "amount": 1, "ingredients": [["SoulofNight", 15]]},
	{"result": "MinecartPowerup", "amount": 1, "ingredients": [["MechanicalWheelPiece", 1], ["MechanicalWagonPiece", 1], ["MechanicalBatteryPiece", 1]]},
	{"result": "ChestLock", "amount": 1, "ingredients": [["Chain", 2], ["Bone", 5]]},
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


func test_endgame_upgrade_items_recipes_and_equipment() -> void:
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
		assert_int(int(player.CountInventoryItem(result_id))).is_equal(int(recipe.get("amount", 1)))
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
	for acc in ["VelociraptorMountItem", "DrillContainmentUnit"]:
		player.ClearMainInventory()
		player.GiveItem(str(acc), 1)
		assert_bool(player.EquipAccessory(str(acc))).override_failure_message(
			str(acc) + " should equip as accessory placeholder").is_true()
		player.SpecialEquip.ClearAccessoriesForTest()
	# Trimarang chain: craft all three boomerangs then upgrade.
	player.ClearMainInventory()
	player.GiveItem("EnchantedBoomerang", 1)
	player.GiveItem("Shroomerang", 1)
	player.GiveItem("IceBoomerang", 1)
	assert_bool(player.CraftItem("Trimarang")).is_true()
	assert_int(int(player.CountInventoryItem("Trimarang"))).is_equal(1)
	await Helper.dispose_world(self, world)
