extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"MetalDetector": 3102,
	"LifeformAnalyzer": 3118,
	"DPSMeter": 3119,
	"Stopwatch": 3099,
	"Radar": 3084,
	"GoblinTech": 3121,
	"REK": 3122,
	"PDA": 3123,
	"CellPhone": 3124,
	"Toolbelt": 407,
	"LaserRuler": 2799,
	"MechanicalLens": 3619,
}

const RECIPES := [
	{"result": "GoblinTech", "amount": 1, "ingredients": [["MetalDetector", 1], ["Stopwatch", 1], ["DPSMeter", 1]]},
	{"result": "REK", "amount": 1, "ingredients": [["TallyCounter", 1], ["LifeformAnalyzer", 1], ["Radar", 1]]},
	{"result": "PDA", "amount": 1, "ingredients": [["GPS", 1], ["FishFinder", 1], ["GoblinTech", 1], ["REK", 1]]},
	{"result": "CellPhone", "amount": 1, "ingredients": [["PDA", 1], ["MagicMirror", 1]]},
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


func test_info_gadget_items_recipes_equip_and_drops() -> void:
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
	for acc in ["MetalDetector", "LifeformAnalyzer", "DPSMeter", "Stopwatch", "Radar", "GoblinTech", "REK", "PDA", "Toolbelt", "LaserRuler", "MechanicalLens"]:
		player.ClearMainInventory()
		player.GiveItem(str(acc), 1)
		assert_bool(player.EquipAccessory(str(acc))).override_failure_message(
			str(acc) + " should equip as accessory").is_true()
		player.SpecialEquip.ClearAccessoriesForTest()
	# Metal Detector 1/2 from Lost Girl and Nymph verified in Bestiary.
	for type_id in ["LostGirl", "Nymph"]:
		for _i in range(50): world.WorldEvents.RecordBestiaryKill(str(type_id))
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in ["LostGirl", "Nymph"]:
		var entry = ui.find_child("Entry_" + type_id, true, false)
		assert_object(entry).override_failure_message("Missing Bestiary entry " + type_id).is_not_null()
		if entry == null: continue
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children(): found[str(row.get_meta("item_id", ""))] = true
		assert_bool(found.has("MetalDetector")).override_failure_message(
			"%s drop list missing MetalDetector (has %s)" % [type_id, str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
