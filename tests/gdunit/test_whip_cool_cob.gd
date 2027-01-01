class_name TestWhipCoolCob
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Cool Whip (4911) and Cobwhip (5473) special effects:
# - CoolWhip whip projectile 912 applies Frostburn2 (buff 324 mapped shared
#   Frostburn) for 240 ticks, spawns one Projectile 917 Cool Flake (damage 15,
#   armorPen 30, local immunity 20 ticks, penetrate -1, target seek 400px,
#   Lerp speed 18px/update by 0.1, no-target velocity *0.92, Dust 43) when player
#   buff 312 CoolWhipPlayerBuff "A Nice Buff" is inactive, and always applies /
#   refreshes buff 312 for 180 ticks; snowflake stays alive while buff active and
#   dies ~2 ticks after expiry.
# - Cobwhip whip projectile 1028 spawns one Projectile 1036 Tiny Spider (damage
#   2, armorPen 30, local immunity 20 ticks, penetrate -1, target range 450px)
#   when player buff 365 CobWhipPlayerBuff "Whip Spider" is inactive, and always
#   applies / refreshes buff 365 for 180 ticks; spider stays alive while buff
#   active, ignores whip tags / prioritized target, dies ~2 ticks after expiry.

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
	player.ResetAccessoryTagStackForTest()
	player.ResetWhipTagProcsForTest()
	player.ResetWhipSpecialEffectsForTest()
	player.ResetUseCooldownForTest()
	player.WhipTagCritRollOverrideForTest = 50.0
	player.WhipTagTimeOffsetForTest = 0.0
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
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"whip_cool_snowflake", "whip_cob_spider",
		"whip_cool_snowflake_dust", "whip_cool_snowflake_hit_dust",
		"whip_cob_spider_dust", "whip_tag_proc",
		"whip_meteor", "whip_constellation_star",
		"whip_tag_fire_explosion", "whip_tag_petal",
		"whip_tag_possession_proc", "whip_tag_lightning_arc",
		"whip_tag_rainbow_proc", "whip_tag_dark_harvest_proc",
		"magic_projectile", "summon_minion", "player_sentry",
		"moon_event_enemy", "enemy", "dropped_item", "vanilla_dust",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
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
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _use(player: CharacterBody3D, item_id: String) -> void:
	player.ResetUseCooldownForTest()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.UseSelectedItem()

