extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const SETS := {
	"Cobalt": {
		"bar": "CobaltBar",
		"helmets": {
			"CobaltHat": {"def": 3, "mana": 40, "magic_dmg": 0.10, "magic_crit": 9, "mana_red": 0.14},
			"CobaltHelmet": {"def": 14, "speed": 0.10, "melee_dmg": 0.15, "melee_spd": 0.15},
			"CobaltMask": {"def": 5, "ranged_dmg": 0.10, "ranged_crit": 10, "ammo_save": 0.20},
		},
		"head_cost": 10,
		"body": "CobaltBreastplate",
		"body_cost": 20,
		"body_stats": {"def": 10, "magic_crit": 5, "melee_crit": 5, "ranged_crit": 5},
		"legs": "CobaltLeggings",
		"legs_cost": 15,
		"legs_stats": {"def": 8, "melee_dmg": 0.03, "ranged_dmg": 0.03, "magic_dmg": 0.03, "summon_dmg": 0.03, "speed": 0.10},
	},
	"Palladium": {
		"bar": "PalladiumBar",
		"helmets": {
			"PalladiumMask": {"def": 14, "melee_dmg": 0.12, "melee_spd": 0.12},
			"PalladiumHelmet": {"def": 5, "ranged_dmg": 0.09, "ranged_crit": 9},
			"PalladiumHeadgear": {"def": 3, "mana": 60, "magic_dmg": 0.09, "magic_crit": 9},
		},
		"head_cost": 12,
		"body": "PalladiumBreastplate",
		"body_cost": 24,
		"body_stats": {"def": 10, "melee_dmg": 0.03, "ranged_dmg": 0.03, "magic_dmg": 0.03, "summon_dmg": 0.03, "melee_crit": 2, "ranged_crit": 2, "magic_crit": 2},
		"legs": "PalladiumLeggings",
		"legs_cost": 18,
		"legs_stats": {"def": 8, "melee_dmg": 0.02, "ranged_dmg": 0.02, "magic_dmg": 0.02, "summon_dmg": 0.02, "melee_crit": 1, "ranged_crit": 1, "magic_crit": 1},
	},
	"Mythril": {
		"bar": "MythrilBar",
		"helmets": {
			"MythrilHood": {"def": 3, "mana": 60, "magic_dmg": 0.15, "mana_red": 0.17},
			"MythrilHelmet": {"def": 16, "melee_crit": 18, "melee_dmg": 0.10},
			"MythrilHat": {"def": 6, "ranged_dmg": 0.12, "ranged_crit": 7, "ammo_save": 0.20},
		},
		"head_cost": 10,
		"body": "MythrilChainmail",
		"body_cost": 20,
		"body_stats": {"def": 12, "melee_dmg": 0.07, "ranged_dmg": 0.07, "magic_dmg": 0.07, "summon_dmg": 0.07},
		"legs": "MythrilGreaves",
		"legs_cost": 15,
		"legs_stats": {"def": 9, "melee_crit": 10, "ranged_crit": 10, "magic_crit": 10},
	},
	"Orichalcum": {
		"bar": "OrichalcumBar",
		"helmets": {
			"OrichalcumMask": {"def": 19, "melee_dmg": 0.11, "melee_spd": 0.11, "speed": 0.07},
			"OrichalcumHelmet": {"def": 7, "ranged_crit": 15, "speed": 0.08},
			"OrichalcumHeadgear": {"def": 4, "mana": 80, "magic_crit": 18},
		},
		"head_cost": 12,
		"body": "OrichalcumBreastplate",
		"body_cost": 24,
		"body_stats": {"def": 13, "melee_crit": 6, "ranged_crit": 6, "magic_crit": 6},
		"legs": "OrichalcumLeggings",
		"legs_cost": 18,
		"legs_stats": {"def": 10, "speed": 0.11, "melee_dmg": 0.08, "ranged_dmg": 0.08, "magic_dmg": 0.08, "summon_dmg": 0.08},
	},
	"Adamantite": {
		"bar": "AdamantiteBar",
		"helmets": {
			"AdamantiteHeadgear": {"def": 4, "mana": 80, "magic_dmg": 0.12, "magic_crit": 12, "mana_red": 0.19},
			"AdamantiteHelmet": {"def": 22, "melee_crit": 7, "melee_dmg": 0.14, "melee_spd": 0.20, "speed": 0.20},
			"AdamantiteMask": {"def": 8, "ranged_dmg": 0.14, "ranged_crit": 10, "ammo_save": 0.25},
		},
		"head_cost": 12,
		"body": "AdamantiteBreastplate",
		"body_cost": 24,
		"body_stats": {"def": 16, "melee_dmg": 0.08, "ranged_dmg": 0.08, "magic_dmg": 0.08, "summon_dmg": 0.08},
		"legs": "AdamantiteLeggings",
		"legs_cost": 18,
		"legs_stats": {"def": 12, "melee_crit": 7, "ranged_crit": 7, "magic_crit": 7, "speed": 0.05},
	},
	"Titanium": {
		"bar": "TitaniumBar",
		"helmets": {
			"TitaniumMask": {"def": 23, "melee_dmg": 0.09, "melee_crit": 9, "melee_spd": 0.09},
			"TitaniumHelmet": {"def": 8, "ranged_dmg": 0.16, "ranged_crit": 7},
			"TitaniumHeadgear": {"def": 4, "mana": 100, "magic_dmg": 0.16, "magic_crit": 7},
		},
		"head_cost": 13,
		"body": "TitaniumBreastplate",
		"body_cost": 26,
		"body_stats": {"def": 15, "melee_dmg": 0.04, "ranged_dmg": 0.04, "magic_dmg": 0.04, "summon_dmg": 0.04, "melee_crit": 3, "ranged_crit": 3, "magic_crit": 3},
		"legs": "TitaniumLeggings",
		"legs_cost": 20,
		"legs_stats": {"def": 11, "melee_dmg": 0.03, "ranged_dmg": 0.03, "magic_dmg": 0.03, "summon_dmg": 0.03, "melee_crit": 3, "ranged_crit": 3, "magic_crit": 3, "speed": 0.06},
	},
}

