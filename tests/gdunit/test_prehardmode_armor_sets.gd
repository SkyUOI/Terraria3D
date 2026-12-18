extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"Ebonwood": 619,
	"RichMahogany": 620,
	"Pearlwood": 621,
	"Shadewood": 911,
	"BorealWood": 2503,
	"PalmWood": 2504,
	"TinOre": 699,
	"LeadOre": 700,
	"TungstenOre": 701,
	"PlatinumOre": 702,
	"TinBar": 703,
	"LeadBar": 704,
	"TungstenBar": 705,
	"PlatinumBar": 706,
	"Cactus": 276,
	"SpiderFang": 2607,
	"PinkThread": 981,
	"EbonwoodHelmet": 730,
	"EbonwoodBreastplate": 731,
	"EbonwoodGreaves": 732,
	"RichMahoganyHelmet": 733,
	"RichMahoganyBreastplate": 734,
	"RichMahoganyGreaves": 735,
	"PearlwoodHelmet": 736,
	"PearlwoodBreastplate": 737,
	"PearlwoodGreaves": 738,
	"ShadewoodHelmet": 924,
	"ShadewoodBreastplate": 925,
	"ShadewoodGreaves": 926,
	"BorealWoodHelmet": 2509,
	"BorealWoodBreastplate": 2510,
	"BorealWoodGreaves": 2511,
	"PalmWoodHelmet": 2512,
	"PalmWoodBreastplate": 2513,
	"PalmWoodGreaves": 2514,
	"TinHelmet": 687,
	"TinChainmail": 688,
	"TinGreaves": 689,
	"LeadHelmet": 690,
	"LeadChainmail": 691,
	"LeadGreaves": 692,
	"TungstenHelmet": 693,
	"TungstenChainmail": 694,
	"TungstenGreaves": 695,
	"PlatinumHelmet": 696,
	"PlatinumChainmail": 697,
	"PlatinumGreaves": 698,
	"CactusHelmet": 894,
	"CactusBreastplate": 895,
	"CactusLeggings": 896,
	"PumpkinHelmet": 1731,
	"PumpkinBreastplate": 1732,
	"PumpkinLeggings": 1733,
	"SpiderMask": 2370,
	"SpiderBreastplate": 2371,
	"SpiderGreaves": 2372,
	"NinjaHood": 256,
	"NinjaShirt": 257,
	"NinjaPants": 258,
	"EskimoHood": 803,
	"EskimoCoat": 804,
	"EskimoPants": 805,
	"PinkEskimoHood": 978,
	"PinkEskimoCoat": 979,
	"PinkEskimoPants": 980,
	"RainHat": 1135,
	"RainCoat": 1136,
}

const ARMOR_DEFENSE := {
	"EbonwoodHelmet": 1,
	"EbonwoodBreastplate": 2,
	"EbonwoodGreaves": 1,
	"RichMahoganyHelmet": 1,
	"RichMahoganyBreastplate": 1,
	"RichMahoganyGreaves": 1,
	"PearlwoodHelmet": 2,
	"PearlwoodBreastplate": 3,
	"PearlwoodGreaves": 2,
	"ShadewoodHelmet": 1,
	"ShadewoodBreastplate": 2,
	"ShadewoodGreaves": 1,
	"BorealWoodHelmet": 1,
	"BorealWoodBreastplate": 1,
	"BorealWoodGreaves": 1,
	"PalmWoodHelmet": 1,
	"PalmWoodBreastplate": 1,
	"PalmWoodGreaves": 1,
	"TinHelmet": 2,
	"TinChainmail": 2,
	"TinGreaves": 1,
	"LeadHelmet": 3,
	"LeadChainmail": 3,
	"LeadGreaves": 2,
	"TungstenHelmet": 4,
	"TungstenChainmail": 5,
	"TungstenGreaves": 3,
	"PlatinumHelmet": 5,
	"PlatinumChainmail": 6,
	"PlatinumGreaves": 5,
	"CactusHelmet": 1,
	"CactusBreastplate": 1,
	"CactusLeggings": 1,
	"PumpkinHelmet": 2,
	"PumpkinBreastplate": 3,
	"PumpkinLeggings": 2,
	"SpiderMask": 5,
	"SpiderBreastplate": 8,
	"SpiderGreaves": 7,
	"NinjaHood": 2,
	"NinjaShirt": 4,
	"NinjaPants": 3,
	"EskimoHood": 3,
	"EskimoCoat": 3,
	"EskimoPants": 3,
	"PinkEskimoHood": 3,
	"PinkEskimoCoat": 3,
	"PinkEskimoPants": 3,
	"RainHat": 1,
	"RainCoat": 2,
}

