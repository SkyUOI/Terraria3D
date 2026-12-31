extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ACCESSORIES := {
	"SorcererEmblem": {"icon": 489, "stats": {"magic_dmg": 0.15}},
	"WarriorEmblem": {"icon": 490, "stats": {"melee_dmg": 0.15}},
	"RangerEmblem": {"icon": 491, "stats": {"ranged_dmg": 0.15}},
	"SummonerEmblem": {"icon": 2998, "stats": {"summon_dmg": 0.15}},
	"EyeoftheGolem": {"icon": 1248, "stats": {"melee_crit": 10, "ranged_crit": 10, "magic_crit": 10}},
	"NecromanticScroll": {"icon": 1845, "stats": {"summon_dmg": 0.1, "max_minions": 1}},
	"AvengerEmblem": {"icon": 935, "stats": {"melee_dmg": 0.12, "ranged_dmg": 0.12, "magic_dmg": 0.12, "summon_dmg": 0.12}},
	"DestroyerEmblem": {"icon": 1301, "stats": {"melee_dmg": 0.1, "ranged_dmg": 0.1, "magic_dmg": 0.1, "summon_dmg": 0.1, "melee_crit": 8, "ranged_crit": 8, "magic_crit": 8}},
	"FeralClaws": {"icon": 211, "stats": {"melee_spd": 0.12}},
	"TitanGlove": {"icon": 536, "stats": {}},
	"PowerGlove": {"icon": 897, "stats": {"melee_spd": 0.12}},
	"MechanicalGlove": {"icon": 936, "stats": {"melee_dmg": 0.12, "melee_spd": 0.12}},
	"MagmaStone": {"icon": 1322, "stats": {}},
	"FireGauntlet": {"icon": 1343, "stats": {"melee_dmg": 0.12, "melee_spd": 0.12}},
	"BerserkerGlove": {"icon": 3992, "stats": {"defense": 8, "melee_spd": 0.12}},
	"CelestialStone": {"icon": 1865, "stats": {"defense": 4, "life_regen": 2, "melee_spd": 0.1, "melee_dmg": 0.1, "ranged_dmg": 0.1, "magic_dmg": 0.1, "summon_dmg": 0.1, "melee_crit": 2, "ranged_crit": 2, "magic_crit": 2}},
	"PutridScent": {"icon": 3015, "stats": {"melee_dmg": 0.05, "ranged_dmg": 0.05, "magic_dmg": 0.05, "summon_dmg": 0.05, "melee_crit": 5, "ranged_crit": 5, "magic_crit": 5}},
	"HerculesBeetle": {"icon": 1167, "stats": {"summon_dmg": 0.15}},
	"PapyrusScarab": {"icon": 1864, "stats": {"summon_dmg": 0.15, "max_minions": 1}},
	"PygmyNecklace": {"icon": 1158, "stats": {"max_minions": 1}},
	"RifleScope": {"icon": 1300, "stats": {}},
	"SniperScope": {"icon": 1858, "stats": {"ranged_dmg": 0.1, "ranged_crit": 10}},
	"ReconScope": {"icon": 4005, "stats": {"ranged_dmg": 0.1, "ranged_crit": 10}},
	"MagicQuiver": {"icon": 1321, "stats": {"arrow_dmg": 0.1, "arrow_save": 0.2}},
	"StalkersQuiver": {"icon": 4006, "stats": {"arrow_dmg": 0.1, "arrow_save": 0.2}},
	"MoltenQuiver": {"icon": 4002, "stats": {"arrow_dmg": 0.1, "arrow_save": 0.2}},
	"MoonStone": {"icon": 900, "stats": {}},
	"CobaltShield": {"icon": 156, "stats": {"defense": 1}},
	"ObsidianShield": {"icon": 397, "stats": {"defense": 2}},
	"ObsidianSkull": {"icon": 193, "stats": {}},
	"AnkhShield": {"icon": 1613, "stats": {"defense": 5}},
	"PaladinsShield": {"icon": 938, "stats": {"defense": 6}},
	"FrozenShield": {"icon": 3997, "stats": {"defense": 6}},
	"HeroShield": {"icon": 3998, "stats": {"defense": 10}},
	"FleshKnuckles": {"icon": 3016, "stats": {"defense": 8}},
	"Aglet": {"icon": 285, "stats": {"speed": 0.05}},
	"AnkletoftheWind": {"icon": 212, "stats": {"speed": 0.1}},
	"RocketBoots": {"icon": 128, "stats": {}},
	"SpectreBoots": {"icon": 405, "stats": {}},
	"IceSkates": {"icon": 950, "stats": {}},
	"LightningBoots": {"icon": 898, "stats": {"speed": 0.08}},
	"FrostsparkBoots": {"icon": 1862, "stats": {"speed": 0.08}},
	"NaturesGift": {"icon": 223, "stats": {"mana_red": 0.06}},
	"ManaFlower": {"icon": 555, "stats": {"mana_red": 0.08}},
	"MagnetFlower": {"icon": 4000, "stats": {"mana_red": 0.08}},
	"ManaCloak": {"icon": 4001, "stats": {"mana_red": 0.08}},
	"DivingHelmet": {"icon": 268, "stats": {"defense": 2}},
}

