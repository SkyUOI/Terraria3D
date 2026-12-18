extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"AncientBattleArmorMaterial": 3783,
	"AncientIronHelmet": 954,
	"AncientGoldHelmet": 955,
	"AncientShadowHelmet": 956,
	"AncientShadowScalemail": 957,
	"AncientShadowGreaves": 958,
	"AncientNecroHelmet": 959,
	"AncientCobaltHelmet": 960,
	"AncientCobaltBreastplate": 961,
	"AncientCobaltLeggings": 962,
	"AncientHallowedMask": 4896,
	"AncientHallowedHelmet": 4897,
	"AncientHallowedHeadgear": 4898,
	"AncientHallowedHood": 4899,
	"AncientHallowedPlateMail": 4900,
	"AncientHallowedGreaves": 4901,
	"AncientBattleArmorHat": 3776,
	"AncientBattleArmorShirt": 3777,
	"AncientBattleArmorPants": 3778,
}

const RECIPES := [
	{"result": "AncientHallowedMask", "ingredients": [["HallowedBar", 12]]},
	{"result": "AncientHallowedHelmet", "ingredients": [["HallowedBar", 12]]},
	{"result": "AncientHallowedHeadgear", "ingredients": [["HallowedBar", 12]]},
	{"result": "AncientHallowedHood", "ingredients": [["HallowedBar", 12]]},
	{"result": "AncientHallowedPlateMail", "ingredients": [["HallowedBar", 24]]},
	{"result": "AncientHallowedGreaves", "ingredients": [["HallowedBar", 18]]},
	{"result": "AncientBattleArmorHat", "ingredients": [["AdamantiteBar", 10], ["AncientBattleArmorMaterial", 1]]},
	{"result": "AncientBattleArmorShirt", "ingredients": [["AdamantiteBar", 20], ["AncientBattleArmorMaterial", 1]]},
	{"result": "AncientBattleArmorPants", "ingredients": [["AdamantiteBar", 16], ["AncientBattleArmorMaterial", 1]]},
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


func _close(actual: float, expected: float, message: String, epsilon: float = 0.0005) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _equip(player: CharacterBody3D, id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(id, 1)
	assert_bool(player.EquipSelectedArmor(id)).override_failure_message("Equip failed: " + id).is_true()


func _equip_set(player: CharacterBody3D, pieces: Array) -> void:
	for p in pieces:
		player.ClearMainInventory()
		player.GiveItem(str(p), 1)
		assert_bool(player.EquipSelectedArmor(str(p))).override_failure_message("Equip failed: " + str(p)).is_true()


func test_ancient_forbidden_armor_icons_recipes_stats_and_sand_elemental_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message("Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message("Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message("Registered item missing: " + str(item_id)).is_equal(1)
	for recipe in RECIPES:
		var res := str(recipe["result"])
		var ings: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for e in ings: player.GiveItem(str(e[0]), int(e[1]))
		assert_bool(player.CraftItem(res)).override_failure_message(res + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(res))).is_equal(1)
		for e in ings: assert_int(int(player.CountInventoryItem(str(e[0])))).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ings.size()):
			var qty := int(ings[idx][1]) - (1 if idx == ings.size() - 1 else 0)
			if qty > 0: player.GiveItem(str(ings[idx][0]), qty)
		assert_bool(player.CraftItem(res)).override_failure_message(res + " recipe should fail when short").is_false()

	var base_def := int(player.EffectiveDefense)
	var base_mana := int(player.EffectiveMaxMana)
	var base_melee_crit := int(player.MeleeCritChance)
	var base_ranged_crit := int(player.RangedCritChance)
	var base_magic_crit := int(player.MagicCritChance)
	var base_speed := float(player.EffectiveSpeed)

	# Ancient Iron / Gold helmet mix with matching normal metal set for vanilla set defense.
	_equip_set(player, ["AncientIronHelmet", "IronChainmail", "IronGreaves"])
	assert_int(int(player.EffectiveDefense)).override_failure_message("Ancient Iron mix defense").is_equal(base_def + 2 + 3 + 2 + 2)
	_equip_set(player, ["AncientGoldHelmet", "GoldChainmail", "GoldGreaves"])
	assert_int(int(player.EffectiveDefense)).override_failure_message("Ancient Gold mix defense").is_equal(base_def + 4 + 5 + 4 + 3)

	# Ancient Shadow full set: 6/7/6 defense + 5 all crit per piece.
	_equip_set(player, ["AncientShadowHelmet", "AncientShadowScalemail", "AncientShadowGreaves"])
	assert_int(int(player.EffectiveDefense)).override_failure_message("Ancient Shadow defense").is_equal(base_def + 6 + 7 + 6)
	assert_int(int(player.MeleeCritChance)).is_equal(base_melee_crit + 15)
	assert_int(int(player.RangedCritChance)).is_equal(base_ranged_crit + 15)
	assert_int(int(player.MagicCritChance)).is_equal(base_magic_crit + 15)

	# Ancient Necro Helmet: 6 defense + 5% ranged damage (Shadow body/legs remain equipped).
	_equip(player, "AncientNecroHelmet")
	assert_int(int(player.EffectiveDefense)).is_equal(base_def + 6 + 7 + 6)
	_close(float(player.RangedDamageMultiplier), 1.05, "Ancient Necro ranged damage")

	# Ancient Cobalt = Jungle stats: 5/6/6 defense, +80 mana, +6% magic dmg, +12 magic crit.
	_equip_set(player, ["AncientCobaltHelmet", "AncientCobaltBreastplate", "AncientCobaltLeggings"])
	assert_int(int(player.EffectiveDefense)).is_equal(base_def + 5 + 6 + 6)
	assert_int(int(player.EffectiveMaxMana)).is_equal(base_mana + 40 + 20 + 20)
	_close(float(player.MagicDamageMultiplier), 1.06, "Ancient Cobalt magic damage")
	assert_int(int(player.MagicCritChance)).is_equal(base_magic_crit + 12)

	# Ancient Hallowed heads + mixed normal/ancient body & legs mirror Hallowed stats.
	var body_legs_stats := {"def": 15 + 11, "melee_dmg": 0.07, "ranged_dmg": 0.07, "magic_dmg": 0.07, "summon_dmg": 0.07, "melee_crit": 7, "ranged_crit": 7, "magic_crit": 7, "speed": 0.08}
	var heads := {
		"AncientHallowedMask": {"def": 24, "melee_dmg": 0.10, "melee_crit": 10, "melee_spd": 0.10},
		"AncientHallowedHelmet": {"def": 9, "ranged_dmg": 0.15, "ranged_crit": 8},
		"AncientHallowedHeadgear": {"def": 5, "magic_dmg": 0.12, "magic_crit": 12, "mana": 100},
		"AncientHallowedHood": {"def": 1, "summon_dmg": 0.10, "max_minions": 1},
	}
	var base_minions := int(player.MaxMinionCount)
	for head in heads:
		_equip_set(player, [head, "HallowedPlateMail", "AncientHallowedGreaves"])
		var st: Dictionary = heads[head]
		var exp_def := int(st.get("def", 0)) + int(body_legs_stats["def"])
		assert_int(int(player.EffectiveDefense)).override_failure_message(head + " defense").is_equal(base_def + exp_def)
		_close(float(player.MeleeDamageMultiplier), 1.0 + float(body_legs_stats["melee_dmg"]) + float(st.get("melee_dmg", 0.0)), head + " melee_dmg")
		_close(float(player.RangedDamageMultiplier), 1.0 + float(body_legs_stats["ranged_dmg"]) + float(st.get("ranged_dmg", 0.0)), head + " ranged_dmg")
		_close(float(player.MagicDamageMultiplier), 1.0 + float(body_legs_stats["magic_dmg"]) + float(st.get("magic_dmg", 0.0)), head + " magic_dmg")
		_close(float(player.SummonDamageMultiplier), 1.0 + float(body_legs_stats["summon_dmg"]) + float(st.get("summon_dmg", 0.0)), head + " summon_dmg")
		assert_int(int(player.MeleeCritChance)).override_failure_message(head + " melee_crit").is_equal(base_melee_crit + int(body_legs_stats["melee_crit"]) + int(st.get("melee_crit", 0)))
		assert_int(int(player.RangedCritChance)).override_failure_message(head + " ranged_crit").is_equal(base_ranged_crit + int(body_legs_stats["ranged_crit"]) + int(st.get("ranged_crit", 0)))
		assert_int(int(player.MagicCritChance)).override_failure_message(head + " magic_crit").is_equal(base_magic_crit + int(body_legs_stats["magic_crit"]) + int(st.get("magic_crit", 0)))
		_close(float(player.MeleeSpeedMultiplier), 1.0 + float(st.get("melee_spd", 0.0)), head + " melee_spd")
		_close(float(player.EffectiveSpeed) / base_speed, 1.0 + float(body_legs_stats["speed"]), head + " speed")
		assert_int(int(player.EffectiveMaxMana)).override_failure_message(head + " mana").is_equal(base_mana + int(st.get("mana", 0)))
		assert_int(int(player.MaxMinionCount)).override_failure_message(head + " minions").is_equal(base_minions + int(st.get("max_minions", 0)))

	# Forbidden armor: 6/12/8 defense.
	_equip_set(player, ["AncientBattleArmorHat", "AncientBattleArmorShirt", "AncientBattleArmorPants"])
	assert_int(int(player.EffectiveDefense)).override_failure_message("Forbidden defense").is_equal(base_def + 6 + 12 + 8)

	var ui = world.get_node("MainGameUI")
	for _i in range(50): world.WorldEvents.RecordBestiaryKill("SandElemental")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var entry = ui.find_child("Entry_SandElemental", true, false)
	assert_object(entry).override_failure_message("Missing Bestiary entry SandElemental").is_not_null()
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if entry != null:
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children(): found[str(row.get_meta("item_id", ""))] = true
		assert_bool(found.has("AncientBattleArmorMaterial")).override_failure_message(
			"SandElemental drop rows should include Forbidden Fragment (has %s)" % str(found.keys())).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
