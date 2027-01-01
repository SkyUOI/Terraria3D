extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const SETS := {
	"Shadow": {
		"order": ["ShadowHelmet", "ShadowScalemail", "ShadowGreaves"],
		"pieces": {
			"ShadowHelmet": {"icon": 102, "stats": {"defense": 6, "melee_crit": 5, "ranged_crit": 5, "magic_crit": 5}},
			"ShadowScalemail": {"icon": 101, "stats": {"defense": 7, "melee_crit": 5, "ranged_crit": 5, "magic_crit": 5}},
			"ShadowGreaves": {"icon": 100, "stats": {"defense": 6, "melee_crit": 5, "ranged_crit": 5, "magic_crit": 5}},
		},
		"set_bonus": {"speed": 0.15},
	},
	"Crimson": {
		"order": ["CrimsonHelmet", "CrimsonScalemail", "CrimsonGreaves"],
		"pieces": {
			"CrimsonHelmet": {"icon": 792, "stats": {"defense": 6, "melee_dmg": 0.03, "ranged_dmg": 0.03, "magic_dmg": 0.03, "summon_dmg": 0.03}},
			"CrimsonScalemail": {"icon": 793, "stats": {"defense": 7, "melee_dmg": 0.03, "ranged_dmg": 0.03, "magic_dmg": 0.03, "summon_dmg": 0.03}},
			"CrimsonGreaves": {"icon": 794, "stats": {"defense": 6, "melee_dmg": 0.03, "ranged_dmg": 0.03, "magic_dmg": 0.03, "summon_dmg": 0.03}},
		},
	},
	"Jungle": {
		"order": ["JungleHat", "JungleShirt", "JunglePants"],
		"pieces": {
			"JungleHat": {"icon": 228, "stats": {"defense": 5, "mana": 40, "magic_crit": 6}},
			"JungleShirt": {"icon": 229, "stats": {"defense": 6, "mana": 20, "magic_dmg": 0.06}},
			"JunglePants": {"icon": 230, "stats": {"defense": 6, "mana": 20, "magic_crit": 6}},
		},
	},
	"Bee": {
		"order": ["BeeHeadgear", "BeeBreastplate", "BeeGreaves"],
		"pieces": {
			"BeeHeadgear": {"icon": 2361, "stats": {"defense": 4, "max_minions": 1, "summon_dmg": 0.04}},
			"BeeBreastplate": {"icon": 2362, "stats": {"defense": 5, "max_minions": 1, "summon_dmg": 0.04}},
			"BeeGreaves": {"icon": 2363, "stats": {"defense": 4, "summon_dmg": 0.05}},
		},
		"set_bonus": {"summon_dmg": 0.10},
	},
	"Necro": {
		"order": ["NecroHelmet", "NecroBreastplate", "NecroGreaves"],
		"pieces": {
			"NecroHelmet": {"icon": 151, "stats": {"defense": 6, "ranged_dmg": 0.05}},
			"NecroBreastplate": {"icon": 152, "stats": {"defense": 7, "ranged_dmg": 0.05}},
			"NecroGreaves": {"icon": 153, "stats": {"defense": 6, "ranged_dmg": 0.05}},
		},
		"set_bonus": {"ranged_crit": 10},
	},
	"Obsidian": {
		"order": ["ObsidianHelm", "ObsidianShirt", "ObsidianPants"],
		"pieces": {
			"ObsidianHelm": {"icon": 3266, "stats": {"defense": 4, "summon_dmg": 0.08}},
			"ObsidianShirt": {"icon": 3267, "stats": {"defense": 6, "max_minions": 1}},
			"ObsidianPants": {"icon": 3268, "stats": {"defense": 5, "summon_dmg": 0.08}},
		},
		"set_bonus": {"summon_dmg": 0.15, "whip_range": 0.30},
	},
	"Spooky": {
		"order": ["SpookyHelmet", "SpookyBreastplate", "SpookyLeggings"],
		"pieces": {
			"SpookyHelmet": {"icon": 1832, "stats": {"defense": 9, "max_minions": 1, "summon_dmg": 0.11}},
			"SpookyBreastplate": {"icon": 1833, "stats": {"defense": 11, "max_minions": 2, "summon_dmg": 0.11}},
			"SpookyLeggings": {"icon": 1834, "stats": {"defense": 10, "speed": 0.2, "max_minions": 1, "summon_dmg": 0.11}},
		},
		"set_bonus": {"summon_dmg": 0.25},
	},
	"Tiki": {
		"order": ["TikiMask", "TikiShirt", "TikiPants"],
		"pieces": {
			"TikiMask": {"icon": 1159, "stats": {"defense": 6, "max_minions": 1, "summon_dmg": 0.1, "whip_range": 0.1}},
			"TikiShirt": {"icon": 1160, "stats": {"defense": 17, "max_minions": 1, "summon_dmg": 0.1}},
			"TikiPants": {"icon": 1161, "stats": {"defense": 12, "max_minions": 1, "summon_dmg": 0.1}},
		},
		"set_bonus": {"max_minions": 1, "whip_range": 0.20},
	},
	"Fossil": {
		"order": ["FossilHelm", "FossilShirt", "FossilPants"],
		"pieces": {
			"FossilHelm": {"icon": 3374, "stats": {"defense": 4, "ranged_crit": 4}},
			"FossilShirt": {"icon": 3375, "stats": {"defense": 5, "ranged_dmg": 0.05}},
			"FossilPants": {"icon": 3376, "stats": {"defense": 4, "ranged_crit": 4}},
		},
	},
}

