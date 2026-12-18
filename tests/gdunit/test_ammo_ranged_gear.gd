extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"IronShortsword": 6,
	"SilverShortsword": 3513,
	"GoldShortsword": 3519,
	"BluePhasesaber": 3764,
	"RedPhasesaber": 3765,
	"GreenPhasesaber": 3766,
	"PurplePhasesaber": 3767,
	"WhitePhasesaber": 3768,
	"YellowPhasesaber": 3769,
	"OrangePhasesaber": 4259,
	"PinkPhaseblade": 5535,
	"RainbowPhaseblade": 5670,
	"CobaltRepeater": 435,
	"MythrilRepeater": 436,
	"AdamantiteRepeater": 481,
	"PalladiumRepeater": 1187,
	"OrichalcumRepeater": 1194,
	"TitaniumRepeater": 1201,
	"HallowedRepeater": 578,
	"MoltenFury": 120,
	"DaoofPow": 389,
	"CobaltNaginata": 537,
	"FlamingArrow": 41,
	"JestersArrow": 51,
	"HellfireArrow": 265,
	"HolyArrow": 516,
	"CursedArrow": 545,
	"FrostburnArrow": 988,
	"ChlorophyteArrow": 1235,
	"IchorArrow": 1334,
	"VenomArrow": 1341,
	"MoonlordArrow": 3568,
	"MeteorShot": 234,
	"SilverBullet": 278,
	"CrystalBullet": 515,
	"CursedBullet": 546,
	"ChlorophyteBullet": 1179,
	"IchorBullet": 1335,
	"MoonlordBullet": 3567,
	"TungstenBullet": 4915,
	"PoisonDart": 1310,
	"CursedDart": 3010,
	"IchorDart": 3011,
	"EndlessQuiver": 3103,
	"EndlessMusketPouch": 3104,
	"CrystalShard": 502,
	"LightShard": 528,
	"UnicornHorn": 526,
	"VialofVenom": 1339,
	"PinkPearl": 4414,
}

