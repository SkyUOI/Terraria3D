class_name TestArmorClassSetBonuses
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 remaining class/pre-hardmode armor set bonuses:
# - Tiki (1159/1160/1161): maxMinions +1, whipRangeMultiplier +0.2.
# - Spooky (1832/1833/1834): minionDamage +0.25.
# - Bee (2361/2362/2363): minionDamage +0.10.
# - Obsidian Outlaw (3266/3267/3268): minionDamage +0.15,
#   whipRangeMultiplier +0.3, whipUseTimeMultiplier /= 1.15 (+15% whip speed).
# - Jungle (head 228/960, body 229/961, legs 230/962): manaCost -0.16.
# - Necro (head 151/959, body 152, legs 153): rangedCrit +10.
# - Fossil (3374/3375/3376): ammoCost80 (20% ammo save).
# - Mining (head 88/5588/4008, body 410/5589, legs 411/5590): pickSpeed -0.1
#   on top of MiningShirt/Pants and Prospector body/legs -0.1 each.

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
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip(player: CharacterBody3D, pieces: Array) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	for piece in pieces:
		player.GiveItem(str(piece), 1)
		assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
			"Equip failed for " + str(piece)).is_true()

func _close(actual: float, expected: float, message: String, epsilon: float = 0.0006) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_tiki_spooky_bee_obsidian_outlaw_set_bonuses() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base_minions := int(player.MaxMinionCount)
	var base_summon := float(player.SummonDamageMultiplier)

	# Tiki: piece minions 1+1+1 plus set +1; mask whip range 0.1 plus set +0.2.
	_equip(player, ["TikiMask", "TikiShirt"])
	assert_bool(bool(player.HasTikiSetEquipped)).is_false()
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 2)
	_close(float(player.WhipRangeMultiplier), 1.10, "Tiki partial whip range")
	_equip(player, ["TikiMask", "TikiShirt", "TikiPants"])
	assert_bool(bool(player.HasTikiSetEquipped)).is_true()
	assert_int(int(player.MaxMinionCount)).override_failure_message(
		"Tiki set adds +1 max minions and +0.2 whip range").is_equal(base_minions + 4)
	_close(float(player.WhipRangeMultiplier), 1.30, "Tiki full whip range 1+0.1+0.2")
	_close(float(player.SummonDamageMultiplier), base_summon + 0.30, "Tiki summon damage")

	# Spooky: piece summon 0.33 plus set +0.25; max minions 1+2+1 (no set minions).
	_equip(player, ["SpookyHelmet", "SpookyBreastplate"])
	assert_bool(bool(player.HasSpookySetEquipped)).is_false()
	_close(float(player.SummonDamageMultiplier), base_summon + 0.22, "Spooky partial summon")
	_equip(player, ["SpookyHelmet", "SpookyBreastplate", "SpookyLeggings"])
	assert_bool(bool(player.HasSpookySetEquipped)).is_true()
	_close(float(player.SummonDamageMultiplier), base_summon + 0.33 + 0.25, "Spooky full summon +0.25")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 4)
	_close(float(player.WhipRangeMultiplier), 1.0, "Spooky no whip range")

	# Bee: piece summon 0.04+0.04+0.05 plus set +0.10; max minions 1+1.
	_equip(player, ["BeeHeadgear", "BeeBreastplate"])
	assert_bool(bool(player.HasBeeSetEquipped)).is_false()
	_close(float(player.SummonDamageMultiplier), base_summon + 0.08, "Bee partial summon")
	_equip(player, ["BeeHeadgear", "BeeBreastplate", "BeeGreaves"])
	assert_bool(bool(player.HasBeeSetEquipped)).is_true()
	_close(float(player.SummonDamageMultiplier), base_summon + 0.13 + 0.10, "Bee full summon +0.10")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 2)

	# Obsidian Outlaw: summon 0.08+0.08+0.15, whip range 0.3, whip speed +15%.
	_equip(player, ["ObsidianHelm", "ObsidianShirt"])
	assert_bool(bool(player.HasObsidianOutlawSetEquipped)).is_false()
	_close(float(player.SummonDamageMultiplier), base_summon + 0.08, "Obsidian partial summon")
	_close(float(player.WhipRangeMultiplier), 1.0, "Obsidian partial whip range")
	_close(float(player.WhipSpeedMultiplier), 1.0, "Obsidian partial whip speed")
	_equip(player, ["ObsidianHelm", "ObsidianShirt", "ObsidianPants"])
	assert_bool(bool(player.HasObsidianOutlawSetEquipped)).is_true()
	_close(float(player.SummonDamageMultiplier), base_summon + 0.16 + 0.15, "Obsidian full summon +0.15")
	_close(float(player.WhipRangeMultiplier), 1.30, "Obsidian full whip range +0.3")
	_close(float(player.WhipSpeedMultiplier), 1.15, "Obsidian whipUseTimeMultiplier /= 1.15")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 1)
	# Additive with whip-hit speed buffs (SwordWhip +25%): 1 + 0.15 + 0.25.
	player.ApplyBuff("SwordWhip", 3.0)
	_close(float(player.WhipSpeedMultiplier), 1.40, "Obsidian + SwordWhip whip speed")

	await Helper.dispose_world(self, world)