const ICONS := {
	"CobaltHat": 371,
	"CobaltHelmet": 372,
	"CobaltMask": 373,
	"CobaltBreastplate": 374,
	"CobaltLeggings": 375,
	"MythrilHood": 376,
	"MythrilHelmet": 377,
	"MythrilHat": 378,
	"MythrilChainmail": 379,
	"MythrilGreaves": 380,
	"AdamantiteHeadgear": 400,
	"AdamantiteHelmet": 401,
	"AdamantiteMask": 402,
	"AdamantiteBreastplate": 403,
	"AdamantiteLeggings": 404,
	"PalladiumMask": 1205,
	"PalladiumHelmet": 1206,
	"PalladiumHeadgear": 1207,
	"PalladiumBreastplate": 1208,
	"PalladiumLeggings": 1209,
	"OrichalcumMask": 1210,
	"OrichalcumHelmet": 1211,
	"OrichalcumHeadgear": 1212,
	"OrichalcumBreastplate": 1213,
	"OrichalcumLeggings": 1214,
	"TitaniumMask": 1215,
	"TitaniumHelmet": 1216,
	"TitaniumHeadgear": 1217,
	"TitaniumBreastplate": 1218,
	"TitaniumLeggings": 1219,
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
		base_speed: float, base_mana: int) -> void:
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		context + " defense").is_equal(int(expected["def"]))
	assert_int(int(player.EffectiveMaxMana)).override_failure_message(
		context + " mana").is_equal(base_mana + int(expected.get("mana", 0)))
	assert_int(int(player.MagicCritChance)).override_failure_message(
		context + " magic_crit").is_equal(int(expected.get("magic_crit", 0)))
	assert_int(int(player.RangedCritChance)).override_failure_message(
		context + " ranged_crit").is_equal(int(expected.get("ranged_crit", 0)))
	assert_int(int(player.MeleeCritChance)).override_failure_message(
		context + " melee_crit").is_equal(int(expected.get("melee_crit", 0)))
	_close(float(player.MagicDamageMultiplier), 1.0 + float(expected.get("magic_dmg", 0.0)),
		context + " magic_dmg")
	_close(float(player.RangedDamageMultiplier), 1.0 + float(expected.get("ranged_dmg", 0.0)),
		context + " ranged_dmg")
	_close(float(player.MeleeDamageMultiplier), 1.0 + float(expected.get("melee_dmg", 0.0)),
		context + " melee_dmg")
	_close(float(player.SummonDamageMultiplier), 1.0 + float(expected.get("summon_dmg", 0.0)),
		context + " summon_dmg")
	_close(float(player.MeleeSpeedMultiplier), 1.0 + float(expected.get("melee_spd", 0.0)),
		context + " melee_spd")
	if base_speed > 0.001:
		_close(float(player.EffectiveSpeed) / base_speed, 1.0 + float(expected.get("speed", 0.0)),
			context + " speed")

