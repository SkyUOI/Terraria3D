extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 stat accessories:
# - Warrior/Ranger/Sorcerer/Summoner Emblems 490/491/489/2998: +15% class damage.
# - Avenger Emblem 935: +12% all four class damages.
# - Destroyer Emblem 1301: +10% all four class damages, +8 all crit.
# - Eye of the Golem 1248: +10 all crit.
# - Putrid Scent 3015: +5% all damages/crit, aggro -400.
# - Flesh Knuckles 3016: +8 defense, aggro +400.
# - Aglet 285: +5% move speed; Anklet of the Wind 212: +10% move speed.
# - Nature's Gift 223: -6% mana cost.
# - Hercules Beetle 1167: +15% summon, minionKB +2.
# - Papyrus Scarab 1864: +15% summon, +1 minion, minionKB +2.
# - Necromantic Scroll 1845: +10% summon, +1 minion.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip(player: CharacterBody3D, ids: Array) -> void:
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	for item_id in ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"EquipAccessory failed for " + str(item_id)).is_true()
		player.ClearMainInventory()

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _check_damage(player: CharacterBody3D, melee: float, ranged: float, magic: float, summon: float,
		context: String) -> void:
	_close(float(player.MeleeDamageMultiplier), melee, context + " melee damage")
	_close(float(player.RangedDamageMultiplier), ranged, context + " ranged damage")
	_close(float(player.MagicDamageMultiplier), magic, context + " magic damage")
	_close(float(player.SummonDamageMultiplier), summon, context + " summon damage")

func _check_crit(player: CharacterBody3D, melee: int, ranged: int, magic: int, context: String) -> void:
	assert_int(int(player.MeleeCritChance)).override_failure_message(context + " melee crit").is_equal(melee)
	assert_int(int(player.RangedCritChance)).override_failure_message(context + " ranged crit").is_equal(ranged)
	assert_int(int(player.MagicCritChance)).override_failure_message(context + " magic crit").is_equal(magic)

func test_emblem_scent_knuckle_mobility_and_mana_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base_speed := float(player.EffectiveSpeed)
	var base_minions := int(player.MaxMinionCount)

	_equip(player, ["WarriorEmblem"])
	_check_damage(player, 1.15, 1.0, 1.0, 1.0, "Warrior Emblem")
	_check_crit(player, 0, 0, 0, "Warrior Emblem")

	_equip(player, ["RangerEmblem"])
	_check_damage(player, 1.0, 1.15, 1.0, 1.0, "Ranger Emblem")

	_equip(player, ["SorcererEmblem"])
	_check_damage(player, 1.0, 1.0, 1.15, 1.0, "Sorcerer Emblem")

	_equip(player, ["SummonerEmblem"])
	_check_damage(player, 1.0, 1.0, 1.0, 1.15, "Summoner Emblem")

	_equip(player, ["AvengerEmblem"])
	_check_damage(player, 1.12, 1.12, 1.12, 1.12, "Avenger Emblem")
	_check_crit(player, 0, 0, 0, "Avenger Emblem")

	_equip(player, ["DestroyerEmblem"])
	_check_damage(player, 1.10, 1.10, 1.10, 1.10, "Destroyer Emblem")
	_check_crit(player, 8, 8, 8, "Destroyer Emblem")

	_equip(player, ["EyeoftheGolem"])
	_check_damage(player, 1.0, 1.0, 1.0, 1.0, "Eye of the Golem")
	_check_crit(player, 10, 10, 10, "Eye of the Golem")

	_equip(player, ["PutridScent"])
	_check_damage(player, 1.05, 1.05, 1.05, 1.05, "Putrid Scent")
	_check_crit(player, 5, 5, 5, "Putrid Scent")
	assert_int(int(player.AggroReduction)).is_equal(400)
	assert_int(int(player.AggroIncrease)).is_equal(0)
	assert_int(int(player.AggroOffset)).is_equal(-400)

	_equip(player, ["FleshKnuckles"])
	assert_int(int(player.EffectiveDefense)).is_equal(8)
	assert_int(int(player.AggroIncrease)).is_equal(400)
	assert_int(int(player.AggroReduction)).is_equal(0)
	assert_int(int(player.AggroOffset)).is_equal(400)
	# Flesh Knuckles + Putrid Scent net zero aggro; Berserker's Glove + Hero Shield add +400 each.
	_equip(player, ["FleshKnuckles", "PutridScent"])
	assert_int(int(player.AggroIncrease)).is_equal(400)
	assert_int(int(player.AggroReduction)).is_equal(400)
	assert_int(int(player.AggroOffset)).is_equal(0)
	_equip(player, ["FleshKnuckles", "BerserkerGlove", "HeroShield", "PutridScent"])
	assert_int(int(player.AggroIncrease)).is_equal(1200)
	assert_int(int(player.AggroReduction)).is_equal(400)
	assert_int(int(player.AggroOffset)).is_equal(800)

	_equip(player, ["Aglet"])
	_close(float(player.EffectiveSpeed) / base_speed, 1.05, "Aglet +5% move speed")
	_equip(player, ["AnkletoftheWind"])
	_close(float(player.EffectiveSpeed) / base_speed, 1.10, "Anklet of the Wind +10% move speed")
	_equip(player, ["Aglet", "AnkletoftheWind"])
	_close(float(player.EffectiveSpeed) / base_speed, 1.15, "Aglet + Anklet speed stacking")
	_equip(player, ["NaturesGift"])
	_close(float(player.ManaCostMultiplier), 0.94, "Nature's Gift -6% mana cost")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions)

	await Helper.dispose_world(self, world)

