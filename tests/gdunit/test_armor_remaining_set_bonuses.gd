class_name TestArmorRemainingSetBonuses
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 remaining armor set bonuses:
# - ShadowScale / AncientShadow (102/956, 101/957, 100/958): shadowArmor ->
#   maxRunSpeed/accRunSpeed x1.15 and runAcceleration/runSlowdown x1.75.
# - Crimson (792/793/794): crimsonRegen -> lifeRegenTime +1/tick extra and
#   regen points x1.5; mapped to NaturalHealthRegenInterval / 3.
# - Meteor (123/124/125): spaceGun -> SpaceGun/LaserRifle/ZapinatorGray/
#   ZapinatorOrange cost 0 mana.
# - Molten (231/232/233): meleeDamage +0.1, fireWalk, OnFire buffImmune; no
#   flat defense set bonus.
# - AshWood (5279/5280/5281): lava damage 80->40, OnFire 420->210 ticks; with
#   lavaRose (Lava Waders/Terraspark/ObsidianRose/MoltenSkullRose) grants
#   lavaImmune.
# - Angler / Upgraded Fishing (2367/5591, 2368/5592, 2369/5593): spawnRate x1.3
#   and maxSpawns x0.7.
# - Crystal Assassin (4982/4983/4984): +10% all class damage, +10 all crits,
#   dashType 5; pieces fixed: Helmet meleeCrit +5, Leggings meleeSpeed +0.1.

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
	player.HealthMax = 100000
	player.Health = 100000
	player.Mana = 500
	player.ManaMax = 500
	player.Godmode = false
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetLavaProtectionForTest()
	player.ResetNinjaGearStateForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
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

func _clear_accessories(player: CharacterBody3D) -> void:
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()