func test_jungle_necro_fossil_mining_set_bonuses() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base_ranged_crit := int(player.RangedCritChance)

	# Jungle: normal and Ancient Cobalt variants mix per slot; manaCost -0.16.
	_equip(player, ["JungleHat", "JungleShirt"])
	assert_bool(bool(player.HasJungleSetEquipped)).is_false()
	_close(float(player.ManaCostMultiplier), 1.0, "Jungle partial mana cost")
	_equip(player, ["JungleHat", "JungleShirt", "JunglePants"])
	assert_bool(bool(player.HasJungleSetEquipped)).is_true()
	_close(float(player.ManaCostMultiplier), 0.84, "Jungle full manaCost -0.16")
	_equip(player, ["AncientCobaltHelmet", "JungleShirt", "AncientCobaltLeggings"])
	assert_bool(bool(player.HasJungleSetEquipped)).is_true()
	_close(float(player.ManaCostMultiplier), 0.84, "Ancient/normal mixed Jungle set manaCost -0.16")
	_equip(player, ["AncientCobaltHelmet", "AncientCobaltBreastplate", "AncientCobaltLeggings"])
	_close(float(player.ManaCostMultiplier), 0.84, "Ancient Cobalt manaCost -0.16")
	_equip(player, ["JungleHat", "MythrilChainmail", "JunglePants"])
	assert_bool(bool(player.HasJungleSetEquipped)).is_false()
	_close(float(player.ManaCostMultiplier), 1.0, "Jungle wrong body no set bonus")

	# Necro: rangedCrit +10; Ancient Necro Helmet completes with normal body/legs.
	_equip(player, ["NecroHelmet", "NecroBreastplate"])
	assert_bool(bool(player.HasNecroSetEquipped)).is_false()
	assert_int(int(player.RangedCritChance)).is_equal(base_ranged_crit)
	_equip(player, ["NecroHelmet", "NecroBreastplate", "NecroGreaves"])
	assert_bool(bool(player.HasNecroSetEquipped)).is_true()
	assert_int(int(player.RangedCritChance)).override_failure_message(
		"Necro full set rangedCrit +10").is_equal(base_ranged_crit + 10)
	_equip(player, ["AncientNecroHelmet", "NecroBreastplate", "NecroGreaves"])
	assert_bool(bool(player.HasNecroSetEquipped)).is_true()
	assert_int(int(player.RangedCritChance)).is_equal(base_ranged_crit + 10)
	_equip(player, ["NecroHelmet", "NecroBreastplate", "CobaltLeggings"])
	assert_bool(bool(player.HasNecroSetEquipped)).is_false()
	assert_int(int(player.RangedCritChance)).is_equal(base_ranged_crit)

	# Fossil: ammoCost80 -> 20% save.
	_equip(player, ["FossilHelm", "FossilShirt"])
	assert_bool(bool(player.HasFossilSetEquipped)).is_false()
	_close(float(player.AmmoSaveChance), 0.0, "Fossil partial ammo save")
	_equip(player, ["FossilHelm", "FossilShirt", "FossilPants"])
	assert_bool(bool(player.HasFossilSetEquipped)).is_true()
	_close(float(player.AmmoSaveChance), 0.20, "Fossil full ammoCost80")
	_close(float(player.GetAmmoSaveChanceForAmmo("bullet")), 0.20, "Fossil bullet save 20%")
	_close(float(player.GetAmmoSaveChanceForAmmo("arrow")), 0.20, "Fossil arrow save 20%")

	# Mining: body/legs pieces -0.1 each; full set adds -0.1 more; all three
	# head variants (MiningHelmet 88, UpgradedMiningHead 5588, UltrabrightHelmet
	# 4008) and both body/leg tiers mix per slot.
	_equip(player, ["MiningHelmet", "MiningShirt"])
	assert_bool(bool(player.HasMiningSetEquipped)).is_false()
	_close(float(player.EquipmentPickSpeedReduction), 0.10, "Mining head+shirt only shirt -0.1")
	_equip(player, ["MiningHelmet", "MiningShirt", "MiningPants"])
	assert_bool(bool(player.HasMiningSetEquipped)).is_true()
	_close(float(player.EquipmentPickSpeedReduction), 0.30,
		"Mining full set body+legs 0.2 plus set pickSpeed -0.1", 0.001)
	_equip(player, ["UpgradedMiningHead", "UpgradedMiningBody", "UpgradedMiningLegs"])
	assert_bool(bool(player.HasMiningSetEquipped)).is_true()
	_close(float(player.EquipmentPickSpeedReduction), 0.30, "Prospector full set pickSpeed 0.3", 0.001)
	_equip(player, ["UltrabrightHelmet", "MiningShirt", "MiningPants"])
	assert_bool(bool(player.HasMiningSetEquipped)).is_true()
	_close(float(player.EquipmentPickSpeedReduction), 0.30, "Ultrabright + Mining full set pickSpeed 0.3", 0.001)
	_equip(player, ["UltrabrightHelmet", "UpgradedMiningBody", "MiningPants"])
	assert_bool(bool(player.HasMiningSetEquipped)).is_true()
	_close(float(player.EquipmentPickSpeedReduction), 0.30, "Mixed mining/Prospector full set pickSpeed 0.3", 0.001)
	_equip(player, ["MiningHelmet", "MiningShirt", "MythrilGreaves"])
	assert_bool(bool(player.HasMiningSetEquipped)).is_false()
	_close(float(player.EquipmentPickSpeedReduction), 0.10, "Mining wrong legs no set bonus")

	await Helper.dispose_world(self, world)
