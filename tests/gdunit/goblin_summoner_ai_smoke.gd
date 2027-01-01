extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-GOBLIN-SUMMONER-FIGHTER-AI (NPC 471, AI_003_Fighters custom block):
# ground chase timer -> summon windup (+10 defense, knockback immunity) -> Shadowflame
# Apparition at 60 ticks (max 10) -> ascend -2 -> dash -3 -> descend -4 -> homing -1 and
# airborne Chaos Ball threshold. Uses a world for real SpawnManager/Enemy plumbing.

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _wait_for_ray_hit(world: Node, from: Vector3, to: Vector3, want_hit: bool,
		max_ms: int = 20000) -> bool:
	var deadline := Time.get_ticks_msec() + max_ms
	while Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
		var space: PhysicsDirectSpaceState3D = (world as Node3D).get_world_3d().direct_space_state
		var hit: Dictionary = space.intersect_ray(PhysicsRayQueryParameters3D.create(from, to))
		if (hit.size() > 0) == want_hit:
			return true
		await get_tree().create_timer(0.05).timeout
	return false

func test_goblin_summoner_ai_states_summons_and_air_defense() -> void:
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
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	# Flat stone platform high above natural terrain so the generic AI_003
	# MoveAndCollide body has a known collision surface.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(4):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 8, fy - 1, cz - 6), Vector3i(cx + 8, fy, cz + 6), stone)
	_fill_box(tool, Vector3i(cx - 8, fy + 1, cz - 6), Vector3i(cx + 8, fy + 6, cz + 6), 0)
	for _f in range(4):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = top_center + Vector3(1.0, 1.0, 0.0)
	var floor_probe: Vector3 = top_center + Vector3(0.0, 1.0, 0.0)
	assert_bool(await _wait_for_ray_hit(world, floor_probe,
		floor_probe - Vector3(0.0, 1.4, 0.0), true)).override_failure_message(
		"Arena floor collision mesh did not appear").is_true()
	await get_tree().process_frame
	await get_tree().physics_frame
	world.SpawnManager.SpawnMinion("GoblinSummoner",
		top_center + Vector3(0.0, 1.0, 0.0))
	var summoner: Node = null
	for _i in range(60):
		await get_tree().physics_frame
		summoner = _find_enemy(world, "GoblinSummoner")
		if summoner != null and is_instance_valid(summoner) and bool(summoner.Ai003Grounded):
			break
	assert_object(summoner).is_not_null()
	if summoner == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(summoner.Ai003Grounded)).override_failure_message(
		"Goblin Summoner did not land before the state-machine test").is_true()
	summoner.set_physics_process(false)
	assert_bool(bool(summoner.IsGoblinSummoner)).is_true()
	assert_bool(bool(summoner.IsAi003Fighter)).is_true()
	assert_int(int(summoner.GoblinSummonerState)).is_equal(0)
	assert_int(int(summoner.GoblinSummonerPhaseTicks)).override_failure_message(
		"AI_003 ground phase timer must tick in physics frames").is_greater(0)
	assert_int(int(summoner.Health.MaxHealth)).is_equal(2000)
	assert_int(int(summoner.Health.Defense)).is_equal(26)

	player.global_position = summoner.global_position + Vector3(4.0, 0.0, 0.0)
	summoner.SetGoblinSummonerStateForTest(0, 0)
	# Vanilla checks state stats at the start of the tick, so at tick 180 the
	# ai[3]=1 transition still has the ground defense/KB from the entry state.
	summoner.AdvanceGoblinSummonerForTest(180)
	assert_int(int(summoner.GoblinSummonerState)).is_equal(1)
	assert_int(int(summoner.GoblinSummonerPhaseTicks)).is_equal(0)
	assert_int(int(summoner.Health.Defense)).is_equal(26)
	assert_float(float(summoner.Health.KnockbackResistance)).is_equal_approx(0.65, 0.0001)
	assert_int(int(summoner.GoblinSummonerShadowFlameSummons)).is_equal(0)

	# The next tick enters ai[3]==1 stats (+10 defense, KB immunity) and
	# ticks ai[2] from 0 to 1; 59 more summon ticks reach ai[2]==60.
	summoner.AdvanceGoblinSummonerForTest(59)
	assert_int(int(summoner.Health.Defense)).is_equal(36)
	assert_float(float(summoner.Health.KnockbackResistance)).is_equal(1.0)
	assert_int(int(summoner.GoblinSummonerShadowFlameSummons)).is_equal(0)
	summoner.AdvanceGoblinSummonerForTest(1)
	assert_int(int(summoner.GoblinSummonerShadowFlameSummons)).is_equal(1)
	assert_int(int(summoner.GoblinSummonerPhaseTicks)).is_equal(60)
	await get_tree().process_frame
	await get_tree().process_frame
	var apparition: Node = _find_enemy(world, "ShadowFlameApparition")
	assert_object(apparition).is_not_null()
	if apparition != null:
		assert_int(int(apparition.Health.MaxHealth)).is_equal(180)
		assert_int(int(apparition.Health.Defense)).is_equal(18)

	summoner.AdvanceGoblinSummonerForTest(30)
	assert_int(int(summoner.GoblinSummonerState)).is_equal(-2)
	assert_int(int(summoner.GoblinSummonerPhaseTicks)).is_equal(0)
	# Entry state on the 90th summon tick was still ai[3]==1 (36 defense).
	assert_int(int(summoner.Health.Defense)).is_equal(36)
	summoner.AdvanceGoblinSummonerForTest(1)
	assert_int(int(summoner.Health.Defense)).is_equal(28)
	assert_int(int(summoner.GoblinSummonerState)).is_equal(-2)

	# -2 -> -3 requires the player center >200 px below the summoner center.
	player.global_position = summoner.global_position + Vector3(1.0, -8.0, 0.0)
	summoner.AdvanceGoblinSummonerForTest(1)
	assert_int(int(summoner.GoblinSummonerState)).is_equal(-3)
	# -3 -> -4 when the player is >300 px behind the dash direction.
	player.global_position = summoner.global_position + Vector3(-12.0, 0.0, 0.0)
	summoner.AdvanceGoblinSummonerForTest(1)
	assert_int(int(summoner.GoblinSummonerState)).is_equal(-4)

	# Airborne localAI[3] threshold spawns Chaos Ball (NPC 30).
	summoner.SetGoblinSummonerStateForTest(-1, 0)
	player.global_position = summoner.global_position + Vector3(30.0, 0.0, 0.0)
	summoner.SetGoblinSummonerChaosCounterForTest(999.0)
	summoner.AdvanceGoblinSummonerForTest(1)
	assert_int(int(summoner.GoblinSummonerChaosBallsSpawned)).is_equal(1)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_object(_find_enemy(world, "ChaosBall")).is_not_null()

	# Homing state -1 enters ground state within 500 px (15.625 world units) of the player.
	summoner.SetGoblinSummonerStateForTest(-1, 0)
	player.global_position = summoner.global_position + Vector3(10.0, 0.0, 0.0)
	summoner.AdvanceGoblinSummonerForTest(1)
	assert_int(int(summoner.GoblinSummonerState)).is_equal(0)
	# Entry state for the landing tick was airborne (28 defense); next tick restores 26.
	assert_int(int(summoner.Health.Defense)).is_equal(28)
	summoner.AdvanceGoblinSummonerForTest(1)
	assert_int(int(summoner.Health.Defense)).is_equal(26)
	await Helper.dispose_world(self, world)
