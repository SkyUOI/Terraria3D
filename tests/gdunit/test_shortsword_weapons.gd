class_name TestShortswordWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 metal shortswords (Item.cs SetDefaults1(6) + per-item overrides):
# useStyle 13, noMelee, autoReuse false, shoot Projectile 938-945, shootSpeed 2.1,
# useTime == useAnimation:
#   Copper 3507/938: 13 ticks, damage 5, KB 4, scale 0.8
#   Tin 3501/939: 12 ticks, damage 7, KB 4, scale 0.85
#   Iron 6/940: 12 ticks, damage 8, KB 4, scale 1
#   Lead 3495/941: 12 ticks, damage 9, KB 4, scale 0.925
#   Silver 3513/942: 12 ticks, damage 9, KB 4, scale 0.95
#   Tungsten 3489/943: 11 ticks, damage 10, KB 4, scale 0.95
#   Gold 3519/944: 11 ticks, damage 12, KB 5, scale 0.95
#   Platinum 3483/945: 10 ticks, damage 13, KB 5, scale 0.975
# Projectile DefaultToShortsword + AI_161_RapierStabs: 18x18, penetrate -1,
# extraUpdates 1 (16 updates = 8 ticks), center = MountedCenter + velocity*(ai0-1),
# opacity = lerp(0..7)*(lerp 16..12), hit line center..center+velocity*6 width 10.

const CASES := [
	["CopperShortsword", 3507, 938, 13, 5, 4.0, 0.8],
	["TinShortsword", 3501, 939, 12, 7, 4.0, 0.85],
	["IronShortsword", 6, 940, 12, 8, 4.0, 1.0],
	["LeadShortsword", 3495, 941, 12, 9, 4.0, 0.925],
	["SilverShortsword", 3513, 942, 12, 9, 4.0, 0.95],
	["TungstenShortsword", 3489, 943, 11, 10, 4.0, 0.95],
	["GoldShortsword", 3519, 944, 11, 12, 5.0, 0.95],
	["PlatinumShortsword", 3483, 945, 10, 13, 5.0, 0.975],
]

