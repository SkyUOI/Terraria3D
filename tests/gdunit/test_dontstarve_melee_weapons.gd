class_name TestDontStarveMeleeWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Don't Starve / Blood Moon broadswords:
# - Slap Hand (3258): useStyle1, useTime/useAnimation 20, autoReuse, damage 55,
#   crit 15, KB 20, scale 1.1; hit effect ParticleOrchestraType.SlapHand plays
#   SoundID.Item175 only.
# - Tentacle Spike (5094): useStyle1, useTurn false, useTime/useAnimation 21,
#   damage 20, KB 5.5, scale 1.2; first melee hit per swing spawns attached
#   Projectile 971 for 540 updates (9s) applying buff 337 TentacleSpike 540 ticks,
#   max 5 per target (kill oldest), 3 DPS true damage via stacked-projectile DoT
#   (1 damage / 20 ticks); Projectile 971 deals no impact damage.
# - Ham Bat (5096): useStyle1, useTurn true, autoReuse, useTime/useAnimation 20,
#   damage 57, KB 6.5, scale 1.2; damage x (1 + 0.05 * WellFed tier) before
#   DamageVar; killing an NPC grants buff 336 HeartyMeal 420 ticks (7s) = +3 HP/s.
# - Bat Bat (5097): useStyle1, useTurn false, useTime/useAnimation 40, damage 36,
#   KB 5.5, scale 1.15; first valid melee hit per swing heals 1 HP when missing
#   health and target is not a critter/immortal.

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
	player.ResetDontStarveMeleeWeaponsForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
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
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	var cam: Camera3D = get_tree().root.get_camera_3d()
	player.AimOverrideForTest = -cam.global_basis.z.normalized()
	return cam

func _clear_combat() -> void:
	for group_name in [
		"tentacle_spike_projectile", "magic_projectile", "moon_event_enemy",
		"enemy", "dropped_item", "vanilla_dust",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 1000, current_hp: int = -1,
		npc_id: int = 305) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(npc_id, pos)
	assert_object(dummy).override_failure_message("Failed to spawn test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.KnockbackResistance = 0.0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp if current_hp < 0 else current_hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _spawn_melee_dummy(world: Node, cam: Camera3D, hp: int = 1000,
		current_hp: int = -1, npc_id: int = 305) -> Node:
	var forward: Vector3 = -cam.global_basis.z.normalized()
	var pos: Vector3 = cam.global_position + forward * 2.4 - Vector3.UP * 0.8
	var dummy = _spawn_dummy(world, pos, hp, current_hp, npc_id)
	await get_tree().physics_frame
	await get_tree().physics_frame
	return dummy

