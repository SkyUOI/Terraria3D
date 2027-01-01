class_name TestHardmodeArmorSetBonuses
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const PX := 0.5 / 16.0

# Vanilla 1.4.6.2 hardmode ore armor set bonuses:
# - CobaltHat/Helmet/Mask + Breastplate + Leggings: manaCost -0.14 /
#   meleeSpeed +0.15 / ammoCost80 (20% save).
# - MythrilHood/Helmet/Hat + Chainmail + Greaves: manaCost -0.17 /
#   meleeCrit +10 / ammoCost80.
# - AdamantiteHeadgear/Helmet/Mask + Breastplate + Leggings: manaCost -0.19 /
#   meleeSpeed +0.2 + moveSpeed +0.2 / ammoCost75 (25% save).
# - Palladium any head + Breastplate + Leggings: onHitRegen -> buff 58
#   RapidHealing 300 ticks, +4 lifeRegenCount/tick = +2 HP/s.
# - Orichalcum any head + Breastplate + Leggings: onHitPetal -> 20 tick
#   petalTimer, Projectile 221 from screen edge toward hit point, 24px/update
#   with extraUpdates 2, 120 updates, damage 36, pierce -1, aiStyle 41.
# - Titanium any head + Breastplate + Leggings: onHitTitaniumStorm -> blocked by
#   NPC 488 / SpawnedFromStatue, 10 tick cooldown, buff 306 600 ticks, up to 7
#   Projectile 908 orbit shards (AI_175, damage 50, knockback 15, penetrate 1).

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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ClearWeaponHitImmunityForTest()
	player.ResetHardmodeArmorSetStateForTest()
	player.ResetUseCooldownForTest()
	player.UseHardmodeArmorPetalStartOverrideForTest = false
	player.UseHardmodeArmorPetalTargetOverrideForTest = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _stage(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"hardmode_armor_petal", "hardmode_armor_titanium_shard",
		"magic_projectile", "summon_minion", "player_sentry",
		"moon_event_enemy", "enemy", "dropped_item", "vanilla_dust",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000, npc_id: int = 305) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(npc_id, pos)
	assert_object(dummy).override_failure_message("Failed to spawn armor test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.KnockbackResistance = 0.0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _equip(player: CharacterBody3D, pieces: Array) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	for piece in pieces:
		player.GiveItem(str(piece), 1)
		assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
			"Equip failed for " + str(piece)).is_true()

func _close(actual: float, expected: float, message: String, epsilon: float = 0.001) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.5f, got %.5f" % [message, expected, actual]).is_true()