const PX_WORLD := 0.5 / 16.0
const SHOOT_SPEED_PX := 2.1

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
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetShortswordWeaponsForTest()
	player.ClearWeaponHitImmunityForTest()
	player.MagmaStoneDirectRollOverrideForTest = -1
	player.MagmaStoneProjectileRollOverrideForTest = -1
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
	for group_name in ["shortsword_stab", "moon_event_enemy", "enemy", "dropped_item"]:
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
	player.ResetShortswordWeaponsForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn shortsword dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _stabs() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("shortsword_stab"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func test_shortsword_catalog_timings_assets_and_dispatch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	for case in CASES:
		var item_id := str(case[0])
		var item_id_number := int(case[1])
		var projectile_id := int(case[2])
		var use_ticks := int(case[3])
		var expected_damage := int(case[4])
		var expected_kb := float(case[5])
		var expected_scale := float(case[6])
		var icon_path := "res://resources/images/Item_%d.png" % item_id_number
		assert_bool(ResourceLoader.exists(icon_path)).override_failure_message(
			"Missing icon " + icon_path).is_true()
		var path := "res://resources/images/Projectile_%d.png" % projectile_id
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).override_failure_message(path + " width").is_equal(32)
		assert_int(tex.get_height()).override_failure_message(path + " height").is_equal(32)

		_select(player, item_id)
		assert_bool(bool(player.SelectedItemIsMeleeWeapon)).override_failure_message(
			item_id + " should classify as melee").is_true()
		assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
			item_id + " autoReuse false must not autoswing without glove").is_false()
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(1)
		_close(float(player.GetUseCooldownForTest()), float(use_ticks) / 60.0,
			"%s useTime %d ticks" % [item_id, use_ticks])
		_close(float(player.LastSwingDuration), float(use_ticks) / 60.0,
			"%s useAnimation %d ticks" % [item_id, use_ticks])
		assert_int(int(player.ShortswordStabsSpawnedForTest)).override_failure_message(
			item_id + " should spawn one stab").is_equal(1)
		var stabs := _stabs()
		assert_int(stabs.size()).override_failure_message(
			item_id + " active shortsword_stab count").is_equal(1)
		if stabs.size() != 1:
			await _clear_combat()
			continue
		var stab = stabs[0]
		stab.set_physics_process(false)
		assert_int(int(stab.ProjectileId)).override_failure_message(
			item_id + " projectile id").is_equal(projectile_id)
		assert_str(str(stab.SourceItemId)).is_equal(item_id)
		assert_int(int(stab.Damage)).override_failure_message(
			item_id + " base damage %d" % expected_damage).is_equal(expected_damage)
		_close(float(stab.Knockback), expected_kb, item_id + " knockback")
		_close(float(stab.ItemScale), expected_scale, item_id + " item scale")
		_close(float(stab.VelocityPxPerUpdate), SHOOT_SPEED_PX,
			item_id + " shootSpeed 2.1")
		_close(float(stab.VelocityWorldPerUpdate), SHOOT_SPEED_PX * PX_WORLD,
			item_id + " velocity world/update")
		assert_int(int(stab.WidthPx)).is_equal(18)
		assert_int(int(stab.HeightPx)).is_equal(18)
		assert_int(int(stab.ExtraUpdates)).is_equal(1)
		assert_int(int(stab.DeathUpdate)).is_equal(16)
		assert_int(int(stab.DurationTicks)).is_equal(8)
		_close(float(stab.HitLineUpdates), 6.0, "hit line velocity * 6")
		_close(float(stab.HitLineWidthPx), 10.0, "hit line width 10 scale")
		assert_bool(stab.Finished).is_false()
		await _clear_combat()

	# Feral Claws: autoReuseGlove enables held use, +12% melee speed scales
	# useTime/useAnimation and divides melee shootSpeed by 1.12 (ItemCheck_Shoot).
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "CopperShortsword")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Feral Claws autoReuseGlove should allow held shortsword use").is_true()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 13.0 / 60.0 / 1.12,
		"CopperShortsword cooldown with melee speed")
	_close(float(player.LastSwingDuration), 13.0 / 60.0 / 1.12,
		"CopperShortsword swing with melee speed")
	var feral_stabs := _stabs()
	assert_int(feral_stabs.size()).is_equal(1)
	if feral_stabs.size() == 1:
		var feral_stab = feral_stabs[0]
		feral_stab.set_physics_process(false)
		_close(float(feral_stab.VelocityPxPerUpdate), SHOOT_SPEED_PX / 1.12,
			"melee shootSpeed divided by player meleeSpeed")
		_close(float(feral_stab.Knockback), 4.0, "Feral Claws does not double KB")
	await _clear_combat()

	# Fire Gauntlet kbGlove doubles shortsword melee knockback and still scales speed.
	player.ClearEquippedGear()
	player.GiveItem("FireGauntlet", 1)
	assert_bool(player.EquipAccessory("FireGauntlet")).is_true()
	_select(player, "GoldShortsword")
	player.UseSelectedItem()
	var gauntlet_stabs := _stabs()
	assert_int(gauntlet_stabs.size()).is_equal(1)
	if gauntlet_stabs.size() == 1:
		var gauntlet_stab = gauntlet_stabs[0]
		gauntlet_stab.set_physics_process(false)
		_close(float(gauntlet_stab.Knockback), 10.0, "kbGlove doubles Gold Shortsword KB 5")
		_close(float(gauntlet_stab.VelocityPxPerUpdate), SHOOT_SPEED_PX / 1.12,
			"Fire Gauntlet melee speed velocity scaling")
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_shortsword_ai161_updates_opacity_center_and_finish() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# No direct melee: a close enemy behind the player is not damaged by UseSelectedItem.
	var behind = _spawn_dummy(world, player.global_position + Vector3(0.0, 0.0, 1.2))
	_select(player, "CopperShortsword")
	player.UseSelectedItem()
	assert_int(int(behind.Health.CurrentHealth)).override_failure_message(
		"Shortsword noMelee must not perform the generic direct-melee sphere cast").is_equal(500000)
	var stabs := _stabs()
	assert_int(stabs.size()).is_equal(1)
	if stabs.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var stab = stabs[0]
	stab.set_physics_process(false)
	var origin: Vector3 = player.global_position + Vector3.UP * 0.95
	var forward := Vector3.FORWARD
	var step_world := SHOOT_SPEED_PX * PX_WORLD
	assert_int(int(stab.ElapsedUpdates)).is_equal(0)
	assert_bool(stab.CurrentCenter.distance_to(origin) < 0.002).is_true()
	assert_bool(stab.CurrentLineEnd.distance_to(origin + forward * step_world * 6.0) < 0.002).is_true()

	# Opacity ramp: lerp(0..7)*lerp(16..12) at updates 1..16.
	_close(float(stab.OpacityForAiUpdate(1.0)), 1.0 / 7.0, "opacity ai0=1", 0.0001)
	_close(float(stab.OpacityForAiUpdate(7.0)), 1.0, "opacity ai0=7", 0.0001)
	_close(float(stab.OpacityForAiUpdate(12.0)), 1.0, "opacity ai0=12", 0.0001)
	_close(float(stab.OpacityForAiUpdate(15.0)), 0.25, "opacity ai0=15", 0.0001)
	_close(float(stab.OpacityForAiUpdate(16.0)), 0.0, "opacity ai0=16", 0.0001)

	# One 60 Hz tick = two projectile updates (extraUpdates 1): ai0 1 then 2.
	stab.StepTicksForTest(1)
	assert_int(int(stab.ElapsedUpdates)).is_equal(2)
	assert_int(int(stab.ElapsedTicks)).is_equal(1)
	_close(float(stab.CurrentOpacity), 2.0 / 7.0, "opacity after tick 1", 0.001)
	assert_bool(stab.CurrentCenter.distance_to(origin + forward * step_world) < 0.002
		).override_failure_message(
		"center = MountedCenter + velocity*(ai0-1) at ai0=2").is_true()
	# Vanilla center progression at ai0=15 is 14 updates of travel.
	assert_bool(stab.GetCenterForAiUpdateForTest(15).distance_to(
		origin + forward * step_world * 14.0) < 0.002).is_true()
	stab.StepTicksForTest(6)
	assert_int(int(stab.ElapsedUpdates)).is_equal(14)
	assert_int(int(stab.ElapsedTicks)).is_equal(7)
	assert_bool(stab.Finished).is_false()
	assert_bool(stab.CurrentCenter.distance_to(origin + forward * step_world * 13.0) < 0.002).is_true()
	_close(float(stab.CurrentOpacity), 0.5, "opacity at ai0=14", 0.001)
	# Tick 8 reaches ai0=16 and dies before a 16th damage check.
	stab.StepTicksForTest(1)
	assert_bool(stab.Finished).override_failure_message(
		"shortsword stab should finish after 16 updates = 8 ticks").is_true()
	assert_int(int(stab.ElapsedUpdates)).is_equal(16)
	await _clear_combat()

	# Feral Claws divides velocity by meleeSpeed (2.1 / 1.12) while fixed 8-tick life.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "CopperShortsword")
	player.UseSelectedItem()
	var feral_stabs := _stabs()
	assert_int(feral_stabs.size()).is_equal(1)
	if feral_stabs.size() == 1:
		var feral_stab = feral_stabs[0]
		feral_stab.set_physics_process(false)
		feral_stab.StepTicksForTest(1)
		var scaled_step := SHOOT_SPEED_PX / 1.12 * PX_WORLD
		assert_bool(feral_stab.CurrentCenter.distance_to(origin + forward * scaled_step) < 0.002
			).override_failure_message("melee speed should divide shortsword stab velocity").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_shortsword_stab_hits_pierces_direction_and_magma_stone() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Forward hit at 1.2 units; vanilla hit line + center progression reaches it.
	var forward_dummy = _spawn_dummy(world, player.global_position + Vector3.FORWARD * 1.2)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "CopperShortsword")
	player.UseSelectedItem()
	var stabs := _stabs()
	assert_int(stabs.size()).is_equal(1)
	if stabs.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var stab = stabs[0]
	stab.set_physics_process(false)
	stab.StepTicksForTest(8)
	assert_int(int(stab.HitsRegistered)).is_equal(1)
	assert_str(str(stab.LastHitTypeId)).is_equal(str(forward_dummy.TypeId))
	var dealt := 500000 - int(forward_dummy.Health.CurrentHealth)
	assert_bool(dealt >= 4 and dealt <= 6).override_failure_message(
		"CopperShortsword base damage should be ~5, got %d" % dealt).is_true()
	await _clear_combat()

	# Piercing: one stab hits three aligned targets and misses a far target.
	var dummies: Array = []
	for dist in [0.8, 1.05, 1.3]:
		dummies.append(_spawn_dummy(world, player.global_position + Vector3.FORWARD * float(dist)))
	var far_dummy = _spawn_dummy(world, player.global_position + Vector3.FORWARD * 2.5)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "IronShortsword")
	player.UseSelectedItem()
	var pierce_stabs := _stabs()
	assert_int(pierce_stabs.size()).is_equal(1)
	if pierce_stabs.size() == 1:
		var pierce_stab = pierce_stabs[0]
		pierce_stab.set_physics_process(false)
		pierce_stab.StepTicksForTest(8)
		assert_int(int(pierce_stab.HitsRegistered)).override_failure_message(
			"shortsword penetrate -1 should hit all three aligned targets").is_equal(3)
		for d in dummies:
			assert_bool(int(d.Health.CurrentHealth) < 500000).override_failure_message(
				"Each aligned target should take stab damage").is_true()
		assert_int(int(far_dummy.Health.CurrentHealth)).override_failure_message(
			"Far target at 2.5 units is outside the stab reach").is_equal(500000)
	await _clear_combat()

	# Aim direction: Right aim hits right, left target stays untouched.
	player.AimOverrideForTest = Vector3.RIGHT
	var right_dummy = _spawn_dummy(world, player.global_position + Vector3.RIGHT * 1.1)
	var left_dummy = _spawn_dummy(world, player.global_position + Vector3.LEFT * 1.1)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "TinShortsword")
	player.UseSelectedItem()
	var right_stabs := _stabs()
	assert_int(right_stabs.size()).is_equal(1)
	if right_stabs.size() == 1:
		var right_stab = right_stabs[0]
		right_stab.set_physics_process(false)
		right_stab.StepTicksForTest(8)
		assert_bool(int(right_dummy.Health.CurrentHealth) < 500000).is_true()
		assert_int(int(left_dummy.Health.CurrentHealth)).override_failure_message(
			"Stab must only hit along the aimed direction").is_equal(500000)
	player.AimOverrideForTest = Vector3.FORWARD
	await _clear_combat()

	# Fire Gauntlet magmaStone projectile branch: Next(7)==0 => 6s Hellfire.
	player.ClearEquippedGear()
	player.GiveItem("FireGauntlet", 1)
	assert_bool(player.EquipAccessory("FireGauntlet")).is_true()
	player.MagmaStoneProjectileRollOverrideForTest = 0
	player.ResetMeleeGloveTestState()
	player.MagmaStoneProjectileRollOverrideForTest = 0
	var burn_dummy = _spawn_dummy(world, player.global_position + Vector3.FORWARD * 1.1)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "PlatinumShortsword")
	player.UseSelectedItem()
	var burn_stabs := _stabs()
	assert_int(burn_stabs.size()).is_equal(1)
	if burn_stabs.size() == 1:
		var burn_stab = burn_stabs[0]
		burn_stab.set_physics_process(false)
		burn_stab.StepTicksForTest(8)
		assert_bool(burn_dummy.HasDebuff("OnFire3")).override_failure_message(
			"shortsword projectile hit should apply Fire Gauntlet Hellfire").is_true()
		_close(float(burn_dummy.GetDebuffRemaining("OnFire3")), 6.0,
			"projectile magmaStone roll 0 duration", 0.05)
	await _clear_combat()
	await Helper.dispose_world(self, world)