const MATERIALS := {
	"DemoniteBar": 57,
	"CrimtaneBar": 1257,
	"JungleSpores": 331,
	"Vine": 210,
	"Cobweb": 150,
	"FossilOre": 3380,
}

const RECIPES := [
	{"result": "DemoniteBar", "ingredients": [["DemoniteOre", 3]]},
	{"result": "CrimtaneBar", "ingredients": [["CrimtaneOre", 3]]},
	{"result": "ShadowHelmet", "ingredients": [["DemoniteBar", 15], ["ShadowScale", 10]]},
	{"result": "ShadowScalemail", "ingredients": [["DemoniteBar", 25], ["ShadowScale", 20]]},
	{"result": "ShadowGreaves", "ingredients": [["DemoniteBar", 20], ["ShadowScale", 15]]},
	{"result": "CrimsonHelmet", "ingredients": [["CrimtaneBar", 15], ["TissueSample", 10]]},
	{"result": "CrimsonScalemail", "ingredients": [["CrimtaneBar", 25], ["TissueSample", 20]]},
	{"result": "CrimsonGreaves", "ingredients": [["CrimtaneBar", 20], ["TissueSample", 15]]},
	{"result": "JungleHat", "ingredients": [["JungleSpores", 8]]},
	{"result": "JungleShirt", "ingredients": [["JungleSpores", 16], ["Stinger", 10]]},
	{"result": "JunglePants", "ingredients": [["JungleSpores", 8], ["Vine", 2]]},
	{"result": "BeeHeadgear", "ingredients": [["BeeWax", 8]]},
	{"result": "BeeBreastplate", "ingredients": [["BeeWax", 12]]},
	{"result": "BeeGreaves", "ingredients": [["BeeWax", 10]]},
	{"result": "NecroHelmet", "ingredients": [["Bone", 40], ["Cobweb", 40]]},
	{"result": "NecroBreastplate", "ingredients": [["Bone", 60], ["Cobweb", 50]]},
	{"result": "NecroGreaves", "ingredients": [["Bone", 50], ["Cobweb", 45]]},
	{"result": "ObsidianHelm", "ingredients": [["Silk", 10], ["Obsidian", 20], ["ShadowScale", 5]]},
	{"result": "ObsidianShirt", "ingredients": [["Silk", 10], ["Obsidian", 20], ["ShadowScale", 10]]},
	{"result": "ObsidianPants", "ingredients": [["Silk", 10], ["Obsidian", 20], ["ShadowScale", 5]]},
	{"result": "SpookyHelmet", "ingredients": [["SpookyWood", 200]]},
	{"result": "SpookyBreastplate", "ingredients": [["SpookyWood", 300]]},
	{"result": "SpookyLeggings", "ingredients": [["SpookyWood", 250]]},
	{"result": "FossilHelm", "ingredients": [["FossilOre", 15]]},
	{"result": "FossilShirt", "ingredients": [["FossilOre", 25]]},
	{"result": "FossilPants", "ingredients": [["FossilOre", 20]]},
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


func _close(actual: float, expected: float, message: String, epsilon: float = 0.0006) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _sum_stats(set_data: Dictionary) -> Dictionary:
	var total := {}
	var set_bonus: Dictionary = set_data.get("set_bonus", {})
	for key in set_bonus:
		total[key] = set_bonus[key]
	for piece in set_data["order"]:
		var stats: Dictionary = set_data["pieces"][piece]["stats"]
		for key in stats:
			if int(stats[key]) == stats[key]:
				total[key] = int(total.get(key, 0)) + int(stats[key])
			else:
				total[key] = float(total.get(key, 0.0)) + float(stats[key])
	return total


func _assert_set_stats(player: CharacterBody3D, base: Dictionary, expected: Dictionary, context: String) -> void:
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		context + " defense").is_equal(int(base["def"]) + int(expected.get("defense", 0)))
	assert_int(int(player.EffectiveMaxMana)).override_failure_message(
		context + " mana").is_equal(int(base["mana"]) + int(expected.get("mana", 0)))
	assert_int(int(player.MaxMinionCount)).override_failure_message(
		context + " minions").is_equal(int(base["minions"]) + int(expected.get("max_minions", 0)))
	_close(float(player.WhipRangeMultiplier), float(base["whip"]) + float(expected.get("whip_range", 0.0)),
		context + " whip_range")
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
	if float(base["speed"]) > 0.001:
		_close(float(player.EffectiveSpeed) / float(base["speed"]),
			1.0 + float(expected.get("speed", 0.0)), context + " speed")


