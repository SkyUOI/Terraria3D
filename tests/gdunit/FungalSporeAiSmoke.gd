extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-FUNGAL-AI050-AND-FUNGIBULB:
# - Fungi Spore (261) / Spore (265) AI_050 gravity + steering and tile-collision flag
# - Fungi Bulb (259) / Giant Fungi Bulb (260) AI_013 plant params and spore volley at 150 ticks

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func test_fungal_spore_ai050_and_giant_fungi_bulb_spore_volley() -> void:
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
	world.SpawnManager.SpawnMinion("FungiSpore", player.global_position + Vector3(6.0, 2.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var fungi_spore: Node = _find_enemy(world, "FungiSpore")
	assert_object(fungi_spore).is_not_null()
	if fungi_spore == null:
		await Helper.dispose_world(self, world)
		return
	fungi_spore.set_physics_process(false)
	assert_bool(bool(fungi_spore.IsFungalSpore)).is_true()
	assert_bool(bool(fungi_spore.FungalSporeCollidesTiles)).is_true()
	assert_bool(bool(fungi_spore.IsFlying)).is_true()
	assert_int(int(fungi_spore.Health.MaxHealth)).is_equal(1)
	assert_int(int(fungi_spore.Health.Defense)).is_equal(0)
	assert_int(int(fungi_spore.ContactDamage)).is_equal(80)

	# Align center heights so only the horizontal AI_050 steering applies.
	player.global_position = fungi_spore.global_position + Vector3(8.0, -0.3, 0.0)
	fungi_spore.ResetFungalSporeStateForTest()
	fungi_spore.AdvanceFungalSporeForTest(1)
	assert_float(float(fungi_spore.FungalSporeVelocityPxPerTick.x)).is_equal_approx(0.1, 0.0001)
	assert_float(float(fungi_spore.FungalSporeVelocityPxPerTick.y)).is_equal_approx(-0.02, 0.0001)

	# Spore (NPC 265) uses AI_050 too but ignores tile collision.
	world.SpawnManager.SpawnMinion("Spore", player.global_position + Vector3(0.0, 3.0, 6.0))
	for _i in range(8):
		await get_tree().physics_frame
	var spore: Node = _find_enemy(world, "Spore")
	assert_object(spore).is_not_null()
	if spore != null:
		spore.set_physics_process(false)
		assert_bool(bool(spore.IsFungalSpore)).is_true()
		assert_bool(bool(spore.FungalSporeCollidesTiles)).is_false()
		assert_int(int(spore.Health.MaxHealth)).is_equal(1)
		assert_int(int(spore.ContactDamage)).is_equal(70)

	# Clear for the Giant Fungi Bulb volley check.
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

	# Raise the player clear of natural terrain so the vanilla Giant Fungi
	# Bulb SolidCollision/LOS/firing-distance gate is satisfied.
	player.global_position += Vector3(0.0, 40.0, 0.0)
	world.SpawnManager.SpawnMinion("GiantFungiBulb", player.global_position + Vector3(4.0, 0.2, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var giant: Node = _find_enemy(world, "GiantFungiBulb")
	assert_object(giant).is_not_null()
	if giant != null:
		giant.set_physics_process(false)
		assert_bool(bool(giant.IsJunglePlant)).is_true()
		assert_int(int(giant.Health.MaxHealth)).is_equal(300)
		assert_int(int(giant.Health.Defense)).is_equal(20)
		assert_int(int(giant.ContactDamage)).is_equal(70)
		player.global_position = giant.global_position + Vector3(6.0, -0.2, 0.0)
		giant.ResetJunglePlantForTest()
		giant.AdvanceJunglePlantForTest(149)
		assert_int(int(giant.JunglePlantSporesSpawned)).is_equal(0)
		giant.AdvanceJunglePlantForTest(1)
		assert_int(int(giant.JunglePlantSporesSpawned)).override_failure_message(
			"Giant Fungi Bulb should launch a Fungi Spore on localAI[0] == 150").is_equal(1)
		var launched: Node = _find_enemy(world, "FungiSpore")
		assert_object(launched).is_not_null()
		if launched != null:
			assert_bool(bool(launched.IsFungalSpore)).is_true()
			var launch_velocity: Vector3 = launched.FungalSporeVelocityPxPerTick
			assert_float(launch_velocity.length()).override_failure_message(
				"Launched Fungi Spore speed should be 14 px/tick").is_equal_approx(14.0, 0.01)
		giant.SetJunglePlantShotCounterForTest(100.0)
		giant.OnDamage(1, Vector3(1.0, 0.0, 0.0), 0.0)
		assert_float(float(giant.JunglePlantShotCounter)).override_failure_message(
			"justHit should clear Giant Fungi Bulb localAI[0]").is_equal_approx(0.0, 0.001)

	# Fungi Bulb (NPC 259) AI_013 base range 100 / max speed 2 stats.
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	world.SpawnManager.SpawnMinion("FungiBulb", player.global_position + Vector3(2.0, 0.2, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var bulb: Node = _find_enemy(world, "FungiBulb")
	assert_object(bulb).is_not_null()
	if bulb != null:
		bulb.set_physics_process(false)
		assert_bool(bool(bulb.IsJunglePlant)).is_true()
		assert_int(int(bulb.Health.MaxHealth)).is_equal(90)
		assert_int(int(bulb.Health.Defense)).is_equal(4)
		assert_int(int(bulb.ContactDamage)).is_equal(24)
		player.global_position = bulb.global_position + Vector3(8.0, -0.2, 0.0)
		bulb.ResetJunglePlantForTest()
		bulb.AdvanceJunglePlantForTest(1)
		assert_float(float(bulb.JunglePlantVelocityPxPerTick.x)).is_equal_approx(0.035, 0.0001)
		bulb.ResetJunglePlantForTest()
		bulb.AdvanceJunglePlantForTest(60)
		assert_float(float(bulb.JunglePlantVelocityPxPerTick.x)).is_equal_approx(2.0, 0.001)

	await Helper.dispose_world(self, world)
