extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 mana accessories:
# - Mana Flower 555: manaFlower (-8% mana cost, auto QuickMana when a cast lacks mana).
# - Magnet Flower 4000: manaFlower + manaMagnet.
# - Arcane Flower 3991: manaFlower + aggro -400 + magic crit +5 + magic damage +5%
#   + -8% mana cost.
# - Celestial Magnet 2219: manaMagnet (+300 px star grab range).
# - Celestial Emblem 2220: manaMagnet + magic damage +15%.
# - Magic Cuffs 1595: magicCuffs (restore mana = raw incoming damage) + max mana 40
#   + defense 2.
# - Celestial Cuffs 2221: magicCuffs + manaMagnet + max mana 40 + defense 2.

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
	player.ManaMax = 100
	player.Mana = 0
	player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetDamageInvincibilityForTest()
	player.ResetManaAccessoriesTestState()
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

func test_mana_accessory_flags_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base_mana := int(player.EffectiveMaxMana)

	# Mana Flower: manaFlower only, -8% mana cost, no base stats.
	_equip(player, ["ManaFlower"])
	assert_bool(bool(player.HasManaFlowerAccessory)).is_true()
	assert_bool(bool(player.HasManaMagnetAccessory)).is_false()
	assert_bool(bool(player.HasMagicCuffsAccessory)).is_false()
	_close(float(player.ManaCostMultiplier), 0.92, "Mana Flower -8% mana cost")
	assert_int(int(player.EffectiveMaxMana)).is_equal(base_mana)
	assert_int(int(player.EffectiveDefense)).is_equal(0)
	_close(float(player.MagicDamageMultiplier), 1.0, "Mana Flower no magic damage")
	assert_int(int(player.MagicCritChance)).is_equal(0)
	assert_int(int(player.AggroReduction)).is_equal(0)

	# Magnet Flower: manaFlower + manaMagnet.
	_equip(player, ["MagnetFlower"])
	assert_bool(bool(player.HasManaFlowerAccessory)).is_true()
	assert_bool(bool(player.HasManaMagnetAccessory)).is_true()
	assert_bool(bool(player.HasMagicCuffsAccessory)).is_false()
	_close(float(player.ManaCostMultiplier), 0.92, "Magnet Flower -8% mana cost")

	# Arcane Flower: manaFlower + aggro -400 + +5 magic crit + +5% magic damage + -8% cost.
	_equip(player, ["ArcaneFlower"])
	assert_bool(bool(player.HasManaFlowerAccessory)).is_true()
	assert_bool(bool(player.HasManaMagnetAccessory)).is_false()
	assert_bool(bool(player.HasMagicCuffsAccessory)).is_false()
	_close(float(player.ManaCostMultiplier), 0.92, "Arcane Flower -8% mana cost")
	assert_int(int(player.MagicCritChance)).is_equal(5)
	_close(float(player.MagicDamageMultiplier), 1.05, "Arcane Flower +5% magic damage")
	assert_int(int(player.AggroReduction)).override_failure_message(
		"Arcane Flower -400 aggro").is_equal(400)

	# Celestial Magnet: manaMagnet only.
	_equip(player, ["CelestialMagnet"])
	assert_bool(bool(player.HasManaFlowerAccessory)).is_false()
	assert_bool(bool(player.HasManaMagnetAccessory)).is_true()
	assert_bool(bool(player.HasMagicCuffsAccessory)).is_false()
	_close(float(player.ManaCostMultiplier), 1.0, "Celestial Magnet no mana cost reduction")

	# Celestial Emblem: manaMagnet + +15% magic damage.
	_equip(player, ["CelestialEmblem"])
	assert_bool(bool(player.HasManaMagnetAccessory)).is_true()
	assert_bool(bool(player.HasMagicCuffsAccessory)).is_false()
	_close(float(player.MagicDamageMultiplier), 1.15, "Celestial Emblem +15% magic damage")
	assert_int(int(player.MagicCritChance)).is_equal(0)

	# Magic Cuffs: magicCuffs + max mana 40 + defense 2.
	_equip(player, ["MagicCuffs"])
	assert_bool(bool(player.HasMagicCuffsAccessory)).is_true()
	assert_bool(bool(player.HasManaMagnetAccessory)).is_false()
	assert_bool(bool(player.HasManaFlowerAccessory)).is_false()
	assert_int(int(player.EffectiveMaxMana)).is_equal(base_mana + 40)
	assert_int(int(player.EffectiveDefense)).is_equal(2)
	_close(float(player.MagicDamageMultiplier), 1.0, "Magic Cuffs no magic damage")

	# Celestial Cuffs: magicCuffs + manaMagnet + max mana 40 + defense 2.
	_equip(player, ["CelestialCuffs"])
	assert_bool(bool(player.HasMagicCuffsAccessory)).is_true()
	assert_bool(bool(player.HasManaMagnetAccessory)).is_true()
	assert_bool(bool(player.HasManaFlowerAccessory)).is_false()
	assert_int(int(player.EffectiveMaxMana)).is_equal(base_mana + 40)
	assert_int(int(player.EffectiveDefense)).is_equal(2)

	# Both cuffs stack their discrete +40 max mana and +2 defense (vanilla UpdateEquips).
	_equip(player, ["MagicCuffs", "CelestialCuffs"])
	assert_int(int(player.EffectiveMaxMana)).is_equal(base_mana + 80)
	assert_int(int(player.EffectiveDefense)).is_equal(4)

	await Helper.dispose_world(self, world)

