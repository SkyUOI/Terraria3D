extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _find_projectile(sprite_name: String) -> Node:
	for node in get_tree().get_nodes_in_group("pirate_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			return node
	return null

func test_ai093_ai075_runtime_ship_cannons_movement_fire_and_ship_death() -> void:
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
			npc.velocity = Vector3.ZERO
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _clear_groups(["boss", "boss_part", "pirate_ship_cannon", "pirate_projectile",
		"pirate_boss_dust", "dropped_item"])

	var base: Vector3 = player.global_position + Vector3(0.0, 10.0, -10.0)
	var ship = world.WorldEvents.SpawnPirateShipForTest(base)
	assert_object(ship).override_failure_message("Flying Dutchman 491 should spawn").is_not_null()
	if ship == null:
		await Helper.dispose_world(self, world)
		return
	# Put the target 320 px to the right on a clear horizontal line so AI_093
	# accelerates right and AI_075 cannons gain line of sight.
	player.global_position = base + Vector3(10.0, -1.5, 0.0)
	for _i in range(12):
		await get_tree().physics_frame

	assert_bool(bool(ship.IsPirateShipBoss)).is_true()
	assert_int(int(ship.PirateShipAi093SpawnedCannons)).override_failure_message(
		"AI_093 localAI0==0 should spawn 4 NPC 492 cannons").is_equal(4)
	assert_int(int(ship.PirateShipAi093TicksProcessed)).is_greater_equal(10)
	assert_bool(int(ship.PirateShipAi093SpawnedCannons) == 4).is_true()
	assert_float(float(ship.PirateShipAi093VelocityXPx)).override_failure_message(
		"AI_093 should accelerate right toward target >= 300 px away").is_greater(0.0)
	assert_float(float(ship.PirateShipAi093Rotation)).is_greater(0.0)
	assert_int(int(ship.PirateShipAi093SpriteDirection)).is_equal(-1)
	assert_float(float(ship.PirateShipAi093VelocityYScreenPx)).is_less_equal(4.0)
	assert_float(float(ship.PirateShipAi093VelocityYScreenPx)).is_greater_equal(-4.0)
	assert_float(absf(ship.global_position.z - base.z)).is_less(0.001)

	var cannons := get_tree().get_nodes_in_group("pirate_ship_cannon")
	assert_int(cannons.size()).override_failure_message(
		"Flying Dutchman should mount 4 cannon parts").is_equal(4)
	for cannon in cannons:
		assert_bool(bool(cannon.Ai075Initialized)).is_true()
		assert_int(int(cannon.Ai075TicksProcessed)).is_greater_equal(8)
		assert_int(int(cannon.Ai075Slot)).is_equal(int(cannon.CannonIndex))
		assert_int(int(cannon.Ai075Ai3)).is_greater_equal(0)
		assert_int(int(cannon.Ai075Ai3)).is_less_equal(240)
		assert_bool(int(cannon.Ai075Ai2) == 0 or int(cannon.Ai075Ai2) >= 1).is_true()

	# Slot 3 starts with ai[3] = 60*3 = 180, so it fires Projectile 240 within 70 ticks.
	var deadline: int = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and int(ship.PirateShipCannonsFired) < 1:
		await get_tree().physics_frame
	assert_int(int(ship.PirateShipCannonsFired)).override_failure_message(
		"AI_075 cannon slot 3 should fire Projectile 240 after ~60 ticks").is_greater_equal(1)
	assert_int(int(ship.PirateShipAttackCount)).is_greater_equal(1)
	assert_str(str(ship.LastPirateShipAttack)).is_equal("Cannonball")
	var cannonball = _find_projectile("Projectile_240")
	assert_object(cannonball).override_failure_message(
		"AI_075 should spawn Projectile 240").is_not_null()
	if cannonball != null:
		assert_int(int(cannonball.Damage)).is_equal(30)
		assert_bool(float(cannonball.ArcGravity) > 0.0).is_true()
		assert_bool(cannonball.global_position.distance_to(ship.global_position) < 8.0).is_true()
	for cannon in cannons:
		assert_float(absf(cannon.global_position.z - ship.global_position.z)).is_less_equal(0.40)

	# Destroying all four NPC 492 cannons triggers AI_093 StrikeNPCNoInteraction death.
	for cannon in get_tree().get_nodes_in_group("pirate_ship_cannon"):
		if is_instance_valid(cannon) and not bool(cannon.IsDead):
			cannon.set_physics_process(false)
			cannon.Health.Kill()
	for _i in range(4):
		await get_tree().physics_frame
		await get_tree().process_frame
	assert_bool(not is_instance_valid(ship) or bool(ship.IsDead)).override_failure_message(
		"AI_093 should kill the Flying Dutchman when all four cannon slots are gone").is_true()
	assert_bool(world.IsBossDefeated("PirateShip")).is_true()
	await _clear_groups(["boss", "boss_part", "pirate_ship_cannon", "pirate_projectile",
		"pirate_boss_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
