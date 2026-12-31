class_name TestClassicNightsEdgeExcaliburSwords
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2:
# - Excalibur 368: useAnimation/useTime 20, autoReuse, noMelee, shootsEveryUse:
#   Projectile 982 aiStyle190 (gold crescent, ai1=itemAnimationMax, scale 1..1.6,
#   penetrate 3, local -1), damage 72, KB 4.5.
# - Night's Edge 273: useAnimation/useTime 25, autoReuse, noMelee, shootsEveryUse:
#   two Projectile 972 aiStyle190 slashes (damage 40, KB 4.5, penetrate 2, local -1):
#   first ai1=itemAnimationMax spin +-1; second ai1=30, ai0=+-0.1, 45px forward
#   offset ramp (ticks 10..25) and +0.4 scale ramp.
# - Classic broadswords: IronBroadsword 20/20, WoodenSword 20/20, Cutlass 16/16,
#   CopperBroadsword 20/21, SilverBroadsword 20/20, GoldBroadsword 18/18.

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
	player.ResetClassicSwordWeaponsForTest()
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
	for group_name in ["true_sword_slash", "moon_event_enemy", "enemy", "dropped_item"]:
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

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn classic sword dummy").is_not_null()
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

func _group_for_projectile(group_name: String, projectile_id: int) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and int(node.ProjectileId) == projectile_id:
			out.append(node)
	return out

func test_excalibur_classic_gold_slash_and_penetrate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z
	for entry in [[972, 170, 680], [982, 170, 680]]:
		var path := "res://resources/images/Projectile_%d.png" % int(entry[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(entry[1]))
		assert_int(tex.get_height()).is_equal(int(entry[2]))
	await _clear_combat()

	_select(player, "Excalibur")
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("Excalibur"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "Excalibur useTime 20 ticks")
	_close(float(player.LastSwingDuration), 20.0 / 60.0, "Excalibur useAnimation 20 ticks")
	assert_int(int(player.ExcaliburSlashesSpawnedForTest)).is_equal(1)
	assert_int(int(player.NightsEdgeSlashesSpawnedForTest)).is_equal(0)
	var slashes := _group_for_projectile("true_sword_slash", 982)
	assert_int(slashes.size()).is_equal(1)
	var slash = slashes[0] if slashes.size() == 1 else null
	assert_object(slash).is_not_null()
	if slash == null:
		await Helper.dispose_world(self, world)
		return
	slash.set_physics_process(false)
	assert_int(int(slash.Damage)).is_equal(72)
	_close(float(slash.Knockback), 4.5, "Excalibur KB 4.5")
	assert_int(int(slash.MaxTargets)).is_equal(3)
	assert_int(int(slash.VisualLayerCount)).is_equal(7)
	_close(float(slash.DurationSeconds), 20.0 / 60.0, "Excalibur 982 ai1 20 ticks")
	assert_bool(int(slash.SpinDirection) == 1 or int(slash.SpinDirection) == -1).is_true()
	await _clear_combat()

	# Excalibur 982 penetrates up to 3 targets in one spin.
	var ring: Array = []
	for i in range(4):
		var angle := float(i) * TAU / 4.0
		ring.append(_spawn_dummy(world,
			player.global_position + Vector3(cos(angle), 0.0, sin(angle)) * 2.2))
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "Excalibur")
	player.UseSelectedItem()
	var ring_slashes := _group_for_projectile("true_sword_slash", 982)
	var ring_slash = ring_slashes[0] if ring_slashes.size() == 1 else null
	var captured_hits := 0
	for _i in range(28):
		await get_tree().physics_frame
		if is_instance_valid(ring_slash):
			captured_hits = int(ring_slash.HitsRegistered)
	assert_int(captured_hits).override_failure_message(
		"Excalibur 982 penetrate 3 should cap at 3 targets").is_equal(3)
	var damaged := 0
	for d in ring:
		if is_instance_valid(d) and int(d.Health.CurrentHealth) < 500000:
			damaged += 1
	assert_int(damaged).is_equal(3)
	await _clear_combat()

	# Feral Claws scales Excalibur cooldown, swing and 982 ai1 duration.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "Excalibur")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0 / 1.12, "Excalibur cooldown with melee speed")
	_close(float(player.LastSwingDuration), 20.0 / 60.0 / 1.12, "Excalibur swing with melee speed")
	var fast_slashes := _group_for_projectile("true_sword_slash", 982)
	if fast_slashes.size() == 1:
		_close(float(fast_slashes[0].DurationSeconds), 20.0 / 60.0 / 1.12,
			"Excalibur 982 duration scales with melee speed")
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_nights_edge_double_972_slashes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	_select(player, "NightsEdge")
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("NightsEdge"))).is_equal(1)
	_close(float(player.GetUseCooldownForTest()), 25.0 / 60.0, "Night's Edge useTime 25 ticks")
	_close(float(player.LastSwingDuration), 25.0 / 60.0, "Night's Edge useAnimation 25 ticks")
	assert_int(int(player.NightsEdgeSlashesSpawnedForTest)).is_equal(2)
	assert_int(int(player.ExcaliburSlashesSpawnedForTest)).is_equal(0)
	var slashes := _group_for_projectile("true_sword_slash", 972)
	assert_int(slashes.size()).is_equal(2)
	if slashes.size() != 2:
		await Helper.dispose_world(self, world)
		return
	var first = null
	var second = null
	for s in slashes:
		s.set_physics_process(false)
		if absf(float(s.DurationSeconds) - 25.0 / 60.0) < 0.002:
			first = s
		elif absf(float(s.DurationSeconds) - 0.5) < 0.002:
			second = s
	assert_object(first).is_not_null()
	assert_object(second).is_not_null()
	if first == null or second == null:
		await Helper.dispose_world(self, world)
		return
	for slash in [first, second]:
		assert_int(int(slash.Damage)).is_equal(40)
		_close(float(slash.Knockback), 4.5, "Night's Edge KB 4.5")
		assert_int(int(slash.MaxTargets)).is_equal(2)
		assert_int(int(slash.VisualLayerCount)).is_equal(5)
		assert_int(int(slash.ProjectileId)).is_equal(972)
	assert_int(int(first.SpinDirection)).is_equal(int(second.SpinDirection))
	_close(float(first.SpinTurns), 1.0, "Night's Edge first 972 full spin")
	_close(float(first.StartAngleOffsetRadians), PI, "Night's Edge first 972 start angle", 0.001)
	_close(float(first.ForwardOffsetPx), 0.0, "Night's Edge first 972 no forward offset")
	_close(float(second.SpinTurns), 0.1, "Night's Edge second 972 ai0 0.1 spin")
	_close(float(second.StartAngleOffsetRadians), 0.1 * PI, "Night's Edge second 972 start angle", 0.001)
	_close(float(second.ForwardOffsetPx), 45.0, "Night's Edge second 972 45 px forward offset")
	_close(float(second.ForwardOffsetScaleBonus), 0.4, "Night's Edge second 972 +0.4 scale ramp")

	# AI_190 forward offset/scale ramp on the second 972 (duration 30 ticks).
	second.SetProgressForShowcase(0.8)
	var num7: float = (24.0 - 10.0) / (25.0 - 10.0)
	_close(float(second.CurrentForwardOffset), 45.0 * (0.5 / 16.0) * num7,
		"Night's Edge second 972 forward offset at tick 24", 0.01)
	_close(float(second.CurrentScale), 1.0 + 0.8 * 0.2 + 0.4 * num7,
		"Night's Edge second 972 scale ramp at tick 24", 0.01)
	await _clear_combat()

	# Both 972 slashes damage a dummy in front; penetrate 2 caps at two targets.
	var dummy = _spawn_dummy(world, player.global_position + forward_of(player) * 2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "NightsEdge")
	player.UseSelectedItem()
	for _i in range(36):
		await get_tree().physics_frame
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Night's Edge slashes should hit dummy").is_less(500000)
	var dealt := 500000 - int(dummy.Health.CurrentHealth)
	assert_bool(dealt >= 60 and dealt <= 110).override_failure_message(
		"Both Night's Edge 972 slashes should hit for ~40 each, got %d" % dealt).is_true()
	await _clear_combat()

	# Feral Claws scales cooldown/swing/first ai1; second 972 ai1 stays 30 ticks.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "NightsEdge")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 25.0 / 60.0 / 1.12, "Night's Edge cooldown with melee speed")
	_close(float(player.LastSwingDuration), 25.0 / 60.0 / 1.12, "Night's Edge swing with melee speed")
	var fast_slashes := _group_for_projectile("true_sword_slash", 972)
	if fast_slashes.size() == 2:
		var short_dur := 0.0
		var long_dur := 0.0
		for s in fast_slashes:
			var d := float(s.DurationSeconds)
			if d < 0.45:
				short_dur = d
			else:
				long_dur = d
		_close(short_dur, 25.0 / 60.0 / 1.12, "Night's Edge first 972 scales with melee speed")
		_close(long_dur, 0.5, "Night's Edge second 972 ai1 30 ticks fixed")
	await _clear_combat()
	await Helper.dispose_world(self, world)