func test_mana_flower_auto_potion_and_cost() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.RemoveBuff("ManaSickness")
	player.Mana = 0

	# Without Mana Flower, lacking mana fails and does not consume a potion.
	_equip(player, [])
	player.GiveItem("ManaPotion", 1)
	assert_bool(bool(player.EnsureManaAvailableForCastForTest(30))).is_false()
	assert_int(int(player.CountInventoryItem("ManaPotion"))).is_equal(1)

	# Mana Flower auto-QuickMana when Mana < cost: consumes one Mana Potion and applies
	# Mana Sickness; the potion restores 100 mana (capped at max).
	_equip(player, ["ManaFlower"])
	player.GiveItem("ManaPotion", 2)
	player.Mana = 0
	assert_bool(bool(player.EnsureManaAvailableForCastForTest(30))).is_true()
	assert_int(int(player.CountInventoryItem("ManaPotion"))).is_equal(1)
	assert_int(int(player.Mana)).is_equal(100)
	assert_bool(player.HasBuff("ManaSickness")).is_true()

	# While Mana Sickness is active, QuickMana is blocked (vanilla manaPotionDelay > 0).
	player.Mana = 0
	assert_bool(bool(player.EnsureManaAvailableForCastForTest(30))).is_false()
	assert_int(int(player.CountInventoryItem("ManaPotion"))).is_equal(1)
	assert_int(int(player.Mana)).is_equal(0)

	# After Mana Sickness expires the second potion can be auto-used again.
	player.RemoveBuff("ManaSickness")
	assert_bool(bool(player.EnsureManaAvailableForCastForTest(30))).is_true()
	assert_int(int(player.CountInventoryItem("ManaPotion"))).is_equal(0)
	assert_int(int(player.Mana)).is_equal(100)

	# Integration: actual DiamondStaff cast through UseSelectedItem triggers Mana Flower.
	player.RemoveBuff("ManaSickness")
	_equip(player, ["ManaFlower"])
	player.ManaMax = 100
	player.Mana = 0
	player.ResetUseCooldownForTest()
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.ClearMainInventory()
	player.GiveItem("DiamondStaff", 1)
	player.GiveItem("ManaPotion", 1)
	assert_bool(player.SelectItemById("DiamondStaff")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	# DiamondStaff base mana 9 * 0.92 = 8.28 -> 8; potion gives 100 -> 92 remains.
	assert_int(int(player.CountInventoryItem("ManaPotion"))).override_failure_message(
		"DiamondStaff cast should auto-consume Mana Potion via Mana Flower").is_equal(0)
	assert_bool(player.HasBuff("ManaSickness")).is_true()
	assert_int(int(player.Mana)).override_failure_message(
		"Mana Flower cast should spend 8 mana from 100").is_equal(92)

	# Mana Flower cost reduction applies to GetMagicManaCost: 9 * 0.92 -> 8.
	assert_int(int(player.GetMagicManaCost("DiamondStaff"))).is_equal(8)

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_magic_cuffs_restore_raw_damage_mana_and_mana_magnet_pickup() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.RemoveBuff("ManaSickness")

	# Magic Cuffs: damage 50 with defense 2 on Classic -> health loses 49, mana gains 50.
	_equip(player, ["MagicCuffs"])
	player.Health = 1000
	player.HealthMax = 1000
	player.Mana = 0
	player.ResetDamageInvincibilityForTest()
	player.ResetManaAccessoriesTestState()
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Health)).override_failure_message(
		"Classic defense 2 reduces 50 damage to 49").is_equal(951)
	assert_int(int(player.Mana)).override_failure_message(
		"Magic Cuffs restore mana equal to raw pre-defense damage (50)").is_equal(50)
	assert_int(int(player.MagicCuffsManaRestoredForTest)).is_equal(50)

	# Restore is capped at effective max mana (100 + 40 = 140).
	player.Mana = 130
	player.Health = 1000
	player.ResetDamageInvincibilityForTest()
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Mana)).is_equal(140)
	assert_int(int(player.MagicCuffsManaRestoredForTest)).is_equal(60)

	# Celestial Cuffs have the same magicCuffs restore.
	_equip(player, ["CelestialCuffs"])
	player.Health = 1000
	player.Mana = 0
	player.ResetDamageInvincibilityForTest()
	player.ResetManaAccessoriesTestState()
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Mana)).is_equal(50)

	# No cuffs: damage does not restore mana.
	_equip(player, ["ManaFlower"])
	player.Health = 1000
	player.Mana = 0
	player.ResetDamageInvincibilityForTest()
	player.ResetManaAccessoriesTestState()
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Mana)).is_equal(0)
	assert_int(int(player.MagicCuffsManaRestoredForTest)).is_equal(0)

	# Celestial Magnet / manaMagnet adds vanilla manaGrabRange 300 px = 9.375m to Star drops.
	_equip(player, [])
	var drop = world.SpawnManager.SpawnDroppedItem("Star", 1, player.global_position + Vector3(2.0, 0.5, 0.0))
	assert_object(drop).is_not_null()
	if drop != null:
		var base_radius := float(drop.PickupRadius)
		var expected_radius := base_radius + 300.0 * 0.03125
		assert_bool(absf(float(drop.EffectivePickupRadius) - base_radius) < 0.001).is_true()
		# ManaCloakStar always gets its own 300px bonus independently of manaMagnet.
		_equip(player, ["CelestialMagnet"])
		assert_bool(absf(float(drop.EffectivePickupRadius) - expected_radius) < 0.001).override_failure_message(
			"Celestial Magnet should add 300px star grab range: expected %.3f got %.3f" % [
				expected_radius, float(drop.EffectivePickupRadius)]).is_true()
		# Multiple manaMagnet accessories do not stack the boolean +300px once.
		_equip(player, ["CelestialMagnet", "MagnetFlower"])
		assert_bool(absf(float(drop.EffectivePickupRadius) - expected_radius) < 0.001).is_true()
		# Non-star items are unaffected.
		var gel = world.SpawnManager.SpawnDroppedItem("Gel", 1, player.global_position + Vector3(1.0, 0.5, 0.0))
		assert_object(gel).is_not_null()
		if gel != null:
			assert_bool(absf(float(gel.EffectivePickupRadius) - float(gel.PickupRadius)) < 0.001).is_true()
			gel.queue_free()
		drop.queue_free()
	_equip(player, ["CelestialEmblem"])
	assert_bool(bool(player.HasManaMagnetAccessory)).is_true()
	await Helper.dispose_world(self, world)