const RECIPES := [
	{"result": "ObsidianSkull", "ingredients": [["Obsidian", 20]]},
	{"result": "PowerGlove", "ingredients": [["TitanGlove", 1], ["FeralClaws", 1]]},
	{"result": "MechanicalGlove", "ingredients": [["PowerGlove", 1], ["AvengerEmblem", 1]]},
	{"result": "FireGauntlet", "ingredients": [["MagmaStone", 1], ["MechanicalGlove", 1]]},
	{"result": "AvengerEmblem", "ingredients": [["WarriorEmblem", 1], ["SoulofMight", 5], ["SoulofSight", 5], ["SoulofFright", 5]]},
	{"result": "DestroyerEmblem", "ingredients": [["AvengerEmblem", 1], ["EyeoftheGolem", 1]]},
	{"result": "CelestialStone", "ingredients": [["SunStone", 1], ["MoonStone", 1]]},
	{"result": "PapyrusScarab", "ingredients": [["NecromanticScroll", 1], ["HerculesBeetle", 1]]},
	{"result": "SniperScope", "ingredients": [["RifleScope", 1], ["DestroyerEmblem", 1]]},
	{"result": "ObsidianShield", "ingredients": [["CobaltShield", 1], ["ObsidianSkull", 1]]},
	{"result": "SpectreBoots", "ingredients": [["HermesBoots", 1], ["RocketBoots", 1]]},
	{"result": "LightningBoots", "ingredients": [["SpectreBoots", 1], ["AnkletoftheWind", 1], ["Aglet", 1]]},
	{"result": "FrostsparkBoots", "ingredients": [["LightningBoots", 1], ["IceSkates", 1]]},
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


func _accumulate(expected: Dictionary, stats: Dictionary) -> void:
	for key in stats:
		if str(key) == "arrow_save":
			# Vanilla magicQuiver is one boolean independent 1/5 roll regardless of
			# how many quivers are equipped; only arrow_dmg stacks additively.
			expected[key] = 0.2
		elif int(stats[key]) == stats[key]:
			expected[key] = int(expected.get(key, 0)) + int(stats[key])
		else:
			expected[key] = float(expected.get(key, 0.0)) + float(stats[key])


func _assert_stats(player: CharacterBody3D, base: Dictionary, expected: Dictionary, context: String) -> void:
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		context + " defense").is_equal(int(base["def"]) + int(expected.get("defense", 0)))
	assert_int(int(player.EffectiveMaxMana)).override_failure_message(
		context + " mana").is_equal(int(base["mana"]) + int(expected.get("mana", 0)))
	_close(float(player.MagicDamageMultiplier), 1.0 + float(expected.get("magic_dmg", 0.0)),
		context + " magic_dmg")
	assert_int(int(player.MagicCritChance)).override_failure_message(
		context + " magic_crit").is_equal(int(expected.get("magic_crit", 0)))
	_close(float(player.RangedDamageMultiplier), 1.0 + float(expected.get("ranged_dmg", 0.0)),
		context + " ranged_dmg")
	_close(float(player.ArrowDamageAdditiveStack), float(expected.get("arrow_dmg", 0.0)),
		context + " arrow_dmg")
	assert_int(int(player.RangedCritChance)).override_failure_message(
		context + " ranged_crit").is_equal(int(expected.get("ranged_crit", 0)))
	_close(float(player.MeleeDamageMultiplier), 1.0 + float(expected.get("melee_dmg", 0.0)),
		context + " melee_dmg")
	assert_int(int(player.MeleeCritChance)).override_failure_message(
		context + " melee_crit").is_equal(int(expected.get("melee_crit", 0)))
	_close(float(player.MeleeSpeedMultiplier), 1.0 + float(expected.get("melee_spd", 0.0)),
		context + " melee_spd")
	_close(float(player.SummonDamageMultiplier), 1.0 + float(expected.get("summon_dmg", 0.0)),
		context + " summon_dmg")
	assert_int(int(player.MaxMinionCount)).override_failure_message(
		context + " max_minions").is_equal(int(base["minions"]) + int(expected.get("max_minions", 0)))
	_close(float(player.ManaCostMultiplier), maxf(0.05, 1.0 - float(expected.get("mana_red", 0.0))),
		context + " mana_red")
	_close(float(player.AmmoSaveChance), float(expected.get("ammo_save", 0.0)),
		context + " ammo_save")
	_close(float(player.GetAmmoSaveChanceForAmmo("arrow")), float(expected.get("arrow_save", 0.0)),
		context + " arrow_save")
	_close(float(player.GetAmmoSaveChanceForAmmo("stake")), float(expected.get("arrow_save", 0.0)),
		context + " stake_save")
	_close(float(player.GetAmmoSaveChanceForAmmo("bullet")), float(expected.get("ammo_save", 0.0)),
		context + " bullet_save")
	_close(float(player.LifeRegenBonus), float(expected.get("life_regen", 0.0)),
		context + " life_regen")
	if float(base["speed"]) > 0.001:
		_close(float(player.EffectiveSpeed) / float(base["speed"]),
			1.0 + float(expected.get("speed", 0.0)), context + " speed")


