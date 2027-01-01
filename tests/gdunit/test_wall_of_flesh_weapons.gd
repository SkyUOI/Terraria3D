class_name TestWallOfFleshWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const PX := 0.5 / 16.0
const TICKS_PER_SECOND := 60.0
const CLOCKWORK_BASE_DAMAGE := 17
const CLOCKWORK_SHOOT_SPEED_PX := 7.75
const MUSKET_BALL_DAMAGE := 7
const MUSKET_BALL_KNOCKBACK := 2.0
const MUSKET_BALL_SPEED_PX := 4.0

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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetClockworkAssaultRifleForTest()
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
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"special_ammo_projectile", "special_gun_projectile",
		"special_ranged_projectile", "ranged_projectile", "moon_event_enemy",
		"enemy", "dropped_item",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _select(player: CharacterBody3D, item_id: String, prefix_id: int = 0) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	if prefix_id > 0:
		player.GiveItemWithPrefixForTest(item_id, 1, prefix_id)
	else:
		player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _select_clockwork(player: CharacterBody3D, ammo_id: String, ammo_count: int,
		prefix_id: int = 0) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	if prefix_id > 0:
		player.GiveItemWithPrefixForTest("ClockworkAssaultRifle", 1, prefix_id)
	else:
		player.GiveItem("ClockworkAssaultRifle", 1)
	if ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById("ClockworkAssaultRifle")).override_failure_message(
		"Could not select ClockworkAssaultRifle").is_true()
	player.ResetUseCooldownForTest()
	player.ResetClockworkAssaultRifleForTest()
	player.velocity = Vector3.ZERO

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _right(cam: Camera3D) -> Vector3:
	return cam.global_basis.x.normalized()

func _up(cam: Camera3D) -> Vector3:
	return cam.global_basis.y.normalized()

func _flat_forward(cam: Camera3D) -> Vector3:
	var forward: Vector3 = -cam.global_basis.z
	forward.y = 0.0
	return forward.normalized()

func _clockwork_projectiles() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_gun_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.SourceItemId) != "ClockworkAssaultRifle":
			continue
		if node.get("Finished") != null and bool(node.get("Finished")):
			continue
		out.append(node)
	return out

func _projectile_by_forward_speed(projectiles: Array, forward: Vector3,
		expected_forward_speed: float) -> Node:
	for proj in projectiles:
		if absf(float(proj.Velocity.dot(forward)) - expected_forward_speed) < 0.02:
			return proj
	return null

func _is_base_or_crit(damage: int, base_damage: int) -> bool:
	return damage == base_damage or damage == base_damage * 2

func _spawn_dummy(world: Node, pos: Vector3, max_hp: int, current_hp: int = -1) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn Wall of Flesh test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = max_hp
		dummy.Health.CurrentHealth = max_hp if current_hp < 0 else current_hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_wall_of_flesh_weapon_data_assets_localization_and_dispatch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for path in [
		"res://resources/images/Item_426.png",
		"res://resources/images/Item_434.png",
		"res://resources/images/Projectile_14.png",
	]:
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing asset " + path).is_true()

	var parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/items.json"))
	assert_object(parsed).is_not_null()
	if typeof(parsed) == TYPE_DICTIONARY:
		var items: Dictionary = parsed["items"]
		var breaker: Dictionary = items["BreakerBlade"]
		assert_str(str(breaker.get("displayName", ""))).is_equal("Breaker Blade")
		assert_int(int(breaker.get("damage", 0))).is_equal(70)
		assert_float(float(breaker.get("knockBack", 0.0))).is_equal_approx(8.0, 0.001)
		assert_bool(bool(breaker.get("autoReuse", false))).is_false()
		var clockwork: Dictionary = items["ClockworkAssaultRifle"]
		assert_str(str(clockwork.get("displayName", ""))).is_equal("Clockwork Assault Rifle")
		assert_int(int(clockwork.get("damage", 0))).is_equal(17)
		assert_float(float(clockwork.get("knockBack", -1.0))).is_equal_approx(0.0, 0.001)
		assert_bool(bool(clockwork.get("autoReuse", false))).is_true()

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.BreakerBlade", "Items.ItemTooltip.BreakerBlade",
			"Items.ItemName.ClockworkAssaultRifle", "Items.ItemTooltip.ClockworkAssaultRifle",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Both items are registered, weapon-category and have no magic mana cost.
	assert_int(player.GetMagicManaCost("BreakerBlade")).is_equal(-1)
	assert_int(player.GetMagicManaCost("ClockworkAssaultRifle")).is_equal(-1)
	var original_auto: bool = bool(player.AutoReuseAllItemsForTest)
	player.AutoReuseAllItemsForTest = false
	_select(player, "BreakerBlade")
	assert_int(int(player.SelectedItemCategoryForTest)).is_equal(1)
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Breaker Blade has no autoReuse").is_false()
	_select(player, "ClockworkAssaultRifle")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Clockwork Assault Rifle autoReuse should allow held use").is_true()
	player.AutoReuseAllItemsForTest = original_auto
	await Helper.dispose_world(self, world)

