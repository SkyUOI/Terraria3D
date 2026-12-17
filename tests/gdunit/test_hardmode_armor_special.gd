extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const SETS := {
	"Hallowed": {
		"heads": {
			"HallowedHelmet": {"def": 9, "ranged_dmg": 0.15, "ranged_crit": 8},
			"HallowedHeadgear": {"def": 5, "magic_dmg": 0.12, "magic_crit": 12, "mana": 100},
			"HallowedMask": {"def": 24, "melee_dmg": 0.1, "melee_crit": 10, "melee_spd": 0.1},
			"HallowedHood": {"def": 1, "summon_dmg": 0.1, "max_minions": 1},
		},
		"bodies": {
			"HallowedPlateMail": {"def": 15, "melee_crit": 7, "ranged_crit": 7, "magic_crit": 7},
		},
		"legs": "HallowedGreaves",
		"legs_stats": {"def": 11, "melee_dmg": 0.07, "ranged_dmg": 0.07, "magic_dmg": 0.07, "summon_dmg": 0.07, "speed": 0.08},
	},
	"Chlorophyte": {
		"heads": {
			"ChlorophyteMask": {"def": 20, "melee_dmg": 0.16, "melee_crit": 6},
			"ChlorophyteHelmet": {"def": 13, "ranged_dmg": 0.16, "ammo_save": 0.2},
			"ChlorophyteHeadgear": {"def": 7, "magic_dmg": 0.16, "mana": 80, "mana_red": 0.17},
			"ChlorophyteVisor": {"def": 2, "summon_dmg": 0.16, "max_minions": 1},
		},
		"bodies": {
			"ChlorophytePlateMail": {"def": 18, "melee_dmg": 0.05, "ranged_dmg": 0.05, "magic_dmg": 0.05, "summon_dmg": 0.05, "melee_crit": 7, "ranged_crit": 7, "magic_crit": 7},
		},
		"legs": "ChlorophyteGreaves",
		"legs_stats": {"def": 13, "melee_crit": 8, "ranged_crit": 8, "magic_crit": 8, "speed": 0.05},
	},
	"Turtle": {
		"heads": {
			"TurtleHelmet": {"def": 21, "melee_dmg": 0.06},
		},
		"bodies": {
			"TurtleScaleMail": {"def": 27, "melee_dmg": 0.08, "melee_crit": 8},
		},
		"legs": "TurtleLeggings",
		"legs_stats": {"def": 17, "melee_crit": 4},
	},
	"Beetle": {
		"heads": {
			"BeetleHelmet": {"def": 23, "melee_dmg": 0.06},
		},
		"bodies": {
			"BeetleScaleMail": {"def": 20, "melee_dmg": 0.08, "melee_crit": 8, "melee_spd": 0.06, "speed": 0.06},
			"BeetleShell": {"def": 32, "melee_dmg": 0.05, "melee_crit": 5},
		},
		"legs": "BeetleLeggings",
		"legs_stats": {"def": 18, "melee_spd": 0.06, "speed": 0.06},
	},
	"Shroomite": {
		"heads": {
			"ShroomiteHeadgear": {"def": 11, "ranged_crit": 5, "ranged_dmg": 0.12},
			"ShroomiteMask": {"def": 11, "ranged_crit": 5, "ranged_dmg": 0.12},
			"ShroomiteHelmet": {"def": 11, "ranged_crit": 5, "ranged_dmg": 0.12},
		},
		"bodies": {
			"ShroomiteBreastplate": {"def": 24, "ranged_crit": 13, "ranged_dmg": 0.13, "ammo_save": 0.2},
		},
		"legs": "ShroomiteLeggings",
		"legs_stats": {"def": 16, "ranged_crit": 7, "speed": 0.12},
	},
	"Spectre": {
		"heads": {
			"SpectreHood": {"def": 6},
			"SpectreMask": {"def": 18, "magic_dmg": 0.1, "magic_crit": 10, "mana": 60, "mana_red": 0.13},
		},
		"bodies": {
			"SpectreRobe": {"def": 14, "magic_dmg": 0.07, "magic_crit": 7},
		},
		"legs": "SpectrePants",
		"legs_stats": {"def": 10, "magic_dmg": 0.08, "speed": 0.08},
	},
	"Frost": {
		"heads": {
			"FrostHelmet": {"def": 10, "melee_dmg": 0.16, "ranged_dmg": 0.16},
		},
		"bodies": {
			"FrostBreastplate": {"def": 20, "melee_crit": 11, "ranged_crit": 11},
		},
		"legs": "FrostLeggings",
		"legs_stats": {"def": 13, "speed": 0.08, "melee_spd": 0.1},
	},
	"Gladiator": {
		"heads": {
			"GladiatorHelmet": {"def": 5},
		},
		"bodies": {
			"GladiatorBreastplate": {"def": 6},
		},
		"legs": "GladiatorLeggings",
		"legs_stats": {"def": 5},
	},
}

