class_name TestHatchetSlimeSharpTears
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 weapon batch:
# - Possessed Hatchet (1122 / Projectile 182): aiStyle 3 boomerang with outbound homing.
# - Slime Gun (2610 / Projectile 406): aiStyle 60 non-damaging Slimed (buff 137) spray.
# - Sharp Tears (4270 / Projectile 756): aiStyle 157 stationary blade line field.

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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearWeaponHitImmunityForTest()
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
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"boomerang_projectile", "slime_gun_projectile", "sharp_tears_projectile",
		"magic_projectile", "magic_hazard", "moon_event_enemy", "dropped_item",
		"sharp_tears_dust", "slimegun_dust", "slimegun_splatter", "slimegun_slimed_vfx"
	]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn weapon test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
	return dummy

func _select_item(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500

func _all_boomerangs(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("boomerang_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			out.append(node)
	return out


func test_possessed_hatchet_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	_select_item(player, "PossessedHatchet")
	player.UseSelectedItem()
	assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
		"Possessed Hatchet useTime 14 ticks").is_equal_approx(14.0 / 60.0, 0.006)
	assert_int(int(player.CountInventoryItem("PossessedHatchet"))).is_equal(1)
	var spawned := _all_boomerangs("PossessedHatchet")
	assert_int(spawned.size()).override_failure_message(
		"Possessed Hatchet should spawn one boomerang").is_equal(1)
	if spawned.size() == 1:
		var proj = spawned[0]
		assert_str(str(proj.SpriteName)).is_equal("Projectile_182")
		assert_int(int(proj.Damage)).is_equal(80)
		assert_float(float(proj.Knockback)).is_equal_approx(5.0, 0.01)
		assert_bool(proj.DoesOutboundHoming).is_true()
		assert_float(float(proj.Velocity.length())).override_failure_message(
			"Possessed Hatchet shootSpeed 12 px/update x extraUpdates 1 -> 45 world/s").is_equal_approx(45.0, 0.05)
		assert_float(float(proj.OutboundTicks)).is_equal_approx(15.0, 0.01)
		assert_float(float(proj.ReturnSpeedWorld)).is_equal_approx(60.0, 0.05)
		assert_float(float(proj.ReturnAccelPerTick)).is_equal_approx(9.0, 0.05)
		assert_float(float(proj.HomingRangeWorld)).is_equal_approx(25.0, 0.01)
		assert_float(float(proj.HomingTargetSpeedWorld)).is_equal_approx(45.0, 0.05)
		assert_float(float(proj.HomingAccelPerTick)).is_equal_approx(1.875, 0.01)
		assert_float(float(proj.HomingStartTicks)).is_equal_approx(5.0, 0.01)
		assert_float(float(proj.HomingExpireTicks)).is_equal_approx(180.0, 0.01)
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_possessed_hatchet_outbound_homing_and_return() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	_select_item(player, "PossessedHatchet")
	player.UseSelectedItem()
	var proj = _all_boomerangs("PossessedHatchet")[0]
	var forward: Vector3 = proj.Velocity.normalized()
	var right: Vector3 = cam.global_basis.x.normalized()
	var dummy = _spawn_dummy(world,
		proj.global_position + forward * 8.0 + right * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	# Homing starts after the first 10 updates (5 60 Hz ticks).
	var saw_homing := false
	var turned := false
	var initial_dir: Vector3 = proj.Velocity.normalized()
	for _i in range(20):
		if not is_instance_valid(proj) or proj.is_queued_for_deletion():
			break
		if bool(proj.HasHomingTarget):
			saw_homing = true
			var to_dummy: Vector3 = dummy.global_position + Vector3.UP * 0.7 - proj.global_position
			if to_dummy.length() > 0.1 and proj.Velocity.normalized().dot(to_dummy.normalized()) > initial_dir.dot(to_dummy.normalized()) + 0.02:
				turned = true
				break
		await get_tree().physics_frame
	assert_bool(saw_homing).override_failure_message(
		"Possessed Hatchet should acquire a visible hostile within 800 px").is_true()
	assert_bool(turned).override_failure_message(
		"Possessed Hatchet velocity should steer toward the homing target").is_true()
	var hp_before := int(dummy.Health.CurrentHealth)
	for _i in range(120):
		if not is_instance_valid(dummy) or int(dummy.Health.CurrentHealth) < hp_before:
			break
		await get_tree().physics_frame
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Possessed Hatchet should hit the homed target").is_less(hp_before)
	await _clear_combat()

	# Without any target, it returns after 30 updates (15 ticks).
	_select_item(player, "PossessedHatchet")
	player.UseSelectedItem()
	var lone = _all_boomerangs("PossessedHatchet")[0]
	var returned_phase := false
	for _i in range(30):
		await get_tree().physics_frame
		if not is_instance_valid(lone) or lone.is_queued_for_deletion():
			break
		if bool(lone.IsReturning):
			returned_phase = true
			break
	assert_bool(returned_phase).override_failure_message(
		"Possessed Hatchet should begin returning when no target is available").is_true()
	for _i in range(120):
		if not is_instance_valid(lone) or lone.is_queued_for_deletion():
			break
		await get_tree().physics_frame
	assert_bool(not is_instance_valid(lone) or lone.is_queued_for_deletion()).override_failure_message(
		"Possessed Hatchet should despawn after returning to the owner").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_slime_gun_dispatch_auto_reuse_and_projectile_lifecycle() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.SlimeGunAi1OverrideForTest = 1.5
	_select_item(player, "SlimeGun")
	assert_int(int(player.CountInventoryItem("SlimeGun"))).is_equal(1)
	player.UseSelectedItem()
	assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
		"Slime Gun useTime 12 ticks").is_equal_approx(12.0 / 60.0, 0.006)
	assert_int(int(player.SlimeGunShotsFiredForTest)).is_equal(1)
	var proj = player.ActiveSlimeGunProjectileForTest()
	assert_object(proj).override_failure_message("Slime Gun should spawn Projectile 406").is_not_null()
	if proj != null:
		proj.set_physics_process(false)
		assert_float(float(proj.VelocityPxPerUpdate.length())).is_equal_approx(8.0, 0.01)
		assert_float(float(proj.VelocityWorldPerSec)).is_equal_approx(45.0, 0.05)
		assert_float(float(proj.Ai1)).is_equal_approx(1.5, 0.01)
		assert_float(float(proj.ScaleValue)).is_equal_approx(1.0, 0.001)
		proj.StepUpdatesForTest(4)
		assert_bool(proj.ContactEnabled).override_failure_message(
			"Slime Gun ai[0] <= 3 should not enable contact yet").is_false()
		proj.StepUpdatesForTest(4)
		assert_bool(proj.ContactEnabled).override_failure_message(
			"Slime Gun should enable contact once ai[0] exceeds 3").is_true()
		assert_float(float(proj.Ai0)).is_greater(4.0)
		proj.StepUpdatesForTest(17)
		assert_bool(proj.VelocityPxPerUpdate.y < -0.05).override_failure_message(
			"Slime Gun should add 0.1 px/update gravity once ai[0] > 30").is_true()
		assert_int(int(proj.DustBurstsSpawned)).is_greater_equal(1)
		proj.StepUpdatesForTest(50)
		assert_bool(proj.Finished).override_failure_message(
			"Slime Gun projectile should splatter when scale reaches 0").is_true()
		assert_int(int(proj.SplatterBurstsSpawned)).is_greater_equal(1)
		assert_bool(player.ActiveSlimeGunProjectileForTest() != null and
			not player.ActiveSlimeGunProjectileForTest().Finished).is_false()
	await _clear_combat()
	# AutoReuse: held use fires again once the 12-tick cooldown is ready.
	player.SlimeGunAi1OverrideForTest = 1.5
	player.ResetUseCooldownForTest()
	_select_item(player, "SlimeGun")
	player.ResetUseCooldownForTest()
	var held_fired := bool(player.ProcessHeldUseForTest())
	assert_bool(held_fired).override_failure_message(
		"Slime Gun autoReuse should fire when held").is_true()
	assert_int(int(player.SlimeGunShotsFiredForTest)).is_greater_equal(2)
	player.UseHeldOverrideForTest = false
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_slime_gun_applies_slimed_without_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.SlimeGunAi1OverrideForTest = 1.5
	_select_item(player, "SlimeGun")
	player.UseSelectedItem()
	var proj = player.ActiveSlimeGunProjectileForTest()
	assert_object(proj).is_not_null()
	if proj != null:
		var aim: Vector3 = proj.VelocityPxPerUpdate.normalized()
		var dummy = _spawn_dummy(world,
			proj.global_position - Vector3.UP * 0.7 + aim * 2.0)
		var hp_before := int(dummy.Health.CurrentHealth)
		for _i in range(12):
			await get_tree().physics_frame
			if bool(dummy.HasDebuff("Slimed")):
				break
		assert_bool(dummy.HasDebuff("Slimed")).override_failure_message(
			"Slime Gun should apply Slimed (buff 137) on contact").is_true()
		assert_float(float(dummy.GetDebuffRemaining("Slimed"))).override_failure_message(
			"Slimed duration should be 180 ticks (3s)").is_between(2.8, 3.0)
		assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
			"Slime Gun deals zero damage").is_equal(hp_before)
		dummy.AdvanceDebuffsForTest(0.35)
		assert_int(int(dummy.StatusVfxPulses)).override_failure_message(
			"Slimed should emit blue slime-drip status VFX").is_greater_equal(1)
		assert_bool(not is_instance_valid(proj) or proj.is_queued_for_deletion() or bool(proj.Finished)).is_true()
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_sharp_tears_vanilla_stats_and_mana_gate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	player.SharpTearsScaleOverrideForTest = 1.0
	assert_int(int(player.GetMagicManaCost("SharpTears"))).is_equal(20)
	_select_item(player, "SharpTears")
	player.UseSelectedItem()
	assert_int(int(player.Mana)).override_failure_message(
		"Sharp Tears should consume 20 mana").is_equal(480)
	assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
		"Sharp Tears useTime 11 ticks").is_equal_approx(11.0 / 60.0, 0.006)
	assert_int(int(player.SharpTearsCastsForTest)).is_equal(1)
	var spawned := get_tree().get_nodes_in_group("sharp_tears_projectile")
	assert_int(spawned.size()).override_failure_message(
		"Sharp Tears should spawn Projectile 756").is_equal(1)
	if spawned.size() == 1:
		var proj = spawned[0]
		proj.set_physics_process(false)
		assert_int(int(proj.ProjectileId)).is_equal(756)
		assert_int(int(proj.Damage)).is_equal(40)
		assert_float(float(proj.Knockback)).is_equal_approx(1.0, 0.01)
		assert_int(int(proj.RemainingPenetrate)).is_equal(4)
		assert_float(float(proj.Ai1Scale)).is_equal_approx(1.0, 0.001)
		assert_bool(int(proj.Frame) >= 0 and int(proj.Frame) < 6).is_true()
		var forward: Vector3 = -cam.global_basis.z.normalized()
		assert_float(float(proj.AimDirection.dot(forward))).is_greater(0.7)
		assert_float(proj.BasePosition.distance_to(player.global_position)).is_less(3.0)
	# Insufficient mana must not spawn or consume mana.
	await _clear_combat()
	_select_item(player, "SharpTears")
	player.Mana = 19
	player.UseSelectedItem()
	assert_int(int(player.Mana)).is_equal(19)
	assert_int(int(player.SharpTearsCastsForTest)).is_equal(1)
	assert_int(get_tree().get_nodes_in_group("sharp_tears_projectile").size()).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_sharp_tears_ramp_fade_line_pierce_and_immunity() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.SharpTearsScaleOverrideForTest = 1.0
	_select_item(player, "SharpTears")
	player.UseSelectedItem()
	var proj = get_tree().get_nodes_in_group("sharp_tears_projectile")[0]
	proj.set_physics_process(false)
	# Ramp in: 10 ticks reaches full opacity/scale (200*scale px long).
	for _i in range(10):
		proj.StepTicksForTest(1)
	assert_float(float(proj.Opacity)).is_equal_approx(1.0, 0.02)
	assert_float(float(proj.CurrentScale)).is_equal_approx(1.0, 0.02)
	assert_float(float(proj.LineLengthWorld)).is_equal_approx(200.0 * 0.5 / 16.0, 0.02)
	assert_bool(bool(proj.SoundPlayed)).override_failure_message(
		"Sharp Tears activation should play Item60").is_true()
	assert_int(int(proj.DustBurstsSpawned)).is_greater_equal(2)

	var origin: Vector3 = proj.BasePosition
	var dir: Vector3 = proj.AimDirection.normalized()
	var dummy = _spawn_dummy(world, origin + dir * 2.0 - Vector3.UP * 0.7)
	var hp_before := int(dummy.Health.CurrentHealth)
	proj.StepTicksForTest(1)
	var hp_after_first := int(dummy.Health.CurrentHealth)
	var first_damage := hp_before - hp_after_first
	# 40 base with vanilla +-15% Main.DamageVar is 34..46; crit doubles to 68..92.
	assert_bool((first_damage >= 34 and first_damage <= 46) or
		(first_damage >= 68 and first_damage <= 92)).override_failure_message(
		"Sharp Tears should deal 40 +-15%% (or crit) magic damage, got %d" % first_damage).is_true()
	assert_int(int(proj.HitsRegistered)).is_equal(1)
	assert_int(int(proj.RemainingPenetrate)).is_equal(3)
	# 25-tick local immunity blocks repeated hits.
	proj.StepTicksForTest(10)
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Local NPC immunity should block hits for 25 ticks").is_equal(hp_after_first)
	assert_int(int(proj.LocalImmunityHits)).is_greater_equal(1)
	# At tick 25+ the same target can be hit again while penetrate remains.
	proj.StepTicksForTest(15)
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Local immunity expires after 25 ticks, allowing a second hit").is_less(hp_after_first)
	assert_int(int(proj.RemainingPenetrate)).is_equal(2)
	dummy.queue_free()
	await _clear_combat()

	# Fresh projectile: line length penetrates at most 4 unique targets.
	_select_item(player, "SharpTears")
	player.SharpTearsScaleOverrideForTest = 1.0
	player.UseSelectedItem()
	var proj2 = get_tree().get_nodes_in_group("sharp_tears_projectile")[0]
	proj2.set_physics_process(false)
	proj2.StepTicksForTest(10)
	var origin2: Vector3 = proj2.BasePosition
	var dir2: Vector3 = proj2.AimDirection.normalized()
	var dummy_ids: Array = []
	for distance in [1.0, 2.0, 3.0, 4.0, 5.0]:
		var d = _spawn_dummy(world, origin2 + dir2 * distance - Vector3.UP * 0.7)
		dummy_ids.append([d, int(d.Health.CurrentHealth)])
	await get_tree().physics_frame
	proj2.StepTicksForTest(1)
	var damaged := 0
	var untouched := 0
	for entry in dummy_ids:
		var d = entry[0]
		if int(d.Health.CurrentHealth) < int(entry[1]):
			damaged += 1
		else:
			untouched += 1
	assert_int(damaged).override_failure_message(
		"Sharp Tears penetrate 4 should damage exactly 4 targets").is_equal(4)
	assert_int(untouched).is_equal(1)
	assert_int(int(proj2.HitsRegistered)).is_equal(4)
	assert_int(int(proj2.RemainingPenetrate)).is_equal(0)
	for entry in dummy_ids:
		if is_instance_valid(entry[0]):
			entry[0].queue_free()
	await _clear_combat()

	# Fade out from tick 30 and kill at ai[0] 35 (36th update).
	_select_item(player, "SharpTears")
	player.SharpTearsScaleOverrideForTest = 1.0
	player.UseSelectedItem()
	var proj3 = get_tree().get_nodes_in_group("sharp_tears_projectile")[0]
	proj3.set_physics_process(false)
	proj3.StepTicksForTest(30)
	var opacity_at_30 := float(proj3.Opacity)
	proj3.StepTicksForTest(5)
	assert_float(float(proj3.Opacity)).override_failure_message(
		"Sharp Tears should fade out from tick 30 by 0.2/tick").is_less(opacity_at_30)
	assert_bool(bool(proj3.Finished)).is_false()
	proj3.StepTicksForTest(1)
	assert_bool(bool(proj3.Finished)).override_failure_message(
		"Sharp Tears should finish at ai[0] >= 35").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