func _group(group_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _free_group(group_name: String) -> void:
	for node in _group(group_name):
		node.queue_free()

func test_set_stat_bonuses_and_partial_set_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ClearAllBuffsForTest()
	var base_melee_speed := float(player.MeleeSpeedMultiplier)
	var base_melee_crit := int(player.MeleeCritChance)
	var base_speed := float(player.EffectiveSpeed)
	assert_float(float(player.ManaCostMultiplier)).is_equal_approx(1.0, 0.0005)
	assert_float(float(player.AmmoSaveChance)).is_equal_approx(0.0, 0.0005)

	# Cobalt caster head: only full set grants manaCost -0.14.
	_equip(player, ["CobaltHat", "CobaltBreastplate"])
	assert_bool(bool(player.HasCobaltSetEquipped)).is_false()
	_close(float(player.ManaCostMultiplier), 1.0, "CobaltHat partial must not grant mana reduction")
	_equip(player, ["CobaltHat", "MythrilChainmail", "CobaltLeggings"])
	assert_bool(bool(player.HasCobaltSetEquipped)).is_false()
	_close(float(player.ManaCostMultiplier), 1.0, "Mismatched body must not grant Cobalt set")
	_equip(player, ["CobaltHat", "CobaltBreastplate", "CobaltLeggings"])
	assert_bool(bool(player.HasCobaltSetEquipped)).is_true()
	_close(float(player.ManaCostMultiplier), 0.86, "CobaltHat set manaCost -0.14")

	# Cobalt melee head: +0.15 meleeSpeed.
	_equip(player, ["CobaltHelmet", "CobaltBreastplate"])
	_close(float(player.MeleeSpeedMultiplier), base_melee_speed, "CobaltHelmet partial melee speed")
	_equip(player, ["CobaltHelmet", "CobaltBreastplate", "CobaltLeggings"])
	_close(float(player.MeleeSpeedMultiplier), base_melee_speed + 0.15, "CobaltHelmet set melee speed +0.15")

	# Cobalt ranged head: ammoCost80 -> 20% save.
	_equip(player, ["CobaltMask", "CobaltBreastplate"])
	_close(float(player.AmmoSaveChance), 0.0, "CobaltMask partial ammo save")
	_equip(player, ["CobaltMask", "CobaltBreastplate", "CobaltLeggings"])
	_close(float(player.AmmoSaveChance), 0.20, "CobaltMask set ammoCost80")

	# Mythril caster / melee / ranged.
	_equip(player, ["MythrilHood", "MythrilChainmail"])
	_close(float(player.ManaCostMultiplier), 1.0, "MythrilHood partial mana")
	_equip(player, ["MythrilHood", "MythrilChainmail", "MythrilGreaves"])
	_close(float(player.ManaCostMultiplier), 0.83, "MythrilHood set manaCost -0.17")

	_equip(player, ["MythrilHelmet", "MythrilChainmail"])
	# Helmet piece itself gives 8 melee crit; no set bonus yet.
	assert_int(int(player.MeleeCritChance)).is_equal(base_melee_crit + 8)
	_equip(player, ["MythrilHelmet", "MythrilChainmail", "MythrilGreaves"])
	# +10 MythrilGreaves piece crit and +10 MythrilHelmet set meleeCrit.
	assert_int(int(player.MeleeCritChance)).is_equal(base_melee_crit + 8 + 10 + 10)

	_equip(player, ["MythrilHat", "MythrilChainmail"])
	_close(float(player.AmmoSaveChance), 0.0, "MythrilHat partial ammo save")
	_equip(player, ["MythrilHat", "MythrilChainmail", "MythrilGreaves"])
	_close(float(player.AmmoSaveChance), 0.20, "MythrilHat set ammoCost80")

	# Adamantite caster / melee / ranged.
	_equip(player, ["AdamantiteHeadgear", "AdamantiteBreastplate"])
	_close(float(player.ManaCostMultiplier), 1.0, "AdamantiteHeadgear partial mana")
	_equip(player, ["AdamantiteHeadgear", "AdamantiteBreastplate", "AdamantiteLeggings"])
	_close(float(player.ManaCostMultiplier), 0.81, "AdamantiteHeadgear set manaCost -0.19")

	_equip(player, ["AdamantiteHelmet", "AdamantiteBreastplate"])
	_close(float(player.MeleeSpeedMultiplier), base_melee_speed, "AdamantiteHelmet partial melee speed")
	_close(float(player.EffectiveSpeed) / base_speed, 1.0, "AdamantiteHelmet partial move speed")
	_equip(player, ["AdamantiteHelmet", "AdamantiteBreastplate", "AdamantiteLeggings"])
	_close(float(player.MeleeSpeedMultiplier), base_melee_speed + 0.20, "AdamantiteHelmet set melee speed +0.2")
	_close(float(player.EffectiveSpeed) / base_speed, 1.25,
		"AdamantiteHelmet set moveSpeed +0.2 plus AdamantiteLeggings +0.05")

	_equip(player, ["AdamantiteMask", "AdamantiteBreastplate"])
	_close(float(player.AmmoSaveChance), 0.0, "AdamantiteMask partial ammo save")
	_equip(player, ["AdamantiteMask", "AdamantiteBreastplate", "AdamantiteLeggings"])
	_close(float(player.AmmoSaveChance), 0.25, "AdamantiteMask set ammoCost75")

	# Palladium / Orichalcum / Titanium only grant on-hit flags; every head works.
	for spec in [
		["Palladium", "PalladiumBreastplate", "PalladiumLeggings",
			["PalladiumMask", "PalladiumHelmet", "PalladiumHeadgear"]],
		["Orichalcum", "OrichalcumBreastplate", "OrichalcumLeggings",
			["OrichalcumMask", "OrichalcumHelmet", "OrichalcumHeadgear"]],
		["Titanium", "TitaniumBreastplate", "TitaniumLeggings",
			["TitaniumMask", "TitaniumHelmet", "TitaniumHeadgear"]],
	]:
		var set_name := str(spec[0])
		var body := str(spec[1])
		var legs := str(spec[2])
		var heads: Array = spec[3]
		for head in heads:
			_equip(player, [head, body])
			match set_name:
				"Palladium":
					assert_bool(bool(player.HasPalladiumSetEquipped)).is_false()
				"Orichalcum":
					assert_bool(bool(player.HasOrichalcumSetEquipped)).is_false()
				"Titanium":
					assert_bool(bool(player.HasTitaniumSetEquipped)).is_false()
			_equip(player, [head, body, legs])
			match set_name:
				"Palladium":
					assert_bool(bool(player.HasPalladiumSetEquipped)).is_true()
				"Orichalcum":
					assert_bool(bool(player.HasOrichalcumSetEquipped)).is_true()
				"Titanium":
					assert_bool(bool(player.HasTitaniumSetEquipped)).is_true()
		# Wrong head from another set does not complete this set.
		_equip(player, ["CobaltHat", body, legs])
		match set_name:
			"Palladium":
				assert_bool(bool(player.HasPalladiumSetEquipped)).is_false()
			"Orichalcum":
				assert_bool(bool(player.HasOrichalcumSetEquipped)).is_false()
			"Titanium":
				assert_bool(bool(player.HasTitaniumSetEquipped)).is_false()
	_close(float(player.ManaCostMultiplier), 1.0, "Palladium/Orichalcum/Titanium no mana bonus")
	_close(float(player.AmmoSaveChance), 0.0, "Palladium/Orichalcum/Titanium no ammo bonus")

	await Helper.dispose_world(self, world)

func test_assets_buffs_and_translations() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for spec in [[221, 20, 60], [908, 288, 28], [58, 32, 32], [306, 32, 32]]:
		var image_id := int(spec[0])
		var path := "res://resources/images/Projectile_%d.png" % image_id
		if image_id == 58 or image_id == 306:
			path = "res://resources/images/Buff_%d.png" % image_id
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing imported sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).override_failure_message(
			path + " width").is_equal(int(spec[1]))
		assert_int(tex.get_height()).override_failure_message(
			path + " height").is_equal(int(spec[2]))
	for key in [
		"Game.BuffName.RapidHealing", "Game.BuffDescription.RapidHealing",
		"Game.BuffName.TitaniumStorm", "Game.BuffDescription.TitaniumStorm",
	]:
		var translated := str(TranslationServer.translate(key))
		assert_str(translated).override_failure_message(
			"Missing translation key " + key).is_not_equal(key)
		assert_bool(not translated.is_empty()).override_failure_message(
			"Empty translation for " + key).is_true()

	# Buff data registered with expected per-second regeneration and durations.
	player.ClearAllBuffsForTest()
	player.ApplyBuff("RapidHealing", 5.0)
	assert_bool(player.HasBuff("RapidHealing")).is_true()
	_close(float(player.GetBuffRemainingTime("RapidHealing")), 5.0,
		"RapidHealing 5s duration", 0.01)
	player.ApplyBuff("TitaniumStorm", 10.0)
	assert_bool(player.HasBuff("TitaniumStorm")).is_true()
	_close(float(player.GetBuffRemainingTime("TitaniumStorm")), 10.0,
		"TitaniumStorm 10s duration", 0.01)

	# StatusHud maps both buffs to authentic Buff_58 / Buff_306 icons.
	player.Health = 100
	player.HealthMax = 1000
	var ui = world.get_node("MainGameUI")
	ui.RefreshAllHud()
	for _i in range(3):
		await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).override_failure_message(
		"StatusHud should show 2 active buff slots, got %d" % int(ui.VisibleBuffSlotCount)
		).is_equal(2)
	var shown_textures := {}
	for i in range(4):
		var slot = ui.find_child("BuffIcon_%d" % i, true, false)
		if slot == null or not bool(slot.visible):
			continue
		var icon = slot.get_node_or_null("Icon")
		if icon != null and icon.texture != null:
			shown_textures[str(icon.texture.resource_path)] = true
	var buff58_path := "res://resources/images/Buff_58.png"
	var buff306_path := "res://resources/images/Buff_306.png"
	assert_bool(shown_textures.has(buff58_path)).override_failure_message(
		"StatusHud must render Buff_58 RapidHealing icon, got %s" % str(shown_textures.keys())
		).is_true()
	assert_bool(shown_textures.has(buff306_path)).override_failure_message(
		"StatusHud must render Buff_306 TitaniumStorm icon, got %s" % str(shown_textures.keys())
		).is_true()
	await Helper.dispose_world(self, world)

