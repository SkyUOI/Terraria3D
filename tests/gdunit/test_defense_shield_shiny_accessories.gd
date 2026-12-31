extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 defensive/survival accessories:
# - Worm Scarf 3224: endurance += 0.17 (17% damage reduction after defense).
# - Frozen Turtle Shell 1253 / Frozen Shield 3997: while life <= 50% max,
#   AddBuff(62, 5) Ice Barrier; buff 62 grants endurance += 0.25 and is removed above 50%.
# - Paladin's Shield 938 / Frozen Shield 3997 / Hero Shield 3998: hasPaladinShield while
#   life > 25% max (team damage share).
# - Shiny Stone 3337: natural regen x1.1, Expert/Master penalty x0.75 (not x0.5), and
#   standing-still lifeRegen branch (6*1.25*1.1*maxLifeFactor + 4 + 1 counts/tick).

func _spawn_world(disable_process: bool = true) -> Array:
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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.HealthMax = 1000000
	player.Health = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.Godmode = false
	player.InvincibilityTime = 0.66
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.Team = 0
	player.set_physics_process(false)
	if disable_process:
		player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ResetDamageInvincibilityForTest()
	player.ResetShinyStoneStateForTest()
	player.RefreshIceBarrierStateForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.get_node("MainGameUI")]

func _equip_list(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"Failed to equip " + str(item_id)).is_true()
	player.RefreshIceBarrierStateForTest()

func _hit(player: CharacterBody3D, amount: int) -> int:
	player.ResetDamageInvincibilityForTest()
	var before := int(player.Health)
	player.TakeDamage(amount, Vector3.ZERO, 0.0, 0)
	return before - int(player.Health)

func _close(actual: float, expected: float, context: String, eps: float = 0.0006) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f, got %.4f" % [context, expected, actual]).is_true()

func test_worm_scarf_and_ice_barrier_endurance_damage_math() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.HealthMax = 100000
	player.Health = 100000

	# Baseline no accessories.
	_equip_list(player, [])
	_close(float(player.TotalEndurance), 0.0, "baseline endurance")
	assert_int(_hit(player, 100)).override_failure_message(
		"Baseline 100 damage should not be reduced").is_equal(100)

	# Worm Scarf: endurance 0.17 -> (int)((1f - 0.17f) * 100) = 82.
	_equip_list(player, ["WormScarf"])
	_close(float(player.EquipmentEndurance), 0.17, "WormScarf equipment endurance")
	_close(float(player.TotalEndurance), 0.17, "WormScarf total endurance")
	assert_int(_hit(player, 100)).override_failure_message(
		"Worm Scarf should reduce 100 damage to vanilla (int)(0.83f*100)=82").is_equal(82)
	# Low damage still floors at 1.
	assert_int(_hit(player, 1)).override_failure_message(
		"Endurance must floor final damage at 1").is_equal(1)

	# Endurance buff 0.10 + Worm Scarf 0.17 stack additively to 0.27 -> 73.
	player.ApplyBuff("Endurance", 10.0)
	_close(float(player.TotalEndurance), 0.27, "Endurance buff + WormScarf")
	assert_int(_hit(player, 100)).override_failure_message(
		"Endurance 0.10 + Worm Scarf 0.17 should reduce 100 damage to 73").is_equal(73)
	player.RemoveBuff("Endurance")

	# Frozen Turtle Shell below 50%: Ice Barrier endurance 0.25 -> 75.
	player.HealthMax = 1000
	player.Health = 1000
	_equip_list(player, ["FrozenTurtleShell"])
	assert_bool(player.IceBarrierActive).is_false()
	assert_int(_hit(player, 100)).override_failure_message(
		"Frozen Turtle Shell above 50% life should not reduce damage").is_equal(100)
	player.Health = 500
	player.RefreshIceBarrierStateForTest()
	assert_bool(player.HasBuff("IceBarrier")).is_true()
	assert_bool(player.IceBarrierActive).is_true()
	_close(float(player.TotalEndurance), 0.25, "Ice Barrier endurance")
	assert_int(_hit(player, 100)).override_failure_message(
		"Ice Barrier should reduce 100 damage to 75").is_equal(75)

	# Frozen Shield has Ice Barrier + Paladin's Shield flag; Hero Shield only Paladin flag.
	_equip_list(player, ["FrozenShield"])
	player.Health = 500
	player.RefreshIceBarrierStateForTest()
	assert_bool(player.HasPaladinShieldEffect).is_true()
	assert_bool(player.IceBarrierActive).is_true()
	_close(float(player.TotalEndurance), 0.25, "Frozen Shield Ice Barrier endurance")
	# Frozen Shield defense 6 -> 97 after defense, then 25% Ice Barrier endurance -> 72.
	assert_int(_hit(player, 100)).override_failure_message(
		"Frozen Shield should reduce 100 damage to (int)(0.75f*97)=72").is_equal(72)

	_equip_list(player, ["HeroShield"])
	player.Health = 500
	player.RefreshIceBarrierStateForTest()
	assert_bool(player.HasPaladinShieldEffect).is_true()
	assert_bool(player.IceBarrierActive).is_false()
	_close(float(player.TotalEndurance), 0.0, "Hero Shield no Ice Barrier")
	# Hero Shield defense 10 -> 95 after Classic defense.
	assert_int(_hit(player, 100)).override_failure_message(
		"Hero Shield should reduce 100 damage to 95 via defense 10").is_equal(95)

	# Worm Scarf + Ice Barrier combined 0.42 -> (int)(0.58f*100)=58.
	_equip_list(player, ["WormScarf", "FrozenShield"])
	player.Health = 500
	player.RefreshIceBarrierStateForTest()
	_close(float(player.TotalEndurance), 0.42, "WormScarf + Ice Barrier")
	# Frozen Shield defense 6 -> 97; 0.17 + 0.25 endurance -> (int)(0.58f*97)=56.
	assert_int(_hit(player, 100)).override_failure_message(
		"0.17 + 0.25 endurance with defense 6 should reduce 100 damage to 56").is_equal(56)

	await Helper.dispose_world(self, world)