func test_shadow_crimson_molten_and_angler_set_bonuses() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	player.ClearEquippedGear()
	var base_def := int(player.EffectiveDefense)
	var base_speed := float(player.EffectiveSpeed)
	var base_melee := float(player.MeleeDamageMultiplier)
	var base_tick_velocity: Vector3 = player.ApplyHorizontalMovementForTest(
		Vector3.ZERO, Vector3.RIGHT, 1.0 / 60.0)

	# ShadowScale: full normal or mixed Ancient Shadow gives +15% run/accRun
	# speed and x1.75 acceleration/slowdown.
	_equip(player, ["ShadowHelmet", "ShadowScalemail"])
	assert_bool(bool(player.HasShadowScaleSetEquipped)).is_false()
	_close(float(player.EffectiveSpeed) / base_speed, 1.0, "Shadow partial speed")
	var partial_tick: Vector3 = player.ApplyHorizontalMovementForTest(
		Vector3.ZERO, Vector3.RIGHT, 1.0 / 60.0)
	_close(partial_tick.x, base_tick_velocity.x, "Shadow partial one-tick acceleration", 0.002)
	_equip(player, ["ShadowHelmet", "ShadowScalemail", "ShadowGreaves"])
	assert_bool(bool(player.HasShadowScaleSetEquipped)).is_true()
	_close(float(player.EffectiveSpeed) / base_speed, 1.15, "Shadow full maxRunSpeed x1.15")
	var shadow_tick: Vector3 = player.ApplyHorizontalMovementForTest(
		Vector3.ZERO, Vector3.RIGHT, 1.0 / 60.0)
	_close(shadow_tick.x / base_tick_velocity.x, 1.75, "Shadow full runAcceleration x1.75", 0.02)
	_equip(player, ["AncientShadowHelmet", "ShadowScalemail", "AncientShadowGreaves"])
	assert_bool(bool(player.HasShadowScaleSetEquipped)).is_true()
	_close(float(player.EffectiveSpeed) / base_speed, 1.15, "Ancient/normal mixed Shadow speed x1.15")

	# Crimson: natural regen interval model /3 (double accrual + x1.5 points).
	_equip(player, ["CrimsonHelmet", "CrimsonScalemail"])
	assert_bool(bool(player.HasCrimsonSetEquipped)).is_false()
	assert_bool(bool(player.CrimsonRegenActive)).is_false()
	_close(float(player.NaturalHealthRegenInterval), 4.5, "Crimson partial regen interval")
	_equip(player, ["CrimsonHelmet", "CrimsonScalemail", "CrimsonGreaves"])
	assert_bool(bool(player.HasCrimsonSetEquipped)).is_true()
	assert_bool(bool(player.CrimsonRegenActive)).is_true()
	_close(float(player.NaturalHealthRegenInterval), 1.5, "Crimson full regen interval 4.5/3")
	player.Health = 100
	player.AdvanceNaturalRegenForTest(1.0)
	assert_int(int(player.Health)).override_failure_message(
		"Crimson 1.5s interval should not heal at 1.0s").is_equal(100)
	player.AdvanceNaturalRegenForTest(0.5)
	assert_int(int(player.Health)).override_failure_message(
		"Crimson should heal 1 HP at 1.5s").is_equal(101)
	player.Health = 100000

	# Molten: +10% melee damage, fireWalk, OnFire immunity, total defense 25.
	_equip(player, ["MoltenHelmet", "MoltenBreastplate"])
	assert_bool(bool(player.HasMoltenSetEquipped)).is_false()
	_close(float(player.MeleeDamageMultiplier), base_melee, "Molten partial melee")
	assert_bool(bool(player.FireWalkActive)).is_false()
	assert_bool(bool(player.IsImmuneToBuff("OnFire"))).is_false()
	assert_int(int(player.EffectiveDefense)).is_equal(base_def + 8 + 9)
	_equip(player, ["MoltenHelmet", "MoltenBreastplate", "MoltenGreaves"])
	assert_bool(bool(player.HasMoltenSetEquipped)).is_true()
	_close(float(player.MeleeDamageMultiplier), base_melee + 0.10, "Molten full melee +0.1")
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Molten set has no flat defense bonus; pieces are 8+9+8=25").is_equal(base_def + 25)
	assert_bool(bool(player.FireWalkActive)).override_failure_message(
		"Molten full set grants fireWalk").is_true()
	assert_bool(bool(player.IsImmuneToBuff("OnFire"))).is_true()
	player.ApplyBuff("OnFire", 5.0)
	assert_bool(player.HasBuff("OnFire")).override_failure_message(
		"Molten set blocks OnFire buff 24").is_false()
	player.ApplyBuff("Burning", 5.0)
	assert_bool(player.HasBuff("Burning")).override_failure_message(
		"Molten set does not block Burning buff 67").is_true()
	player.ClearAllBuffsForTest()

	# Angler: spawnRate x1.3, maxSpawns x0.7; upgraded variants mix per slot.
	_equip(player, ["AnglerHat", "AnglerVest"])
	assert_bool(bool(player.HasAnglerSetEquipped)).is_false()
	assert_int(int(spawner.EffectiveMaxSpawns)).is_equal(10)
	_close(float(spawner.EffectiveSpawnIntervalMultiplier), 1.0, "Angler partial spawn multiplier")
	_equip(player, ["AnglerHat", "AnglerVest", "AnglerPants"])
	assert_bool(bool(player.HasAnglerSetEquipped)).is_true()
	assert_int(int(spawner.EffectiveMaxSpawns)).override_failure_message(
		"Angler set maxSpawns 10 -> int(10*0.7) = 7").is_equal(7)
	_close(float(spawner.EffectiveSpawnIntervalMultiplier), 1.3, "Angler spawnRate x1.3")
	_equip(player, ["UpgradedFishingHead", "AnglerVest", "UpgradedFishingLegs"])
	assert_bool(bool(player.HasAnglerSetEquipped)).is_true()
	assert_int(int(spawner.EffectiveMaxSpawns)).is_equal(7)
	_close(float(spawner.EffectiveSpawnIntervalMultiplier), 1.3, "Upgraded Angler mix x1.3")
	_equip(player, ["AnglerHat", "MiningShirt", "AnglerPants"])
	assert_bool(bool(player.HasAnglerSetEquipped)).is_false()
	assert_int(int(spawner.EffectiveMaxSpawns)).is_equal(10)
	_close(float(spawner.EffectiveSpawnIntervalMultiplier), 1.0, "Angler wrong body no bonus")

	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)