func test_breaker_blade_timing_and_high_health_2_5x_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward: Vector3 = _flat_forward(cam)
	await _clear_combat()

	# Pure vanilla threshold/multiplier: life >= lifeMax * 0.9f -> int(damage * 2.5f).
	assert_int(player.BreakerBladeDamageForTest(70, 1000, 1000)).is_equal(175)
	assert_int(player.BreakerBladeDamageForTest(70, 900, 1000)).is_equal(175)
	assert_int(player.BreakerBladeDamageForTest(70, 899, 1000)).is_equal(70)
	assert_int(player.BreakerBladeDamageForTest(3, 900, 1000)).is_equal(7)
	assert_int(player.BreakerBladeDamageForTest(70, 0, 0)).is_equal(70)

	# Item 426 useTime/useAnimation 35 ticks; melee speed scales both; no autoReuse.
	_select(player, "BreakerBlade")
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("BreakerBlade"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 35.0 / 60.0, "Breaker Blade useTime 35 ticks")
	_close(float(player.LastSwingDuration), 35.0 / 60.0, "Breaker Blade useAnimation 35 ticks")
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).override_failure_message(
		"Feral Claws equip failed").is_true()
	_select(player, "BreakerBlade")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 35.0 / 60.0 / 1.12,
		"Breaker Blade useTime with meleeSpeed 1.12")
	_close(float(player.LastSwingDuration), 35.0 / 60.0 / 1.12,
		"Breaker Blade useAnimation with meleeSpeed 1.12")
	player.ClearEquippedGear()

	# Direct melee hits verify both sides of the 90% life threshold.
	# 70 * 2.5 = 175; DamageVar +/-15% -> 149..201 (or doubled crit -> out of this range
	# only if crit procs; player starts with 0 melee crit so crit cannot proc here).
	var cases := [
		{"name": "full health", "max": 1000, "cur": 1000, "min": 149, "max_dealt": 201},
		{"name": "exactly 90%", "max": 1000, "cur": 900, "min": 149, "max_dealt": 201},
		{"name": "89.9%", "max": 1000, "cur": 899, "min": 59, "max_dealt": 82},
	]
	for entry in cases:
		await _clear_combat()
		player.ClearEquippedGear()
		player.ClearWeaponHitImmunityForTest()
		var dummy = _spawn_dummy(world,
			cam.global_position + forward * 2.4 - Vector3.UP * 0.8,
			int(entry["max"]), int(entry["cur"]))
		assert_object(dummy).is_not_null()
		await get_tree().physics_frame
		await get_tree().physics_frame
		var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
		_select(player, "BreakerBlade")
		player.UseSelectedItem()
		assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
			"Breaker Blade should hit the %s dummy" % str(entry["name"])).is_less(hp_before)
		var dealt := hp_before - int(dummy.Health.CurrentHealth)
		assert_int(dealt).override_failure_message(
			"Breaker Blade %s damage should be in %d..%d with variance, got %d" % [
				str(entry["name"]), int(entry["min"]), int(entry["max_dealt"]), dealt
			]).is_between(int(entry["min"]), int(entry["max_dealt"]))
		await _clear_combat()
	await Helper.dispose_world(self, world)