func test_palladium_rapid_healing_on_hit_and_target_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	_equip(player, ["PalladiumMask", "PalladiumBreastplate"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	var dummy = _spawn_dummy(world, player.global_position + Vector3(12.0, 0.0, 0.0))
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_bool(player.HasBuff("RapidHealing")).override_failure_message(
		"Partial Palladium set must not apply RapidHealing").is_false()
	assert_int(int(player.HardmodeArmorPalladiumProcs)).is_equal(0)

	_equip(player, ["PalladiumMask", "PalladiumBreastplate", "PalladiumLeggings"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	assert_float(float(player.MeleeSpeedMultiplier)).is_equal_approx(1.12, 0.0005)
	dummy = _spawn_dummy(world, player.global_position + Vector3(12.0, 0.0, 0.0))
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_bool(player.HasBuff("RapidHealing")).override_failure_message(
		"Palladium full set OnHit must apply RapidHealing").is_true()
	assert_float(float(player.GetBuffRemainingTime("RapidHealing"))).override_failure_message(
		"RapidHealing must last 300 ticks = 5s").is_between(4.9, 5.0)
	assert_int(int(player.HardmodeArmorPalladiumProcs)).is_equal(1)

	# Buff 58 adds +4 lifeRegenCount/tick -> 2 HP/s.
	player.ProcessBuffsForTest(0.01)
	player.Health = 500
	player.ProcessBuffsForTest(1.0)
	assert_int(int(player.Health)).override_failure_message(
		"RapidHealing should heal +2 HP in 1 second, got %d -> %d" % [500, int(player.Health)]
		).is_equal(502)

	# A second hit refreshes the 5s buff.
	dummy = _spawn_dummy(world, player.global_position + Vector3(13.0, 0.0, 0.0))
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_float(float(player.GetBuffRemainingTime("RapidHealing"))).override_failure_message(
		"Second hit refreshes RapidHealing to 5s").is_between(4.9, 5.0)
	assert_int(int(player.HardmodeArmorPalladiumProcs)).is_equal(2)

	# TargetDummy / SpawnedFromStatue still triggers Palladium (only Titanium blocks).
	player.ClearAllBuffsForTest()
	dummy = _spawn_dummy(world, player.global_position + Vector3(14.0, 0.0, 0.0))
	dummy.SpawnedFromStatue = true
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_bool(player.HasBuff("RapidHealing")).override_failure_message(
		"SpawnedFromStatue only blocks Titanium, not Palladium").is_true()
	dummy = _spawn_dummy(world, player.global_position + Vector3(15.0, 0.0, 0.0))
	dummy.TypeId = "TargetDummy"
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorPalladiumProcs)).is_equal(4)

	# Vanilla OnHit guard: targets with <= 5 life before the hit do not proc.
	player.ClearAllBuffsForTest()
	var procs_before := int(player.HardmodeArmorPalladiumProcs)
	dummy = _spawn_dummy(world, player.global_position + Vector3(16.0, 0.0, 0.0), 5)
	dummy.TakeDamage(3, Vector3.RIGHT, 0.0, 0)
	assert_bool(player.HasBuff("RapidHealing")).override_failure_message(
		"OnHit requires victim life > 5 before the hit").is_false()
	assert_int(int(player.HardmodeArmorPalladiumProcs)).is_equal(procs_before)

	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)

func test_orichalcum_petal_spawn_geometry_cooldown_and_projectile() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	# Partial Orichalcum set never spawns a petal.
	_equip(player, ["OrichalcumMask", "OrichalcumBreastplate"])
	player.ResetHardmodeArmorSetStateForTest()
	var dummy = _spawn_dummy(world, player.global_position + Vector3(12.0, 0.0, 0.0))
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(0)
	assert_int(_group("hardmode_armor_petal").size()).is_equal(0)

	# Full set: deterministic start override verifies Projectile 221 stats + motion.
	_equip(player, ["OrichalcumMask", "OrichalcumBreastplate", "OrichalcumLeggings"])
	player.ResetHardmodeArmorSetStateForTest()
	var target_center: Vector3 = dummy.global_position + Vector3.UP * 0.7
	var start_pos: Vector3 = target_center + Vector3(3.0, 0.5, 0.0)
	player.UseHardmodeArmorPetalStartOverrideForTest = true
	player.HardmodeArmorPetalStartOverrideForTest = start_pos
	dummy = _spawn_dummy(world, player.global_position + Vector3(13.0, 0.0, 0.0))
	target_center = dummy.global_position + Vector3.UP * 0.7
	start_pos = target_center + Vector3(3.0, 0.5, 0.0)
	player.HardmodeArmorPetalStartOverrideForTest = start_pos
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(1)
	assert_int(int(player.HardmodeArmorOrichalcumCooldownRemainingTicks)).is_equal(20)
	var petals := _group("hardmode_armor_petal")
	assert_int(petals.size()).is_equal(1)
	var petal = petals[0] if petals.size() == 1 else null
	assert_object(petal).is_not_null()
	if petal != null:
		petal.set_physics_process(false)
		assert_int(int(petal.ProjectileId)).is_equal(221)
		assert_int(int(petal.Damage)).is_equal(36)
		assert_float(float(petal.Knockback)).is_equal_approx(0.0, 0.0001)
		assert_int(int(petal.TimeLeftUpdatesRemaining)).is_equal(120)
		assert_int(int(petal.UpdatesProcessed)).is_equal(0)
		assert_float(float(petal.VisualScale)).is_between(1.0, 1.3)
		_close(float(petal.HitRadius), 10.0 * PX + 0.45, "petal hit radius")
		var vel: Vector3 = petal.VelocityPxPerUpdate
		_close(vel.length(), 24.0, "petal speed 24px/update", 0.001)
		var want_dir: Vector3 = (target_center - start_pos).normalized()
		assert_float(vel.normalized().dot(want_dir)).override_failure_message(
			"petal should aim at hit center (within +-5px jitter)").is_greater(0.98)
		var before_pos: Vector3 = petal.global_position
		petal.StepTicksForTest(1)
		assert_int(int(petal.TicksProcessed)).is_equal(1)
		assert_int(int(petal.UpdatesProcessed)).is_equal(3)
		assert_int(int(petal.TimeLeftUpdatesRemaining)).is_equal(117)
		assert_int(int(petal.Frame)).is_between(0, 2)
		_close(float(petal.SpinRotation), vel.x * 0.01 * 3.0, "petal rotation per update")
		var moved: Vector3 = petal.global_position - before_pos
		assert_float(moved.length()).override_failure_message(
			"petal should advance 3 updates of 24px per tick").is_equal_approx(3.0 * 24.0 * PX, 0.002)
		# 120 updates total = 40 ticks.
		petal.StepTicksForTest(39)
		assert_bool(bool(petal.Finished)).override_failure_message(
			"Projectile 221 expires after 120 updates (40 ticks)").is_true()
		assert_int(int(petal.TimeLeftUpdatesRemaining)).is_equal(0)
	await _clear_combat()

	# 20-tick petalTimer cooldown blocks repeat spawns; timer decrements per tick.
	_equip(player, ["OrichalcumMask", "OrichalcumBreastplate", "OrichalcumLeggings"])
	player.ResetHardmodeArmorSetStateForTest()
	player.UseHardmodeArmorPetalStartOverrideForTest = true
	player.HardmodeArmorPetalStartOverrideForTest = player.global_position + Vector3(3.0, 2.0, 0.0)
	for i in range(4):
		var d = _spawn_dummy(world, player.global_position + Vector3(12.0 + i, 0.0, 0.0))
		d.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
		if i == 0:
			assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(1)
			assert_int(int(player.HardmodeArmorOrichalcumCooldownRemainingTicks)).is_equal(20)
			player.AdvanceHardmodeArmorSetTicksForTest(19)
			assert_int(int(player.HardmodeArmorOrichalcumCooldownRemainingTicks)).is_equal(1)
		elif i == 1:
			# Still on cooldown (19 ticks elapsed): no new petal and timer not reset.
			assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(1)
			assert_int(int(player.HardmodeArmorOrichalcumCooldownRemainingTicks)).is_equal(1)
			player.AdvanceHardmodeArmorSetTicksForTest(1)
			assert_int(int(player.HardmodeArmorOrichalcumCooldownRemainingTicks)).is_equal(0)
		elif i == 2:
			assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(2)
		else:
			assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(2)
	for p in _group("hardmode_armor_petal"):
		p.set_physics_process(false)
	await _clear_combat()

	# Screen-edge spawn: facing +X (vanilla direction > 0) uses the left edge;
	# facing -X uses the right edge at the target's camera depth.
	_equip(player, ["OrichalcumMask", "OrichalcumBreastplate", "OrichalcumLeggings"])
	player.ResetHardmodeArmorSetStateForTest()
	player.UseHardmodeArmorPetalStartOverrideForTest = false
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	var view_size := get_viewport().get_visible_rect().size
	var front_target: Vector3 = player.global_position + forward * 4.0 + Vector3.UP * 1.0
	dummy = _spawn_dummy(world, front_target - Vector3.UP * 0.7)
	await get_tree().physics_frame
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(1)
	var start_left: Vector3 = player.LastHardmodeArmorPetalStart
	var screen_left: Vector2 = cam.unproject_position(start_left)
	assert_float(screen_left.x).override_failure_message(
		"Orichalcum petal should spawn at left screen edge, got x=%.2f" % screen_left.x
		).is_between(-1.5, 3.0)
	assert_float(screen_left.y).is_between(-1.5, float(view_size.y) + 1.5)
	for p in _group("hardmode_armor_petal"):
		p.set_physics_process(false)
	await _clear_combat()

	player.ResetHardmodeArmorSetStateForTest()
	player.AimOverrideForTest = Vector3(-1.0, 0.0, -0.1)
	dummy = _spawn_dummy(world, front_target - Vector3.UP * 0.7)
	await get_tree().physics_frame
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(1)
	var start_right: Vector3 = player.LastHardmodeArmorPetalStart
	var screen_right: Vector2 = cam.unproject_position(start_right)
	assert_float(screen_right.x).override_failure_message(
		"Orichalcum petal with facing -X should spawn at right screen edge, got x=%.2f (width %.1f)" % [
			screen_right.x, view_size.x]).is_between(float(view_size.x) - 3.0, float(view_size.x) + 1.5)
	for p in _group("hardmode_armor_petal"):
		p.set_physics_process(false)
	await _clear_combat()

	# Projectile 221 body: piercing -1, 10-tick static immunity, damage 36, no
	# recursive armor OnHit trigger even with Orichalcum set equipped, fixed frame.
	_equip(player, ["OrichalcumMask", "OrichalcumBreastplate", "OrichalcumLeggings"])
	player.ResetHardmodeArmorSetStateForTest()
	var hit_center: Vector3 = player.global_position + Vector3(6.0, 1.0, 0.0)
	var dummy_a = _spawn_dummy(world, hit_center - Vector3.UP * 0.7 + Vector3(0.0, 0.0, -0.12))
	var dummy_b = _spawn_dummy(world, hit_center - Vector3.UP * 0.7 + Vector3(0.0, 0.0, 0.12))
	await get_tree().physics_frame
	var hp_a := int(dummy_a.Health.CurrentHealth)
	var hp_b := int(dummy_b.Health.CurrentHealth)
	var manual_petal = load("res://src/items/OrichalcumPetalProjectile.cs").new()
	manual_petal.OwnerPlayer = player
	manual_petal.Damage = 36
	manual_petal.Knockback = 0.0
	manual_petal.VelocityPxPerUpdate = Vector3.ZERO
	world.add_child(manual_petal)
	manual_petal.global_position = hit_center
	manual_petal.set_physics_process(false)
	manual_petal.StepTicksForTest(1)
	assert_int(int(manual_petal.HitsRegistered)).override_failure_message(
		"piercing petal should hit both overlapping dummies").is_equal(2)
	assert_int(hp_a - int(dummy_a.Health.CurrentHealth)).override_failure_message(
		"Projectile 221 exact 36 damage to target A").is_equal(36)
	assert_int(hp_b - int(dummy_b.Health.CurrentHealth)).override_failure_message(
		"Projectile 221 exact 36 damage to target B").is_equal(36)
	assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).override_failure_message(
		"Projectile 221 hits must not recursively trigger Orichalcum OnHit").is_equal(0)
	assert_int(int(player.HardmodeArmorOrichalcumCooldownRemainingTicks)).is_equal(0)
	var first_frame := int(manual_petal.Frame)
	# 10-tick NPC immunity prevents repeat hits on the same overlapping dummies.
	manual_petal.StepTicksForTest(9)
	assert_int(int(manual_petal.HitsRegistered)).is_equal(2)
	assert_int(int(dummy_a.Health.CurrentHealth)).is_equal(hp_a - 36)
	manual_petal.StepTicksForTest(1)
	assert_int(int(manual_petal.HitsRegistered)).override_failure_message(
		"10-tick immunity expires and petal hits both dummies again").is_equal(4)
	assert_int(int(dummy_a.Health.CurrentHealth)).is_equal(hp_a - 72)
	assert_int(int(manual_petal.Frame)).is_equal(first_frame)
	manual_petal.StepTicksForTest(29)
	assert_bool(bool(manual_petal.Finished)).is_true()

	# Rotation uses velocity.X * 0.01 per update (3 updates/tick).
	var moving_petal = load("res://src/items/OrichalcumPetalProjectile.cs").new()
	moving_petal.OwnerPlayer = player
	moving_petal.Damage = 36
	moving_petal.VelocityPxPerUpdate = Vector3(24.0, 0.0, 0.0)
	world.add_child(moving_petal)
	moving_petal.global_position = player.global_position + Vector3(-20.0, 5.0, 0.0)
	moving_petal.set_physics_process(false)
	moving_petal.StepTicksForTest(2)
	_close(float(moving_petal.SpinRotation), 24.0 * 0.01 * 3.0 * 2.0,
		"Projectile 221 rotation += velocity.X * 0.01 per update")
	moving_petal.queue_free()

	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)

