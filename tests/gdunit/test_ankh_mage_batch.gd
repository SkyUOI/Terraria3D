extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"AdhesiveBandage": 885,
	"ArmorPolish": 886,
	"Bezoar": 887,
	"Blindfold": 888,
	"FastClock": 889,
	"Megaphone": 890,
	"Nazar": 891,
	"Vitamins": 892,
	"TrifoldMap": 893,
	"PocketMirror": 3781,
	"ArmorBracing": 901,
	"MedicatedBandage": 902,
	"ThePlan": 903,
	"CountercurseMantra": 904,
	"ReflectiveShades": 5354,
	"AnkhCharm": 1612,
	"Robe": 262,
	"Amethyst": 181,
	"Topaz": 180,
	"Sapphire": 177,
	"Emerald": 179,
	"Diamond": 182,
	"Amber": 999,
	"WizardHat": 238,
	"MagicHat": 2275,
	"AmethystRobe": 1282,
	"TopazRobe": 1283,
	"SapphireRobe": 1284,
	"EmeraldRobe": 1285,
	"RubyRobe": 1286,
	"DiamondRobe": 1287,
	"AmberRobe": 4256,
	"GypsyRobe": 2279,
}

const RECIPES := [
	{"result": "ArmorBracing", "ingredients": [["ArmorPolish", 1], ["Vitamins", 1]]},
	{"result": "MedicatedBandage", "ingredients": [["Bezoar", 1], ["AdhesiveBandage", 1]]},
	{"result": "ThePlan", "ingredients": [["FastClock", 1], ["TrifoldMap", 1]]},
	{"result": "CountercurseMantra", "ingredients": [["Megaphone", 1], ["Nazar", 1]]},
	{"result": "ReflectiveShades", "ingredients": [["Blindfold", 1], ["PocketMirror", 1]]},
	{"result": "AnkhCharm", "ingredients": [["ArmorBracing", 1], ["MedicatedBandage", 1], ["ThePlan", 1], ["CountercurseMantra", 1], ["ReflectiveShades", 1]]},
	{"result": "AnkhShield", "ingredients": [["ObsidianShield", 1], ["AnkhCharm", 1]]},
	{"result": "Robe", "ingredients": [["Silk", 20]]},
	{"result": "AmethystRobe", "ingredients": [["Robe", 1], ["Amethyst", 10]]},
	{"result": "TopazRobe", "ingredients": [["Robe", 1], ["Topaz", 10]]},
	{"result": "SapphireRobe", "ingredients": [["Robe", 1], ["Sapphire", 10]]},
	{"result": "EmeraldRobe", "ingredients": [["Robe", 1], ["Emerald", 10]]},
	{"result": "RubyRobe", "ingredients": [["Robe", 1], ["Ruby", 10]]},
	{"result": "DiamondRobe", "ingredients": [["Robe", 1], ["Diamond", 10]]},
	{"result": "AmberRobe", "ingredients": [["Robe", 1], ["Amber", 10]]},
]

const DROP_EXPECTATIONS := {
	"Werewolf": ["AdhesiveBandage"],
	"ArmoredSkeleton": ["ArmorPolish"],
	"ToxicSludge": ["Bezoar"],
	"MossHornet": ["Bezoar"],
	"Crimslime": ["Blindfold"],
	"Pixie": ["FastClock", "Megaphone"],
	"CursedSkull": ["Nazar"],
	"CursedHammer": ["Nazar"],
	"EnchantedSword": ["Nazar"],
	"CrimsonAxe": ["Nazar"],
	"GiantCursedSkull": ["Nazar"],
	"Corruptor": ["Vitamins"],
	"FloatyGross": ["Vitamins"],
	"Clown": ["TrifoldMap"],
	"Wraith": ["FastClock"],
}

const ROBES := {
	"AmethystRobe": {"def": 0, "mana": 20, "mana_red": 0.05},
	"TopazRobe": {"def": 1, "mana": 40, "mana_red": 0.07},
	"SapphireRobe": {"def": 1, "mana": 40, "mana_red": 0.09},
	"EmeraldRobe": {"def": 2, "mana": 60, "mana_red": 0.11},
	"RubyRobe": {"def": 2, "mana": 60, "mana_red": 0.13},
	"DiamondRobe": {"def": 3, "mana": 80, "mana_red": 0.15},
	"AmberRobe": {"def": 3, "mana": 60, "mana_red": 0.13},
	"GypsyRobe": {"def": 2, "magic_dmg": 0.06, "magic_crit": 6, "mana_red": 0.1},
}

const HEADS := {
	"WizardHat": {"def": 4, "magic_dmg": 0.05},
	"MagicHat": {"def": 2, "magic_dmg": 0.06, "magic_crit": 6},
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


func _close(actual: float, expected: float, message: String, epsilon: float = 0.0005) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func test_ankh_chain_recipes_drops_and_mage_robe_set_bonuses() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Names/icons/inventory registration for all 33 new items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact recipes succeed and fail when one ingredient is short.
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

	# All WizardHat / MagicHat + 8 robe combinations: stats and vanilla set bonuses.
	var base := {
		"def": int(player.EffectiveDefense),
		"mana": int(player.EffectiveMaxMana),
		"crit": int(player.MagicCritChance),
	}
	for hat_name in HEADS:
		var hat_stats: Dictionary = HEADS[hat_name]
		player.ClearMainInventory()
		player.GiveItem(str(hat_name), 1)
		assert_bool(player.EquipSelectedArmor(str(hat_name))).override_failure_message(
			"Equip failed for " + str(hat_name)).is_true()
		for robe_name in ROBES:
			var robe_stats: Dictionary = ROBES[robe_name]
			player.ClearMainInventory()
			player.GiveItem(str(robe_name), 1)
			assert_bool(player.EquipSelectedArmor(str(robe_name))).override_failure_message(
				"Equip failed for " + str(robe_name)).is_true()
			var context := "%s/%s" % [hat_name, robe_name]
			var expected_def := int(base["def"]) + int(hat_stats.get("def", 0)) + int(robe_stats.get("def", 0))
			var expected_mana := int(base["mana"]) + int(robe_stats.get("mana", 0)) + (60 if hat_name == "MagicHat" else 0)
			var expected_crit := int(base["crit"]) + int(hat_stats.get("magic_crit", 0)) + int(robe_stats.get("magic_crit", 0)) + (10 if hat_name == "WizardHat" else 0)
			var expected_magic := 1.0 + float(hat_stats.get("magic_dmg", 0.0)) + float(robe_stats.get("magic_dmg", 0.0))
			var expected_red := float(robe_stats.get("mana_red", 0.0))
			assert_int(int(player.EffectiveDefense)).override_failure_message(
				context + " defense").is_equal(expected_def)
			assert_int(int(player.EffectiveMaxMana)).override_failure_message(
				context + " mana").is_equal(expected_mana)
			assert_int(int(player.MagicCritChance)).override_failure_message(
				context + " magic crit").is_equal(expected_crit)
			_close(float(player.MagicDamageMultiplier), expected_magic, context + " magic dmg")
			_close(float(player.ManaCostMultiplier), maxf(0.05, 1.0 - expected_red), context + " mana red")

	# Bestiary drop rows for the 15 Ankh immunity sources.
	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book := ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var drop_list := ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in DROP_EXPECTATIONS:
		var entry := ui.find_child("Entry_" + str(type_id), true, false)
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
				"Bestiary drop row missing %s for %s (has %s)" % [
					str(item_id), str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