func forward_of(player: CharacterBody3D) -> Vector3:
	var cam: Camera3D = get_tree().root.get_camera_3d()
	var fwd: Vector3 = -cam.global_basis.z
	fwd.y = 0.0
	return fwd.normalized()

func test_classic_broadsword_timings_and_direct_hit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z
	await _clear_combat()
	var cases := {
		"IronBroadsword": [20.0, 20.0, 12],
		"WoodenSword": [20.0, 20.0, 7],
		"Cutlass": [16.0, 16.0, 53],
		"CopperBroadsword": [20.0, 21.0, 9],
		"SilverBroadsword": [20.0, 20.0, 14],
		"GoldBroadsword": [18.0, 18.0, 15],
	}
	for item_id in cases.keys():
		_select(player, str(item_id))
		player.UseSelectedItem()
		var expected: Array = cases[item_id]
		_close(float(player.GetUseCooldownForTest()), float(expected[0]) / 60.0,
			"%s useTime %d ticks" % [item_id, int(expected[0])])
		_close(float(player.LastSwingDuration), float(expected[1]) / 60.0,
			"%s useAnimation %d ticks" % [item_id, int(expected[1])])
		assert_int(int(player.CountInventoryItem(str(item_id)))).is_equal(1)
		assert_int(int(player.ComputeMeleeDamageForTest(int(expected[2])))).is_equal(int(expected[2]))
		await _clear_combat()

	# Direct melee still hits and uses item damage (IronBroadsword 12).
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.4 - Vector3.UP * 0.8)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "IronBroadsword")
	player.UseSelectedItem()
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"IronBroadsword should damage dummy").is_less(500000)
	var dealt := 500000 - int(dummy.Health.CurrentHealth)
	assert_bool(dealt >= 10 and dealt <= 15).override_failure_message(
		"IronBroadsword base damage should be ~12 (+-variance), got %d" % dealt).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