func _all_group(group_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _assert_damage_range(dealt: int, base_damage: int, message: String) -> void:
	var ok := dealt >= int(base_damage * 0.84) and dealt <= int(base_damage * 1.16) + 2
	assert_bool(ok).override_failure_message(
		"%s: expected ~%d +/-15%%, got %d" % [message, base_damage, dealt]).is_true()

func test_assets_swings_buffs_and_debuffs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	for spec in [[917, 46, 46], [1036, 24, 56]]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	for icon in ["Buff_312", "Buff_365", "Item_4911", "Item_5473"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing image " + icon).is_true()
	for key in ["Game.BuffName.CoolWhipPlayerBuff", "Game.BuffDescription.CoolWhipPlayerBuff",
			"Game.BuffName.CobWhipPlayerBuff", "Game.BuffDescription.CobWhipPlayerBuff"]:
		var translated := TranslationServer.translate(key)
		assert_str(translated).override_failure_message(
			"Missing translation key " + key).is_not_equal(key)
		assert_bool(not translated.is_empty()).is_true()

	var forward: Vector3 = -cam.global_basis.z.normalized()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# CoolWhip swing: tag 6, Frostburn 4s, buff 312 3s, one snowflake.
	var before := Time.get_ticks_msec() * 0.001
	_use(player, "CoolWhip")
	assert_str(str(dummy.get_meta("whip_tag_item", ""))).is_equal("CoolWhip")
	assert_int(int(dummy.get_meta("whip_tag_bonus", -1))).is_equal(6)
	var duration: float = float(dummy.get_meta("whip_tag_expire", 0.0)) - before
	assert_bool(absf(duration - 4.0) < 0.6).is_true()
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(0.5, 0.02)
	assert_bool(player.HasBuff("CoolWhip")).is_true()
	assert_bool(float(player.GetBuffRemainingTime("CoolWhip")) > 2.5).is_true()
	assert_bool(bool(dummy.HasDebuff("Frostburn"))).is_true()
	assert_int(int(player.CoolWhipWhipHits)).is_equal(1)
	assert_int(int(player.CoolWhipSnowflakeSpawns)).is_equal(1)
	assert_int(int(player.CoolWhipFrostburnApplications)).is_equal(1)
	var snowflakes := _all_group("whip_cool_snowflake")
	assert_int(snowflakes.size()).is_equal(1)
	if snowflakes.size() == 1:
		var sf = snowflakes[0]
		sf.set_physics_process(false)
		assert_int(int(sf.ProjectileId)).is_equal(917)
		assert_str(str(sf.SpriteName)).is_equal("Projectile_917")
		assert_int(int(sf.SpriteFrames)).is_equal(1)
		assert_int(int(sf.Damage)).is_equal(15)
		assert_int(int(sf.ArmorPenetration)).is_equal(30)
		assert_int(int(sf.LocalHitCooldownTicks)).is_equal(20)
		assert_float(float(sf.TargetRangePx)).is_equal_approx(400.0, 0.01)
		assert_float(float(sf.HomingSpeedPx)).is_equal_approx(18.0, 0.01)
		sf.queue_free()

	dummy.queue_free()
	await _clear_combat()
	player.ClearAllBuffsForTest()
	player.ResetAccessoryTagStackForTest()
	player.ResetWhipSpecialEffectsForTest()

	# Cobwhip swing: tag 3, buff 365 3s, one tiny spider (24x56 4-frame sheet).
	dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
	await get_tree().physics_frame
	await get_tree().physics_frame
	before = Time.get_ticks_msec() * 0.001
	_use(player, "CobWhip")
	assert_str(str(dummy.get_meta("whip_tag_item", ""))).is_equal("CobWhip")
	assert_int(int(dummy.get_meta("whip_tag_bonus", -1))).is_equal(3)
	duration = float(dummy.get_meta("whip_tag_expire", 0.0)) - before
	assert_bool(absf(duration - 4.0) < 0.6).is_true()
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(35.0 / 60.0, 0.02)
	assert_bool(player.HasBuff("CobWhip")).is_true()
	assert_bool(float(player.GetBuffRemainingTime("CobWhip")) > 2.5).is_true()
	assert_int(int(player.CobWhipWhipHits)).is_equal(1)
	assert_int(int(player.CobWhipSpiderSpawns)).is_equal(1)
	var spiders := _all_group("whip_cob_spider")
	assert_int(spiders.size()).is_equal(1)
	if spiders.size() == 1:
		var spider = spiders[0]
		spider.set_physics_process(false)
		assert_int(int(spider.ProjectileId)).is_equal(1036)
		assert_str(str(spider.SpriteName)).is_equal("Projectile_1036")
		assert_int(int(spider.SpriteFrames)).is_equal(4)
		assert_int(int(spider.Damage)).is_equal(2)
		assert_int(int(spider.ArmorPenetration)).is_equal(30)
		assert_int(int(spider.LocalHitCooldownTicks)).is_equal(20)
		assert_float(float(spider.TargetRangePx)).is_equal_approx(450.0, 0.01)
		spider.queue_free()

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_cool_whip_snowflake_homing_immunity_refresh_expiry() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var dummy = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	player.ApplyWhipTagToTarget(dummy, "CoolWhip")
	assert_bool(player.HasBuff("CoolWhip")).is_true()
	assert_bool(bool(dummy.HasDebuff("Frostburn"))).is_true()
	assert_int(int(player.CoolWhipSnowflakeSpawns)).is_equal(1)
	var list := _all_group("whip_cool_snowflake")
	assert_int(list.size()).is_equal(1)
	if list.size() == 1:
		var sf = list[0]
		sf.set_physics_process(false)
		sf.VelocityPxPerUpdate = Vector3.ZERO
		sf.global_position = dummy.global_position + Vector3(2.5, 0.5, 0.0)
		sf.StepTicksForTest(1)
		assert_bool(bool(sf.HasTarget)).is_true()
		assert_str(str(sf.CurrentTargetTypeId)).is_equal(str(dummy.TypeId))
		assert_bool(float(sf.VelocityPxPerUpdate.length()) > 0.0).is_true()
		assert_bool(float(sf.VelocityPxPerUpdate.length()) < 18.01).is_true()

		# Hit at target center: 15 damage, armorPen 30, local immunity 20 ticks.
		sf.global_position = dummy.global_position + Vector3(0.0, 0.7, 0.0)
		sf.VelocityPxPerUpdate = Vector3.ZERO
		var hp_before := int(dummy.Health.CurrentHealth)
		sf.StepTicksForTest(1)
		assert_int(int(sf.HitsRegistered)).is_equal(1)
		assert_str(str(sf.LastHitTypeId)).is_equal(str(dummy.TypeId))
		assert_int(int(sf.LocalImmunityTicksRemainingForTest(dummy))).is_equal(20)
		_assert_damage_range(hp_before - int(dummy.Health.CurrentHealth), 15,
			"CoolWhip snowflake 15 damage")
		sf.StepTicksForTest(19)
		assert_int(int(sf.HitsRegistered)).is_equal(1)
		assert_int(int(sf.LocalImmunityTicksRemainingForTest(dummy))).is_equal(1)
		var hp_before_second := int(dummy.Health.CurrentHealth)
		sf.StepTicksForTest(1)
		assert_int(int(sf.HitsRegistered)).is_equal(2)
		_assert_damage_range(hp_before_second - int(dummy.Health.CurrentHealth), 15,
			"CoolWhip snowflake second hit after 20-tick immunity")
		assert_int(int(sf.DustBurstsSpawned)).is_greater_equal(1)

		# Second CoolWhip hit refreshes buff/Frostburn and keeps one snowflake.
		player.ApplyWhipTagToTarget(dummy, "CoolWhip")
		assert_bool(player.HasBuff("CoolWhip")).is_true()
		assert_bool(float(player.GetBuffRemainingTime("CoolWhip")) > 2.5).is_true()
		assert_int(int(player.CoolWhipSnowflakeSpawns)).is_equal(1)
		assert_int(int(player.CoolWhipFrostburnApplications)).is_equal(2)
		assert_int(_all_group("whip_cool_snowflake").size()).is_equal(1)
		assert_bool(bool(sf.Finished)).is_false()

		# Buff expiry kills the snowflake within 2 ticks.
		player.ProcessBuffsForTest(4.0)
		assert_bool(player.HasBuff("CoolWhip")).is_false()
		sf.StepTicksForTest(1)
		assert_bool(bool(sf.Finished)).is_false()
		sf.StepTicksForTest(1)
		assert_bool(bool(sf.Finished)).is_true()

		# Next hit after buff expiry spawns a fresh snowflake.
		player.ApplyWhipTagToTarget(dummy, "CoolWhip")
		assert_int(int(player.CoolWhipSnowflakeSpawns)).is_equal(2)
		var fresh := _all_group("whip_cool_snowflake")
		assert_int(fresh.size()).is_equal(1)
		if fresh.size() == 1:
			fresh[0].set_physics_process(false)

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_cob_whip_spider_hits_immunity_refresh_expiry() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	var dummy = _spawn_dummy(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	var dummy2 = _spawn_dummy(world, dummy.global_position + Vector3(0.2, 0.0, 0.0))
	player.ApplyWhipTagToTarget(dummy, "CobWhip")
	assert_bool(player.HasBuff("CobWhip")).is_true()
	assert_int(int(player.CobWhipSpiderSpawns)).is_equal(1)
	var list := _all_group("whip_cob_spider")
	assert_int(list.size()).is_equal(1)
	if list.size() == 1:
		var spider = list[0]
		spider.set_physics_process(false)
		spider.global_position = dummy.global_position + Vector3(0.0, 0.7, 0.0)
		spider.VelocityPxPerUpdate = Vector3.ZERO
		var hp1_before := int(dummy.Health.CurrentHealth)
		var hp2_before := int(dummy2.Health.CurrentHealth)
		spider.StepTicksForTest(1)
		# Penetrate -1 hits BOTH nearby dummies; tag 3 is NOT added (raw 2 damage).
		assert_int(int(spider.HitsRegistered)).is_equal(2)
		assert_int(int(spider.LocalImmunityTicksRemainingForTest(dummy))).is_equal(20)
		assert_int(int(spider.LocalImmunityTicksRemainingForTest(dummy2))).is_equal(20)
		_assert_damage_range(hp1_before - int(dummy.Health.CurrentHealth), 2,
			"Cobwhip spider raw 2 damage on target 1 (no tag)")
		_assert_damage_range(hp2_before - int(dummy2.Health.CurrentHealth), 2,
			"Cobwhip spider raw 2 damage on target 2")
		spider.StepTicksForTest(19)
		assert_int(int(spider.HitsRegistered)).is_equal(2)
		spider.StepTicksForTest(1)
		assert_int(int(spider.HitsRegistered)).is_equal(4)
		# Target acquisition and steering properties (max 4 px/update).
		assert_bool(bool(spider.HasTarget)).is_true()
		assert_bool(float(spider.VelocityPxPerUpdate.length()) <= 4.05).is_true()

		# Refresh keeps one spider and resets buff to 3s.
		player.ApplyWhipTagToTarget(dummy, "CobWhip")
		assert_int(int(player.CobWhipSpiderSpawns)).is_equal(1)
		assert_int(_all_group("whip_cob_spider").size()).is_equal(1)
		assert_bool(player.HasBuff("CobWhip")).is_true()
		assert_bool(float(player.GetBuffRemainingTime("CobWhip")) > 2.5).is_true()
		assert_bool(bool(spider.Finished)).is_false()

		# Buff expiry kills spider within 2 ticks; next hit spawns a fresh one.
		player.ProcessBuffsForTest(4.0)
		assert_bool(player.HasBuff("CobWhip")).is_false()
		spider.StepTicksForTest(1)
		assert_bool(bool(spider.Finished)).is_false()
		spider.StepTicksForTest(1)
		assert_bool(bool(spider.Finished)).is_true()
		player.ApplyWhipTagToTarget(dummy, "CobWhip")
		assert_int(int(player.CobWhipSpiderSpawns)).is_equal(2)
		var fresh := _all_group("whip_cob_spider")
		assert_int(fresh.size()).is_equal(1)
		if fresh.size() == 1:
			fresh[0].set_physics_process(false)

	await _clear_combat()
	await Helper.dispose_world(self, world)