func _active_spikes() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("tentacle_spike_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
			continue
		out.append(node)
	return out

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_dontstarve_melee_data_assets_localization_timings_and_dispatch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	for spec in [[971, 10, 22]]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	for icon in ["Item_3258", "Item_5094", "Item_5096", "Item_5097", "Buff_336"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing icon " + icon).is_true()

	var parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/items.json"))
	assert_object(parsed).is_not_null()
	if typeof(parsed) == TYPE_DICTIONARY:
		var items: Dictionary = parsed["items"]
		var slap: Dictionary = items["SlapHand"]
		assert_int(int(slap.get("damage", 0))).is_equal(55)
		assert_float(float(slap.get("knockBack", 0.0))).is_equal_approx(20.0, 0.001)
		assert_int(int(slap.get("critBonus", 0))).is_equal(15)
		assert_bool(bool(slap.get("autoReuse", false))).is_true()
		var spike: Dictionary = items["TentacleSpike"]
		assert_int(int(spike.get("damage", 0))).is_equal(20)
		assert_float(float(spike.get("knockBack", 0.0))).is_equal_approx(5.5, 0.001)
		assert_bool(bool(spike.get("autoReuse", false))).is_false()
		var hambat: Dictionary = items["HamBat"]
		assert_int(int(hambat.get("damage", 0))).is_equal(57)
		assert_float(float(hambat.get("knockBack", 0.0))).is_equal_approx(6.5, 0.001)
		assert_bool(bool(hambat.get("autoReuse", false))).is_true()
		var batbat: Dictionary = items["BatBat"]
		assert_int(int(batbat.get("damage", 0))).is_equal(36)
		assert_float(float(batbat.get("knockBack", 0.0))).is_equal_approx(5.5, 0.001)
		assert_bool(bool(batbat.get("autoReuse", false))).is_false()

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.SlapHand",
			"Items.ItemName.TentacleSpike", "Items.ItemTooltip.TentacleSpike",
			"Items.ItemName.HamBat", "Items.ItemTooltip.HamBat",
			"Items.ItemName.BatBat", "Items.ItemTooltip.BatBat",
			"Game.BuffName.HeartyMeal", "Game.BuffDescription.HeartyMeal",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	# HeartyMeal buff registry entry exists with 7s default duration.
	player.ClearAllBuffsForTest()
	player.ApplyBuff("HeartyMeal", -1.0)
	assert_bool(bool(player.HasBuff("HeartyMeal"))).override_failure_message(
		"HeartyMeal must be registered in buffs.json").is_true()
	_close(float(player.GetBuffRemainingTime("HeartyMeal")), 7.0,
		"HeartyMeal default duration 420 ticks = 7s")
	# Buff bar HUD must display the authentic Buff_336 icon and timer.
	var ui: Control = world.get_node("MainGameUI")
	ui.visible = true
	for _i in range(3):
		await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).override_failure_message(
		"HeartyMeal buff slot must be visible in the buff bar").is_equal(1)
	var buff_icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(buff_icon).is_not_null()
	if buff_icon != null:
		var icon_rect := buff_icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_rect).is_not_null()
		if icon_rect != null and icon_rect.texture != null:
			assert_str(icon_rect.texture.resource_path).ends_with("Buff_336.png")
		var time_label := buff_icon.find_child("Time", true, false) as Label
		assert_object(time_label).is_not_null()
		if time_label != null:
			assert_bool(not time_label.text.is_empty()).override_failure_message(
				"HeartyMeal 7s timer must be displayed").is_true()
	player.ClearAllBuffsForTest()

	var original_auto: bool = bool(player.AutoReuseAllItemsForTest)
	player.AutoReuseAllItemsForTest = false
	var expectations := [
		["SlapHand", 20.0, 20.0, true, 15],
		["TentacleSpike", 21.0, 21.0, false, 0],
		["HamBat", 20.0, 20.0, true, 0],
		["BatBat", 40.0, 40.0, false, 0],
	]
	for entry in expectations:
		var item_id: String = str(entry[0])
		_select(player, item_id)
		assert_int(int(player.SelectedItemCategoryForTest)).is_equal(1)
		assert_int(int(player.GetMagicManaCost(item_id))).is_equal(-1)
		assert_int(int(player.SelectedItemCriticalBonus)).is_equal(int(entry[4]))
		assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
			"%s autoReuse=%s" % [item_id, str(entry[3])]).is_equal(bool(entry[3]))
		player.UseSelectedItem()
		_close(float(player.GetUseCooldownForTest()), float(entry[1]) / 60.0,
			"%s useTime %.0f ticks" % [item_id, float(entry[1])])
		_close(float(player.LastSwingDuration), float(entry[2]) / 60.0,
			"%s useAnimation %.0f ticks" % [item_id, float(entry[2])])
	player.AutoReuseAllItemsForTest = original_auto

	# Melee speed (+12% Feral Claws) scales BatBat useAnimation/useTime.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "BatBat")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 40.0 / 60.0 / 1.12,
		"BatBat useTime with meleeSpeed 1.12")
	_close(float(player.LastSwingDuration), 40.0 / 60.0 / 1.12,
		"BatBat useAnimation with meleeSpeed 1.12")
	player.ClearEquippedGear()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_slap_hand_and_bat_bat_melee_hooks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	# Slap Hand: 55 damage / 15% crit / KB 20 / Item175 hit sound.
	# Use npc 341 (not AI003) so knockback remains on Velocity instead of being
	# converted into vanilla AI003 fighter pixel velocity and zeroed.
	var dummy = await _spawn_melee_dummy(world, cam, 1000, -1, 341)
	_select(player, "SlapHand")
	player.ResetDontStarveMeleeWeaponsForTest()
	var spatial_before := int(world.SoundManagerNode.SpatialPlayedCount)
	player.UseSelectedItem()
	assert_int(int(player.SlapHandHitsForTest)).is_equal(1)
	assert_int(int(world.SoundManagerNode.SpatialPlayedCount)).is_greater(spatial_before)
	assert_str(str(world.SoundManagerNode.LastSpatialSound)).is_equal("Item_175")
	var slap_dealt := 1000 - int(dummy.Health.CurrentHealth)
	var slap_normal: bool = slap_dealt >= 46 and slap_dealt <= 63
	var slap_crit: bool = slap_dealt >= 92 and slap_dealt <= 126
	assert_bool(slap_normal or slap_crit).override_failure_message(
		"Slap Hand damage should be 46..63 or crit 92..126, got %d" % slap_dealt).is_true()
	_close(float(dummy.velocity.length()), 20.0, "Slap Hand knockback 20", 0.1)
	await _clear_combat()

	# Bat Bat full health: hit does not heal and keeps its once-per-swing flag.
	player.ClearAllBuffsForTest()
	player.Health = int(player.EffectiveMaxHealth)
	dummy = await _spawn_melee_dummy(world, cam, 1000)
	_select(player, "BatBat")
	player.ResetDontStarveMeleeWeaponsForTest()
	player.UseSelectedItem()
	assert_int(int(player.BatBatHealsForTest)).is_equal(0)
	assert_bool(bool(player.BatBatCanHealForTest)).override_failure_message(
		"Bat Bat must not spend its heal when already at full health").is_true()
	assert_int(int(dummy.Health.CurrentHealth)).is_less(1000)
	await _clear_combat()

	# Missing health: first hit heals 1 HP and consumes the swing flag.
	player.Health = 1000
	dummy = await _spawn_melee_dummy(world, cam, 1000)
	_select(player, "BatBat")
	player.ResetDontStarveMeleeWeaponsForTest()
	player.UseSelectedItem()
	assert_int(int(player.BatBatHealsForTest)).override_failure_message(
		"Bat Bat should heal 1 HP on first hit while hurt").is_equal(1)
	assert_int(int(player.Health)).is_equal(1001)
	assert_bool(bool(player.BatBatCanHealForTest)).is_false()
	await _clear_combat()

	# Next swing resets the once-per-swing flag.
	player.Health = 1000
	dummy = await _spawn_melee_dummy(world, cam, 1000)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.BatBatHealsForTest)).is_equal(2)
	assert_int(int(player.Health)).is_equal(1001)
	await _clear_combat()

	# Immortal targets are not HittableForOnHitRewards: no heal, flag retained.
	player.Health = 1000
	dummy = await _spawn_melee_dummy(world, cam, 1000)
	dummy.Immortal = true
	player.ResetUseCooldownForTest()
	player.ResetDontStarveMeleeWeaponsForTest()
	player.UseSelectedItem()
	assert_int(int(player.BatBatHealsForTest)).is_equal(0)
	assert_int(int(player.Health)).is_equal(1000)
	assert_bool(bool(player.BatBatCanHealForTest)).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_ham_bat_food_bonus_kill_buff_and_hearty_meal_regen() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	# Food-buff tiers: WellFed1/2/3 = 1/2/3 -> x1.05/x1.10/x1.15 truncating.
	player.ClearAllBuffsForTest()
	player.ResetDontStarveMeleeWeaponsForTest()
	assert_int(int(player.HamBatFoodBuffTierForTest())).is_equal(0)
	assert_int(int(player.HamBatDamageForTest(57))).is_equal(57)
	player.ApplyBuff("WellFed1", 60.0)
	assert_int(int(player.HamBatFoodBuffTierForTest())).is_equal(1)
	assert_int(int(player.HamBatDamageForTest(57))).is_equal(59)
	player.ApplyBuff("WellFed2", 60.0)
	assert_int(int(player.HamBatFoodBuffTierForTest())).is_equal(2)
	assert_int(int(player.HamBatDamageForTest(57))).is_equal(62)
	player.ApplyBuff("WellFed3", 60.0)
	assert_int(int(player.HamBatFoodBuffTierForTest())).is_equal(3)
	assert_int(int(player.HamBatDamageForTest(57))).is_equal(65)
	assert_bool(bool(player.HasBuff("WellFed1"))).is_false()
	player.ClearAllBuffsForTest()

	# Live hit under WellFed3: 65 base * DamageVar +/-15% = 55..74 (0 crit).
	player.ApplyBuff("WellFed3", 60.0)
	var dummy = await _spawn_melee_dummy(world, cam, 1000)
	_select(player, "HamBat")
	player.ResetDontStarveMeleeWeaponsForTest()
	player.UseSelectedItem()
	assert_int(int(player.SelectedItemCriticalBonus)).is_equal(0)
	var dealt := 1000 - int(dummy.Health.CurrentHealth)
	assert_int(dealt).override_failure_message(
		"Ham Bat with Exquisitely Stuffed should deal 55..74, got %d" % dealt
		).is_between(55, 74)
	assert_int(int(player.HamBatKillsForTest)).is_equal(0)
	assert_bool(bool(player.HasBuff("HeartyMeal"))).is_false()
	await _clear_combat()
	player.ClearAllBuffsForTest()

	# Killing an NPC with Ham Bat grants HeartyMeal 420 ticks = 7s.
	player.Health = 1000
	dummy = await _spawn_melee_dummy(world, cam, 10)
	_select(player, "HamBat")
	player.ResetDontStarveMeleeWeaponsForTest()
	player.UseSelectedItem()
	assert_bool(bool(dummy.IsDead)).override_failure_message(
		"Ham Bat should kill the 10 HP dummy").is_true()
	assert_int(int(player.HamBatKillsForTest)).is_equal(1)
	assert_bool(bool(player.HasBuff("HeartyMeal"))).override_failure_message(
		"Ham Bat kill should grant HeartyMeal buff").is_true()
	_close(float(player.GetBuffRemainingTime("HeartyMeal")), 7.0,
		"HeartyMeal 420 ticks = 7s")
	player.Health = 1000
	player.ProcessBuffsForTest(1.0)
	assert_int(int(player.Health)).override_failure_message(
		"HeartyMeal healthRegenPerSec 3 should heal 3 HP in 1s").is_equal(1003)
	_close(float(player.GetBuffRemainingTime("HeartyMeal")), 6.0,
		"HeartyMeal remaining after 1s", 0.01)
	player.ProcessBuffsForTest(6.01)
	assert_bool(bool(player.HasBuff("HeartyMeal"))).is_false()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_tentacle_spike_javelin_and_dot_lifecycle() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var SpikeScript = load("res://src/items/TentacleSpikeProjectile.cs")

	# First melee hit of a Tentacle Spike swing spawns Projectile 971 + buff 337.
	var dummy = await _spawn_melee_dummy(world, cam, 100000)
	_select(player, "TentacleSpike")
	player.ResetDontStarveMeleeWeaponsForTest()
	player.UseSelectedItem()
	assert_int(int(player.TentacleSpikesSpawnedForTest)).is_equal(1)
	assert_bool(bool(player.TentacleSpikePendingForTest)).is_false()
	var spikes := _active_spikes()
	assert_int(spikes.size()).is_equal(1)
	if spikes.size() == 1:
		var spike = spikes[0]
		assert_int(int(spike.ProjectileId)).is_equal(971)
		assert_int(int(spike.TicksRemaining)).is_equal(540)
		assert_bool(is_same(spike.Target, dummy)).is_true()
		assert_float(spike.AttachOffset.length()).is_greater(0.4)
	assert_bool(bool(dummy.HasDebuff("TentacleSpike"))).override_failure_message(
		"Tentacle Spike must apply debuff 337 TentacleSpike").is_true()
	_close(float(dummy.GetDebuffRemaining("TentacleSpike")), 9.0,
		"TentacleSpike debuff 540 ticks = 9s", 0.01)
	var melee_dealt := 100000 - int(dummy.Health.CurrentHealth)
	assert_int(melee_dealt).override_failure_message(
		"Tentacle Spike hit damage should be 17..23 with variance, got %d" % melee_dealt
		).is_between(17, 23)
	await _clear_combat()

	# Exact 3 DPS cadence (1 true damage / 20 ticks), 540 ticks lifetime, 18 pulses.
	dummy = _spawn_dummy(world, player.global_position + Vector3.UP * 4.0, 5000)
	var dot = SpikeScript.new()
	dot.OwnerPlayer = player
	dot.Target = dummy
	dot.Damage = 20
	dot.Knockback = 5.5
	dot.AttachOffset = Vector3(0.0, 0.05, 0.55)
	world.add_child(dot)
	assert_int(int(dot.TicksRemaining)).is_equal(540)
	dot.StepTicksForTest(19)
	assert_int(int(dot.TotalDamageDealt)).is_equal(0)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(5000)
	dot.StepTicksForTest(1)
	assert_int(int(dot.TicksProcessed)).is_equal(20)
	assert_int(int(dot.TicksRemaining)).is_equal(520)
	assert_int(int(dot.TotalDamageDealt)).is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(4999)
	dot.StepTicksForTest(25)
	assert_int(int(dot.TotalDamageDealt)).is_equal(2)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(4998)
	dot.StepTicksForTest(15)
	assert_int(int(dot.TicksProcessed)).is_equal(60)
	assert_int(int(dot.TotalDamageDealt)).is_equal(3)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(4997)
	dot.StepTicksForTest(480)
	assert_int(int(dot.TicksProcessed)).is_equal(540)
	assert_int(int(dot.TotalDamageDealt)).override_failure_message(
		"One Tentacle Spike should deal 27 true damage over 9s").is_equal(27)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(4973)
	assert_int(int(dot.TicksRemaining)).is_equal(0)
	assert_int(int(dot.HitEffectPulses)).is_equal(18)
	assert_int(int(dot.DamageTicks)).is_equal(27)
	assert_bool(bool(dot.Finished)).is_true()
	# Debuff 337 ticks independently for 540 ticks (9s).
	dummy.AdvanceDebuffsForTest(8.9)
	assert_bool(bool(dummy.HasDebuff("TentacleSpike"))).is_true()
	dummy.AdvanceDebuffsForTest(0.2)
	assert_bool(bool(dummy.HasDebuff("TentacleSpike"))).is_false()
	await _clear_combat()

	# Max 5 per target: 6th spike kills the oldest attached spike.
	dummy = _spawn_dummy(world, player.global_position + Vector3.UP * 4.0, 5000)
	var spawned: Array = []
	for i in range(6):
		var spike = SpikeScript.new()
		spike.OwnerPlayer = player
		spike.Target = dummy
		spike.AttachOffset = Vector3(float(i) * 0.05, 0.05, 0.55)
		world.add_child(spike)
		spawned.append(spike)
	var first_order := int(spawned[0].AttachOrder)
	assert_bool(bool(spawned[0].Finished)).override_failure_message(
		"6th spike must kill oldest Tentacle Spike for the target").is_true()
	assert_bool(bool(spawned[1].Finished)).is_false()
	assert_bool(bool(spawned[5].Finished)).is_false()
	assert_int(_active_spikes().size()).is_equal(5)
	assert_int(int(spawned[5].AttachOrder)).is_equal(first_order + 5)
	await _clear_combat()

	# Lethal DoT finishes the spike and kills the target.
	dummy = _spawn_dummy(world, player.global_position + Vector3.UP * 4.0, 1)
	var lethal = SpikeScript.new()
	lethal.OwnerPlayer = player
	lethal.Target = dummy
	lethal.AttachOffset = Vector3(0.0, 0.05, 0.55)
	world.add_child(lethal)
	lethal.StepTicksForTest(20)
	assert_int(int(lethal.TotalDamageDealt)).is_equal(1)
	assert_bool(bool(dummy.IsDead)).is_true()
	assert_bool(bool(lethal.Finished)).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