func test_hardmode_armor_icons_recipes_and_all_piece_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for set_name in SETS:
		var set_data: Dictionary = SETS[set_name]
		var names: Array = set_data["helmets"].keys()
		for item_id in names + [set_data["body"], set_data["legs"]]:
			var display := str(item_id)
			assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[display]))).override_failure_message(
				"Missing imported icon for " + display).is_true()
			assert_str(str(TranslationServer.translate("Items.ItemName." + display))).override_failure_message(
				"Missing item name key " + display).is_not_equal("Items.ItemName." + display)
			assert_str(str(TranslationServer.translate("Items.ItemTooltip." + display))).override_failure_message(
				"Missing vanilla tooltip key " + display).is_not_equal("Items.ItemTooltip." + display)
		var bar := str(set_data["bar"])
		var head_cost := int(set_data["head_cost"])
		for helmet in set_data["helmets"]:
			player.ClearMainInventory()
			player.GiveItem(bar, head_cost - 1)
			assert_bool(player.CraftItem(str(helmet))).override_failure_message(
				str(helmet) + " must require " + str(head_cost) + " " + bar).is_false()
			player.GiveItem(bar, 1)
			assert_bool(player.CraftItem(str(helmet))).override_failure_message(
				str(helmet) + " recipe should craft").is_true()
			assert_int(player.CountInventoryItem(str(helmet))).is_equal(1)
			assert_int(player.CountInventoryItem(bar)).is_equal(0)
		# Body recipe.
		player.ClearMainInventory()
		player.GiveItem(bar, int(set_data["body_cost"]))
		assert_bool(player.CraftItem(str(set_data["body"]))).override_failure_message(
			str(set_data["body"]) + " recipe should craft").is_true()
		assert_int(player.CountInventoryItem(str(set_data["body"]))).is_equal(1)
		# Legs recipe.
		player.ClearMainInventory()
		player.GiveItem(bar, int(set_data["legs_cost"]))
		assert_bool(player.CraftItem(str(set_data["legs"]))).override_failure_message(
			str(set_data["legs"]) + " recipe should craft").is_true()
		assert_int(player.CountInventoryItem(str(set_data["legs"]))).is_equal(1)

	# Equip every piece and verify each helmet variant against authentic stats.
	var base_speed := float(player.EffectiveSpeed)
	var base_mana := int(player.EffectiveMaxMana)
	for set_name in SETS:
		var set_data: Dictionary = SETS[set_name]
		var body_id := str(set_data["body"])
		var legs_id := str(set_data["legs"])
		var helmet_names: Array = set_data["helmets"].keys()
		for helmet_index in range(helmet_names.size()):
			var head_id := str(helmet_names[helmet_index])
			if helmet_index == 0:
				# Establish the full set: head, body, legs.
				player.ClearMainInventory()
				for piece in [head_id, body_id, legs_id]:
					player.GiveItem(str(piece), 1)
					assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
						"Equip failed for " + str(piece)).is_true()
			else:
				# Swap to the alternate helmet class variant (replaces head slot only).
				player.ClearMainInventory()
				player.GiveItem(head_id, 1)
				assert_bool(player.EquipSelectedArmor(head_id)).override_failure_message(
					"Equip failed for " + head_id).is_true()
			var expected := _stats_sum([
				set_data["helmets"][head_id],
				set_data["body_stats"],
				set_data["legs_stats"],
			])
			_assert_equipment_stats(player, expected, "%s/%s" % [set_name, head_id], base_speed, base_mana)

	await Helper.dispose_world(self, world)