const ICONS := {
	"HallowedHelmet": 553,
	"HallowedHeadgear": 558,
	"HallowedMask": 559,
	"HallowedHood": 4873,
	"HallowedPlateMail": 551,
	"HallowedGreaves": 552,
	"ChlorophyteMask": 1001,
	"ChlorophyteHelmet": 1002,
	"ChlorophyteHeadgear": 1003,
	"ChlorophytePlateMail": 1004,
	"ChlorophyteGreaves": 1005,
	"ChlorophyteVisor": 5524,
	"TurtleHelmet": 1316,
	"TurtleScaleMail": 1317,
	"TurtleLeggings": 1318,
	"BeetleHelmet": 2199,
	"BeetleScaleMail": 2200,
	"BeetleShell": 2201,
	"BeetleLeggings": 2202,
	"ShroomiteHeadgear": 1546,
	"ShroomiteMask": 1547,
	"ShroomiteHelmet": 1548,
	"ShroomiteBreastplate": 1549,
	"ShroomiteLeggings": 1550,
	"SpectreHood": 1503,
	"SpectreRobe": 1504,
	"SpectrePants": 1505,
	"SpectreMask": 2189,
	"FrostHelmet": 684,
	"FrostBreastplate": 685,
	"FrostLeggings": 686,
	"GladiatorHelmet": 3187,
	"GladiatorBreastplate": 3188,
	"GladiatorLeggings": 3189,
	"ChlorophyteOre": 947,
	"ChlorophyteBar": 1006,
	"TurtleShell": 1328,
	"ShroomiteBar": 1552,
	"GlowingMushroom": 183,
	"SpectreBar": 3261,
	"FrostCore": 2161,
}

const MATERIALS := {
	"ChlorophyteOre": 947,
	"ChlorophyteBar": 1006,
	"TurtleShell": 1328,
	"ShroomiteBar": 1552,
	"GlowingMushroom": 183,
	"SpectreBar": 3261,
	"FrostCore": 2161,
}

const TOOLTIP_ITEMS := ["HallowedHelmet", "HallowedHeadgear", "HallowedMask", "HallowedHood", "HallowedPlateMail", "HallowedGreaves", "ChlorophyteMask", "ChlorophyteHelmet", "ChlorophyteHeadgear", "ChlorophyteVisor", "ChlorophytePlateMail", "ChlorophyteGreaves", "TurtleHelmet", "TurtleScaleMail", "TurtleLeggings", "BeetleHelmet", "BeetleScaleMail", "BeetleShell", "BeetleLeggings", "ShroomiteHeadgear", "ShroomiteMask", "ShroomiteHelmet", "ShroomiteBreastplate", "ShroomiteLeggings", "SpectreRobe", "SpectrePants", "SpectreMask", "FrostHelmet", "FrostBreastplate", "FrostLeggings"]