func test_ice_barrier_buff_lifecycle_hud_and_localization() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.HealthMax = 1000
	player.Health = 1000
	_equip_list(player, ["FrozenTurtleShell"])
	player.set_process(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("IceBarrier")).is_false()

	# Drop to <=50%: next frame applies 5-tick Ice Barrier and HUD icon Buff_62.
	player.Health = 500
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("IceBarrier")).override_failure_message(
		"Frozen Turtle Shell must apply Ice Barrier at <=50% life").is_true()
	assert_bool(player.IceBarrierActive).is_true()
	_close(float(player.TotalEndurance), 0.25, "Ice Barrier endurance after frame")
	assert_int(int(ui.VisibleBuffSlotCount)).is_greater_equal(1)
	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon0).is_not_null()
	if icon0 != null:
		var tex := icon0.find_child("Icon", true, false) as TextureRect
		assert_object(tex).is_not_null()
		if tex != null and tex.texture != null:
			assert_str(str(tex.texture.resource_path)).ends_with("Buff_62.png")
		var time_label := icon0.find_child("Time", true, false) as Label
		if time_label != null:
			assert_str(str(time_label.text)).override_failure_message(
				"Ice Barrier buff timer must be hidden (buffNoTimeDisplay[62])").is_empty()
	for key in ["Game.BuffName.IceBarrier", "Game.BuffDescription.IceBarrier"]:
		var translated := str(TranslationServer.translate(key))
		assert_bool(translated != key and not translated.is_empty()).override_failure_message(
			"Missing translation for " + key).is_true()

	# Above 50%: UpdateBuffs removes buff 62 immediately.
	player.Health = 501
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("IceBarrier")).override_failure_message(
		"Ice Barrier must be removed above 50% life").is_false()
	assert_bool(player.IceBarrierActive).is_false()
	_close(float(player.TotalEndurance), 0.0, "endurance after leaving Ice Barrier")

	# Unequip while <=50%: the 5-tick buff expires naturally, then endurance clears.
	player.Health = 400
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.IceBarrierActive).is_true()
	player.SpecialEquip.ClearAccessoriesForTest()
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(player.HasBuff("IceBarrier")).override_failure_message(
		"Unequipped Ice Barrier buff should expire within 5 ticks").is_false()
	assert_bool(player.IceBarrierActive).is_false()
	_close(float(player.TotalEndurance), 0.0, "endurance after Ice Barrier expiry")

	await Helper.dispose_world(self, world)

