extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func test_ai016_special_fish_variants_runtime() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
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
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	var rows := [
		["Orca", 8],
		["Goldfish", 4],
		["Pufferfish", 7],
		["Dolphin", 6],
		["AnglerFish", 5],
	]
	var nodes := {}
	for row in rows:
		world.SpawnManager.SpawnMinion(str(row[0]), arena + Vector3(0.0, 0.0, rows.find(row) * 2.0))
	await get_tree().process_frame
	for row in rows:
		var id: String = str(row[0])
		var enemy = _find_enemy(id)
		assert_object(enemy).override_failure_message("Failed to spawn " + id).is_not_null()
		if enemy != null:
			enemy.set_physics_process(false)
			enemy.ResetFish016StateForTest(Vector3.ZERO)
			assert_bool(bool(enemy.IsFishAi016)).override_failure_message(id + " IsFishAi016").is_true()
			assert_int(int(enemy.Fish016Variant)).override_failure_message(
				id + " variant expected %d got %d" % [int(row[1]), int(enemy.Fish016Variant)]).is_equal(int(row[1]))
		nodes[id] = enemy

	var orca = nodes.get("Orca")
	var goldfish = nodes.get("Goldfish")
	var puffer = nodes.get("Pufferfish")
	var dolphin = nodes.get("Dolphin")
	var angler = nodes.get("AnglerFish")
	if orca == null or goldfish == null or puffer == null or dolphin == null or angler == null:
		await Helper.dispose_world(self, world)
		return

	# Orca dry land slides (*0.94, stop <0.2) and ignores flop impulse.
	orca.ResetFish016StateForTest(Vector3(1.0, 0.0, 0.0))
	orca.AdvanceFish016ForTest(1, false, false, false, false, false)
	assert_float(orca.Fish016VelocityPx.x).is_equal_approx(0.94, 0.001)
	assert_float(orca.Fish016VelocityPx.y).is_equal_approx(-0.3, 0.001)
	assert_float(orca.Fish016Rotation).is_equal_approx(0.03, 0.001)

	# Orca wet chase: 0.15 accel horizontal/vertical (target below), caps 5/3;
	# rotation clamped within +/-0.3 while chasing.
	player.global_position = orca.global_position + Vector3(4.0, -0.8, 0.0)
	orca.ResetFish016StateForTest(Vector3.ZERO)
	orca.AdvanceFish016ForTest(1, true, true, true, false, false)
	assert_float(orca.Fish016VelocityPx.x).is_equal_approx(0.15, 0.001)
	assert_float(orca.Fish016VelocityPx.y).is_equal_approx(-0.15, 0.001)
	assert_float(orca.Fish016Ai0).is_equal(0.0)
	assert_bool(absf(orca.Fish016Rotation) <= 0.3001).is_true()
	orca.ResetFish016StateForTest(Vector3(10.0, 0.0, 0.0))
	orca.AdvanceFish016ForTest(1, true, true, true, false, false)
	assert_float(orca.Fish016VelocityPx.x).is_equal_approx(5.0, 0.001)

	# Goldfish (NoChase) ignores a wet player to the right and swims along its
	# own Direction (-1): -0.1 horizontal, -0.01 vertical oscillation.
	player.global_position = goldfish.global_position + Vector3(4.0, -0.8, 0.0)
	goldfish.SetFish016SpecialStateForTest(Vector3.ZERO, -1, 0.0, 0.0, 0.0, 0.0)
	goldfish.AdvanceFish016ForTest(1, true, true, true, false, false)
	assert_float(goldfish.Fish016VelocityPx.x).is_equal_approx(-0.1, 0.001)
	assert_float(goldfish.Fish016VelocityPx.y).is_equal_approx(-0.01, 0.001)
	assert_int(int(goldfish.Fish016Direction)).is_equal(-1)

	# Pufferfish hit puff: ai[2]=1, localAI[0]=180, velocity *0.98 then wet lift +0.3.
	puffer.SetFish016SpecialStateForTest(Vector3(10.0, 0.0, 0.0), 1, 0.0, 0.0, 0.0, 0.0)
	puffer.SetFish016JustHitForTest()
	puffer.AdvanceFish016ForTest(1, true, false, false, false, false)
	assert_float(puffer.Fish016Ai2).is_equal(1.0)
	assert_float(puffer.Fish016LocalAi0).is_equal(180.0)
	assert_float(puffer.Fish016VelocityPx.x).is_equal_approx(9.8, 0.001)
	assert_float(puffer.Fish016VelocityPx.y).is_equal_approx(0.3, 0.001)
	assert_int(int(puffer.Fish016NetUpdates)).is_greater_equal(1)

	# Pufferfish timer expiry: localAI[0]=1 decrements to 0, resets to 120 and ai[2] clears.
	puffer.SetFish016SpecialStateForTest(Vector3.ZERO, 1, 0.0, 1.0, 0.0, 1.0)
	puffer.AdvanceFish016ForTest(1, false, false, false, false, false)
	assert_float(puffer.Fish016Ai2).is_equal(0.0)
	assert_float(puffer.Fish016LocalAi0).is_equal(120.0)
	assert_int(int(puffer.Fish016NetUpdates)).is_greater_equal(1)

	# Dolphin idle ai3=299 reaches threshold 300; roll 1 is forced to spout
	# state 2 because canReachUp=false; waterline snaps velocity to 2 px/tick,
	# rotation becomes -PI/5, velocity X damps 0.95 and Ai3 becomes 1.
	dolphin.SetFish016SpecialStateForTest(Vector3(2.0, 0.0, 0.0), 1, 0.0, 0.0, 299.0, 0.0)
	dolphin.AdvanceFish016SpecialForTest(1, true, true, true, false, false, false,
		true, 200.0, 141.0, 150.0, false)
	assert_float(dolphin.Fish016Ai2).is_equal(2.0)
	assert_float(dolphin.Fish016Ai3).is_equal(1.0)
	assert_float(dolphin.Fish016VelocityPx.x).is_equal_approx(1.9, 0.001)
	assert_float(dolphin.Fish016VelocityPx.y).is_equal_approx(2.0, 0.001)
	assert_float(dolphin.Fish016Rotation).is_equal_approx(-PI / 5.0, 0.001)
	assert_int(int(dolphin.Fish016NetUpdates)).is_greater_equal(1)

	# Dolphin spout sound roll at Ai3==60 (null RNG returns min 0 -> sound).
	dolphin.SetFish016SpecialStateForTest(Vector3.ZERO, 1, 0.0, 2.0, 59.0, 0.0)
	dolphin.AdvanceFish016SpecialForTest(1, true, true, true, false, false, false,
		true, 200.0, 141.0, 150.0, false)
	assert_float(dolphin.Fish016Ai3).is_equal(60.0)
	assert_int(int(dolphin.Fish016SpoutSounds)).is_greater_equal(1)
	# Vanilla SoundEngine.PlaySound(45): Dolphin spout Zombie_109 at volume 0.3 on Ambient bus.
	var sm = world.SoundManagerNode
	assert_str(str(sm.LastSpatialSound)).is_equal("Zombie_109")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.3, 0.0001)
	assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")

	# Dolphin spout exit at 300 ticks: ai2=0, ai3=0, downward push velY=-4.
	dolphin.SetFish016SpecialStateForTest(Vector3.ZERO, 1, 0.0, 2.0, 299.0, 0.0)
	dolphin.AdvanceFish016SpecialForTest(1, true, true, true, false, false, false,
		true, 200.0, 141.0, 150.0, false)
	assert_float(dolphin.Fish016Ai2).is_equal(0.0)
	assert_float(dolphin.Fish016Ai3).is_equal(0.0)
	assert_float(dolphin.Fish016VelocityPx.y).is_equal_approx(-4.0, 0.001)

	# AnglerFish on dry land flops (random -50..-20 *0.1 upward impulse then -0.3)
	# instead of sliding *0.94 like Shark/Orca.
	angler.ResetFish016StateForTest(Vector3(1.0, 0.0, 0.0))
	angler.AdvanceFish016ForTest(1, false, false, false, false, false)
	assert_float(angler.Fish016VelocityPx.y).is_between(1.65, 4.75)
	assert_float(absf(angler.Fish016VelocityPx.x)).is_less_equal(2.0)

	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
