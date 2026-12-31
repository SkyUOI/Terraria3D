extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for group_name in ["enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _proj_speed(node: Node) -> float:
	var velocity: Vector3 = node.get("Velocity")
	return velocity.length()

func _projectiles() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _spawn_caster(world: Node, player: CharacterBody3D, type_id: String,
		offset: Vector3) -> Node:
	world.SpawnManager.SpawnMinion(type_id,
		player.global_position + Vector3(4.0, 3.0, 0.0))
	await get_tree().process_frame
	var caster = _find_enemy(world, type_id)
	if caster == null:
		return null
	caster.set_physics_process(false)
	caster.global_position = player.global_position + offset
	caster.ResetCasterStateForTest()
	return caster

func test_ai008_special_casters_exact_schedules_and_projectiles() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	world.SpawnManager.MaxSpawns = 200
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.set_process(false)
	await _clear_entities()

	# Goblin Sorcerer 29: cast at ai0 100, ChaosBall at ai1 25 offset CenterY-35px.
	world.SpawnManager.SpawnMinion("GoblinSorcerer",
		player.global_position + Vector3(4.0, 3.0, 0.0))
	await get_tree().process_frame
	var sorcerer = _find_enemy(world, "GoblinSorcerer")
	assert_object(sorcerer).is_not_null()
	if sorcerer == null:
		await Helper.dispose_world(self, world)
		return
	sorcerer.set_physics_process(false)
	sorcerer.global_position = player.global_position + Vector3(4.0, 0.0, 0.0)
	sorcerer.ResetCasterStateForTest()
	sorcerer.SetCasterStateForTest(99, 0)
	sorcerer.AdvanceCasterForTest(1)
	assert_int(int(sorcerer.CasterAttackTimer)).is_equal(100)
	assert_int(int(sorcerer.CasterCastTimer)).is_equal(29)
	sorcerer.AdvanceCasterForTest(4)
	assert_int(int(sorcerer.CasterCastTimer)).is_equal(25)
	assert_int(int(sorcerer.CasterSummonsSpawned)).is_equal(1)
	assert_int(int(sorcerer.CasterCastSoundCount)).is_equal(1)
	var chaos = _find_enemy(world, "ChaosBall")
	assert_object(chaos).override_failure_message(
		"Goblin Sorcerer should spawn ChaosBall at ai1 25").is_not_null()
	if chaos != null:
		var expected_chaos = Vector3(
			float(sorcerer.CasterCenterXPx) * 0.03125,
			-(float(sorcerer.CasterCenterYPx) - 35.0) * 0.03125,
			sorcerer.global_position.z)
		assert_bool(chaos.global_position.is_equal_approx(expected_chaos)).override_failure_message(
			"ChaosBall expected %s got %s" % [expected_chaos, chaos.global_position]).is_true()

	# Rune Wizard 172: cast 74->75, Projectile 129 at ai1 25, no cast sound,
	# alpha fade, hit reset to 450/alpha 0, teleport alpha 255 and height 40.
	await _clear_entities()
	var rune = await _spawn_caster(world, player, "RuneWizard", Vector3(4.0, 0.0, 0.0))
	assert_object(rune).is_not_null()
	if rune != null:
		rune.SetCasterStateForTest(74, 0)
		rune.AdvanceCasterForTest(1)
		assert_int(int(rune.CasterAttackTimer)).is_equal(75)
		assert_int(int(rune.CasterCastTimer)).is_equal(29)
		assert_float(float(rune.CasterAlpha)).is_equal_approx(1.0, 0.001)
		rune.AdvanceCasterForTest(4)
		assert_int(int(rune.CasterCastTimer)).is_equal(25)
		assert_int(int(rune.CasterProjectilesSpawned)).is_equal(1)
		assert_int(int(rune.CasterLastProjectileId)).is_equal(129)
		assert_int(int(rune.CasterCastSoundCount)).is_equal(0)
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_129.png")).is_true()
		var rune_projs := _projectiles()
		assert_int(rune_projs.size()).is_equal(1)
		if rune_projs.size() > 0:
			var proj = rune_projs[0]
			assert_str(str(proj.get("SpriteName"))).is_equal("Projectile_129")
			assert_int(int(proj.get("Damage"))).is_equal(40)
			assert_float(float(proj.get("LifeSeconds"))).is_equal_approx(5.0, 0.01)
			assert_float(_proj_speed(proj)).is_equal_approx(18.75, 0.2)
			var expected_origin = Vector3(
				float(rune.CasterCenterXPx) * 0.03125,
				-float(rune.CasterCenterYPx) * 0.03125,
				rune.global_position.z)
			assert_bool(proj.global_position.is_equal_approx(expected_origin)).override_failure_message(
				"RuneBlast origin expected %s got %s" % [expected_origin, proj.global_position]).is_true()
		await _clear_entities()
		rune = await _spawn_caster(world, player, "RuneWizard", Vector3(4.0, 0.0, 0.0))
		if rune != null:
			rune.NotifyCasterHitForTest()
			rune.AdvanceCasterForTest(1)
			assert_int(int(rune.CasterAttackTimer)).is_equal(451)
			assert_float(float(rune.CasterAlpha)).is_equal_approx(0.0, 0.001)
			rune.ResetCasterStateForTest()
			rune.SetCasterStateForTest(649, 0)
			rune.AdvanceCasterForTest(1)
			assert_bool(bool(rune.CasterDestinationPending)).is_true()
			rune.AdvanceCasterForTest(1)
			assert_int(int(rune.CasterTeleportCount)).is_equal(1)
			assert_int(int(rune.CasterTeleportSoundCount)).is_equal(2)
			assert_float(float(rune.CasterAlpha)).is_equal_approx(255.0, 0.001)
			assert_bool(bool(rune.CasterDestinationPending)).is_false()

	# Necromancer 283: cast at 100, Projectile 290 at ai1 25, classic dmg 30.
	await _clear_entities()
	var necro = await _spawn_caster(world, player, "Necromancer", Vector3(4.0, 0.0, 0.0))
	assert_object(necro).is_not_null()
	if necro != null:
		necro.SetCasterStateForTest(99, 0)
		necro.AdvanceCasterForTest(1)
		assert_int(int(necro.CasterAttackTimer)).is_equal(100)
		assert_int(int(necro.CasterCastTimer)).is_equal(29)
		necro.AdvanceCasterForTest(4)
		assert_int(int(necro.CasterCastTimer)).is_equal(25)
		assert_int(int(necro.CasterProjectilesSpawned)).is_equal(1)
		assert_int(int(necro.CasterLastProjectileId)).is_equal(290)
		assert_int(int(necro.CasterCastSoundCount)).is_equal(1)
		var necro_projs := _projectiles()
		assert_int(necro_projs.size()).is_equal(1)
		if necro_projs.size() > 0:
			var nproj = necro_projs[0]
			assert_int(int(nproj.get("Damage"))).is_equal(30)
			assert_float(float(nproj.get("LifeSeconds"))).is_equal_approx(100.0 / 60.0, 0.01)
			assert_float(_proj_speed(nproj)).is_equal_approx(11.25, 0.2)
			var expected_npos = Vector3(
				float(necro.CasterCenterXPx) * 0.03125,
				-(float(necro.CasterCenterYPx) - 20.0) * 0.03125,
				necro.global_position.z)
			assert_bool(nproj.global_position.is_equal_approx(expected_npos)).override_failure_message(
				"ShadowBeam origin expected %s got %s" % [expected_npos, nproj.global_position]).is_true()

	# Ragged Caster 281/282: cast ticks 120/340 and Projectile 293 at ai1 25.
	await _clear_entities()
	var ragged = await _spawn_caster(world, player, "RaggedCaster", Vector3(4.0, 0.0, 0.0))
	assert_object(ragged).is_not_null()
	if ragged != null:
		ragged.SetCasterStateForTest(119, 0)
		ragged.AdvanceCasterForTest(1)
		assert_int(int(ragged.CasterAttackTimer)).is_equal(120)
		assert_int(int(ragged.CasterCastTimer)).is_equal(29)
		ragged.AdvanceCasterForTest(4)
		assert_int(int(ragged.CasterProjectilesSpawned)).is_equal(1)
		assert_int(int(ragged.CasterLastProjectileId)).is_equal(293)
		var ragged_projs := _projectiles()
		if ragged_projs.size() == 1:
			var rproj = ragged_projs[0]
			assert_int(int(rproj.get("Damage"))).is_equal(40)
			assert_float(float(rproj.get("HomingTurnRatePerSecond"))).is_equal_approx(60.0 / 101.0, 0.001)
			assert_float(_proj_speed(rproj)).is_equal_approx(7.5, 0.2)
	await _clear_entities()
	var ragged2 = await _spawn_caster(world, player, "RaggedCasterOpenCoat", Vector3(4.0, 0.0, 0.0))
	assert_object(ragged2).is_not_null()
	if ragged2 != null:
		ragged2.SetCasterStateForTest(339, 0)
		ragged2.AdvanceCasterForTest(1)
		assert_int(int(ragged2.CasterAttackTimer)).is_equal(340)
		assert_int(int(ragged2.CasterCastTimer)).is_equal(29)

	# Diabolist 285/286: cast at 300, Projectile 291 speed 8 px/tick, twice
	# damage range from 40 (Classic) to 32 (Expert).
	await _clear_entities()
	var diabolist = await _spawn_caster(world, player, "DiabolistRed", Vector3(4.0, 0.0, 0.0))
	assert_object(diabolist).is_not_null()
	if diabolist != null:
		diabolist.SetCasterStateForTest(299, 0)
		diabolist.AdvanceCasterForTest(1)
		assert_int(int(diabolist.CasterAttackTimer)).is_equal(300)
		assert_int(int(diabolist.CasterCastTimer)).is_equal(29)
		diabolist.AdvanceCasterForTest(4)
		assert_int(int(diabolist.CasterProjectilesSpawned)).is_equal(1)
		assert_int(int(diabolist.CasterLastProjectileId)).is_equal(291)
		var dia_projs := _projectiles()
		if dia_projs.size() == 1:
			var dproj = dia_projs[0]
			assert_int(int(dproj.get("Damage"))).is_equal(40)
			assert_float(_proj_speed(dproj)).is_equal_approx(15.0, 0.2)
	await _clear_entities()
	world.SetWorldDifficulty("Expert")
	var diabolist2 = await _spawn_caster(world, player, "DiabolistWhite", Vector3(4.0, 0.0, 0.0))
	assert_object(diabolist2).is_not_null()
	if diabolist2 != null:
		diabolist2.SetCasterStateForTest(99, 0)
		diabolist2.AdvanceCasterForTest(1)
		assert_int(int(diabolist2.CasterCastTimer)).is_equal(29)
		diabolist2.AdvanceCasterForTest(4)
		assert_int(int(diabolist2.CasterLastProjectileId)).is_equal(291)
		var dia2_projs := _projectiles()
		if dia2_projs.size() == 1:
			assert_int(int(dia2_projs[0].get("Damage"))).is_equal(32)
	world.SetWorldDifficulty("Classic")

	# Desert Djinn 533: ai0 179->180 sets ai1 181->180; wave at ai1 120 spawns
	# Projectile 596 at a random empty tile center with 3s life and Item8 sound.
	await _clear_entities()
	var djinn = await _spawn_caster(world, player, "DesertDjinn", Vector3(4.0, 0.0, 0.0))
	assert_object(djinn).is_not_null()
	if djinn != null:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_596.png")).is_true()
		djinn.SetCasterStateForTest(179, 0)
		djinn.AdvanceCasterForTest(1)
		assert_int(int(djinn.CasterAttackTimer)).is_equal(180)
		assert_int(int(djinn.CasterCastTimer)).is_equal(180)
		assert_int(int(djinn.CasterCastSoundCount)).is_equal(0)
		assert_int(int(djinn.CasterProjectilesSpawned)).is_equal(0)
		djinn.AdvanceCasterForTest(60)
		assert_int(int(djinn.CasterCastTimer)).is_equal(120)
		assert_int(int(djinn.CasterCastSoundCount)).is_equal(1)
		assert_int(int(djinn.CasterProjectilesSpawned)).is_equal(1)
		assert_int(int(djinn.CasterLastProjectileId)).is_equal(596)
		var djinn_projs := _projectiles()
		assert_int(djinn_projs.size()).is_equal(1)
		if djinn_projs.size() > 0:
			var jproj = djinn_projs[0]
			assert_str(str(jproj.get("SpriteName"))).is_equal("Projectile_596")
			assert_int(int(jproj.get("Damage"))).is_equal(0)
			assert_float(float(jproj.get("LifeSeconds"))).is_equal_approx(3.0, 0.01)
			var expected_jpos = Vector3(
				float(djinn.CasterLastProjectileXPx) * 0.03125,
				-float(djinn.CasterLastProjectileYPx) * 0.03125,
				djinn.global_position.z)
			assert_bool(jproj.global_position.is_equal_approx(expected_jpos)).override_failure_message(
				"DesertDjinnCurse origin expected %s got %s" % [expected_jpos, jproj.global_position]).is_true()

	await _clear_entities()
	await Helper.dispose_world(self, world)