const RECIPES := [
	{"result": "HallowedHelmet", "amount": 1, "ingredients": [["HallowedBar", 12]]},
	{"result": "HallowedPlateMail", "amount": 1, "ingredients": [["HallowedBar", 24]]},
	{"result": "HallowedGreaves", "amount": 1, "ingredients": [["HallowedBar", 18]]},
	{"result": "HallowedHeadgear", "amount": 1, "ingredients": [["HallowedBar", 12]]},
	{"result": "HallowedMask", "amount": 1, "ingredients": [["HallowedBar", 12]]},
	{"result": "HallowedHood", "amount": 1, "ingredients": [["HallowedBar", 12]]},
	{"result": "ChlorophyteBar", "amount": 1, "ingredients": [["ChlorophyteOre", 5]]},
	{"result": "ChlorophyteMask", "amount": 1, "ingredients": [["ChlorophyteBar", 12]]},
	{"result": "ChlorophyteHelmet", "amount": 1, "ingredients": [["ChlorophyteBar", 12]]},
	{"result": "ChlorophyteHeadgear", "amount": 1, "ingredients": [["ChlorophyteBar", 12]]},
	{"result": "ChlorophytePlateMail", "amount": 1, "ingredients": [["ChlorophyteBar", 24]]},
	{"result": "ChlorophyteGreaves", "amount": 1, "ingredients": [["ChlorophyteBar", 18]]},
	{"result": "ChlorophyteVisor", "amount": 1, "ingredients": [["ChlorophyteBar", 12]]},
	{"result": "TurtleHelmet", "amount": 1, "ingredients": [["ChlorophyteBar", 12], ["TurtleShell", 1]]},
	{"result": "TurtleScaleMail", "amount": 1, "ingredients": [["ChlorophyteBar", 24], ["TurtleShell", 1]]},
	{"result": "TurtleLeggings", "amount": 1, "ingredients": [["ChlorophyteBar", 18], ["TurtleShell", 1]]},
	{"result": "BeetleHelmet", "amount": 1, "ingredients": [["BeetleHusk", 4], ["TurtleHelmet", 1]]},
	{"result": "BeetleScaleMail", "amount": 1, "ingredients": [["BeetleHusk", 8], ["TurtleScaleMail", 1]]},
	{"result": "BeetleShell", "amount": 1, "ingredients": [["BeetleHusk", 8], ["TurtleScaleMail", 1]]},
	{"result": "BeetleLeggings", "amount": 1, "ingredients": [["BeetleHusk", 6], ["TurtleLeggings", 1]]},
	{"result": "ShroomiteBar", "amount": 1, "ingredients": [["ChlorophyteBar", 1], ["GlowingMushroom", 15]]},
	{"result": "ShroomiteHeadgear", "amount": 1, "ingredients": [["ShroomiteBar", 12]]},
	{"result": "ShroomiteMask", "amount": 1, "ingredients": [["ShroomiteBar", 12]]},
	{"result": "ShroomiteHelmet", "amount": 1, "ingredients": [["ShroomiteBar", 12]]},
	{"result": "ShroomiteBreastplate", "amount": 1, "ingredients": [["ShroomiteBar", 24]]},
	{"result": "ShroomiteLeggings", "amount": 1, "ingredients": [["ShroomiteBar", 18]]},
	{"result": "SpectreBar", "amount": 2, "ingredients": [["ChlorophyteBar", 2], ["Ectoplasm", 1]]},
	{"result": "SpectreHood", "amount": 1, "ingredients": [["SpectreBar", 12]]},
	{"result": "SpectreRobe", "amount": 1, "ingredients": [["SpectreBar", 24]]},
	{"result": "SpectrePants", "amount": 1, "ingredients": [["SpectreBar", 18]]},
	{"result": "SpectreMask", "amount": 1, "ingredients": [["SpectreBar", 12]]},
	{"result": "FrostHelmet", "amount": 1, "ingredients": [["AdamantiteBar", 10], ["FrostCore", 1]]},
	{"result": "FrostBreastplate", "amount": 1, "ingredients": [["AdamantiteBar", 20], ["FrostCore", 1]]},
	{"result": "FrostLeggings", "amount": 1, "ingredients": [["AdamantiteBar", 16], ["FrostCore", 1]]},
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
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _close(actual: float, expected: float, message: String, epsilon: float = 0.0005) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _stats_sum(stats_list: Array) -> Dictionary:
	var total := {"def": 0}
	for stats in stats_list:
		for key in stats:
			if key == "def":
				total["def"] = int(total["def"]) + int(stats[key])
			else:
				total[key] = float(total.get(key, 0.0)) + float(stats[key])
	return total


func _assert_equipment_stats(player: CharacterBody3D, expected: Dictionary, context: String,
		base: Dictionary) -> void:
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		context + " defense").is_equal(int(base["def"]) + int(expected.get("def", 0)))
	assert_int(int(player.EffectiveMaxMana)).override_failure_message(
		context + " mana").is_equal(int(base["mana"]) + int(expected.get("mana", 0)))
	assert_int(int(player.MeleeCritChance)).override_failure_message(
		context + " melee_crit").is_equal(int(expected.get("melee_crit", 0)))
	assert_int(int(player.RangedCritChance)).override_failure_message(
		context + " ranged_crit").is_equal(int(expected.get("ranged_crit", 0)))
	assert_int(int(player.MagicCritChance)).override_failure_message(
		context + " magic_crit").is_equal(int(expected.get("magic_crit", 0)))
	_close(float(player.MeleeDamageMultiplier), 1.0 + float(expected.get("melee_dmg", 0.0)),
		context + " melee_dmg")
	_close(float(player.RangedDamageMultiplier), 1.0 + float(expected.get("ranged_dmg", 0.0)),
		context + " ranged_dmg")
	_close(float(player.MagicDamageMultiplier), 1.0 + float(expected.get("magic_dmg", 0.0)),
		context + " magic_dmg")
	_close(float(player.SummonDamageMultiplier), 1.0 + float(expected.get("summon_dmg", 0.0)),
		context + " summon_dmg")
	_close(float(player.MeleeSpeedMultiplier), 1.0 + float(expected.get("melee_spd", 0.0)),
		context + " melee_spd")
	assert_int(int(player.MaxMinionCount)).override_failure_message(
		context + " max_minions").is_equal(int(base["minions"]) + int(expected.get("max_minions", 0)))
	_close(float(player.ManaCostMultiplier), maxf(0.05, 1.0 - float(expected.get("mana_red", 0.0))),
		context + " mana_red")
	_close(float(player.AmmoSaveChance), float(expected.get("ammo_save", 0.0)),
		context + " ammo_save")
	if float(base["speed"]) > 0.001:
		_close(float(player.EffectiveSpeed) / float(base["speed"]),
			1.0 + float(expected.get("speed", 0.0)), context + " speed")