const RECIPES := [
	{"result": "EbonwoodHelmet", "ingredients": [["Ebonwood", 20]]},
	{"result": "EbonwoodBreastplate", "ingredients": [["Ebonwood", 30]]},
	{"result": "EbonwoodGreaves", "ingredients": [["Ebonwood", 25]]},
	{"result": "RichMahoganyHelmet", "ingredients": [["RichMahogany", 20]]},
	{"result": "RichMahoganyBreastplate", "ingredients": [["RichMahogany", 30]]},
	{"result": "RichMahoganyGreaves", "ingredients": [["RichMahogany", 25]]},
	{"result": "PearlwoodHelmet", "ingredients": [["Pearlwood", 20]]},
	{"result": "PearlwoodBreastplate", "ingredients": [["Pearlwood", 30]]},
	{"result": "PearlwoodGreaves", "ingredients": [["Pearlwood", 25]]},
	{"result": "ShadewoodHelmet", "ingredients": [["Shadewood", 20]]},
	{"result": "ShadewoodBreastplate", "ingredients": [["Shadewood", 30]]},
	{"result": "ShadewoodGreaves", "ingredients": [["Shadewood", 25]]},
	{"result": "BorealWoodHelmet", "ingredients": [["BorealWood", 20]]},
	{"result": "BorealWoodBreastplate", "ingredients": [["BorealWood", 30]]},
	{"result": "BorealWoodGreaves", "ingredients": [["BorealWood", 25]]},
	{"result": "PalmWoodHelmet", "ingredients": [["PalmWood", 20]]},
	{"result": "PalmWoodBreastplate", "ingredients": [["PalmWood", 30]]},
	{"result": "PalmWoodGreaves", "ingredients": [["PalmWood", 25]]},
	{"result": "TinHelmet", "ingredients": [["TinBar", 12]]},
	{"result": "TinChainmail", "ingredients": [["TinBar", 20]]},
	{"result": "TinGreaves", "ingredients": [["TinBar", 16]]},
	{"result": "LeadHelmet", "ingredients": [["LeadBar", 15]]},
	{"result": "LeadChainmail", "ingredients": [["LeadBar", 25]]},
	{"result": "LeadGreaves", "ingredients": [["LeadBar", 20]]},
	{"result": "TungstenHelmet", "ingredients": [["TungstenBar", 15]]},
	{"result": "TungstenChainmail", "ingredients": [["TungstenBar", 25]]},
	{"result": "TungstenGreaves", "ingredients": [["TungstenBar", 20]]},
	{"result": "PlatinumHelmet", "ingredients": [["PlatinumBar", 20]]},
	{"result": "PlatinumChainmail", "ingredients": [["PlatinumBar", 30]]},
	{"result": "PlatinumGreaves", "ingredients": [["PlatinumBar", 25]]},
	{"result": "TinBar", "ingredients": [["TinOre", 3]]},
	{"result": "LeadBar", "ingredients": [["LeadOre", 3]]},
	{"result": "TungstenBar", "ingredients": [["TungstenOre", 4]]},
	{"result": "PlatinumBar", "ingredients": [["PlatinumOre", 4]]},
	{"result": "CactusHelmet", "ingredients": [["Cactus", 20]]},
	{"result": "CactusBreastplate", "ingredients": [["Cactus", 30]]},
	{"result": "CactusLeggings", "ingredients": [["Cactus", 25]]},
	{"result": "PumpkinHelmet", "ingredients": [["Pumpkin", 20]]},
	{"result": "PumpkinBreastplate", "ingredients": [["Pumpkin", 30]]},
	{"result": "PumpkinLeggings", "ingredients": [["Pumpkin", 25]]},
	{"result": "SpiderMask", "ingredients": [["SpiderFang", 8]]},
	{"result": "SpiderBreastplate", "ingredients": [["SpiderFang", 16]]},
	{"result": "SpiderGreaves", "ingredients": [["SpiderFang", 12]]},
	{"result": "PinkEskimoHood", "ingredients": [["EskimoHood", 1], ["PinkThread", 3]]},
	{"result": "PinkEskimoCoat", "ingredients": [["EskimoCoat", 1], ["PinkThread", 3]]},
	{"result": "PinkEskimoPants", "ingredients": [["EskimoPants", 1], ["PinkThread", 3]]},
]