func test_shiny_stone_standing_still_regen_and_interval() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.HealthMax = 400
	player.Health = 100
	_equip_list(player, ["ShinyStone"])
	player.ResetShinyStoneStateForTest()
	player.SetUseCooldownForTest(0.0)
	player.velocity = Vector3.ZERO
	assert_bool(player.ShinyStoneStandingStillActive).is_true()

	# 400 max HP: num5 = 6*1.25*1.1*1.0 = 8.25 -> round 8; +4 flag lifeRegen +1 extra
	# count = 13 counts/tick = 6.5 HP/s.
	player.AdvanceSurvivalAccessoriesForTest(1.0)
	_close(float(player.ShinyStoneHealingPerSecond), 6.5, "Shiny Stone 400 HP rate")
	assert_int(int(player.Health)).override_failure_message(
		"Shiny Stone should heal 6 HP in first second (accumulator 6.5)").is_equal(106)
	_close(float(player.ShinyStoneTotalHealed), 6.0, "Shiny Stone total healed 1s")
	player.AdvanceSurvivalAccessoriesForTest(1.0)
	assert_int(int(player.Health)).override_failure_message(
		"Shiny Stone second second keeps fractional carry (0.5+6.5 -> 7 HP)").is_equal(113)
	_close(float(player.ShinyStoneTotalHealed), 13.0, "Shiny Stone total healed 2s")

	# Moving cancels standing-still branch.
	player.velocity = Vector3(1.0, 0.0, 0.0)
	assert_bool(player.IsConsideredStandingStill).is_false()
	assert_bool(player.ShinyStoneStandingStillActive).is_false()
	player.AdvanceSurvivalAccessoriesForTest(1.0)
	assert_int(int(player.Health)).override_failure_message(
		"Shiny Stone must not heal while moving").is_equal(113)
	_close(float(player.ShinyStoneHealingPerSecond), 0.0, "moving rate")

	# itemTime != 0 cancels standing-still branch.
	player.velocity = Vector3.ZERO
	player.SetUseCooldownForTest(0.2)
	assert_bool(player.ShinyStoneStandingStillActive).is_false()
	player.AdvanceSurvivalAccessoriesForTest(1.0)
	assert_int(int(player.Health)).is_equal(113)
	player.SetUseCooldownForTest(0.0)

	# 500 max HP: num5 = 6*1.25*1.1*1.2125 = 10.003 -> round 10; +5 = 15 -> 7.5 HP/s.
	player.HealthMax = 500
	player.Health = 100
	player.ResetShinyStoneStateForTest()
	player.AdvanceSurvivalAccessoriesForTest(1.0)
	_close(float(player.ShinyStoneHealingPerSecond), 7.5, "Shiny Stone 500 HP rate")
	assert_int(int(player.Health)).override_failure_message(
		"Shiny Stone 500 HP should heal 7 HP in first second").is_equal(107)

	# Full health: no standing-still regen.
	player.Health = 500
	player.AdvanceSurvivalAccessoriesForTest(1.0)
	assert_int(int(player.Health)).is_equal(500)
	_close(float(player.ShinyStoneHealingPerSecond), 0.0, "full health rate")

	# Standing-still lifeRegenTime ramp: 30s -> lifeRegenTime 10800 -> extra 26 points
	# -> num5 32 -> round(32*1.25*1.1*1.2125)=53? compute via 500 max factor 1.2125:
	# 32*1.25*1.1*1.2125 = 53.35 -> round 53 + 5 = 58 counts/tick = 29 HP/s.
	player.HealthMax = 500
	player.ResetShinyStoneStateForTest()
	for _i in range(30):
		player.Health = 1
		player.AdvanceSurvivalAccessoriesForTest(1.0)
	_close(float(player.ShinyStoneHealingPerSecond), 29.0, "Shiny Stone 30s ramp rate")
	# Taking damage resets lifeRegenTime back to the 1800 base branch (7.5 HP/s at 500 max).
	player.Health = 400
	_hit(player, 10)
	player.AdvanceSurvivalAccessoriesForTest(1.0)
	_close(float(player.ShinyStoneHealingPerSecond), 7.5, "Shiny Stone rate after damage reset")

	# Natural regen interval: x1.1 with Shiny Stone; Expert uses 4/3 instead of 2.
	player.Health = 100
	_close(float(player.NaturalHealthRegenInterval), 4.5 / 1.1, "Shiny Stone Classic interval")
	world.SetWorldDifficulty("Expert")
	_close(float(player.NaturalHealthRegenInterval), 4.5 / 1.1 * 4.0 / 3.0, "Shiny Stone Expert interval")
	_equip_list(player, [])
	_close(float(player.NaturalHealthRegenInterval), 9.0, "No Shiny Stone Expert interval")

	await Helper.dispose_world(self, world)

func test_paladin_shield_effect_sources() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.HealthMax = 1000
	player.Health = 600
	player.Team = 1

	_equip_list(player, [])
	assert_bool(player.HasPaladinShieldEffect).is_false()
	assert_bool(player.CanDefendWithPaladinsShield(1)).is_false()

	for entry in [["PaladinsShield", 6], ["FrozenShield", 6], ["HeroShield", 10]]:
		var item_id := str(entry[0])
		_equip_list(player, [item_id])
		assert_bool(player.HasPaladinShieldEffect).override_failure_message(
			item_id + " should grant Paladin's Shield effect").is_true()
		assert_int(int(player.EffectiveDefense)).override_failure_message(
			item_id + " defense").is_equal(int(entry[1]))
		assert_bool(player.CanDefendWithPaladinsShield(1)).override_failure_message(
			item_id + " should defend same-team ally above 25% life").is_true()
		assert_bool(player.CanDefendWithPaladinsShield(2)).override_failure_message(
			item_id + " must not defend other team").is_false()
		player.Health = 250 # exactly 25% -> vanilla requires > 25%.
		assert_bool(player.CanDefendWithPaladinsShield(1)).override_failure_message(
			item_id + " must stop defending at <=25% life").is_false()
		player.Health = 600

	await Helper.dispose_world(self, world)