func _combine(stats_list: Array) -> Dictionary:
	return _stats_sum(stats_list)


func test_hardmode_armor_special_icons_recipes_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Names and imported vanilla icons for all 34 armor pieces and 7 materials.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
	for item_id in TOOLTIP_ITEMS:
		assert_str(str(TranslationServer.translate("Items.ItemTooltip." + str(item_id)))).override_failure_message(
			"Missing vanilla tooltip key " + str(item_id)).is_not_equal("Items.ItemTooltip." + str(item_id))

	# Exact recipes: succeed with exact ingredients and fail when one ingredient is short.
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var amount := int(recipe["amount"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result amount").is_equal(amount)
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

	# Legacy wrong Hallowed recipe (Gold/Silver) must no longer craft.
	player.ClearMainInventory()
	player.GiveItem("GoldBar", 16)
	player.GiveItem("SilverBar", 12)
	assert_bool(player.CraftItem("HallowedHelmet")).override_failure_message(
		"Hallowed Helmet must use HallowedBar, not legacy Gold/Silver").is_false()

	# Aggregate baseline stats, then verify every head/body/legs combination for each set.
	var base := {
		"def": int(player.EffectiveDefense),
		"mana": int(player.EffectiveMaxMana),
		"minions": int(player.MaxMinionCount),
		"speed": float(player.EffectiveSpeed),
	}
	for set_name in SETS:
		var set_data: Dictionary = SETS[set_name]
		var head_names: Array = set_data["heads"].keys()
		var body_names: Array = set_data["bodies"].keys()
		var first_head := str(head_names[0])
		var first_body := str(body_names[0])
		var legs_id := str(set_data["legs"])
		player.ClearMainInventory()
		for piece in [first_head, first_body, legs_id]:
			player.GiveItem(str(piece), 1)
			assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
				"Equip failed for " + str(piece)).is_true()
		var expected := _combine([
			set_data["heads"][first_head], set_data["bodies"][first_body], set_data["legs_stats"]
		])
		_assert_equipment_stats(player, expected, "%s/%s/%s" % [set_name, first_head, first_body], base)
		# Swap every alternate helmet.
		for hi in range(1, head_names.size()):
			var head_id := str(head_names[hi])
			player.ClearMainInventory()
			player.GiveItem(head_id, 1)
			assert_bool(player.EquipSelectedArmor(head_id)).override_failure_message(
				"Equip failed for " + head_id).is_true()
			expected = _combine([set_data["heads"][head_id], set_data["bodies"][first_body], set_data["legs_stats"]])
			_assert_equipment_stats(player, expected, "%s/%s/%s" % [set_name, head_id, first_body], base)
		# Swap every alternate body (Beetle Scale Mail / Shell).
		for bi in range(1, body_names.size()):
			var body_id := str(body_names[bi])
			player.ClearMainInventory()
			player.GiveItem(first_head, 1)
			assert_bool(player.EquipSelectedArmor(first_head)).override_failure_message(
				"Equip failed for " + first_head).is_true()
			player.GiveItem(body_id, 1)
			assert_bool(player.EquipSelectedArmor(body_id)).override_failure_message(
				"Equip failed for " + body_id).is_true()
			expected = _combine([set_data["heads"][first_head], set_data["bodies"][body_id], set_data["legs_stats"]])
			_assert_equipment_stats(player, expected, "%s/%s/%s" % [set_name, first_head, body_id], base)

	await Helper.dispose_world(self, world)