const RECIPES := [
	{"result": "IronShortsword", "amount": 1, "ingredients": [["IronBar", 6]]},
	{"result": "SilverShortsword", "amount": 1, "ingredients": [["SilverBar", 6]]},
	{"result": "GoldShortsword", "amount": 1, "ingredients": [["GoldBar", 6]]},
	{"result": "BluePhasesaber", "amount": 1, "ingredients": [["BluePhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "RedPhasesaber", "amount": 1, "ingredients": [["RedPhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "GreenPhasesaber", "amount": 1, "ingredients": [["GreenPhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "PurplePhasesaber", "amount": 1, "ingredients": [["PurplePhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "WhitePhasesaber", "amount": 1, "ingredients": [["WhitePhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "YellowPhasesaber", "amount": 1, "ingredients": [["YellowPhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "OrangePhasesaber", "amount": 1, "ingredients": [["OrangePhaseblade", 1], ["CrystalShard", 25]]},
	{"result": "PinkPhaseblade", "amount": 1, "ingredients": [["MeteoriteBar", 15], ["PinkPearl", 1]]},
	{"result": "RainbowPhaseblade", "amount": 1, "ingredients": [["MeteoriteBar", 15], ["Amethyst", 3], ["Topaz", 3], ["Sapphire", 3], ["Emerald", 3], ["Ruby", 3], ["Diamond", 3], ["Amber", 3]]},
	{"result": "CobaltRepeater", "amount": 1, "ingredients": [["CobaltBar", 10]]},
	{"result": "MythrilRepeater", "amount": 1, "ingredients": [["MythrilBar", 10]]},
	{"result": "AdamantiteRepeater", "amount": 1, "ingredients": [["AdamantiteBar", 12]]},
	{"result": "PalladiumRepeater", "amount": 1, "ingredients": [["PalladiumBar", 12]]},
	{"result": "OrichalcumRepeater", "amount": 1, "ingredients": [["OrichalcumBar", 12]]},
	{"result": "TitaniumRepeater", "amount": 1, "ingredients": [["TitaniumBar", 13]]},
	{"result": "HallowedRepeater", "amount": 1, "ingredients": [["HallowedBar", 12]]},
	{"result": "MoltenFury", "amount": 1, "ingredients": [["HellstoneBar", 15]]},
	{"result": "DaoofPow", "amount": 1, "ingredients": [["DarkShard", 1], ["LightShard", 1], ["SoulofNight", 7], ["SoulofLight", 7]]},
	{"result": "CobaltNaginata", "amount": 1, "ingredients": [["CobaltBar", 10]]},
	{"result": "FlamingArrow", "amount": 10, "ingredients": [["WoodenArrow", 10], ["Torch", 1]]},
	{"result": "JestersArrow", "amount": 10, "ingredients": [["WoodenArrow", 10], ["FallenStar", 1]]},
	{"result": "HellfireArrow", "amount": 100, "ingredients": [["WoodenArrow", 100], ["HellstoneBar", 1]]},
	{"result": "HolyArrow", "amount": 200, "ingredients": [["WoodenArrow", 200], ["PixieDust", 3], ["UnicornHorn", 1]]},
	{"result": "CursedArrow", "amount": 150, "ingredients": [["WoodenArrow", 150], ["CursedFlame", 1]]},
	{"result": "FrostburnArrow", "amount": 10, "ingredients": [["WoodenArrow", 10], ["IceTorch", 1]]},
	{"result": "ChlorophyteArrow", "amount": 150, "ingredients": [["ChlorophyteBar", 1]]},
	{"result": "IchorArrow", "amount": 150, "ingredients": [["WoodenArrow", 150], ["Ichor", 1]]},
	{"result": "VenomArrow", "amount": 35, "ingredients": [["WoodenArrow", 35], ["VialofVenom", 1]]},
	{"result": "MoonlordArrow", "amount": 333, "ingredients": [["LunarBar", 1]]},
	{"result": "MeteorShot", "amount": 70, "ingredients": [["MusketBall", 70], ["MeteoriteBar", 1]]},
	{"result": "SilverBullet", "amount": 70, "ingredients": [["MusketBall", 70], ["SilverBar", 1]]},
	{"result": "CrystalBullet", "amount": 100, "ingredients": [["MusketBall", 100], ["CrystalShard", 1]]},
	{"result": "CursedBullet", "amount": 150, "ingredients": [["MusketBall", 150], ["CursedFlame", 1]]},
	{"result": "ChlorophyteBullet", "amount": 60, "ingredients": [["MusketBall", 60], ["ChlorophyteBar", 1]]},
	{"result": "IchorBullet", "amount": 150, "ingredients": [["MusketBall", 150], ["Ichor", 1]]},
	{"result": "MoonlordBullet", "amount": 333, "ingredients": [["LunarBar", 1]]},
	{"result": "TungstenBullet", "amount": 70, "ingredients": [["MusketBall", 70], ["TungstenBar", 1]]},
	{"result": "PoisonDart", "amount": 100, "ingredients": [["Stinger", 1]]},
	{"result": "CursedDart", "amount": 100, "ingredients": [["CursedFlame", 1]]},
	{"result": "IchorDart", "amount": 100, "ingredients": [["Ichor", 1]]},
	{"result": "EndlessQuiver", "amount": 1, "ingredients": [["WoodenArrow", 9999]]},
	{"result": "EndlessMusketPouch", "amount": 1, "ingredients": [["MusketBall", 9999]]},
]

const DROP_EXPECTATIONS := {
	"LightMummy": ["TrifoldMap", "LightShard"],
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


func test_ammo_ranged_gear_items_icons_and_recipes() -> void:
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

	# Ammo stacks merge in inventory and follow 999 MaxStack (Endless items stay 1).
	player.ClearMainInventory()
	player.GiveItem("ChlorophyteArrow", 1200)
	assert_int(int(player.CountInventoryItem("ChlorophyteArrow"))).is_equal(1200)
	player.ClearMainInventory()
	player.GiveItem("EndlessQuiver", 1)
	assert_int(int(player.CountInventoryItem("EndlessQuiver"))).is_equal(1)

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
			var qty := int(entry[1])
			if idx == ingredients.size() - 1:
				qty -= 1
			if qty > 0:
				player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)


func test_ammo_ranged_gear_loot_tables_in_bestiary() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in DROP_EXPECTATIONS:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message("Missing Bestiary entry " + str(type_id)).is_not_null()
		if entry == null:
			continue
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children():
				found[str(row.get_meta("item_id", ""))] = true
		for item_id in DROP_EXPECTATIONS[type_id]:
			assert_bool(found.has(str(item_id))).override_failure_message(
				"Bestiary drop row missing %s for %s (has %s)" % [str(item_id), str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