func test_meteor_ashwood_and_crystal_assassin_set_bonuses() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearEquippedGear()
	var base_def := int(player.EffectiveDefense)
	var base_speed := float(player.EffectiveSpeed)

	# Meteor: spaceGun gives free mana to SpaceGun/LaserRifle/Zapinators.
	_equip(player, ["MeteorHelmet", "MeteorSuit"])
	assert_bool(bool(player.HasMeteorSetEquipped)).is_false()
	assert_bool(bool(player.SpaceGunActive)).is_false()
	assert_int(int(player.GetMagicManaCost("SpaceGun"))).is_equal(6)
	_equip(player, ["MeteorHelmet", "MeteorSuit", "MeteorLeggings"])
	assert_bool(bool(player.HasMeteorSetEquipped)).is_true()
	assert_bool(bool(player.SpaceGunActive)).is_true()
	assert_int(int(player.GetMagicManaCost("SpaceGun"))).override_failure_message(
		"Meteor spaceGun makes SpaceGun cost 0 mana").is_equal(0)
	assert_int(int(player.GetMagicManaCost("LaserRifle"))).is_equal(0)
	assert_int(int(player.GetMagicManaCost("ZapinatorGray"))).is_equal(0)
	assert_int(int(player.GetMagicManaCost("ZapinatorOrange"))).is_equal(0)
	assert_int(int(player.GetMagicManaCost("DiamondStaff"))).is_greater(0)
	player.ClearMainInventory()
	player.GiveItem("SpaceGun", 1)
	assert_bool(player.SelectItemById("SpaceGun")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 100
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.Mana)).override_failure_message(
		"Meteor spaceGun SpaceGun cast consumes 0 mana").is_equal(100)
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

	# Crystal Assassin: piece stat fixes + set all class damage/crit +10, dash 5.
	_equip(player, ["CrystalNinjaHelmet", "CrystalNinjaChestplate"])
	assert_bool(bool(player.HasCrystalAssassinSetEquipped)).is_false()
	assert_int(int(player.MeleeCritChance)).is_equal(5)
	assert_int(int(player.RangedCritChance)).is_equal(5)
	assert_int(int(player.MagicCritChance)).is_equal(5)
	_close(float(player.MeleeDamageMultiplier), 1.05, "Crystal partial chest generic +5%")
	_close(float(player.MeleeSpeedMultiplier), 1.0, "Crystal partial no melee speed")
	assert_int(int(player.NinjaDashType)).is_equal(0)
	_equip(player, ["CrystalNinjaHelmet", "CrystalNinjaChestplate", "CrystalNinjaLeggings"])
	assert_bool(bool(player.HasCrystalAssassinSetEquipped)).is_true()
	assert_int(int(player.EffectiveDefense)).is_equal(base_def + 12 + 14 + 10)
	assert_int(int(player.MeleeCritChance)).override_failure_message(
		"Crystal helmet meleeCrit 5 + set 10 = 15").is_equal(15)
	assert_int(int(player.RangedCritChance)).is_equal(15)
	assert_int(int(player.MagicCritChance)).is_equal(15)
	_close(float(player.MeleeDamageMultiplier), 1.15, "Crystal melee +5% piece +10% set")
	_close(float(player.RangedDamageMultiplier), 1.15, "Crystal ranged +5% piece +10% set")
	_close(float(player.MagicDamageMultiplier), 1.15, "Crystal magic +5% piece +10% set")
	_close(float(player.SummonDamageMultiplier), 1.15, "Crystal summon +5% piece +10% set")
	_close(float(player.MeleeSpeedMultiplier), 1.10, "Crystal leggings meleeSpeed +0.1")
	_close(float(player.EffectiveSpeed) / base_speed, 1.20, "Crystal leggings speed +0.2")
	_close(float(player.ManaCostMultiplier), 0.90, "Crystal helmet manaCost -0.1")
	_close(float(player.AmmoSaveChance), 0.10, "Crystal chest ammo save 10%")
	assert_int(int(player.NinjaDashType)).override_failure_message(
		"Crystal Assassin full set grants dashType 5").is_equal(5)
	player.ResetNinjaGearStateForTest()
	var v := Vector3.ZERO
	v = player.StepNinjaDashForTest(v, false, true, false)
	assert_bool(bool(player.NinjaDashing)).is_false()
	v = player.StepNinjaDashForTest(v, false, true, false)
	assert_bool(bool(player.NinjaDashing)).override_failure_message(
		"Crystal Assassin dashType 5 starts on double-tap").is_true()
	assert_int(int(player.DashDelayTicksForTest)).is_equal(-1)

	# AshWood: lava damage 80->40, OnFire 420->210 ticks; + lavaRose = lavaImmune.
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.Health = 100000
	player.ResetLavaProtectionForTest()
	assert_int(int(player.AdvanceLavaContactForTest(true, 1.0 / 60.0))).is_equal(1)
	assert_int(int(player.Health)).override_failure_message(
		"Base lava contact 80 damage").is_equal(100000 - 80)
	player.ClearAllBuffsForTest()
	_equip(player, ["AshWoodHelmet", "AshWoodBreastplate"])
	assert_bool(bool(player.HasAshWoodSetEquipped)).is_false()
	assert_bool(bool(player.IsLavaImmune)).is_false()
	_equip(player, ["AshWoodHelmet", "AshWoodBreastplate", "AshWoodGreaves"])
	assert_bool(bool(player.HasAshWoodSetEquipped)).is_true()
	assert_bool(bool(player.IsLavaImmune)).is_false()
	player.Health = 100000
	player.ClearAllBuffsForTest()
	player.ResetLavaProtectionForTest()
	assert_int(int(player.AdvanceLavaContactForTest(true, 1.0 / 60.0))).is_equal(1)
	var ash_loss := 100000 - int(player.Health)
	assert_bool(ash_loss >= 30 and ash_loss < 60).override_failure_message(
		"AshWood lava contact should halve 80->40 before 7 defense, got loss %d" % ash_loss).is_true()
	assert_float(float(player.GetBuffRemainingTime("OnFire"))).override_failure_message(
		"AshWood lava OnFire duration 420->210 ticks = 3.5s").is_between(3.4, 3.5)
	player.ClearAllBuffsForTest()
	_clear_accessories(player)
	player.GiveItem("LavaWaders", 1)
	assert_bool(player.EquipAccessory("LavaWaders")).is_true()
	assert_bool(bool(player.IsLavaImmune)).override_failure_message(
		"AshWood full set + lavaRose (Lava Waders) grants lavaImmune").is_true()
	player.Health = 100000
	player.ResetLavaProtectionForTest()
	player.SetLavaTimeTicksForTest(0)
	assert_int(int(player.AdvanceLavaContactForTest(true, 1.0 / 60.0))).override_failure_message(
		"AshWood + lavaRose lavaImmune must prevent lava damage").is_equal(0)
	assert_int(int(player.Health)).is_equal(100000)
	_clear_accessories(player)
	_equip(player, ["AshWoodHelmet", "AshWoodBreastplate"])
	player.GiveItem("LavaWaders", 1)
	assert_bool(player.EquipAccessory("LavaWaders")).is_true()
	assert_bool(bool(player.IsLavaImmune)).override_failure_message(
		"Partial AshWood + lavaRose must not grant lavaImmune").is_false()

	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)