func test_clockwork_burst_timing_ammo_and_spread_branches() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	var up := _up(cam)
	await _clear_combat()

	# No bullet ammo: the trigger still starts the 12/14 tick Clockwork animation cycle
	# but fires nothing and plays no shot.
	_select_clockwork(player, "", 0)
	player.UseSelectedItem()
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).is_equal(0)
	assert_int(_clockwork_projectiles().size()).is_equal(0)
	_close(float(player.GetUseCooldownForTest()), 24.0 / 60.0, "No-ammo Clockwork cycle 24 ticks")
	_close(float(player.LastSwingDuration), 12.0 / 60.0, "No-ammo Clockwork animation 12 ticks")

	# Initial trigger: shot 1 is base velocity, consumes one ammo, full 24-tick cycle.
	_select_clockwork(player, "MusketBall", 50)
	player.ClockworkSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("MusketBall"))).override_failure_message(
		"Clockwork first shot should consume one Musket Ball").is_equal(49)
	assert_int(int(player.ClockworkAssaultRifleBurstsStarted)).is_equal(1)
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).is_equal(1)
	assert_int(int(player.ClockworkAssaultRifleFollowUpShotsFired)).is_equal(0)
	assert_bool(bool(player.ClockworkAssaultRifleBurstActive)).is_true()
	assert_int(int(player.ClockworkAssaultRifleTicksUntilNextShot)).is_equal(4)
	assert_int(int(player.ClockworkAssaultRifleAnimationTicks)).is_equal(11)
	assert_int(int(player.ClockworkAssaultRifleShotsRemaining)).is_equal(2)
	_close(float(player.GetUseCooldownForTest()), 24.0 / 60.0,
		"Clockwork 12 animation + 14 reuseDelay - 2 overlap = 24 tick cycle")
	_close(float(player.LastSwingDuration), 12.0 / 60.0, "Clockwork useAnimation 12 ticks")

	var base_speed := (CLOCKWORK_SHOOT_SPEED_PX + MUSKET_BALL_SPEED_PX) * 2.0 * PX * TICKS_PER_SECOND
	assert_float(base_speed).is_equal_approx(44.0625, 0.001)
	var first_shots := _clockwork_projectiles()
	assert_int(first_shots.size()).is_equal(1)
	if first_shots.size() == 1:
		var p = first_shots[0]
		assert_int(int(p.ProjectileId)).is_equal(14)
		assert_str(str(p.SpriteName)).is_equal("Projectile_14")
		assert_bool(_is_base_or_crit(int(p.Damage), 24)).override_failure_message(
			"Clockwork + Musket Ball damage should be 17+7=24 or 48, got %d" % int(p.Damage)).is_true()
		assert_float(float(p.Knockback)).is_equal_approx(MUSKET_BALL_KNOCKBACK, 0.02)
		assert_float(p.Velocity.dot(forward)).is_equal_approx(base_speed, 0.02)
		assert_float((p.Velocity - forward * p.Velocity.dot(forward)).length()).is_less(0.01)

	# 3 ticks after the first shot: still only shot 1; no extra ammo consumed.
	player.AdvanceClockworkAssaultRifleForTest(3)
	assert_int(_clockwork_projectiles().size()).is_equal(1)
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(49)
	assert_int(int(player.ClockworkAssaultRifleTicksUntilNextShot)).is_equal(1)
	assert_int(int(player.ClockworkAssaultRifleAnimationTicks)).is_equal(8)

	# Tick 4 -> shot 2 at itemAnimation 7 (<10): *1.05 speed, ammo not consumed.
	player.AdvanceClockworkAssaultRifleForTest(1)
	assert_int(int(player.CountInventoryItem("MusketBall"))).override_failure_message(
		"Clockwork follow-up shots must not consume ammo").is_equal(49)
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).is_equal(2)
	assert_int(int(player.ClockworkAssaultRifleFollowUpShotsFired)).is_equal(1)
	var after_two := _clockwork_projectiles()
	assert_int(after_two.size()).is_equal(2)
	var second = _projectile_by_forward_speed(after_two, forward, base_speed * 1.05)
	assert_object(second).override_failure_message(
		"Clockwork shot 2 should travel at base * 1.05").is_not_null()
	if second != null:
		assert_bool(_is_base_or_crit(int(second.Damage), 24)).is_true()
		assert_float(float(second.Knockback)).is_equal_approx(MUSKET_BALL_KNOCKBACK, 0.02)
		assert_float((second.Velocity - forward * second.Velocity.dot(forward)).length()).is_less(0.01)

	# Tick 8 -> shot 3 at itemAnimation 3 (<5): *1.1 speed, burst ends.
	player.AdvanceClockworkAssaultRifleForTest(3)
	assert_int(_clockwork_projectiles().size()).is_equal(2)
	player.AdvanceClockworkAssaultRifleForTest(1)
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).is_equal(3)
	assert_int(int(player.ClockworkAssaultRifleFollowUpShotsFired)).is_equal(2)
	assert_bool(bool(player.ClockworkAssaultRifleBurstActive)).is_false()
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(49)
	var after_three := _clockwork_projectiles()
	assert_int(after_three.size()).is_equal(3)
	var third = _projectile_by_forward_speed(after_three, forward, base_speed * 1.1)
	assert_object(third).override_failure_message(
		"Clockwork shot 3 should travel at base * 1.1").is_not_null()
	if third != null:
		assert_bool(_is_base_or_crit(int(third.Damage), 24)).is_true()
		assert_float((third.Velocity - forward * third.Velocity.dot(forward)).length()).is_less(0.01)
	assert_int(int(player.SpecialGunVolleysFired)).is_equal(1)
	assert_int(int(player.SpecialGunProjectilesSpawned)).is_equal(3)

	# Vanilla PickAmmo runs again on follow-ups and still needs a bullet: with only one
	# Musket Ball, shot 1 consumes it and the two follow-ups find no ammo and do not fire.
	await _clear_combat()
	_select_clockwork(player, "MusketBall", 1)
	player.ClockworkSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(0)
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).is_equal(1)
	player.AdvanceClockworkAssaultRifleForTest(8)
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).override_failure_message(
		"Follow-up PickAmmo without remaining bullets should not fire").is_equal(1)
	assert_int(_clockwork_projectiles().size()).is_equal(1)

	# Endless Musket Pouch is never consumed and still fires all three shots.
	await _clear_combat()
	_select_clockwork(player, "EndlessMusketPouch", 1)
	player.ClockworkSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	player.AdvanceClockworkAssaultRifleForTest(8)
	assert_int(int(player.CountInventoryItem("EndlessMusketPouch"))).is_equal(1)
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).is_equal(3)
	assert_int(_clockwork_projectiles().size()).is_equal(3)

	# Deterministic max spread rolls: shot 2 uses +-20*0.01 px/tick, shot 3 +-40*0.01.
	await _clear_combat()
	_select_clockwork(player, "MusketBall", 10)
	player.ClockworkSpreadRollOverrideForTest = 40
	player.UseSelectedItem()
	player.AdvanceClockworkAssaultRifleForTest(4)
	var spread_two := _clockwork_projectiles()
	var max_second = _projectile_by_forward_speed(spread_two, forward, base_speed * 1.05)
	assert_object(max_second).is_not_null()
	if max_second != null:
		var per_axis_2 := 20.0 * 0.01 * 2.0 * PX * TICKS_PER_SECOND * 1.05
		assert_float(max_second.Velocity.dot(right)).is_equal_approx(per_axis_2, 0.005)
		assert_float(max_second.Velocity.dot(up)).is_equal_approx(per_axis_2, 0.005)
	player.AdvanceClockworkAssaultRifleForTest(4)
	var spread_three := _clockwork_projectiles()
	var max_third = _projectile_by_forward_speed(spread_three, forward, base_speed * 1.1)
	assert_object(max_third).is_not_null()
	if max_third != null:
		var per_axis_3 := 40.0 * 0.01 * 2.0 * PX * TICKS_PER_SECOND * 1.1
		assert_float(max_third.Velocity.dot(right)).is_equal_approx(per_axis_3, 0.005)
		assert_float(max_third.Velocity.dot(up)).is_equal_approx(per_axis_3, 0.005)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_clockwork_multi_ammo_endless_and_prefix_rounding() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()

	# Silver Bullet: projectile 981, damage 17+9=26, KB 0+3, speed (7.75+4.5)=12.25.
	_select_clockwork(player, "SilverBullet", 10)
	player.ClockworkSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("SilverBullet"))).is_equal(9)
	player.AdvanceClockworkAssaultRifleForTest(8)
	assert_int(int(player.CountInventoryItem("SilverBullet"))).is_equal(9)
	var silver := _clockwork_projectiles()
	assert_int(silver.size()).is_equal(3)
	var silver_base := (CLOCKWORK_SHOOT_SPEED_PX + 4.5) * 2.0 * PX * TICKS_PER_SECOND
	for proj in silver:
		assert_int(int(proj.ProjectileId)).is_equal(981)
		assert_str(str(proj.SpriteName)).is_equal("Projectile_981")
		assert_bool(_is_base_or_crit(int(proj.Damage), 26)).override_failure_message(
			"Silver Bullet damage expected 26 or 52, got %d" % int(proj.Damage)).is_true()
		assert_float(float(proj.Knockback)).is_equal_approx(3.0, 0.02)
	assert_object(_projectile_by_forward_speed(silver, forward, silver_base)).is_not_null()
	assert_object(_projectile_by_forward_speed(silver, forward, silver_base * 1.05)).is_not_null()
	assert_object(_projectile_by_forward_speed(silver, forward, silver_base * 1.1)).is_not_null()

	# Nano Bullet: PickAmmo applies 1.25x to combined damage per shot ((17+10)*1.25 = 33),
	# projectile 285 has extraUpdates 2 (MaxUpdates 3) and ammo is never consumed on follow-ups.
	await _clear_combat()
	_select_clockwork(player, "NanoBullet", 10)
	player.ClockworkSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	player.AdvanceClockworkAssaultRifleForTest(8)
	assert_int(int(player.CountInventoryItem("NanoBullet"))).is_equal(9)
	var nano := _clockwork_projectiles()
	assert_int(nano.size()).is_equal(3)
	var nano_base := (CLOCKWORK_SHOOT_SPEED_PX + 4.6) * 3.0 * PX * TICKS_PER_SECOND
	for proj in nano:
		assert_int(int(proj.ProjectileId)).is_equal(285)
		assert_bool(_is_base_or_crit(int(proj.Damage), 33)).override_failure_message(
			"Clockwork + Nano Bullet damage expected int((17+10)*1.25)=33 or 66, got %d" % int(proj.Damage)).is_true()
	assert_object(_projectile_by_forward_speed(nano, forward, nano_base)).is_not_null()
	assert_object(_projectile_by_forward_speed(nano, forward, nano_base * 1.05)).is_not_null()
	assert_object(_projectile_by_forward_speed(nano, forward, nano_base * 1.1)).is_not_null()

	# Ammo slot priority: one slot consumed on first shot, main inventory untouched; follow-ups
	# still pick the ammo slot bullet because PickAmmo runs again without consuming.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("ClockworkAssaultRifle", 1)
	player.GiveItem("MusketBall", 5)
	player.SetAmmoSlotForTest(0, "SilverBullet", 5, 0)
	assert_bool(player.SelectItemById("ClockworkAssaultRifle")).is_true()
	player.ResetUseCooldownForTest()
	player.ResetClockworkAssaultRifleForTest()
	player.ClockworkSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	player.AdvanceClockworkAssaultRifleForTest(8)
	assert_int(int(player.GetSpecialRangedAmmoSlotAmountForTest(0))).is_equal(4)
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(5)
	var slot_shots := _clockwork_projectiles()
	assert_int(slot_shots.size()).is_equal(3)
	for proj in slot_shots:
		assert_int(int(proj.ProjectileId)).is_equal(981)

	# Rapid prefix (17): useSpeed 0.85, shootSpeed 1.1 (scales weapon shootSpeed 7.75 only;
	# PickAmmo adds unscaled Musket Ball shootSpeed 4.0).
	# Rounded ticks: useAnimation round(12*.85)=10, useTime round(4*.85)=3,
	# reuseDelay round(14*.85)=12 -> cycle 10+12-2=20 ticks.
	# First shot itemAnimation=9 (<10 branch) so it gets *1.05; shot 2 at tick 3 (anim 6) also
	# *1.05; shot 3 at tick 6 (anim 3) gets *1.1.
	await _clear_combat()
	_select_clockwork(player, "MusketBall", 10, 17)
	player.ClockworkSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "Rapid Clockwork cycle 20 ticks")
	_close(float(player.LastSwingDuration), 10.0 / 60.0, "Rapid Clockwork useAnimation 10 ticks")
	assert_int(int(player.ClockworkAssaultRifleTicksUntilNextShot)).is_equal(3)
	assert_int(int(player.ClockworkAssaultRifleAnimationTicks)).is_equal(9)
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(9)
	player.AdvanceClockworkAssaultRifleForTest(3)
	player.AdvanceClockworkAssaultRifleForTest(3)
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).is_equal(3)
	assert_int(int(player.ClockworkAssaultRifleFollowUpShotsFired)).is_equal(2)
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(9)
	var rapid := _clockwork_projectiles()
	assert_int(rapid.size()).is_equal(3)
	var rapid_base := (CLOCKWORK_SHOOT_SPEED_PX * 1.1 + MUSKET_BALL_SPEED_PX) * 2.0 * PX * TICKS_PER_SECOND
	var rapid_105 := 0
	var rapid_110 := 0
	for proj in rapid:
		var fwd_speed := float(proj.Velocity.dot(forward))
		if absf(fwd_speed - rapid_base * 1.05) < 0.02:
			rapid_105 += 1
		elif absf(fwd_speed - rapid_base * 1.1) < 0.02:
			rapid_110 += 1
	assert_int(rapid_105).override_failure_message(
		"Rapid Clockwork shots 1/2 should use the itemAnimation <10 (*1.05) branch").is_equal(2)
	assert_int(rapid_110).override_failure_message(
		"Rapid Clockwork shot 3 should use the itemAnimation <5 (*1.1) branch").is_equal(1)

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_clockwork_real_process_ticker_fires_full_burst() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	_select_clockwork(player, "MusketBall", 10)
	player.ClockworkSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).is_equal(1)
	assert_int(int(player.CountInventoryItem("MusketBall"))).is_equal(9)
	# Player._Process drives the 60 Hz burst ticker in real gameplay; wait enough frames
	# for tick offsets 4 and 8 without calling the manual test driver.
	await get_tree().create_timer(0.40).timeout
	assert_int(int(player.ClockworkAssaultRifleShotsFired)).override_failure_message(
		"Player._Process should fire both Clockwork follow-up shots").is_equal(3)
	assert_int(int(player.ClockworkAssaultRifleFollowUpShotsFired)).is_equal(2)
	assert_int(int(player.CountInventoryItem("MusketBall"))).override_failure_message(
		"Only the first Clockwork shot consumes ammo").is_equal(9)
	assert_bool(bool(player.ClockworkAssaultRifleBurstActive)).is_false()
	assert_int(_clockwork_projectiles().size()).is_equal(3)
	await _clear_combat()
	await Helper.dispose_world(self, world)
