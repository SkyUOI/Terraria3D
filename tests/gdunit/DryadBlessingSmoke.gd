extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_npc(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func test_town_progression_stats_and_dryad_blessing_projectile() -> void:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.SetHardmodeForTest(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200

	# Flat stone arena.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 7), Vector3i(cx + 12, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 7), Vector3i(cx + 12, fy + 7, cz + 7), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	var stand_y := floor_y + 0.96
	player.global_position = Vector3(base_x + 3.0, floor_y + 2.0, base_z + 3.0)
	world.CombatBookUsed = false
	world.CombatBookVolumeTwoUsed = false

	var guide = _find_npc("Guide")
	assert_object(guide).override_failure_message("Missing Guide").is_not_null()
	if guide == null:
		await Helper.dispose_world(self, world)
		return
	guide.set_physics_process(false)
	guide.global_position = Vector3(base_x + 2.0, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	guide.HasMovedIn = true
	guide.HomePosition = guide.global_position
	guide.SetAi007HomeForTest(guide.global_position)
	guide.ResetAi007ForTest(1)
	guide.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Health.MaxHealth)).is_equal(250)
	assert_int(int(guide.Health.Defense)).is_equal(30)
	assert_float(float(guide.Ai007CombatDamageScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(guide.Ai007CombatChanceScale)).is_equal_approx(2.0, 0.0001)

	# Combat Books in real scene.
	world.CombatBookUsed = true
	world.CombatBookVolumeTwoUsed = true
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Health.MaxHealth)).is_equal(750)
	assert_int(int(guide.Health.Defense)).is_equal(46)
	assert_float(float(guide.Ai007CombatDamageScale)).is_equal_approx(1.5, 0.0001)
	assert_float(float(guide.Ai007CombatChanceScale)).is_equal_approx(1.28, 0.0001)
	world.CombatBookUsed = false
	world.CombatBookVolumeTwoUsed = false
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Health.MaxHealth)).is_equal(250)
	assert_int(int(guide.Health.Defense)).is_equal(30)

	var dryad = world.SpawnManager.SpawnNpcAtPosition("Dryad",
		Vector3(base_x, stand_y, base_z))
	assert_object(dryad).override_failure_message("Could not spawn Dryad").is_not_null()
	if dryad == null:
		await Helper.dispose_world(self, world)
		return
	dryad.set_physics_process(false)
	dryad.global_position = Vector3(base_x, stand_y, base_z)
	dryad.velocity = Vector3.ZERO
	dryad.HasMovedIn = true
	dryad.HomePosition = dryad.global_position
	dryad.SetAi007HomeForTest(dryad.global_position)
	dryad.ResetAi007ForTest(1)
	dryad.SetAi007StateForTest(14.0, 599.0, 0.0, 23.0, 1, 0.0, 0.0)
	dryad.AdvanceAi007ForTest(1)
	assert_int(int(dryad.Ai007RangedShots)).override_failure_message(
		"Dryad state 14 should spawn Projectile 586").is_equal(1)

	var enemy = world.SpawnManager.SpawnMinionEntity("Zombie",
		Vector3(base_x + 2.0, stand_y, base_z - 2.0))
	assert_object(enemy).override_failure_message("Could not spawn Zombie").is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	enemy.set_physics_process(false)
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	enemy.global_position = Vector3(base_x + 2.0, stand_y, base_z - 2.0)
	enemy.Health.MaxHealth = 500
	enemy.Health.CurrentHealth = 500

	var projectiles := get_tree().get_nodes_in_group("town_attack_projectile")
	assert_int(projectiles.size()).is_equal(1)
	var ward = projectiles[0]
	ward.set_physics_process(false)
	ward.AdvanceForTest(30)
	assert_bool(player.HasBuff("DryadsWard")).override_failure_message(
		"Dryad's Blessing should apply buff 165 to local player").is_true()
	assert_bool(bool(guide.DryadWardActive)).override_failure_message(
		"Dryad's Blessing should apply buff 165 to town NPCs").is_true()
	assert_bool(bool(enemy.HasDebuff("DryadsBane"))).override_failure_message(
		"Dryad's Blessing should apply buff 186 to enemies").is_true()
	assert_float(float(guide.DryadWardBuffRemaining)).is_equal_approx(2.0, 0.001)

	# Town buff 165 adds +10 ward defense in Classic and triggers CheckLifeRegen.
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Health.Defense)).override_failure_message(
		"Dryad's Blessing should add +10 Classic ward defense").is_equal(40)
	guide.Health.CurrentHealth = 100
	for _i in range(20):
		guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007FriendlyRegenHeals)).override_failure_message(
		"Guide with Dryad's Blessing regen should heal within 17 ticks").is_greater_equal(1)
	assert_int(int(guide.Health.CurrentHealth)).is_greater(100)

	# Dryad's Bane DPS in Classic with no bosses is 4 (1s = 4 damage).
	var hp_before := int(enemy.Health.CurrentHealth)
	enemy.AdvanceDebuffsForTest(1.0)
	assert_int(hp_before - int(enemy.Health.CurrentHealth)).override_failure_message(
		"Dryad's Bane should deal vanilla 4 DPS in Classic").is_equal(4)

	# Boss flags + Hardmode update town progression (ward active: 30+10+2+3+12=57).
	world.MarkBossDefeated("EyeOfCthulhu")
	world.MarkBossDefeated("QueenBee")
	world.SetHardmodeForTest(true)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Health.Defense)).override_failure_message(
		"Bosses/Hardmode/Dryad ward town defense mismatch").is_equal(57)
	assert_float(float(guide.Ai007CombatDamageScale)).is_equal_approx(1.55, 0.0001)
	assert_float(float(guide.Ai007CombatChanceScale)).is_equal_approx(
		2.0 * 0.985 * 0.985 * 0.985, 0.0001)

	await Helper.dispose_world(self, world)