func test_summoner_minion_stats_and_minion_knockback() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base_minions := int(player.MaxMinionCount)
	player.ClearMainInventory()
	player.GiveItem("LeatherWhip", 1)
	player.SelectHotbarSlot(0)

	_equip(player, [])
	_close(float(player.MinionKnockbackBonus), 0.0, "No summoner gear minionKB")
	_close(float(player.WhipKnockbackForTest(4.0)), 4.0, "No summoner gear whip knockback")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions)

	_equip(player, ["HerculesBeetle"])
	_check_damage(player, 1.0, 1.0, 1.0, 1.15, "Hercules Beetle")
	_close(float(player.MinionKnockbackBonus), 2.0, "Hercules Beetle minionKB +2")
	_close(float(player.WhipKnockbackForTest(4.0)), 6.0, "Hercules Beetle whip knockback +2")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions)

	_equip(player, ["PapyrusScarab"])
	_check_damage(player, 1.0, 1.0, 1.0, 1.15, "Papyrus Scarab")
	_close(float(player.MinionKnockbackBonus), 2.0, "Papyrus Scarab minionKB +2")
	_close(float(player.WhipKnockbackForTest(4.0)), 6.0, "Papyrus Scarab whip knockback +2")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 1)

	_equip(player, ["NecromanticScroll"])
	_check_damage(player, 1.0, 1.0, 1.0, 1.10, "Necromantic Scroll")
	_close(float(player.MinionKnockbackBonus), 0.0, "Necromantic Scroll no minionKB")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 1)

	# Hercules + Papyrus stack flat +2 each (minionKB 4) and +30% summon damage.
	_equip(player, ["HerculesBeetle", "PapyrusScarab"])
	_check_damage(player, 1.0, 1.0, 1.0, 1.30, "Hercules + Papyrus")
	_close(float(player.MinionKnockbackBonus), 4.0, "Hercules + Papyrus minionKB stacks to +4")
	_close(float(player.WhipKnockbackForTest(4.0)), 8.0, "Stacked minionKB whip knockback")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 1)

	# All three summoner accessories stack data-driven summon damage and max minions.
	_equip(player, ["HerculesBeetle", "PapyrusScarab", "NecromanticScroll"])
	_check_damage(player, 1.0, 1.0, 1.0, 1.40, "Full summoner accessory set")
	_close(float(player.MinionKnockbackBonus), 4.0, "Full summoner accessory minionKB")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 2)

	# Whip selected with Savage prefix (1.1x): (4 * 1.1) + 4 = 8.4.
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest("LeatherWhip", 1, 4)
	player.SelectHotbarSlot(0)
	_close(float(player.WhipKnockbackForTest(4.0)), 8.4, "Prefix then stacked minionKB whip knockback", 0.01)

	player.ClearMainInventory()
	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)
