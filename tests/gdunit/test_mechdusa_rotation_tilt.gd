extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for BOSS-MECHDUSA-FORMATION-ROLL-TILT-AND-EYE-SPIN-VISUALS:
# Vanilla 1.4.5.8 2D sprite rotation now drives the 3D boss models:
# - NPC aiStyle 32 IsMechQueenUp:
#     rotation = rotation.AngleLerp(velocity.X / 15f * 0.5f, 0.75f)
#   applied as local-Z roll on Skeletron Prime's model.
# - NPC aiStyle 30/31 phase transition:
#     rotation += ai[2]  (ai[2] ramps 0..0.5 at 0.005/tick over 100 ticks,
#     then back to 0 over the next 100 ticks)
#   accumulates and rolls Retinazer/Spazmatism models, standalone or in formation.
# - NPC aiStyle 37 IsMechQueenUp Destroyer head:
#     rotation = num30 * 0.75f + PI
#   where num30 = Prime.velocity.X * 0.025; mapped to a downward head orientation
#   with mandibles pointing straight down at PI and banking with formation velocity.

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


func _clear_combat() -> void:
	for group in ["boss", "boss_part", "boss_minion", "boss_projectile", "destroyer_segment",
			"dropped_item", "magic_projectile", "ranged_projectile", "arrow_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame


func _wait_transition(boss: Node, property_name: String, max_frames: int = 20) -> bool:
	for _i in range(max_frames):
		await get_tree().physics_frame
		if bool(boss.get(property_name)):
			return true
	return false


func test_mechdusa_formation_roll_tilt_and_twin_transition_spin() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_combat()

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
	assert_object(prime).is_not_null()
	assert_object(rein).is_not_null()
	assert_object(spaz).is_not_null()
	assert_object(destroyer).is_not_null()
	if prime == null or rein == null or spaz == null or destroyer == null:
		await _clear_combat()
		await Helper.dispose_world(self, world)
		return

	# Freeze the other bosses; Prime's live horizontal formation velocity drives both
	# its own roll and the linked Destroyer head rotation.
	for boss in [rein, spaz, destroyer]:
		boss.set_physics_process(false)
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)
	await get_tree().physics_frame

	var prime_model := prime.get_node_or_null("Model/Model3D") as Node3D
	var destroyer_model := destroyer.get_node_or_null("Model/Model3D") as Node3D
	assert_object(prime_model).is_not_null()
	assert_object(destroyer_model).is_not_null()

	# Stage Prime far to the left of the player so vanilla formation acceleration builds
	# positive velocity.X and a clear roll target velocity.X / 15 * 0.5.
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)
	prime.global_position = pc + Vector3(-22.0, 3.0, -6.0)
	var waited := 0
	while waited < 45 and float(prime.SkeletronPrimeHeadVelocityPx.x) < 1.5:
		await get_tree().physics_frame
		waited += 1
	var prime_vx := float(prime.SkeletronPrimeHeadVelocityPx.x)
	assert_float(prime_vx).override_failure_message(
		"Prime formation velocity.X did not build toward +X (got %.3f)" % prime_vx).is_greater(1.5)
	assert_bool(bool(prime.MechdusaFormationActive)).is_true()
	var roll := float(prime.SkeletronPrimeFormationRoll)
	var roll_target := prime_vx / 15.0 * 0.5
	assert_float(roll).override_failure_message(
		"Prime formation roll should follow AngleLerp(velocity.X/15*0.5, 0.75); got %.4f target %.4f" % [
			roll, roll_target]).is_greater(0.04)
	assert_float(roll).is_less(0.30)
	assert_float(absf(roll - roll_target)).override_failure_message(
		"Prime roll should converge to velocity.X/15*0.5 (roll %.4f target %.4f)" % [roll, roll_target]
		).is_less(0.03)
	# Freeze Prime so visual model assertions use one stable roll/angle snapshot.
	prime.set_physics_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	roll = float(prime.SkeletronPrimeFormationRoll)
	prime_vx = float(prime.SkeletronPrimeHeadVelocityPx.x)
	roll_target = prime_vx / 15.0 * 0.5
	if prime_model != null:
		assert_float(prime_model.rotation.z).override_failure_message(
			"Prime model local-Z roll must mirror -SkeletronPrimeFormationRoll").is_equal_approx(-roll, 0.01)

	# Destroyer head uses vanilla formation rotation = num30*0.75 + PI.
	var destroyer_theta := float(destroyer.MechdusaDestroyerRotation)
	var expected_forward := Vector3(sin(destroyer_theta), cos(destroyer_theta), 0.0)
	assert_float(absf(destroyer_theta)).override_failure_message(
		"Destroyer formation rotation should carry PI + formation tilt, got %.4f" % destroyer_theta
		).is_greater(3.0)
	assert_float(expected_forward.y).is_less(-0.95)
	await get_tree().process_frame
	if destroyer_model != null:
		var actual_forward: Vector3 = destroyer_model.basis.y.normalized()
		assert_float(actual_forward.dot(expected_forward)).override_failure_message(
			"Destroyer model +Y forward must match vanilla head rotation vector; got %s expected %s" % [
				str(actual_forward), str(expected_forward)]).is_greater(0.999)
		assert_float(destroyer_model.basis.x.normalized().length()).is_equal_approx(1.0, 0.001)
		assert_float(destroyer_model.basis.x.normalized().dot(actual_forward)).is_equal_approx(0.0, 0.001)

	# Retinazer transition spin: 0.005*(1+2+...+n) after n normal ticks.
	rein.set_physics_process(true)
	rein.Health.CurrentHealth = int(float(rein.Health.MaxHealth) * 0.35)
	var rein_entered := await _wait_transition(rein, "RetinazerInTransition", 10)
	assert_bool(rein_entered).override_failure_message(
		"Retinazer did not enter its phase-transition spin").is_true()
	if rein_entered:
		var rein_spin_start := float(rein.RetinazerTransitionSpin)
		for _i in range(5):
			await get_tree().physics_frame
		rein.set_physics_process(false)
		await get_tree().process_frame
		await get_tree().process_frame
		var rein_spin := float(rein.RetinazerTransitionSpin)
		var rein_expected := 0.005 * (5.0 * 6.0 / 2.0)
		assert_float(rein_spin).override_failure_message(
			"Retinazer transition spin should accumulate ai[2]; got %.4f expected about %.4f" % [
				rein_spin, rein_expected]).is_greater(0.07)
		assert_float(rein_spin - rein_spin_start).is_equal_approx(rein_expected, 0.03)
		var rein_model := rein.get_node_or_null("Model/Model3D") as Node3D
		assert_object(rein_model).is_not_null()
		if rein_model != null:
			assert_float(rein_model.rotation.z).override_failure_message(
				"Retinazer model roll must mirror -transition spin").is_equal_approx(-rein_spin, 0.01)
		# Finish the 200-tick transition quickly and verify spin freezes in phase 2.
		rein.set_physics_process(true)
		Engine.time_scale = 4.0
		var rein_phase2 := await _wait_transition(rein, "RetinazerPhase2Active", 140)
		Engine.time_scale = 1.0
		assert_bool(rein_phase2).is_true()
		var rein_spin_phase2 := float(rein.RetinazerTransitionSpin)
		for _i in range(4):
			await get_tree().physics_frame
		assert_float(float(rein.RetinazerTransitionSpin)).override_failure_message(
			"Phase-2 Retinazer must stop accumulating transition spin").is_equal_approx(rein_spin_phase2, 0.001)
	rein.set_physics_process(false)

	# Spazmatism uses the same aiStyle 31 transition rotation accumulation.
	spaz.set_physics_process(true)
	spaz.Health.CurrentHealth = int(float(spaz.Health.MaxHealth) * 0.35)
	var spaz_entered := await _wait_transition(spaz, "SpazmatismInTransition", 10)
	assert_bool(spaz_entered).override_failure_message(
		"Spazmatism did not enter its phase-transition spin").is_true()
	if spaz_entered:
		for _i in range(4):
			await get_tree().physics_frame
		spaz.set_physics_process(false)
		await get_tree().process_frame
		await get_tree().process_frame
		var spaz_spin := float(spaz.SpazmatismTransitionSpin)
		var spaz_expected := 0.005 * (4.0 * 5.0 / 2.0)
		assert_float(spaz_spin).override_failure_message(
			"Spazmatism transition spin should accumulate ai[2]").is_equal_approx(spaz_expected, 0.03)
		var spaz_model := spaz.get_node_or_null("Model/Model3D") as Node3D
		assert_object(spaz_model).is_not_null()
		if spaz_model != null:
			assert_float(spaz_model.rotation.z).is_equal_approx(-spaz_spin, 0.01)
	spaz.set_physics_process(false)

	# Standalone Retinazer (no Mechdusa queen) still spins during its vanilla transition.
	world.SetSpecialSeedFlagsForTest(false, false, false)
	await _clear_combat()
	var lone = world.SpawnManager.SpawnBossAt("Retinazer", pc + Vector3(0.0, 5.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(lone).is_not_null()
	if lone != null:
		lone.Health.CurrentHealth = int(float(lone.Health.MaxHealth) * 0.35)
		var lone_entered := await _wait_transition(lone, "RetinazerInTransition", 10)
		assert_bool(lone_entered).is_true()
		for _i in range(4):
			await get_tree().physics_frame
		lone.set_physics_process(false)
		await get_tree().process_frame
		await get_tree().process_frame
		var lone_spin := float(lone.RetinazerTransitionSpin)
		assert_bool(bool(lone.MechdusaFormationActive)).is_false()
		assert_float(lone_spin).override_failure_message(
			"Standalone Retinazer transition must accumulate rotation += ai[2]").is_greater(0.04)
		var lone_model: Node3D = lone.get_node_or_null("Model/Model3D")
		assert_object(lone_model).is_not_null()
		if lone_model != null:
			assert_float(lone_model.rotation.z).is_equal_approx(-lone_spin, 0.01)

	# Standalone Skeletron Prime has no formation roll (model Z remains upright).
	await _clear_combat()
	var lone_prime = world.SpawnManager.SpawnBossAt("SkeletronPrime", pc + Vector3(-5.0, 4.0, -5.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(lone_prime).is_not_null()
	if lone_prime != null:
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(bool(lone_prime.MechdusaFormationActive)).is_false()
		assert_float(float(lone_prime.SkeletronPrimeFormationRoll)).is_equal_approx(0.0, 0.001)
		var lone_prime_model: Node3D = lone_prime.get_node_or_null("Model/Model3D")
		assert_object(lone_prime_model).is_not_null()
		if lone_prime_model != null:
			assert_float(lone_prime_model.rotation.z).is_equal_approx(0.0, 0.001)

	world.SetSpecialSeedFlagsForTest(false, false, false)
	await _clear_combat()
	await Helper.dispose_world(self, world)
