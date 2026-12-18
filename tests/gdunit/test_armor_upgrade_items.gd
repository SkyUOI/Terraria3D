extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Goggles": 37,
	"GreenCap": 867,
	"VikingHelmet": 879,
	"Gi": 2277,
	"MoonLordLegs": 5001,
	"DeadMansSweater": 5007,
	"FlinxFurCoat": 5068,
	"UpgradedMiningHead": 5588,
	"UpgradedMiningBody": 5589,
	"UpgradedMiningLegs": 5590,
	"UpgradedFishingHead": 5591,
	"UpgradedFishingBody": 5592,
	"UpgradedFishingLegs": 5593,
}

const RECIPES := [
	{"result": "Goggles", "amount": 1, "ingredients": [["Lens", 2]]},
	{"result": "FlinxFurCoat", "amount": 1, "ingredients": [["Silk", 10], ["FlinxFur", 8], ["GoldBar", 8]]},
	{"result": "UpgradedMiningHead", "amount": 1, "ingredients": [["MiningHelmet", 1], ["MythrilBar", 10]]},
	{"result": "UpgradedMiningBody", "amount": 1, "ingredients": [["MiningShirt", 1], ["MythrilBar", 10]]},
	{"result": "UpgradedMiningLegs", "amount": 1, "ingredients": [["MiningPants", 1], ["MythrilBar", 10]]},
	{"result": "UpgradedFishingHead", "amount": 1, "ingredients": [["AnglerHat", 1], ["MythrilBar", 10]]},
	{"result": "UpgradedFishingBody", "amount": 1, "ingredients": [["AnglerVest", 1], ["MythrilBar", 10]]},
	{"result": "UpgradedFishingLegs", "amount": 1, "ingredients": [["AnglerPants", 1], ["MythrilBar", 10]]},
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


func test_armor_upgrade_items_recipes_equip_and_drops() -> void:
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
		assert_int(int(player.CountInventoryItem(result_id))).is_equal(1)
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

	# Equip each armor piece into its mapped head/body/legs slot and verify vanilla defense.
	# Sequential same-slot equips swap out the previous piece, so each defense check sees
	# exactly one newly equipped piece against the unarmored base defense.
	var expected_head := {
		"Goggles": 1, "GreenCap": 2, "VikingHelmet": 4,
		"UpgradedMiningHead": 10, "UpgradedFishingHead": 10,
	}
	var expected_body := {
		"Gi": 4, "DeadMansSweater": 4, "FlinxFurCoat": 1,
		"UpgradedMiningBody": 12, "UpgradedFishingBody": 12,
	}
	var expected_legs := {
		"MoonLordLegs": 3, "UpgradedMiningLegs": 11, "UpgradedFishingLegs": 11,
	}
	var base_defense := int(player.EffectiveDefense)
	var fixed_slot_bonus := 0
	for group in [expected_head, expected_body, expected_legs]:
		for item_id in group:
			player.ClearMainInventory()
			player.GiveItem(str(item_id), 1)
			assert_bool(player.EquipSelectedArmor(str(item_id))).override_failure_message(
				str(item_id) + " should equip in its armor slot").is_true()
			var expected_total := base_defense + fixed_slot_bonus + int(group[item_id])
			assert_int(int(player.EffectiveDefense)).override_failure_message(
				str(item_id) + " defense total").is_equal(expected_total)
		fixed_slot_bonus += int(group[group.keys()[-1]])

	# Viking Helmet drop from Armored Viking (1/50) verified in Bestiary.
	for _i in range(50):
		world.WorldEvents.RecordBestiaryKill("ArmoredViking")
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var entry = ui.find_child("Entry_ArmoredViking", true, false)
	assert_object(entry).is_not_null()
	if entry != null: entry.emit_signal("pressed")
	await get_tree().process_frame
	var found: Dictionary = {}
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		for row in drop_list.get_children(): found[str(row.get_meta("item_id", ""))] = true
	assert_bool(found.has("VikingHelmet")).override_failure_message(
		"ArmoredViking drop list missing VikingHelmet (has %s)" % str(found.keys())).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
