class_name TestMagicChainWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 aiStyle 4 chain magic weapons:
# - Nettle Burst (788): Projectile root 150 (50% ->151 on first update), alternating
#   150/151 segments, final 152 when a 151 reaches ai1>=10, 4-tick cadence, 75/3 alpha.
# - Crystal Vile Shard (3051): Projectile 494 chain, 8-9 segments with final 493 at
#   ai1 7+rand(0..1), 1.25x damage/knockback, 3-tick cadence, 100/4 alpha.

const STEP_WORLD := 1.0
const PX_WORLD := 0.5 / 16.0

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
		"magic_projectile", "magic_chain_projectile", "magic_chain_dust",
		"magic_hazard", "vanilla_dust", "moon_event_enemy", "dropped_item"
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

func _single_chain(item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			return node
	return null

func _assert_close(actual: float, expected: float, message: String, eps: float = 0.001) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f got %.4f" % [message, expected, actual]).is_true()

func _assert_pos(actual: Vector3, expected: Vector3, message: String) -> void:
	assert_bool(actual.distance_to(expected) <= 0.002).override_failure_message(
		"%s: expected %s got %s" % [message, expected, actual]).is_true()


func test_chain_assets_dispatch_and_vanilla_stats() -> void:
	for sprite_id in [150, 151, 152, 493, 494]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied chain projectile sprite Projectile_%d.png" % sprite_id).is_true()
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ChainNettleInitialUpgradeRollOverrideForTest = 1
	_select_item(player, "NettleBurst")
	player.UseSelectedItem()
	assert_int(int(player.Mana)).override_failure_message("Nettle Burst mana 12").is_equal(488)
	_assert_close(float(player.GetUseCooldownForTest()), 25.0 / 60.0, "Nettle Burst useTime 25")
	assert_int(int(player.NettleBurstCastsForTest)).is_equal(1)
	var nettle := _single_chain("NettleBurst")
	assert_object(nettle).override_failure_message("Nettle Burst should spawn ChainMagicProjectile").is_not_null()
	if nettle != null:
		nettle.set_physics_process(false)
		assert_str(str(nettle.ChainKind)).is_equal("NettleBurst")
		assert_int(int(nettle.RootTypeId)).is_equal(150)
		assert_int(int(nettle.SegmentCount)).is_equal(1)
		assert_int(int(nettle.ArmorPenetration)).is_equal(10)
		_assert_close(float(nettle.Velocity.length()), 60.0, "Nettle Burst 32 px/tick = 60 world/s")
		assert_bool(nettle.DieOnTerrain).is_false()
		assert_int(int(nettle.PierceRemaining)).is_greater(1000000)
	await _clear_combat()

	player.ChainCrystalFinalThresholdRollOverrideForTest = 0
	_select_item(player, "CrystalVileShard")
	player.UseSelectedItem()
	assert_int(int(player.Mana)).override_failure_message("Crystal Vile Shard mana 13").is_equal(487)
	_assert_close(float(player.GetUseCooldownForTest()), 33.0 / 60.0, "Crystal Vile Shard useTime 33")
	assert_int(int(player.CrystalVileShardCastsForTest)).is_equal(1)
	var crystal := _single_chain("CrystalVileShard")
	assert_object(crystal).override_failure_message("Crystal Vile Shard should spawn ChainMagicProjectile").is_not_null()
	if crystal != null:
		crystal.set_physics_process(false)
		assert_str(str(crystal.ChainKind)).is_equal("CrystalVileShard")
		assert_int(int(crystal.RootTypeId)).is_equal(494)
		assert_int(int(crystal.ArmorPenetration)).is_equal(10)
		_assert_close(float(crystal.Velocity.length()), 60.0, "Crystal Vile Shard speed")
		assert_bool(crystal.DieOnTerrain).is_false()
	player.ChainNettleInitialUpgradeRollOverrideForTest = -1
	player.ChainCrystalFinalThresholdRollOverrideForTest = -1
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_nettle_chain_sequence_spacing_alpha_dust_and_lifetime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ChainNettleInitialUpgradeRollOverrideForTest = 1
	_select_item(player, "NettleBurst")
	player.UseSelectedItem()
	var chain := _single_chain("NettleBurst")
	assert_object(chain).is_not_null()
	if chain == null:
		await Helper.dispose_world(self, world)
		return
	chain.set_physics_process(false)
	var origin: Vector3 = chain.OriginPosition
	var dir: Vector3 = chain.Direction.normalized()
	# Root phase 0: alpha 255 -> 180 -> 105 -> 30 -> 0 over four updates.
	chain.StepTicksForTest(1)
	assert_int(int(chain.SegmentPhaseForTest(0))).is_equal(0)
	assert_int(int(chain.SegmentAlphaForTest(0))).is_equal(180)
	chain.StepTicksForTest(3)
	assert_int(int(chain.SegmentPhaseForTest(0))).is_equal(1)
	assert_int(int(chain.SegmentAlphaForTest(0))).is_equal(0)
	assert_int(int(chain.SegmentAi1ForTest(0))).is_equal(1)
	_assert_pos(chain.SegmentPositionForTest(0), origin + dir * STEP_WORLD, "root moves one 32px step on spawn")
	assert_int(int(chain.SegmentCount)).is_equal(2)
	assert_int(int(chain.SegmentTypeForTest(1))).is_equal(151)
	assert_int(int(chain.SegmentAi1ForTest(1))).is_equal(2)
	assert_int(int(chain.SegmentPhaseForTest(1))).is_equal(0)
	_assert_pos(chain.SegmentPositionForTest(1), origin + dir * STEP_WORLD * 2.0, "first child at ai1*step")
	chain.StepTicksForTest(4)
	assert_int(int(chain.SegmentCount)).is_equal(3)
	assert_int(int(chain.SegmentTypeForTest(2))).is_equal(150)
	assert_int(int(chain.SegmentAi1ForTest(2))).is_equal(3)
	assert_bool(bool(chain.SoundPlayed)).is_true()
	assert_int(int(chain.SoundCount)).is_equal(1)
	assert_int(int(chain.SegmentArmorPenetrationForTest(0))).is_equal(10)
	assert_int(int(chain.SegmentArmorPenetrationForTest(1))).is_equal(10)

	# Continue to the full 11-segment no-upgrade chain ending in type 152 at ai1=11.
	chain.StepTicksForTest(36)
	var expected_types := [150, 151, 150, 151, 150, 151, 150, 151, 150, 151, 152]
	assert_int(int(chain.SegmentCount)).override_failure_message(
		"No-upgrade Nettle Burst chain should produce 11 segments").is_equal(11)
	for i in range(mini(int(chain.SegmentCount), expected_types.size())):
		assert_int(int(chain.SegmentTypeForTest(i))).override_failure_message(
			"segment %d type" % i).is_equal(int(expected_types[i]))
		assert_int(int(chain.SegmentAi1ForTest(i))).is_equal(i + 1)
		_assert_pos(chain.SegmentPositionForTest(i), origin + dir * STEP_WORLD * float(i + 1),
			"segment %d spacing" % i)
	assert_int(int(chain.FinalSegmentTypeId)).is_equal(152)
	assert_int(int(chain.FinalSegmentAi1)).is_equal(11)

	# Phase 1 alpha rises +3/tick; dust triggers once when crossing alpha 170.
	chain.StepTicksForTest(40)
	assert_bool(bool(chain.SegmentDustDoneForTest(0))).override_failure_message(
		"Root should emit dust 7 when phase-1 alpha crosses 170").is_true()
	assert_int(int(chain.DustBurstsSpawned)).is_greater_equal(1)
	assert_bool(bool(chain.SegmentAliveForTest(0))).is_true()
	# Root phase-1 alpha rises +3/tick from tick 4 and dies when reaching 255 at tick 89.
	chain.StepTicksForTest(10)
	assert_bool(bool(chain.SegmentAliveForTest(0))).is_false()
	# Full chain lifespan ends after the final 152 fades out (~tick 129).
	assert_bool(bool(chain.Finished)).is_false()
	chain.StepTicksForTest(45)
	assert_bool(bool(chain.Finished)).override_failure_message(
		"Chain should finish after all segments fade to alpha 255").is_true()
	await _clear_combat()

	# Upgrade roll 0 changes root 150->151 and yields 12 segments ending in 152 at ai1=12.
	await get_tree().process_frame
	player.ChainNettleInitialUpgradeRollOverrideForTest = 0
	_select_item(player, "NettleBurst")
	player.UseSelectedItem()
	var upgraded := _single_chain("NettleBurst")
	assert_object(upgraded).is_not_null()
	if upgraded != null:
		upgraded.set_physics_process(false)
		upgraded.StepTicksForTest(44)
		assert_int(int(upgraded.RootTypeId)).is_equal(151)
		assert_int(int(upgraded.SegmentCount)).is_equal(12)
		var upgraded_types := [151, 150, 151, 150, 151, 150, 151, 150, 151, 150, 151, 152]
		for i in range(mini(int(upgraded.SegmentCount), upgraded_types.size())):
			assert_int(int(upgraded.SegmentTypeForTest(i))).override_failure_message(
				"upgraded segment %d type" % i).is_equal(int(upgraded_types[i]))
		assert_int(int(upgraded.FinalSegmentTypeId)).is_equal(152)
		assert_int(int(upgraded.FinalSegmentAi1)).is_equal(12)
	player.ChainNettleInitialUpgradeRollOverrideForTest = -1
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_nettle_chain_damages_dummies_along_vine() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ChainNettleInitialUpgradeRollOverrideForTest = 1
	_select_item(player, "NettleBurst")
	player.UseSelectedItem()
	var chain := _single_chain("NettleBurst")
	assert_object(chain).is_not_null()
	if chain == null:
		await Helper.dispose_world(self, world)
		return
	chain.set_physics_process(false)
	var origin: Vector3 = chain.OriginPosition
	var dir: Vector3 = chain.Direction.normalized()
	var dummies: Array = []
	var before_hps: Array = []
	for distance in [3.0, 5.0, 7.0]:
		var dummy = _spawn_dummy(world, origin + dir * distance - Vector3.UP * 0.7)
		dummies.append(dummy)
		before_hps.append(int(dummy.Health.CurrentHealth))
	await get_tree().physics_frame
	await get_tree().physics_frame
	chain.StepTicksForTest(30)
	for i in range(dummies.size()):
		var dummy = dummies[i]
		var lost := int(before_hps[i]) - int(dummy.Health.CurrentHealth)
		var valid := (lost >= 30 and lost <= 40) or (lost >= 60 and lost <= 80)
		assert_bool(valid).override_failure_message(
			"Nettle segment at distance %s should deal 35 +-15%% (or crit), got %d" % [str([3.0, 5.0, 7.0][i]), lost]).is_true()
		dummy.queue_free()
	assert_int(int(chain.HitsRegistered)).is_greater_equal(3)
	await _clear_combat()
	player.ChainNettleInitialUpgradeRollOverrideForTest = -1
	await Helper.dispose_world(self, world)


func test_crystal_chain_sequence_final_shard_bonus_and_hits() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ChainCrystalFinalThresholdRollOverrideForTest = 0
	_select_item(player, "CrystalVileShard")
	player.UseSelectedItem()
	var chain := _single_chain("CrystalVileShard")
	assert_object(chain).is_not_null()
	if chain == null:
		await Helper.dispose_world(self, world)
		return
	chain.set_physics_process(false)
	var origin: Vector3 = chain.OriginPosition
	var dir: Vector3 = chain.Direction.normalized()
	var base_damage := int(chain.Damage)
	var base_kb := float(chain.Knockback)
	# Crystal phase 0 is alpha 255 -> 155 -> 55 -> 0 (3 updates per segment).
	chain.StepTicksForTest(1)
	assert_int(int(chain.SegmentAlphaForTest(0))).is_equal(155)
	chain.StepTicksForTest(2)
	assert_int(int(chain.SegmentPhaseForTest(0))).is_equal(1)
	assert_int(int(chain.SegmentAlphaForTest(0))).is_equal(0)
	assert_int(int(chain.SegmentAi1ForTest(0))).is_equal(1)
	assert_int(int(chain.SegmentCount)).is_equal(2)
	chain.StepTicksForTest(18)
	assert_int(int(chain.SegmentCount)).override_failure_message(
		"Threshold 7 Crystal chain should produce 8 total segments").is_equal(8)
	for i in range(7):
		assert_int(int(chain.SegmentTypeForTest(i))).is_equal(494)
		assert_int(int(chain.SegmentAi1ForTest(i))).is_equal(i + 1)
		_assert_pos(chain.SegmentPositionForTest(i), origin + dir * STEP_WORLD * float(i + 1),
			"Crystal segment %d spacing" % i)
	assert_int(int(chain.SegmentTypeForTest(7))).is_equal(493)
	assert_int(int(chain.SegmentAi1ForTest(7))).is_equal(8)
	_assert_pos(chain.SegmentPositionForTest(7), origin + dir * STEP_WORLD * 8.0, "final 493 position")
	assert_int(int(chain.SegmentDamageForTest(0))).is_equal(base_damage)
	assert_int(int(chain.SegmentDamageForTest(7))).is_equal(int(float(base_damage) * 1.25))
	_assert_close(float(chain.SegmentKnockbackForTest(7)), base_kb * 1.25, "final 493 knockback x1.25")
	assert_int(int(chain.SegmentArmorPenetrationForTest(7))).is_equal(10)
	assert_bool(bool(chain.SoundPlayed)).is_true()
	assert_int(int(chain.SoundCount)).is_equal(1)

	# Final 493 hits a dummy at its 8th segment center for 1.25x base damage.
	var dummy = _spawn_dummy(world, origin + dir * STEP_WORLD * 8.0 - Vector3.UP * 0.7)
	var hp_before := int(dummy.Health.CurrentHealth)
	await get_tree().physics_frame
	await get_tree().physics_frame
	chain.StepTicksForTest(6)
	var lost := hp_before - int(dummy.Health.CurrentHealth)
	var expected := int(float(base_damage) * 1.25)
	var valid_hit := false
	for pct in [-15, 0, 15]:
		var normal_dmg := int(round(float(expected) * (1.0 + pct / 100.0)))
		if lost == normal_dmg or lost == normal_dmg * 2:
			valid_hit = true
	if not valid_hit:
		# Accept any integer inside the +-15% variance band or its crit double.
		var lo := int(floor(float(expected) * 0.85))
		var hi := int(ceil(float(expected) * 1.15))
		valid_hit = (lost >= lo and lost <= hi) or (lost >= lo * 2 and lost <= hi * 2)
	assert_bool(valid_hit).override_failure_message(
		"Final 493 hit should deal 1.25x base (31) +-15%% or crit, got %d" % lost).is_true()
	assert_int(int(chain.HitsRegistered)).is_greater_equal(1)
	dummy.queue_free()
	await _clear_combat()

	# After all segments fade the chain finishes and dust was emitted for every segment.
	await get_tree().process_frame
	player.ChainCrystalFinalThresholdRollOverrideForTest = 1
	_select_item(player, "CrystalVileShard")
	player.UseSelectedItem()
	var chain9 := _single_chain("CrystalVileShard")
	assert_object(chain9).is_not_null()
	if chain9 != null:
		chain9.set_physics_process(false)
		chain9.StepTicksForTest(24)
		assert_int(int(chain9.SegmentCount)).override_failure_message(
			"Threshold 8 Crystal chain should produce 9 total segments").is_equal(9)
		assert_int(int(chain9.SegmentTypeForTest(8))).is_equal(493)
		assert_int(int(chain9.FinalSegmentAi1)).is_equal(9)
		chain9.StepTicksForTest(100)
		assert_bool(bool(chain9.SegmentDustDoneForTest(0))).is_true()
		assert_int(int(chain9.DustBurstsSpawned)).is_equal(9)
		assert_bool(bool(chain9.Finished)).override_failure_message(
			"Crystal chain should finish after fade-out").is_true()
	await _clear_combat()
	player.ChainCrystalFinalThresholdRollOverrideForTest = -1
	await Helper.dispose_world(self, world)
