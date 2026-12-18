extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Wrench": 509,
	"WireCutter": 510,
	"Bell": 507,
	"Lever": 513,
	"RedPressurePlate": 529,
	"GreenPressurePlate": 541,
	"GrayPressurePlate": 542,
	"BrownPressurePlate": 543,
	"BluePressurePlate": 852,
	"YellowPressurePlate": 853,
	"LihzahrdPressurePlate": 1151,
	"Timer1Second": 583,
	"Timer3Second": 584,
	"Timer5Second": 585,
	"InletPump": 581,
	"OutletPump": 582,
	"Detonator": 3545,
	"Actuator": 849,
	"WirePipe": 3616,
	"WireBulb": 3629,
	"ConveyorBeltLeft": 3609,
	"ConveyorBeltRight": 3610,
	"ProjectilePressurePad": 3707,
	"LandMine": 937,
	"Explosives": 580,
	"SuperDartTrap": 1146,
	"FlameTrap": 1147,
	"SpikyBallTrap": 1148,
	"SpearTrap": 1149,
	"VenomDartTrap": 5135,
	"SnowballLauncher": 951,
	"BunnyCannon": 1337,
	"ConfettiCannon": 3369,
	"MinecartTrack": 2340,
	"PressureTrack": 2492,
	"BoosterTrack": 2739,
	"TinkerersWorkshop": 398,
	"Autohammer": 1551,
	"Sawmill": 363,
	"Loom": 332,
	"Hellforge": 221,
	"ClayPot": 222,
	"CookingPot": 345,
	"Sign": 171,
	"Tombstone": 321,
	"PiggyBank": 87,
	"Safe": 346,
}

const RECIPES := [
	{"result": "Timer1Second", "amount": 1, "ingredients": [["GoldWatch", 1], ["Wire", 1]]},
	{"result": "Timer3Second", "amount": 1, "ingredients": [["SilverWatch", 1], ["Wire", 1]]},
	{"result": "Timer5Second", "amount": 1, "ingredients": [["CopperWatch", 1], ["Wire", 1]]},
	{"result": "InletPump", "amount": 1, "ingredients": [["IronBar", 10], ["Wire", 2]]},
	{"result": "OutletPump", "amount": 1, "ingredients": [["IronBar", 10], ["Wire", 2]]},
	{"result": "ConveyorBeltLeft", "amount": 1, "ingredients": [["ConveyorBeltRight", 1]]},
	{"result": "ConveyorBeltRight", "amount": 1, "ingredients": [["ConveyorBeltLeft", 1]]},
	{"result": "Explosives", "amount": 1, "ingredients": [["Dynamite", 3], ["Wire", 1]]},
	{"result": "VenomDartTrap", "amount": 1, "ingredients": [["DartTrap", 1], ["SpiderFang", 2]]},
	{"result": "MinecartTrack", "amount": 50, "ingredients": [["IronBar", 1], ["Wood", 1]]},
	{"result": "PressureTrack", "amount": 1, "ingredients": [["MinecartTrack", 1], ["GrayPressurePlate", 1]]},
	{"result": "Sawmill", "amount": 1, "ingredients": [["Wood", 10], ["IronBar", 2], ["Chain", 1]]},
	{"result": "Loom", "amount": 1, "ingredients": [["Wood", 12]]},
	{"result": "ClayPot", "amount": 1, "ingredients": [["ClayBlock", 5]]},
	{"result": "CookingPot", "amount": 1, "ingredients": [["IronBar", 10], ["Wood", 2]]},
	{"result": "Sign", "amount": 1, "ingredients": [["Wood", 6]]},
	{"result": "ActuationRod", "amount": 1, "ingredients": [["Actuator", 50], ["IronBar", 10], ["Wire", 10]]},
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


func test_wiring_station_items_and_recipes() -> void:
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