const SETS := [
	{"name": "Ebonwood", "pieces": ["EbonwoodHelmet", "EbonwoodBreastplate", "EbonwoodGreaves"], "bonus_def": 1, "kind": "none"},
	{"name": "RichMahogany", "pieces": ["RichMahoganyHelmet", "RichMahoganyBreastplate", "RichMahoganyGreaves"], "bonus_def": 1, "kind": "none"},
	{"name": "Pearlwood", "pieces": ["PearlwoodHelmet", "PearlwoodBreastplate", "PearlwoodGreaves"], "bonus_def": 1, "kind": "none"},
	{"name": "Shadewood", "pieces": ["ShadewoodHelmet", "ShadewoodBreastplate", "ShadewoodGreaves"], "bonus_def": 1, "kind": "none"},
	{"name": "BorealWood", "pieces": ["BorealWoodHelmet", "BorealWoodBreastplate", "BorealWoodGreaves"], "bonus_def": 1, "kind": "none"},
	{"name": "PalmWood", "pieces": ["PalmWoodHelmet", "PalmWoodBreastplate", "PalmWoodGreaves"], "bonus_def": 1, "kind": "none"},
	{"name": "Tin", "pieces": ["TinHelmet", "TinChainmail", "TinGreaves"], "bonus_def": 2, "kind": "none"},
	{"name": "Lead", "pieces": ["LeadHelmet", "LeadChainmail", "LeadGreaves"], "bonus_def": 3, "kind": "none"},
	{"name": "Tungsten", "pieces": ["TungstenHelmet", "TungstenChainmail", "TungstenGreaves"], "bonus_def": 3, "kind": "none"},
	{"name": "Platinum", "pieces": ["PlatinumHelmet", "PlatinumChainmail", "PlatinumGreaves"], "bonus_def": 4, "kind": "none"},
	{"name": "Cactus", "pieces": ["CactusHelmet", "CactusBreastplate", "CactusLeggings"], "bonus_def": 0, "kind": "cactus"},
	{"name": "Pumpkin", "pieces": ["PumpkinHelmet", "PumpkinBreastplate", "PumpkinLeggings"], "bonus_def": 0, "kind": "pumpkin"},
	{"name": "Spider", "pieces": ["SpiderMask", "SpiderBreastplate", "SpiderGreaves"], "bonus_def": 0, "kind": "spider"},
	{"name": "Ninja", "pieces": ["NinjaHood", "NinjaShirt", "NinjaPants"], "bonus_def": 0, "kind": "ninja"},
	{"name": "Snow", "pieces": ["EskimoHood", "EskimoCoat", "EskimoPants"], "bonus_def": 0, "kind": "snow"},
	{"name": "PinkSnow", "pieces": ["PinkEskimoHood", "PinkEskimoCoat", "PinkEskimoPants"], "bonus_def": 0, "kind": "snow"},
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
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _close(actual: float, expected: float, message: String, epsilon: float = 0.0005) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _equip(player: CharacterBody3D, armor_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(armor_id, 1)
	assert_bool(player.EquipSelectedArmor(armor_id)).override_failure_message(
		"Equip failed for " + armor_id).is_true()


func _equip_set(player: CharacterBody3D, pieces: Array) -> void:
	for piece in pieces:
		player.ClearMainInventory()
		player.GiveItem(str(piece), 1)
		assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
			"Equip failed for " + str(piece)).is_true()


func test_prehardmode_armor_sets_items_recipes_stats_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Names, vanilla icons and inventory registration for all 67 new items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 46 recipes succeed and fail when one ingredient is short.
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(1)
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

	# Baseline equipment stats while no armor is equipped.
	var base_def := int(player.EffectiveDefense)
	var base_mana := int(player.EffectiveMaxMana)
	var base_speed := float(player.EffectiveSpeed)
	var base_minions := int(player.MaxMinionCount)
	var base_melee := float(player.MeleeDamageMultiplier)
	var base_ranged := float(player.RangedDamageMultiplier)
	var base_magic := float(player.MagicDamageMultiplier)
	var base_summon := float(player.SummonDamageMultiplier)
	assert_float(base_speed).is_greater(0.0)

	# Partial Ebonwood set: no set bonus until all three pieces are equipped.
	_equip(player, "EbonwoodHelmet")
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Ebonwood head only defense").is_equal(base_def + 1)
	_equip(player, "EbonwoodBreastplate")
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Ebonwood head+body defense without set bonus").is_equal(base_def + 1 + 2)
	_equip(player, "EbonwoodGreaves")
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Ebonwood full set defense").is_equal(base_def + 1 + 2 + 1 + 1)

	# All 16 three-piece sets: per-piece defense, set defense bonus and set bonuses.
	for set_entry in SETS:
		var set_name := str(set_entry["name"])
		var pieces: Array = set_entry["pieces"]
		var kind := str(set_entry["kind"])
		_equip_set(player, pieces)
		var sum_def := 0
		for piece in pieces:
			sum_def += int(ARMOR_DEFENSE[str(piece)])
		var expected_def := base_def + sum_def + int(set_entry["bonus_def"])
		assert_int(int(player.EffectiveDefense)).override_failure_message(
			set_name + " defense").is_equal(expected_def)
		assert_int(int(player.EffectiveMaxMana)).override_failure_message(
			set_name + " mana unchanged").is_equal(base_mana)
		assert_int(int(player.MaxMinionCount)).override_failure_message(
			set_name + " minions unchanged").is_equal(base_minions)
		var melee_bonus := 0.10 if kind == "pumpkin" else 0.0
		var ranged_bonus := 0.10 if kind == "pumpkin" else 0.0
		var magic_bonus := 0.10 if kind == "pumpkin" else 0.0
		var summon_bonus := (0.10 if kind == "pumpkin" else 0.0) + (0.12 if kind == "spider" else 0.0)
		_close(float(player.MeleeDamageMultiplier), base_melee + melee_bonus, set_name + " melee_dmg")
		_close(float(player.RangedDamageMultiplier), base_ranged + ranged_bonus, set_name + " ranged_dmg")
		_close(float(player.MagicDamageMultiplier), base_magic + magic_bonus, set_name + " magic_dmg")
		_close(float(player.SummonDamageMultiplier), base_summon + summon_bonus, set_name + " summon_dmg")
		var speed_mul := 1.20 if kind == "ninja" else 1.0
		_close(float(player.EffectiveSpeed) / base_speed, speed_mul, set_name + " move speed")

	# Snow and Pink Snow pieces can be mixed and still equip as a complete armor set.
	_equip_set(player, ["EskimoHood", "PinkEskimoCoat", "EskimoPants"])
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Mixed Snow set defense").is_equal(base_def + 3 + 3 + 3)
	_close(float(player.EffectiveSpeed) / base_speed, 1.0, "Snow set has no speed bonus")

	# Rain armor has only head+body and no set bonus; legs remain EskimoPants (3 defense).
	_equip_set(player, ["RainHat", "RainCoat"])
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Rain set defense with existing legs").is_equal(base_def + 1 + 2 + 3)
	_close(float(player.MeleeDamageMultiplier), base_melee, "Rain set has no damage bonus")
	_close(float(player.EffectiveSpeed) / base_speed, 1.0, "Rain set has no speed bonus")

	# Survival drop rows: BlackRecluse -> SpiderFang, ZombieRaincoat -> RainHat/RainCoat.
	var ui = world.get_node("MainGameUI")
	for type_id in ["BlackRecluse", "ZombieRaincoat"]:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(type_id)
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
	var loot_rows := {
		"BlackRecluse": ["SpiderFang"],
		"ZombieRaincoat": ["RainHat", "RainCoat"],
	}
	for type_id in loot_rows:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message(
			"Missing Bestiary entry " + str(type_id)).is_not_null()
		if entry == null:
			continue
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children():
				found[str(row.get_meta("item_id", ""))] = true
		for item_id in loot_rows[type_id]:
			assert_bool(found.has(str(item_id))).override_failure_message(
				"Bestiary drop row missing %s for %s (has %s)" % [
					str(item_id), str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