func test_titanium_storm_shards_ai_limits_and_block_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	# Partial Titanium set never procs.
	_equip(player, ["TitaniumMask", "TitaniumBreastplate"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	var dummy = _spawn_dummy(world, player.global_position + Vector3(12.0, 0.0, 0.0))
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_bool(player.HasBuff("TitaniumStorm")).is_false()
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(0)
	assert_int(_group("hardmode_armor_titanium_shard").size()).is_equal(0)

	# Full set OnHit: buff 306 10s, 10-tick cooldown, one shard at player center.
	_equip(player, ["TitaniumMask", "TitaniumBreastplate", "TitaniumLeggings"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	dummy = _spawn_dummy(world, player.global_position + Vector3(12.0, 0.0, 0.0))
	dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_bool(player.HasBuff("TitaniumStorm")).override_failure_message(
		"Titanium full set OnHit must apply TitaniumStorm").is_true()
	assert_float(float(player.GetBuffRemainingTime("TitaniumStorm"))).override_failure_message(
		"TitaniumStorm must last 600 ticks = 10s").is_between(9.9, 10.0)
	assert_int(int(player.HardmodeArmorTitaniumCooldownRemainingTicks)).is_equal(10)
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(1)
	assert_int(int(player.HardmodeArmorTitaniumShardsSpawned)).is_equal(1)
	assert_int(int(player.TitaniumStormShardCount)).is_equal(1)
	var shards := _group("hardmode_armor_titanium_shard")
	assert_int(shards.size()).is_equal(1)
	var shard = shards[0] if shards.size() == 1 else null
	assert_object(shard).is_not_null()
	if shard != null:
		shard.set_physics_process(false)
		assert_int(int(shard.ProjectileId)).is_equal(908)
		assert_int(int(shard.Damage)).is_equal(50)
		assert_float(float(shard.Knockback)).is_equal_approx(15.0, 0.0001)
		assert_int(int(shard.Frame)).override_failure_message(
			"frame is not chosen until the first AI_175 tick").is_equal(-1)
		_close(float(shard.HitRadius), 7.0 * PX + 0.45, "shard hit radius")
		var center0: Vector3 = player.global_position + Vector3.UP * 0.7
		shard.StepTicksForTest(1)
		assert_int(int(shard.TicksProcessed)).is_equal(1)
		assert_int(int(shard.Frame)).is_between(0, 11)
		assert_int(int(shard.GroupIndex)).is_equal(0)
		assert_int(int(shard.GroupTotal)).is_equal(1)
		_close(float(shard.RadiusPx), 30.0, "single shard orbit radius 24+1*6")
		_close(float(shard.OrbitAngle), 0.0, "angle with miscCounter=0, index=0")
		assert_int(int(shard.DrawLayer)).is_equal(3)
		var offset: Vector3 = shard.global_position - center0
		_close(offset.x, 30.0 * PX * 0.3, "first tick Lerp 0.3 toward +X orbit point")
		_close(offset.y, 0.0, "sin(0) vertical bob")
		_close(offset.z, 0.0, "sin(0) orbit Z")
		var rot_after_first := float(shard.SpinRotation)
		shard.StepTicksForTest(19)
		offset = shard.global_position - center0
		_close(offset.x, 30.0 * PX, "shard settles at 30px radius +X", 0.002)
		_close(offset.z, 0.0, "shard Z", 0.002)
		_close(float(shard.SpinRotation) - rot_after_first, 19.0 * PI / 200.0,
			"rotation += PI/200 per tick", 0.001)
		# Advance miscCounter 25 ticks, then let the shard settle on the fixed
		# final angle: 25/300*6*2pi = pi (target -X).
		player.AdvanceHardmodeArmorSetTicksForTest(25)
		shard.StepTicksForTest(25)
		assert_int(int(player.VanillaMiscCounter)).is_equal(25)
		_close(float(shard.OrbitAngle), PI, "angle after 25 miscCounter ticks", 0.001)
		offset = shard.global_position - center0
		_close(offset.x, -30.0 * PX, "shard orbits to -X at angle pi", 0.003)
		_close(offset.z, 0.0, "shard Z at angle pi", 0.003)
		_close(float(shard.SpinRotation) - float(shard.TicksProcessed) * PI / 200.0,
			rot_after_first - PI / 200.0, "cumulative rotation", 0.002)
	await _clear_combat()

	# 7 shard cap, group index/total, radius 24+6*total, and phase angle.
	_equip(player, ["TitaniumMask", "TitaniumBreastplate", "TitaniumLeggings"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	var trigger_dummies: Array = []
	for i in range(7):
		if i > 0:
			player.AdvanceHardmodeArmorSetTicksForTest(10)
			assert_int(int(player.HardmodeArmorTitaniumCooldownRemainingTicks)).is_equal(0)
		var d = _spawn_dummy(world, player.global_position + Vector3(20.0 + i, 0.0, 0.0))
		trigger_dummies.append(d)
		d.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
		assert_int(int(player.HardmodeArmorTitaniumShardsSpawned)).is_equal(i + 1)
		assert_int(int(player.TitaniumStormShardCount)).is_equal(i + 1)
	# 8th proc refreshes buff/cooldown but does not exceed 7 shards.
	player.AdvanceHardmodeArmorSetTicksForTest(10)
	var extra_dummy = _spawn_dummy(world, player.global_position + Vector3(30.0, 0.0, 0.0))
	extra_dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(8)
	assert_int(int(player.HardmodeArmorTitaniumShardsSpawned)).is_equal(7)
	assert_int(int(player.TitaniumStormShardCount)).is_equal(7)
	var all_shards := _group("hardmode_armor_titanium_shard")
	assert_int(all_shards.size()).is_equal(7)
	var m := int(player.VanillaMiscCounter)
	var expected_angles := {}
	for s in all_shards:
		s.set_physics_process(false)
		s.StepTicksForTest(1)
		assert_int(int(s.GroupTotal)).override_failure_message(
			"AI_175 totalIndexesInGroup = active owned shard count").is_equal(7)
		_close(float(s.RadiusPx), 24.0 + 7.0 * 6.0, "7 shard orbit radius 66px")
		var idx := int(s.GroupIndex)
		expected_angles[idx] = true
		var expected_angle := (float(idx) / 7.0 + (float(m) / 300.0) * 6.0) * TAU
		var delta := fposmod(float(s.OrbitAngle) - expected_angle + PI, TAU) - PI
		_close(delta, 0.0, "shard angle formula for group index %d" % idx, 0.001)
	assert_int(expected_angles.size()).override_failure_message(
		"7 shards must have unique group indexes 0..6").is_equal(7)
	await _clear_combat()

	# Cooldown blocks repeated procs until 10 ticks elapse.
	_equip(player, ["TitaniumMask", "TitaniumBreastplate", "TitaniumLeggings"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	var d1 = _spawn_dummy(world, player.global_position + Vector3(12.0, 0.0, 0.0))
	d1.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(1)
	var d2 = _spawn_dummy(world, player.global_position + Vector3(13.0, 0.0, 0.0))
	d2.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorTitaniumProcs)).override_failure_message(
		"10-tick titaniumStormCooldown must block a second OnHit proc").is_equal(1)
	assert_int(int(player.TitaniumStormShardCount)).is_equal(1)
	assert_int(int(player.HardmodeArmorTitaniumBlockedHits)).is_equal(1)
	player.AdvanceHardmodeArmorSetTicksForTest(9)
	var d3 = _spawn_dummy(world, player.global_position + Vector3(14.0, 0.0, 0.0))
	d3.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(1)
	player.AdvanceHardmodeArmorSetTicksForTest(1)
	var d4 = _spawn_dummy(world, player.global_position + Vector3(15.0, 0.0, 0.0))
	d4.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(2)
	assert_int(int(player.TitaniumStormShardCount)).is_equal(2)

	# Buff 306 expiry or removal kills shards on their next tick.
	player.ProcessBuffsForTest(10.1)
	assert_bool(player.HasBuff("TitaniumStorm")).is_false()
	for sh in _group("hardmode_armor_titanium_shard"):
		sh.set_physics_process(false)
	var shards_before_expiry := _group("hardmode_armor_titanium_shard")
	assert_int(shards_before_expiry.size()).is_equal(2)
	shards_before_expiry[0].StepTicksForTest(1)
	assert_bool(bool(shards_before_expiry[0].Finished)).override_failure_message(
		"AI_175 kills shard when TitaniumStorm buff expires").is_true()
	player.RemoveBuff("TitaniumStorm")
	shards_before_expiry[1].StepTicksForTest(1)
	assert_bool(bool(shards_before_expiry[1].Finished)).is_true()
	for s in _group("hardmode_armor_titanium_shard"):
		s.set_physics_process(false)
	await _clear_combat()

	# TargetDummy (NPC 488) and SpawnedFromStatue block TitaniumStorm entirely.
	_equip(player, ["TitaniumMask", "TitaniumBreastplate", "TitaniumLeggings"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	var statue_dummy = _spawn_dummy(world, player.global_position + Vector3(12.0, 0.0, 0.0))
	statue_dummy.SpawnedFromStatue = true
	statue_dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_bool(player.HasBuff("TitaniumStorm")).override_failure_message(
		"SpawnedFromStatue must block TitaniumStorm").is_false()
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(0)
	assert_int(int(player.HardmodeArmorTitaniumCooldownRemainingTicks)).is_equal(0)
	assert_int(int(player.HardmodeArmorTitaniumBlockedHits)).is_equal(1)
	var type_dummy = _spawn_dummy(world, player.global_position + Vector3(13.0, 0.0, 0.0))
	type_dummy.TypeId = "TargetDummy"
	type_dummy.TakeDamage(10, Vector3.RIGHT, 0.0, 0)
	assert_bool(player.HasBuff("TitaniumStorm")).override_failure_message(
		"TargetDummy NPC 488 must block TitaniumStorm").is_false()
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(0)
	assert_int(int(player.HardmodeArmorTitaniumBlockedHits)).is_equal(2)

	# Projectile 908: 50 damage, knockback 15, penetrate 1 -> dies after one hit,
	# and never recursively triggers Player.OnHit armor effects.
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	player.ApplyBuff("TitaniumStorm", 10.0)
	var center_now: Vector3 = player.global_position + Vector3.UP * 0.7
	# NPC 330 Poltergeist (flying Moon enemy) keeps raw Entity knockback velocity
	# visible; NPC 305 Scarecrow redirects it into its AI_003 velocity state.
	var victim = _spawn_dummy(world, center_now - Vector3.UP * 0.7, 500000, 330)
	await get_tree().physics_frame
	var hp_before := int(victim.Health.CurrentHealth)
	var manual_shard = load("res://src/items/TitaniumStormShardProjectile.cs").new()
	manual_shard.OwnerPlayer = player
	manual_shard.Damage = 50
	manual_shard.Knockback = 15.0
	manual_shard.CreationSerial = 42
	world.add_child(manual_shard)
	manual_shard.global_position = center_now
	manual_shard.set_physics_process(false)
	manual_shard.StepTicksForTest(1)
	assert_int(int(manual_shard.HitsRegistered)).override_failure_message(
		"shard at player center should hit adjacent dummy after moving toward orbit").is_equal(1)
	assert_int(int(manual_shard.PenetrateRemaining)).is_equal(0)
	assert_bool(bool(manual_shard.Finished)).override_failure_message(
		"Projectile 908 penetrate=1 dies after its first hit").is_true()
	assert_int(hp_before - int(victim.Health.CurrentHealth)).override_failure_message(
		"Projectile 908 deals exact 50 damage").is_equal(50)
	assert_int(int(player.HardmodeArmorTitaniumProcs)).override_failure_message(
		"Projectile 908 hits must not trigger TitaniumStorm OnHit").is_equal(0)
	assert_float(float(victim.velocity.length())).override_failure_message(
		"Projectile 908 knockback 15 should push dummy, got %.3f" % float(victim.velocity.length())
		).is_equal_approx(15.0, 0.2)

	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)

func test_real_weapon_projectile_hits_trigger_armor_sets() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	# Titanium: Wand of Sparking projectile hit applies buff 306 and spawns shard.
	_equip(player, ["TitaniumMask", "TitaniumBreastplate", "TitaniumLeggings"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	var dummy = _spawn_dummy(world,
		cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("WandOfSparking", 1)
	assert_bool(player.SelectItemById("WandOfSparking")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var titanium_proc := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(player.HardmodeArmorTitaniumProcs) > 0:
			titanium_proc = true
			break
	assert_bool(titanium_proc).override_failure_message(
		"Real WandOfSparking projectile hit should trigger TitaniumStorm").is_true()
	assert_bool(player.HasBuff("TitaniumStorm")).is_true()
	assert_int(int(player.TitaniumStormShardCount)).is_equal(1)
	await _clear_combat()

	# Orichalcum: real projectile hit spawns Projectile 221 petal.
	_equip(player, ["OrichalcumMask", "OrichalcumBreastplate", "OrichalcumLeggings"])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	dummy = _spawn_dummy(world,
		cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("WandOfSparking", 1)
	assert_bool(player.SelectItemById("WandOfSparking")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var petal_proc := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(player.HardmodeArmorOrichalcumPetalsSpawned) > 0:
			petal_proc = true
			break
	assert_bool(petal_proc).override_failure_message(
		"Real WandOfSparking projectile hit should trigger Orichalcum petal").is_true()
	var petals := _group("hardmode_armor_petal")
	assert_int(petals.size()).is_greater_equal(1)
	if petals.size() > 0:
		assert_int(int(petals[0].ProjectileId)).is_equal(221)
		assert_int(int(petals[0].Damage)).is_equal(36)

	# Without a full hardmode ore set, the same projectile hit procs nothing.
	_equip(player, [])
	player.ClearAllBuffsForTest()
	player.ResetHardmodeArmorSetStateForTest()
	await _clear_combat()
	dummy = _spawn_dummy(world,
		cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("WandOfSparking", 1)
	assert_bool(player.SelectItemById("WandOfSparking")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var hit_no_set := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < 500000:
			hit_no_set = true
			break
	assert_bool(hit_no_set).is_true()
	assert_int(int(player.HardmodeArmorTitaniumProcs)).is_equal(0)
	assert_int(int(player.HardmodeArmorOrichalcumPetalsSpawned)).is_equal(0)
	assert_int(int(player.HardmodeArmorPalladiumProcs)).is_equal(0)

	await Helper.dispose_world(self, world)
