extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const PX := 0.03125

# Regression for BOSS-MECHDUSA-SHARED-FORMATION-ATTACKS:
# Vanilla NPC.SpawnMechQueen / IsMechQueenUp in Get Fixed Boi:
# - all four mechs spawn at the same point and link to Skeletron Prime (queen),
# - Destroyer uses GetDestroyerSegmentsCount() = 100 + tail in GoodWorld,
# - Retinazer/Spazmatism/Destroyer orbit queenCenter (+14 px up) rotated by
#   Prime.velocity.X * 0.025 at vanilla formation offsets,
# - two linked Probes anchor +/-26 px to Destroyer and are invulnerable,
# - Spazmatism formation side-fire and linked Probe 8 px/tick leading shots,
# - killing Prime ends the formation and releases links; probes outlive Destroyer.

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(180.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.TypeId) == type_id and not bool(node.IsDead):
			return node
	return null

func _rot2(offset: Vector2, angle: float) -> Vector3:
	var r := offset.rotated(angle)
	return Vector3(r.x, -r.y, 0.0) * PX

func _probes_of(owner: Node) -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.PartKind) == "Probe" and node.OwnerBoss == owner:
			result.append(node)
	return result

func _clear_groups() -> void:
	for group in ["boss", "boss_part", "boss_minion", "boss_projectile", "dropped_item",
			"destroyer_segment"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_mechdusa_shared_formation_anchors_attacks_and_probe_lifecycle() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_groups()

	world.SetSpecialSeedFlagsForTest(false, true, true)
	player.ClearMainInventory()
	player.GiveItem("MechdusaSummon", 1)
	player.SelectItemById("MechdusaSummon")
	player.UseSelectedItem()
	await get_tree().physics_frame
	await get_tree().physics_frame

	var prime: Node = _find_boss("SkeletronPrime")
	var rein: Node = _find_boss("Retinazer")
	var spaz: Node = _find_boss("Spazmatism")
	var destroyer: Node = _find_boss("TheDestroyer")
	assert_object(prime).override_failure_message("Missing SkeletronPrime").is_not_null()
	assert_object(rein).override_failure_message("Missing Retinazer").is_not_null()
	assert_object(spaz).override_failure_message("Missing Spazmatism").is_not_null()
	assert_object(destroyer).override_failure_message("Missing TheDestroyer").is_not_null()
	if prime == null or rein == null or spaz == null or destroyer == null:
		await _clear_groups()
		await Helper.dispose_world(self, world)
		return

	# GetDestroyerSegmentsCount(): GoodWorld = 100 body + tail.
	assert_int(int(destroyer.DestroyerVisualCount)).override_failure_message(
		"GetGoodWorld Destroyer must have 100 body + 1 tail visuals").is_equal(101)
	assert_int(int(destroyer.DestroyerHitboxCount)).override_failure_message(
		"GetGoodWorld Destroyer must have 100 body + 1 tail hitboxes").is_equal(101)
	assert_int(get_tree().get_nodes_in_group("destroyer_segment").size()).is_equal(101)

	# All four linked to Prime and the two Probes linked to Destroyer.
	assert_bool(bool(prime.IsMechdusaQueen)).is_true()
	assert_bool(bool(prime.MechdusaFormationActive)).is_true()
	assert_bool(bool(rein.MechdusaFormationActive)).is_true()
	assert_bool(bool(spaz.MechdusaFormationActive)).is_true()
	assert_bool(bool(destroyer.MechdusaFormationActive)).is_true()
	assert_object(rein.MechdusaQueen).is_same(prime)
	assert_object(spaz.MechdusaQueen).is_same(prime)
	assert_object(destroyer.MechdusaQueen).is_same(prime)
	var probes := _probes_of(destroyer)
	assert_int(probes.size()).override_failure_message(
		"SpawnMechQueen must spawn two linked Destroyer Probes").is_equal(2)
	if probes.size() != 2:
		await _clear_groups()
		await Helper.dispose_world(self, world)
		return
	var probe_neg: Node = null
	var probe_pos: Node = null
	for probe in probes:
		assert_bool(bool(probe.LinkedFormationActive)).override_failure_message(
			"Spawned Probe must be linked to the mechQueen formation").is_true()
		assert_bool(bool(probe.DamageImmune)).override_failure_message(
			"Linked formation Probe must be invulnerable").is_true()
		if int(probe.FormationSide) < 0:
			probe_neg = probe
		else:
			probe_pos = probe
	assert_object(probe_neg).override_failure_message("Missing -1 Probe").is_not_null()
	assert_object(probe_pos).override_failure_message("Missing +1 Probe").is_not_null()
	if probe_neg == null or probe_pos == null:
		await _clear_groups()
		await Helper.dispose_world(self, world)
		return

	# Let the shared formation fly and attack for 150 ticks.
	for _i in range(150):
		await get_tree().physics_frame
	assert_bool(bool(prime.MechdusaFormationActive)).override_failure_message(
		"Formation ended unexpectedly while all four bosses live").is_true()
	assert_bool(bool(rein.MechdusaFormationActive)).is_true()
	assert_bool(bool(spaz.MechdusaFormationActive)).is_true()
	assert_bool(bool(destroyer.MechdusaFormationActive)).is_true()

	var center: Vector3 = prime.MechdusaQueenCenterForTest
	var angle: float = float(prime.MechdusaFormationAngleForTest)
	var prime_vel: Vector3 = prime.SkeletronPrimeHeadVelocityPx
	var prime_pos: Vector3 = prime.global_position
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)
	var x_offset_px: float = absf(prime_pos.x - pc.x) / PX
	var y_offset_px: float = (prime_pos.y - pc.y) / PX
	assert_float(absf(angle)).override_failure_message(
		"Prime formation velocity must rotate the formation (vel=%s angle=%s)" % [
			str(prime_vel), str(angle)]).is_greater(0.002)
	assert_float(x_offset_px).override_failure_message(
		"Prime formation X should move toward the 350..550px side band (got %.1fpx)" % x_offset_px
		).is_greater(280.0)
	assert_float(x_offset_px).is_less(720.0)
	assert_float(y_offset_px).override_failure_message(
		"Prime formation Y should hover near the 270..320px band (got %.1fpx)" % y_offset_px
		).is_greater(180.0)
	assert_float(y_offset_px).is_less(450.0)

	# Anchors: Destroyer exact, Retinazer/Spazmatism near rotating offsets.
	var expected_destroyer: Vector3 = center + _rot2(Vector2(0.0, 100.0), angle)
	var destroyer_pos: Vector3 = destroyer.global_position
	var destroyer_err_px: float = destroyer_pos.distance_to(expected_destroyer) / PX
	assert_float(destroyer_err_px).override_failure_message(
		"Destroyer head must be pinned below queenCenter (err %.2fpx)" % destroyer_err_px
		).is_less(0.5)
	var expected_rein: Vector3 = center + _rot2(Vector2(-150.0, -250.0) * 0.75, angle)
	var expected_spaz: Vector3 = center + _rot2(Vector2(150.0, -250.0) * 0.75, angle)
	var rein_pos: Vector3 = rein.global_position
	var spaz_pos: Vector3 = spaz.global_position
	var rein_err_px: float = rein_pos.distance_to(expected_rein) / PX
	var spaz_err_px: float = spaz_pos.distance_to(expected_spaz) / PX
	# Retinazer uses vanilla 60-tick velocity smoothing, so it can visibly lag a
	# reversing Prime; Spazmatism uses 5-tick smoothing.
	assert_float(rein_err_px).override_failure_message(
		"Retinazer formation target error %.2fpx" % rein_err_px).is_less(120.0)
	assert_float(spaz_err_px).override_failure_message(
		"Spazmatism formation target error %.2fpx" % spaz_err_px).is_less(80.0)

	# Probes: anchored +/-26 px by Destroyer rotation and immune to direct damage.
	var destroyer_rotation: float = angle * 0.75 + PI
	var expected_neg: Vector3 = destroyer_pos + _rot2(Vector2(-26.0, 0.0), destroyer_rotation)
	var expected_pos: Vector3 = destroyer_pos + _rot2(Vector2(26.0, 0.0), destroyer_rotation)
	var probe_neg_pos: Vector3 = probe_neg.global_position
	var probe_pos_pos: Vector3 = probe_pos.global_position
	assert_float(probe_neg_pos.distance_to(expected_neg) / PX).override_failure_message(
		"Left linked Probe anchor mismatch").is_less(0.5)
	assert_float(probe_pos_pos.distance_to(expected_pos) / PX).override_failure_message(
		"Right linked Probe anchor mismatch").is_less(0.5)
	var probe_hp_before: int = int(probe_neg.Health.CurrentHealth)
	probe_neg.TakeDamage(100, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	assert_bool(bool(probe_neg.LinkedFormationActive)).is_true()
	assert_int(int(probe_neg.Health.CurrentHealth)).override_failure_message(
		"Invulnerable linked Probe must ignore damage").is_equal(probe_hp_before)

	# Formation attack outputs: Spazmatism side-fire, Retinazer lasers, Probe 8px/tick.
	assert_int(int(spaz.SpazmatismFormationSideFlamesFired)).override_failure_message(
		"Spazmatism should fire formation side-flames").is_greater(0)
	assert_int(int(rein.RetinazerLasersFired)).override_failure_message(
		"Retinazer should fire formation lasers (timer 90/120, GoodWorld +0.5)").is_greater(0)
	for probe in [probe_neg, probe_pos]:
		assert_int(int(probe.ProjectilesFired)).override_failure_message(
			"Linked formation Probe should fire at least once").is_greater(0)
		assert_float(absf(float(probe.LastLaserSpeedPx) - 8.0)).override_failure_message(
			"Linked formation Probe fires vanilla 8 px/tick PinkLaser, got %s" % str(probe.LastLaserSpeedPx)
			).is_less(0.001)

	# Killing Prime ends IsMechQueenUp: anchors/links release, Probes become vulnerable.
	prime.set_physics_process(false)
	prime.set_process(false)
	prime.TakeDamage(99999999, Vector3.ZERO, 0.0, 0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_bool(bool(rein.MechdusaFormationActive)).override_failure_message(
		"Retinazer formation must end when Prime dies").is_false()
	assert_bool(bool(spaz.MechdusaFormationActive)).is_false()
	assert_bool(bool(destroyer.MechdusaFormationActive)).is_false()
	for probe in [probe_neg, probe_pos]:
		assert_bool(bool(probe.LinkedFormationActive)).override_failure_message(
			"Probe formation link must end when Prime dies").is_false()
		assert_bool(bool(probe.DamageImmune)).override_failure_message(
			"Probe must become vulnerable when formation ends").is_false()

	# Killing Destroyer releases surviving Probes (independent vanilla NPC 139).
	destroyer.set_physics_process(false)
	destroyer.set_process(false)
	destroyer.TakeDamage(99999999, Vector3.ZERO, 0.0, 0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	for probe in [probe_neg, probe_pos]:
		assert_bool(is_instance_valid(probe)).override_failure_message(
			"Destroyer death must not free surviving Probes").is_true()
		if is_instance_valid(probe):
			assert_bool(bool(probe.DetachedFromOwner)).override_failure_message(
				"Probe should detach from dead Destroyer owner").is_true()
			assert_bool(bool(probe.DamageImmune)).is_false()

	world.SetSpecialSeedFlagsForTest(false, false, false)
	await _clear_groups()
	player.SetTeamForTest(0)
	await Helper.dispose_world(self, world)
