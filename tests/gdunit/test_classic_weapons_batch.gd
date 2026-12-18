extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Shuriken": 42,
	"Vilethorn": 64,
	"Musket": 96,
	"BallOHurt": 162,
	"BlueMoon": 163,
	"TheRottedFork": 802,
	"Grenade": 168,
	"StickyGrenade": 2586,
	"BouncyGrenade": 3116,
	"PartyGirlGrenade": 3548,
	"Sandgun": 266,
	"Blowpipe": 281,
	"Blowgun": 986,
	"BreathingReed": 186,
	"Flamethrower": 506,
	"Megashark": 533,
	"Frostbrand": 676,
	"Boomstick": 964,
	"CrimsonRod": 1256,
	"BloodyMachete": 1825,
	"BladedGlove": 1827,
	"RedRyder": 1870,
	"Revolver": 2269,
	"Gatligator": 2270,
	"WandofFrosting": 5147,
	"StickyGlowstick": 286,
	"BouncyGlowstick": 3112,
	"SpelunkerGlowstick": 3002,
	"IllegalGunParts": 324,
}

const RECIPES := [
	{"result": "Sandgun", "amount": 1, "ingredients": [["IllegalGunParts", 1], ["AntlionMandible", 10], ["Topaz", 5]]},
	{"result": "Flamethrower", "amount": 1, "ingredients": [["IronBar", 20], ["IllegalGunParts", 1], ["SoulofFright", 20]]},
	{"result": "Megashark", "amount": 1, "ingredients": [["Minishark", 1], ["IllegalGunParts", 1], ["SharkFin", 5], ["SoulofMight", 20]]},
	{"result": "StickyGrenade", "amount": 5, "ingredients": [["Grenade", 5], ["Gel", 1]]},
	{"result": "BouncyGrenade", "amount": 2, "ingredients": [["Grenade", 2], ["PinkGel", 1]]},
	{"result": "StickyGlowstick", "amount": 5, "ingredients": [["Glowstick", 5], ["Gel", 1]]},
	{"result": "BouncyGlowstick", "amount": 5, "ingredients": [["Glowstick", 5], ["PinkGel", 1]]},
	{"result": "WandofFrosting", "amount": 1, "ingredients": [["WandOfSparking", 1], ["IceTorch", 99]]},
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


func test_classic_weapons_items_recipes_and_drops() -> void:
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

	# Ice Mimic hardmode 4-way pool approximation: Frostbrand 25% verified in Bestiary.
	for _i in range(50):
		world.WorldEvents.RecordBestiaryKill("IceMimic")
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var entry = ui.find_child("Entry_IceMimic", true, false)
	assert_object(entry).is_not_null()
	if entry != null: entry.emit_signal("pressed")
	await get_tree().process_frame
	var found: Dictionary = {}
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		for row in drop_list.get_children(): found[str(row.get_meta("item_id", ""))] = true
	assert_bool(found.has("Frostbrand")).override_failure_message(
		"IceMimic drop list missing Frostbrand (has %s)" % str(found.keys())).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