func test_class_armor_sets_localization_icons_recipes_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Names, tooltips and icons.
	for item_id in MATERIALS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(MATERIALS[item_id]))).override_failure_message(
			"Missing material icon " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing material name " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
	for set_name in SETS:
		for piece in SETS[set_name]["order"]:
			var icon_id := int(SETS[set_name]["pieces"][piece]["icon"])
			assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % icon_id)).override_failure_message(
				"Missing icon for " + str(piece)).is_true()
			assert_str(str(TranslationServer.translate("Items.ItemName." + str(piece)))).override_failure_message(
				"Missing name key " + str(piece)).is_not_equal("Items.ItemName." + str(piece))
			assert_str(str(TranslationServer.translate("Items.ItemTooltip." + str(piece)))).override_failure_message(
				"Missing tooltip key " + str(piece)).is_not_equal("Items.ItemTooltip." + str(piece))

	# Exact recipes; every recipe must fail when one ingredient is short.
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(player.CountInventoryItem(result_id)).is_equal(1)
		for entry in ingredients:
			assert_int(player.CountInventoryItem(str(entry[0]))).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var amount := int(entry[1])
			if idx == ingredients.size() - 1:
				amount -= 1
			if amount > 0:
				player.GiveItem(str(entry[0]), amount)
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()

	# Equip each full set in sequence and verify cumulative piece stats.
	var base := {
		"def": int(player.EffectiveDefense),
		"mana": int(player.EffectiveMaxMana),
		"speed": float(player.EffectiveSpeed),
		"minions": int(player.MaxMinionCount),
		"whip": float(player.WhipRangeMultiplier),
	}
	for set_name in SETS:
		var set_data: Dictionary = SETS[set_name]
		player.ClearMainInventory()
		for piece in set_data["order"]:
			player.GiveItem(str(piece), 1)
			assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
				"Equip failed for " + str(piece)).is_true()
		_assert_set_stats(player, base, _sum_stats(set_data), str(set_name))

	await Helper.dispose_world(self, world)