func test_accessory_batch_localization_icons_recipes_and_all_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Localization keys and icons for all 47 accessories.
	for item_id in ACCESSORIES:
		var icon_id := int(ACCESSORIES[item_id]["icon"])
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % icon_id)).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		assert_str(str(TranslationServer.translate("Items.ItemTooltip." + str(item_id)))).override_failure_message(
			"Missing item tooltip key " + str(item_id)).is_not_equal("Items.ItemTooltip." + str(item_id))

	# Exact recipes: succeed with full ingredients and fail when one ingredient is short.
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(player.CountInventoryItem(result_id)).is_equal(1)
		for entry in ingredients:
			assert_int(player.CountInventoryItem(str(entry[0]))).override_failure_message(
				result_id + " should consume " + str(entry[0])).is_equal(0)

		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var amount := int(entry[1])
			if idx == ingredients.size() - 1:
				amount -= 1
			if amount > 0:
				player.GiveItem(str(entry[0]), amount)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail with ingredients short").is_false()

	await Helper.dispose_world(self, world)

	# Equip every accessory across fresh worlds/loadouts (5 slots each) and verify cumulative stats.
	var ids: Array = ACCESSORIES.keys()
	var cursor := 0
	while cursor < ids.size():
		var new_holder: Array = await _spawn_world()
		var new_world: Node = new_holder[0]
		var new_player: CharacterBody3D = new_holder[1]
		var base := {
			"def": int(new_player.EffectiveDefense),
			"mana": int(new_player.EffectiveMaxMana),
			"speed": float(new_player.EffectiveSpeed),
			"minions": int(new_player.MaxMinionCount),
		}
		for loadout in range(3):
			if cursor >= ids.size():
				break
			if loadout > 0:
				new_player.ChangeLoadout(loadout)
			var expected := {}
			for _slot in range(5):
				if cursor >= ids.size():
					break
				var item_id := str(ids[cursor])
				cursor += 1
				new_player.GiveItem(item_id, 1)
				assert_bool(new_player.EquipAccessory(item_id)).override_failure_message(
					"EquipAccessory failed for " + item_id).is_true()
				_accumulate(expected, ACCESSORIES[item_id]["stats"])
				_assert_stats(new_player, base, expected, item_id)
		await Helper.dispose_world(self, new_world)
