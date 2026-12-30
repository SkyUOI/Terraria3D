extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_combat() -> void:
	for group in ["enemy", "dropped_item", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	for node in get_tree().get_nodes_in_group("placed_doors"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _collider_half_height(enemy: Node) -> float:
	var collider_node = enemy.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.95

func _spawn_fighter(world: Node, type_id: String, pos: Vector3) -> Node:
	world.SpawnManager.SpawnMinion(type_id, pos)
	var enemy := _find_enemy(type_id)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.velocity = Vector3.ZERO
		var ai_node = enemy.get_node_or_null("Ai")
		if ai_node != null:
			ai_node.set_physics_process(false)
			ai_node.set_process(false)
		enemy.global_position = pos
	return enemy

func _place_fighter(enemy: Node, x: float, z: float, floor_y: float, heading: Vector3) -> void:
	var half := _collider_half_height(enemy)
	enemy.global_position = Vector3(x, floor_y + half + 0.02, z)
	enemy.velocity = Vector3.ZERO
	enemy.ResetAi003FighterForTest(heading)

func _free_enemy(enemy: Node) -> void:
	if enemy != null and is_instance_valid(enemy):
		enemy.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _settle_voxels() -> void:
	for _f in range(20):
		await get_tree().process_frame
		await get_tree().physics_frame
	# Voxel mesh/collision rebuild can lag under heavy parallel test load;
	# allow a short wall-time flush in addition to the frame yield.
	await get_tree().create_timer(0.15).timeout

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

func test_ai003_fighter_runtime_chase_day_step_wall_ledge_door_and_hit() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _free_combat()

	# Build a flat stone arena 20 m above the natural surface so all movement is on a known grid.
	# Move the player's VoxelViewer up first and let chunks stream so block collision is live.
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
	_fill_box(tool, Vector3i(cx - 10, fy - 1, cz - 7), Vector3i(cx + 10, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 10, fy + 1, cz - 7), Vector3i(cx + 10, fy + 7, cz + 7), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	var edge_x := base_x + 10.5 * 0.5

	# Profiles, handoff, AI controller disabled on real spawned fighters.
	var roster := [
		["Zombie", 1.0],
		["Skeleton", 1.5],
		["ArmoredSkeleton", 2.0],
		["Mummy", 1.0],
		["TheGroom", 1.0],
		["Crawdad", 1.0],
		["Crawdad2", 1.0],
		["PossessedArmor", 1.5],
		["AngryBones", 1.5],
		["AngryBonesBig", 2.0],
		["AngryBonesBigMuscle", 1.75],
		["AngryBonesBigHelmet", 1.25],
		["RustyArmoredBonesAxe", 2.0],
		["RustyArmoredBonesFlail", 1.0],
		["RustyArmoredBonesSword", 1.5],
		["RustyArmoredBonesSwordNoArmor", 3.0],
		["BlueArmoredBones", 1.25],
		["BlueArmoredBonesMace", 3.0],
		["BlueArmoredBonesNoPants", 3.25],
		["BlueArmoredBonesSword", 2.0],
		["HellArmoredBones", 2.75],
		["HellArmoredBonesSpikeShield", 1.8],
		["HellArmoredBonesMace", 1.3],
		["HellArmoredBonesSword", 2.5],
		["BloodZombie", 2.0],
		["Werewolf", 2.0],
		["CorruptBunny", 1.5],
		["CorruptPenguin", 1.5],
		["CrimsonBunny", 1.5],
		["CrimsonPenguin", 1.5],
		["SnowFlinx", 1.5],
		["Nymph", 2.0],
		["BoneLee", 5.0],
		["Fritz", 4.0],
		["CochinealBeetle", 1.5],
		["CyanBeetle", 1.5],
		["LacBeetle", 1.5],
		["SeaSnail", 0.5],
		["AnomuraFungus", 2.0],
		["MushiLadybug", 3.0],
		["Psycho", 3.75],
		["Nailhead", 0.75],
		["ZombieMerman", 1.5],
		["CreatureFromTheDeep", 2.0],
		["ThePossessed", 3.25],
		["Eyezor", 1.0],
		["IceGolem", 1.0],
		["GraniteGolem", 1.5],
		["Clown", 2.0],
		["Crab", 0.5],
		["SwampThing", 3.0],
		["Frankenstein", 2.0],
		["FaceMonster", 1.5],
		["Lihzahrd", 1.5],
		["LihzahrdCrawler", 4.0],
		["ChaosElemental", 3.0],
		["Medusa", 1.5],
		["Butcher", 3.0],
	]
	for row in roster:
		var enemy = _spawn_fighter(world, str(row[0]), Vector3(base_x, floor_y + 1.2, base_z))
		assert_object(enemy).override_failure_message("Failed to spawn " + str(row[0])).is_not_null()
		if enemy != null:
			assert_bool(bool(enemy.IsAi003Fighter)).override_failure_message(
				str(row[0]) + " should use AI_003 fighter component").is_true()
			assert_float(float(enemy.Ai003BaseMaxSpeedPx)).override_failure_message(
				str(row[0]) + " speed profile mismatch").is_equal_approx(float(row[1]), 0.001)
			if str(row[0]).begins_with("Crawdad"):
				assert_bool(bool(enemy.Ai003HasSwipeAttack)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_float(float(enemy.Ai003SwipeRangePx)).is_equal_approx(42.0, 0.001)
			if str(row[0]) == "Psycho":
				assert_bool(bool(enemy.Ai003HasPsychoStealth)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
			if str(row[0]) == "MushiLadybug":
				assert_bool(bool(enemy.Ai003HasMushiJump)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
			if str(row[0]) == "ZombieMerman":
				assert_bool(bool(enemy.Ai003HasZombieMerman)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_true()
			if str(row[0]) == "CreatureFromTheDeep":
				assert_bool(bool(enemy.Ai003HasCreatureFromTheDeep)).is_true()
				assert_bool(bool(enemy.Ai003HasZombieMerman)).is_false()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_true()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
			if str(row[0]) == "ThePossessed":
				assert_bool(bool(enemy.Ai003HasThePossessed)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
			if str(row[0]) == "Eyezor":
				assert_bool(bool(enemy.Ai003HasEyezor)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
			if str(row[0]) == "IceGolem":
				assert_bool(bool(enemy.Ai003HasIceGolem)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
			if str(row[0]) == "GraniteGolem":
				assert_bool(bool(enemy.Ai003HasGraniteGolem)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
			if str(row[0]) == "Clown":
				assert_bool(bool(enemy.Ai003HasClown)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
			if str(row[0]) == "Crab":
				assert_bool(bool(enemy.Ai003HasCrab)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_true()
			if str(row[0]) == "SwampThing":
				assert_bool(bool(enemy.Ai003HasSwampThing)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
			if str(row[0]) == "Frankenstein":
				assert_bool(bool(enemy.Ai003HasFrankenstein)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_true()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
				assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_false()
			if str(row[0]) == "FaceMonster":
				assert_bool(bool(enemy.Ai003HasFaceMonster)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_true()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
				assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_true()
			if str(row[0]) == "Lihzahrd":
				assert_bool(bool(enemy.Ai003HasLihzahrd)).is_true()
				assert_bool(bool(enemy.Ai003HasLihzahrdCrawler)).is_false()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_true()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
				assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_true()
			if str(row[0]) == "LihzahrdCrawler":
				assert_bool(bool(enemy.Ai003HasLihzahrdCrawler)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
				assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_true()
			if str(row[0]) == "ChaosElemental":
				assert_bool(bool(enemy.Ai003HasChaosElemental)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
				assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_true()
			if str(row[0]) == "Medusa":
				assert_bool(bool(enemy.Ai003HasMedusa)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_false()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
				assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_false()
			if str(row[0]) == "Butcher":
				assert_bool(bool(enemy.Ai003HasButcher)).is_true()
				assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_true()
				assert_bool(bool(enemy.Ai003DoorNeedsBloodMoon)).is_false()
			var ai_node = enemy.get_node_or_null("Ai")
			if ai_node != null:
				assert_bool(ai_node.is_physics_processing()).is_false()
			await _free_enemy(enemy)

	# Night chase +X for Zombie.
	world.DayCycleNode.SetMinutes(0.0)
	var zombie = _spawn_fighter(world, "Zombie", Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(zombie).is_not_null()
	if zombie != null:
		_place_fighter(zombie, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = zombie.global_position + Vector3(4.0, 0.0, 0.0)
		var z_start: Vector3 = zombie.global_position
		zombie.AdvanceAi003FighterForTest(30)
		assert_float(zombie.global_position.x).override_failure_message(
			"Zombie should chase toward player +X at night").is_greater(z_start.x + 0.2)
		assert_float(zombie.Ai003VelocityPx.x).is_equal_approx(1.0, 0.05)
		assert_bool(bool(zombie.Ai003DespawnEncouraged)).is_false()
		assert_float(zombie.Ai003Ai3).is_equal_approx(0.0, 0.01)

		# Day surface discouragement: same orientation, player behind, walk +X not toward player.
		world.DayCycleNode.SetMinutes(600.0)
		_place_fighter(zombie, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = zombie.global_position + Vector3(-3.0, 0.0, 0.0)
		var day_start: Vector3 = zombie.global_position
		zombie.AdvanceAi003FighterForTest(20)
		assert_bool(bool(zombie.Ai003DespawnEncouraged)).override_failure_message(
			"Day surface Zombie must raise EncourageDespawn").is_true()
		assert_float(zombie.global_position.x).is_greater(day_start.x + 0.05)
		assert_float(zombie.Ai003VelocityPx.x).is_greater(0.0)
		await _free_enemy(zombie)

	# Day-immune ArmoredSkeleton still targets the player behind it and can lunge.
	var armored = _spawn_fighter(world, "ArmoredSkeleton", Vector3(base_x, floor_y + 1.2, base_z))
	assert_object(armored).is_not_null()
	if armored != null:
		_place_fighter(armored, base_x, base_z, floor_y, Vector3.RIGHT)
		player.global_position = armored.global_position + Vector3(-3.0, 0.0, 0.0)
		var a_start: Vector3 = armored.global_position
		armored.AdvanceAi003FighterForTest(60)
		assert_bool(bool(armored.Ai003DespawnEncouraged)).is_false()
		assert_float(armored.global_position.x).override_failure_message(
			"ArmoredSkeleton is exempt from daytime discouragement and should chase -X").is_less(a_start.x - 0.3)
		assert_int(int(armored.Ai003Lunges)).is_greater_equal(1)
		await _free_enemy(armored)

	# Skeleton 3D heading +Z acceleration/chase.
	world.DayCycleNode.SetMinutes(0.0)
	var skeleton = _spawn_fighter(world, "Skeleton", Vector3(base_x, floor_y + 1.2, base_z - 1.5))
	assert_object(skeleton).is_not_null()
	if skeleton != null:
		_place_fighter(skeleton, base_x, base_z - 1.5, floor_y, Vector3.BACK)
		player.global_position = skeleton.global_position + Vector3(0.0, 0.0, 4.0)
		var s_start: Vector3 = skeleton.global_position
		skeleton.AdvanceAi003FighterForTest(30)
		assert_float(skeleton.global_position.z).override_failure_message(
			"Skeleton should chase along +Z toward player").is_greater(s_start.z + 0.3)
		assert_float(skeleton.Ai003VelocityPx.z).is_equal_approx(1.5, 0.05)
		assert_float(absf(skeleton.global_position.x - s_start.x)).is_less(0.05)
		await _free_enemy(skeleton)

	# One-voxel step-up: snap onto the stone cell without a jump.
	var step_z0 := cz - 1
	var step_z1 := cz + 1
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 3, fy + 1, step_z1), stone)
	await _settle_voxels()
	var step_top_world: Vector3 = terrain.to_global(Vector3(cx + 2.75, fy + 2.0, cz + 0.5))
	assert_bool(await _wait_for_ray_hit(world,
		step_top_world + Vector3.UP * 1.0, step_top_world - Vector3.UP * 0.2,
		true)).override_failure_message("Voxel step collision mesh did not appear").is_true()
	var stepper = _spawn_fighter(world, "Zombie", Vector3(base_x + 0.25, floor_y + 1.2, base_z))
	assert_object(stepper).is_not_null()
	if stepper != null:
		_place_fighter(stepper, base_x + 0.25, base_z, floor_y, Vector3.RIGHT)
		stepper.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(0.5, 0.0, 0.0), Vector3.RIGHT)
		player.global_position = stepper.global_position + Vector3(4.0, 0.0, 0.0)
		var step_start: Vector3 = stepper.global_position
		stepper.AdvanceAi003FighterForTest(30)
		assert_int(int(stepper.Ai003StepUps)).override_failure_message(
			"Zombie should snap up the 1-voxel step").is_greater_equal(1)
		assert_float(stepper.global_position.y).is_greater(step_start.y + 0.4)
		assert_float(stepper.global_position.x).is_greater(step_start.x + 0.05)
		await _free_enemy(stepper)
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 3, fy + 1, step_z1), 0)
	await _settle_voxels()
	assert_bool(await _wait_for_ray_hit(world,
		step_top_world + Vector3.UP * 1.0, step_top_world - Vector3.UP * 0.2,
		false)).override_failure_message("Voxel step collision mesh did not clear").is_true()

	# Three-voxel wall: head cell + clear above-head cell => vanilla -7 jump.
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 2, fy + 3, step_z1), stone)
	await _settle_voxels()
	var jumper = _spawn_fighter(world, "Zombie", Vector3(base_x + 0.25, floor_y + 1.2, base_z))
	assert_object(jumper).is_not_null()
	if jumper != null:
		_place_fighter(jumper, base_x + 0.25, base_z, floor_y, Vector3.RIGHT)
		player.global_position = jumper.global_position + Vector3(4.0, 0.0, 0.0)
		jumper.AdvanceAi003FighterForTest(1)
		assert_int(int(jumper.Ai003Jumps)).is_equal(1)
		assert_int(int(jumper.Ai003StepUps)).is_equal(0)
		assert_float(jumper.Ai003VelocityPx.y).override_failure_message(
			"3-voxel wall should use -7 (+0.3 gravity => 6.7 px/tick up)").is_equal_approx(6.7, 0.05)
		await _free_enemy(jumper)
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 2, fy + 3, step_z1), 0)
	await _settle_voxels()

	# Platform edge overflow: target at same height => ledge jump -8 and horizontal *1.5.
	var ledger = _spawn_fighter(world, "Zombie", Vector3(edge_x - 0.42, floor_y + 1.2, base_z))
	assert_object(ledger).is_not_null()
	if ledger != null:
		_place_fighter(ledger, edge_x - 0.42, base_z, floor_y, Vector3.RIGHT)
		player.global_position = Vector3(edge_x + 2.0, ledger.global_position.y - 0.1, base_z)
		ledger.AdvanceAi003FighterForTest(1)
		assert_int(int(ledger.Ai003Jumps)).override_failure_message(
			"Zombie at a 2-tile gap with target at/above feet should ledge-jump").is_equal(1)
		assert_float(ledger.Ai003VelocityPx.y).is_equal_approx(7.7, 0.05)
		assert_float(ledger.Ai003VelocityPx.x).is_equal_approx(0.105, 0.005)
		await _free_enemy(ledger)

	# Armed zombie swipe: trigger -> active 1.5x ContactDamage -> 20-tick window.
	world.DayCycleNode.SetMinutes(0.0)
	var armed = _spawn_fighter(world, "ArmedZombie", Vector3(base_x, floor_y + 1.2, base_z))
	assert_object(armed).is_not_null()
	if armed != null:
		_place_fighter(armed, base_x, base_z, floor_y, Vector3.RIGHT)
		assert_bool(bool(armed.IsAi003Fighter)).is_true()
		assert_bool(bool(armed.Ai003HasSwipeAttack)).is_true()
		assert_bool(bool(armed.Ai003DoorPushAllowed)).is_false()
		assert_float(float(armed.Ai003BaseMaxSpeedPx)).is_equal_approx(1.0, 0.001)
		var armed_base_damage := int(armed.Ai003BaseContactDamage)
		assert_int(armed_base_damage).override_failure_message(
			"ArmedZombie vanilla defDamage is 14").is_equal(14)
		assert_int(int(armed.ContactDamage)).is_equal(armed_base_damage)
		armed.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(0.5, 0.0, 0.0), Vector3.RIGHT)
		player.global_position = armed.global_position + Vector3(1.0, 0.0, 0.0)
		armed.AdvanceAi003FighterForTest(1)
		assert_float(float(armed.Ai003Ai2)).override_failure_message(
			"Armed zombie should start swipe ai[2]=1 in range at night").is_equal_approx(1.0, 0.001)
		assert_bool(bool(armed.Ai003SwipeActive)).is_false()
		assert_int(int(armed.ContactDamage)).is_equal(armed_base_damage)
		assert_float(float(armed.Ai003VelocityPx.x)).is_equal_approx(0.399, 0.005)
		armed.AdvanceAi003FighterForTest(1)
		assert_float(float(armed.Ai003Ai2)).is_equal_approx(2.0, 0.001)
		assert_bool(bool(armed.Ai003SwipeActive)).is_true()
		assert_int(int(armed.ContactDamage)).is_equal(int(armed_base_damage * 1.5))
		assert_float(float(armed.Ai003Ai3)).is_equal_approx(1.0, 0.01)
		armed.AdvanceAi003FighterForTest(18)
		assert_float(float(armed.Ai003Ai2)).override_failure_message(
			"Swipe should end at 20 ticks").is_equal_approx(0.0, 0.001)
		assert_int(int(armed.ContactDamage)).is_equal(int(armed_base_damage * 1.5))
		armed.AdvanceAi003FighterForTest(1)
		assert_bool(bool(armed.Ai003SwipeActive)).is_false()
		assert_int(int(armed.ContactDamage)).is_equal(armed_base_damage)

		# Daytime above surface never triggers swipe.
		world.DayCycleNode.SetMinutes(600.0)
		_place_fighter(armed, base_x, base_z, floor_y, Vector3.RIGHT)
		armed.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(0.5, 0.0, 0.0), Vector3.RIGHT)
		player.global_position = armed.global_position + Vector3(1.0, 0.0, 0.0)
		armed.AdvanceAi003FighterForTest(2)
		assert_float(float(armed.Ai003Ai2)).is_equal_approx(0.0, 0.001)
		assert_bool(bool(armed.Ai003SwipeActive)).is_false()
		assert_int(int(armed.ContactDamage)).is_equal(armed_base_damage)
		await _free_enemy(armed)
	world.DayCycleNode.SetMinutes(0.0)

	# Crawdad 494/495: armed swipe branch uses 42 px range instead of 50.
	world.DayCycleNode.SetMinutes(0.0)
	var crawdad = _spawn_fighter(world, "Crawdad", Vector3(base_x, floor_y + 1.2, base_z))
	assert_object(crawdad).is_not_null()
	if crawdad != null:
		_place_fighter(crawdad, base_x, base_z, floor_y, Vector3.RIGHT)
		assert_bool(bool(crawdad.Ai003HasSwipeAttack)).is_true()
		assert_bool(bool(crawdad.Ai003DoorPushAllowed)).is_false()
		assert_float(float(crawdad.Ai003SwipeRangePx)).is_equal_approx(42.0, 0.001)
		var crawdad_base_damage := int(crawdad.Ai003BaseContactDamage)
		assert_int(crawdad_base_damage).override_failure_message(
			"Crawdad vanilla defDamage is 28").is_equal(28)
		crawdad.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(0.5, 0.0, 0.0), Vector3.RIGHT)
		player.global_position = crawdad.global_position + Vector3(1.2, 0.0, 0.0) # 38.4 px < 42
		crawdad.AdvanceAi003FighterForTest(1)
		assert_float(float(crawdad.Ai003Ai2)).override_failure_message(
			"Crawdad should trigger swipe inside 42 px").is_equal_approx(1.0, 0.001)
		crawdad.ResetAi003FighterForTest(Vector3.RIGHT)
		crawdad.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(0.5, 0.0, 0.0), Vector3.RIGHT)
		player.global_position = crawdad.global_position + Vector3(1.4, 0.0, 0.0) # 44.8 px > 42
		crawdad.AdvanceAi003FighterForTest(1)
		assert_float(float(crawdad.Ai003Ai2)).override_failure_message(
			"Crawdad must not trigger swipe outside 42 px").is_equal_approx(0.0, 0.001)
		# Active swipe damage uses floor(28 * 1.5) = 42.
		crawdad.ResetAi003FighterForTest(Vector3.RIGHT)
		player.global_position = crawdad.global_position + Vector3(1.2, 0.0, 0.0)
		crawdad.SetAi003FighterStateForTest(0.0, 0.0, 1.0, 0.0, Vector3(1.0, 0.0, 0.0), Vector3.RIGHT)
		crawdad.AdvanceAi003FighterForTest(1)
		assert_bool(bool(crawdad.Ai003SwipeActive)).is_true()
		assert_int(int(crawdad.ContactDamage)).is_equal(42)
		await _free_enemy(crawdad)

	# BloodZombie 489: classic max speed scales down with center distance.
	world.DayCycleNode.SetMinutes(0.0)
	var blood = _spawn_fighter(world, "BloodZombie", Vector3(base_x - 2.5, floor_y + 1.2, base_z))
	assert_object(blood).is_not_null()
	if blood != null:
		_place_fighter(blood, base_x - 2.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = blood.global_position + Vector3(3.0, 0.0, 0.0)
		blood.AdvanceAi003FighterForTest(30)
		assert_float(float(blood.Ai003VelocityPx.x)).override_failure_message(
			"Close BloodZombie should accelerate toward ~1.8 px/tick classic cap").is_greater(1.6)
		assert_float(float(blood.Ai003VelocityPx.x)).is_less(2.01)
		blood.ResetAi003FighterForTest(Vector3.RIGHT)
		player.global_position = blood.global_position + Vector3(20.0, 0.0, 0.0)
		blood.AdvanceAi003FighterForTest(30)
		assert_float(float(blood.Ai003VelocityPx.x)).override_failure_message(
			"Far BloodZombie distance clamp should cap at 0.8 px/tick").is_equal_approx(0.8, 0.03)
		await _free_enemy(blood)

	# Fritz 462 runtime charger leap: close target + speed 4 -> 7 px/tick and
	# +4.5 up (then gravity 4.2); BoneLee 287 runtime leap -> 9.6 x / 4.1 y.
	world.DayCycleNode.SetMinutes(0.0)
	var fritz = _spawn_fighter(world, "Fritz", Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(fritz).is_not_null()
	if fritz != null:
		_place_fighter(fritz, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		assert_bool(bool(fritz.Ai003HasSwipeAttack)).is_false()
		fritz.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(4.0, 0.0, 0.0), Vector3.RIGHT)
		player.global_position = fritz.global_position + Vector3(3.0, 0.0, 0.0)
		fritz.AdvanceAi003FighterForTest(1)
		assert_int(int(fritz.Ai003Jumps)).is_equal(1)
		assert_float(float(fritz.Ai003VelocityPx.x)).is_equal_approx(7.0, 0.05)
		assert_float(float(fritz.Ai003VelocityPx.y)).is_equal_approx(4.2, 0.05)
		await _free_enemy(fritz)
	var bone_lee = _spawn_fighter(world, "BoneLee", Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(bone_lee).is_not_null()
	if bone_lee != null:
		_place_fighter(bone_lee, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		bone_lee.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(1.0, 0.0, 0.0), Vector3.RIGHT)
		player.global_position = bone_lee.global_position + Vector3(3.0, 0.0, 0.0)
		bone_lee.AdvanceAi003FighterForTest(1)
		assert_int(int(bone_lee.Ai003Lunges)).is_equal(1)
		assert_float(float(bone_lee.Ai003VelocityPx.x)).is_equal_approx(9.6, 0.1)
		assert_float(float(bone_lee.Ai003VelocityPx.y)).is_equal_approx(4.1, 0.05)
		await _free_enemy(bone_lee)

	# MushiLadybug 258: grounded jump when target center is >50px above enemy top.
	var mushi = _spawn_fighter(world, "MushiLadybug", Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(mushi).is_not_null()
	if mushi != null:
		_place_fighter(mushi, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		mushi.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(0.5, 0.0, 0.0), Vector3.RIGHT)
		player.global_position = mushi.global_position + Vector3(1.0, 2.6, 0.0)
		mushi.AdvanceAi003FighterForTest(1)
		assert_int(int(mushi.Ai003Jumps)).is_equal(1)
		assert_float(float(mushi.Ai003VelocityPx.y)).is_equal_approx(6.7, 0.05)
		await _free_enemy(mushi)

	# Psycho 466: hidden stationary -> 16-tick alpha fade -> active speed 3.75.
	var psycho = _spawn_fighter(world, "Psycho", Vector3(base_x - 2.0, floor_y + 1.2, base_z))
	assert_object(psycho).is_not_null()
	if psycho != null:
		_place_fighter(psycho, base_x - 2.0, base_z, floor_y, Vector3.RIGHT)
		assert_bool(bool(psycho.Ai003HasPsychoStealth)).is_true()
		assert_bool(bool(psycho.Ai003DoorPushAllowed)).is_false()
		player.global_position = psycho.global_position + Vector3(10.0, 0.0, 0.0)
		var psycho_hidden_x: float = psycho.global_position.x
		psycho.AdvanceAi003FighterForTest(1)
		assert_float(float(psycho.Ai003Ai2)).is_equal_approx(0.0, 0.001)
		assert_float(float(psycho.Ai003Alpha)).is_equal_approx(200.0, 0.001)
		assert_float(float(psycho.Ai003VisualOpacity)).is_equal_approx(1.0 - 200.0 / 255.0, 0.001)
		assert_float(psycho.global_position.x).is_equal_approx(psycho_hidden_x, 0.001)
		player.global_position = psycho.global_position + Vector3(2.0, 0.0, 0.0)
		psycho.AdvanceAi003FighterForTest(1)
		assert_float(float(psycho.Ai003Ai2)).is_equal_approx(-16.0, 0.001)
		assert_float(float(psycho.Ai003Alpha)).is_equal_approx(200.0, 0.001)
		psycho.AdvanceAi003FighterForTest(15)
		assert_float(float(psycho.Ai003Ai2)).is_equal_approx(-1.0, 0.001)
		assert_float(float(psycho.Ai003Alpha)).is_equal_approx(20.0, 0.001)
		psycho.AdvanceAi003FighterForTest(1)
		assert_float(float(psycho.Ai003Ai2)).is_equal_approx(1.0, 0.001)
		assert_float(float(psycho.Ai003Alpha)).is_equal_approx(8.0, 0.001)
		assert_float(float(psycho.Ai003VelocityPx.x)).is_equal_approx(2.0, 0.05)
		psycho.AdvanceAi003FighterForTest(1)
		assert_float(float(psycho.Ai003Alpha)).is_equal_approx(0.0, 0.001)
		assert_float(float(psycho.Ai003VisualOpacity)).is_equal_approx(1.0, 0.001)
		assert_float(float(psycho.Ai003VelocityPx.x)).is_equal_approx(2.07, 0.02)
		await _free_enemy(psycho)

	# ZombieMerman 586: spawn burst/fade, wet swim, exit burst, special jump.
	var merman = _spawn_fighter(world, "ZombieMerman", Vector3(base_x, floor_y + 1.2, base_z))
	assert_object(merman).is_not_null()
	if merman != null:
		assert_bool(bool(merman.Ai003HasZombieMerman)).is_true()
		assert_float(float(merman.Ai003BaseMaxSpeedPx)).is_equal_approx(1.5, 0.001)
		_place_fighter(merman, base_x - 2.0, base_z, floor_y, Vector3.RIGHT)
		assert_float(float(merman.Ai003Alpha)).is_equal_approx(255.0, 0.001)
		player.global_position = merman.global_position + Vector3(4.0, 0.0, 0.0)
		merman.AdvanceAi003FighterForTest(1)
		assert_float(float(merman.Ai003Alpha)).is_equal_approx(240.0, 0.001)
		assert_float(float(merman.Ai003VelocityPx.y)).is_equal_approx(5.7, 0.05)
		assert_int(int(merman.Ai003Jumps)).is_equal(1)

		# Wet swim in a pool high above the arena (no overlap with later tests).
		var water_center := Vector3(base_x, floor_y + 25.0, base_z)
		world.FluidSystem.AddFluidBox("TestMermanWater", 1, water_center, Vector3(12.0, 6.0, 6.0))
		player.global_position = water_center + Vector3(6.0, 0.0, 0.0)
		merman.global_position = water_center
		merman.ResetAi003FighterForTest(Vector3.RIGHT)
		await get_tree().physics_frame
		merman.AdvanceAi003FighterForTest(1)
		assert_bool(bool(merman.Ai003WasWet)).override_failure_message(
			"ZombieMerman center inside water volume must be wet").is_true()
		assert_float(float(merman.Ai003VelocityPx.y)).is_equal_approx(4.8, 0.05)
		var wet_x0: float = merman.global_position.x
		merman.AdvanceAi003FighterForTest(30)
		assert_bool(bool(merman.Ai003WasWet)).is_true()
		assert_float(float(merman.Ai003Alpha)).is_equal_approx(0.0, 0.001)
		assert_float(float(merman.Ai003VelocityPx.x)).is_between(4.0, 5.2)
		assert_float(float(merman.Ai003VelocityPx.y)).is_between(-1.5, 0.5)
		assert_float(merman.global_position.x).is_greater(wet_x0 + 2.0)
		assert_float(merman.global_position.y).is_greater(water_center.y + 0.2)
		var wet_vx := float(merman.Ai003VelocityPx.x)
		var wet_vy := float(merman.Ai003VelocityPx.y)
		var wet_speed := sqrt(wet_vx * wet_vx + wet_vy * wet_vy)
		var exit_speed := minf(15.0, wet_speed * 2.0)

		# Dry above the pool: exit burst doubles speed (cap 15) and gravity resumes.
		merman.global_position = water_center + Vector3(0.0, 4.0, 0.0)
		player.global_position = merman.global_position + Vector3(6.0, 0.0, 0.0)
		merman.AdvanceAi003FighterForTest(1)
		assert_bool(bool(merman.Ai003WasWet)).is_false()
		assert_float(float(merman.Ai003VelocityPx.x)).is_equal_approx(
			wet_vx / wet_speed * exit_speed, 0.05)
		assert_float(float(merman.Ai003VelocityPx.y)).is_equal_approx(
			wet_vy / wet_speed * exit_speed - 0.3, 0.05)

		# Special elevated-target jump (Classic too): 12-tile gap -> 11 px/tick up.
		# Use the untouched left half of the arena (the right side hosted the
		# transient step/wall voxel edits earlier).
		var merman_half := _collider_half_height(merman)
		merman.global_position = Vector3(base_x - 2.0, floor_y + merman_half + 0.02, base_z)
		merman.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		var self_bottom: float = merman.global_position.y - merman_half
		player.global_position = Vector3(merman.global_position.x + 1.0,
			self_bottom + 6.5 + float(player.FeetOffsetY), merman.global_position.z)
		var jumps_before := int(merman.Ai003Jumps)
		merman.AdvanceAi003FighterForTest(1)
		assert_int(int(merman.Ai003Jumps)).override_failure_message(
			"Elevated target 12 tiles above with LOS should trigger ZombieMerman jump").is_equal(jumps_before + 1)
		assert_float(float(merman.Ai003VelocityPx.y)).is_equal_approx(10.7, 0.1)
		await _free_enemy(merman)

	# Butcher 460: accel ramp, airborne knockback resist and difficulty scaling.
	var butcher = _spawn_fighter(world, "Butcher", Vector3(base_x, floor_y + 1.2, base_z))
	assert_object(butcher).is_not_null()
	if butcher != null:
		assert_bool(bool(butcher.Ai003HasButcher)).is_true()
		assert_float(float(butcher.Ai003BaseMaxSpeedPx)).is_equal_approx(3.0, 0.001)
		world.SetWorldDifficulty("Classic")
		_place_fighter(butcher, base_x, base_z, floor_y, Vector3.LEFT)
		player.global_position = butcher.global_position + Vector3(-4.0, 0.0, 0.0)
		var butcher_start: Vector3 = butcher.global_position
		# Start moving left (not at rest) so the first tick has no rest hop:
		# -.2 - .1 = -.3. Left half of the arena is untouched by voxel edits.
		butcher.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		butcher.AdvanceAi003FighterForTest(1)
		assert_float(float(butcher.Ai003VelocityPx.x)).is_equal_approx(-0.3, 0.01)
		assert_float(float(butcher.Health.KnockbackResistance)).is_equal_approx(0.75, 0.001)
		butcher.AdvanceAi003FighterForTest(29)
		assert_float(absf(float(butcher.Ai003VelocityPx.x))).is_greater(2.5)
		assert_float(absf(float(butcher.Ai003VelocityPx.x))).is_less_equal(3.01)
		assert_float(butcher.global_position.x).is_less(butcher_start.x - 1.0)
		# Airborne velocity => vanilla knockBackResist=0 => repo resistance 1.0.
		butcher.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(0.0, 1.0, 0.0), Vector3.RIGHT)
		butcher.AdvanceAi003FighterForTest(1)
		assert_float(float(butcher.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
		# Grounded difficulty scaling: 0.25 * 0.9 Expert = 0.225 => resistance 0.775.
		world.SetWorldDifficulty("Expert")
		_place_fighter(butcher, base_x, base_z, floor_y, Vector3.RIGHT)
		butcher.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		butcher.AdvanceAi003FighterForTest(1)
		assert_float(float(butcher.Health.KnockbackResistance)).is_equal_approx(0.775, 0.001)
		world.SetWorldDifficulty("Master")
		_place_fighter(butcher, base_x, base_z, floor_y, Vector3.RIGHT)
		butcher.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		butcher.AdvanceAi003FighterForTest(1)
		assert_float(float(butcher.Health.KnockbackResistance)).is_equal_approx(0.8, 0.001)
		world.SetWorldDifficulty("Classic")
		await _free_enemy(butcher)

	# CreatureFromTheDeep 461: dry speed/knockback, wet 19/20 swim, cap-10 exit.
	var deep = _spawn_fighter(world, "CreatureFromTheDeep", Vector3(base_x, floor_y + 1.2, base_z))
	assert_object(deep).is_not_null()
	if deep != null:
		assert_bool(bool(deep.Ai003HasCreatureFromTheDeep)).is_true()
		assert_bool(bool(deep.Ai003DoorPushAllowed)).is_true()
		assert_bool(bool(deep.Ai003DoorNeedsBloodMoon)).is_false()
		world.SetWorldDifficulty("Classic")
		_place_fighter(deep, base_x, base_z, floor_y, Vector3.LEFT)
		player.global_position = deep.global_position + Vector3(-4.0, 0.0, 0.0)
		var deep_start: Vector3 = deep.global_position
		deep.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		deep.AdvanceAi003FighterForTest(1)
		assert_float(float(deep.Ai003VelocityPx.x)).is_equal_approx(-0.27, 0.01)
		assert_float(float(deep.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
		deep.AdvanceAi003FighterForTest(29)
		assert_float(absf(float(deep.Ai003VelocityPx.x))).is_equal_approx(2.0, 0.05)
		assert_float(deep.global_position.x).is_less(deep_start.x - 0.8)
		# Dry difficulty scaling: 0.4 * 0.9 Expert=.36 => repo .64; Master .32 => .68.
		world.SetWorldDifficulty("Expert")
		_place_fighter(deep, base_x, base_z, floor_y, Vector3.LEFT)
		player.global_position = deep.global_position + Vector3(-4.0, 0.0, 0.0)
		deep.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.LEFT)
		deep.AdvanceAi003FighterForTest(1)
		assert_float(float(deep.Health.KnockbackResistance)).is_equal_approx(0.64, 0.001)
		world.SetWorldDifficulty("Master")
		_place_fighter(deep, base_x, base_z, floor_y, Vector3.LEFT)
		player.global_position = deep.global_position + Vector3(-4.0, 0.0, 0.0)
		deep.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.LEFT)
		deep.AdvanceAi003FighterForTest(1)
		assert_float(float(deep.Health.KnockbackResistance)).is_equal_approx(0.68, 0.001)
		world.SetWorldDifficulty("Classic")
		# Wet form: pool high above arena, 19/20 steering toward +X target.
		var deep_water_center := Vector3(base_x, floor_y + 25.0, base_z)
		world.FluidSystem.AddFluidBox("TestDeepWater", 1, deep_water_center, Vector3(24.0, 10.0, 10.0))
		player.global_position = deep_water_center + Vector3(10.0, 0.0, 0.0)
		deep.global_position = deep_water_center
		deep.ResetAi003FighterForTest(Vector3.RIGHT)
		await get_tree().physics_frame
		deep.AdvanceAi003FighterForTest(1)
		assert_bool(bool(deep.Ai003WasWet)).is_true()
		assert_float(float(deep.Ai003VelocityPx.x)).is_equal_approx(0.25, 0.01)
		assert_float(float(deep.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
		assert_float(float(deep.Ai003Alpha)).is_equal_approx(0.0, 0.001)
		var deep_wet_x0: float = deep.global_position.x
		deep.AdvanceAi003FighterForTest(40)
		assert_bool(bool(deep.Ai003WasWet)).is_true()
		assert_float(float(deep.Ai003VelocityPx.x)).is_greater(4.0)
		assert_float(float(deep.Ai003VelocityPx.x)).is_less_equal(5.0)
		assert_float(absf(float(deep.Ai003VelocityPx.y))).is_less(0.2)
		assert_float(deep.global_position.x).is_greater(deep_wet_x0 + 2.0)
		var deep_vx := float(deep.Ai003VelocityPx.x)
		var deep_vy := float(deep.Ai003VelocityPx.y)
		var deep_speed := sqrt(deep_vx * deep_vx + deep_vy * deep_vy)
		var deep_exit_speed := minf(10.0, deep_speed * 2.0)
		# Dry above pool: cap-10 exit burst, gravity resumes, dry knockback .6.
		deep.global_position = deep_water_center + Vector3(0.0, 6.0, 0.0)
		player.global_position = deep.global_position + Vector3(6.0, 0.0, 0.0)
		deep.AdvanceAi003FighterForTest(1)
		assert_bool(bool(deep.Ai003WasWet)).is_false()
		assert_float(float(deep.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
		assert_float(float(deep.Ai003VelocityPx.x)).is_equal_approx(
			deep_vx / deep_speed * deep_exit_speed, 0.05)
		assert_float(float(deep.Ai003VelocityPx.y)).is_equal_approx(
			deep_vy / deep_speed * deep_exit_speed - 0.3, 0.05)
		await _free_enemy(deep)

	# ThePossessed 469: flag8=false, wall bounce, wall dash and knockback.
	var possessed = _spawn_fighter(world, "ThePossessed",
		Vector3(base_x - 2.5, floor_y + 1.2, base_z))
	assert_object(possessed).is_not_null()
	if possessed != null:
		assert_bool(bool(possessed.Ai003HasThePossessed)).is_true()
		assert_bool(bool(possessed.Ai003DoorPushAllowed)).is_false()
		var wall_solid := Vector3i(cx - 5, fy, cz)
		var wall_normal := Vector3i(0, 1, 0)
		assert_bool(world.Walls.PlaceWall(wall_solid, wall_normal, "WoodWall")).is_true()
		world.SetWorldDifficulty("Classic")
		_place_fighter(possessed, base_x - 2.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = possessed.global_position + Vector3(3.0, 0.0, 0.0)
		possessed.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		possessed.AdvanceAi003FighterForTest(1)
		assert_int(int(possessed.Ai003Jumps)).override_failure_message(
			"Near wall at Y==0 should wall-bounce +4.6 up").is_equal(1)
		assert_float(float(possessed.Ai003VelocityPx.y)).is_equal_approx(4.3, 0.1)
		assert_float(float(possessed.Health.KnockbackResistance)).is_equal_approx(0.55, 0.001)
		# Dry difficulty scaling: 0.45*0.9 Expert=.405 => repo .595; Master .36 => .64.
		world.SetWorldDifficulty("Expert")
		_place_fighter(possessed, base_x - 2.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = possessed.global_position + Vector3(3.0, 0.0, 0.0)
		possessed.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		possessed.AdvanceAi003FighterForTest(1)
		assert_float(float(possessed.Health.KnockbackResistance)).is_equal_approx(0.595, 0.001)
		world.SetWorldDifficulty("Master")
		_place_fighter(possessed, base_x - 2.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = possessed.global_position + Vector3(3.0, 0.0, 0.0)
		possessed.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		possessed.AdvanceAi003FighterForTest(1)
		assert_float(float(possessed.Health.KnockbackResistance)).is_equal_approx(0.64, 0.001)
		world.SetWorldDifficulty("Classic")
		# Falling near wall arms + starts dash; next tick gets dash knockback immunity.
		_place_fighter(possessed, base_x - 2.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = possessed.global_position + Vector3(3.0, 0.0, 0.0)
		possessed.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(0.0, -0.5, 0.0), Vector3.RIGHT)
		possessed.AdvanceAi003FighterForTest(1)
		assert_bool(bool(possessed.Ai003DashActive)).override_failure_message(
			"Falling near wall with target LOS should start ThePossessed dash").is_true()
		var dash_vx1 := float(possessed.Ai003VelocityPx.x)
		assert_float(dash_vx1).is_greater(0.0)
		possessed.AdvanceAi003FighterForTest(1)
		assert_bool(bool(possessed.Ai003DashActive)).is_true()
		assert_float(float(possessed.Ai003VelocityPx.x)).is_greater(dash_vx1)
		assert_float(float(possessed.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
		# Removing the wall ends the dash and restores grounded knockback.
		assert_bool(world.Walls.RemoveWall(wall_solid, wall_normal)).is_true()
		possessed.AdvanceAi003FighterForTest(1)
		assert_bool(bool(possessed.Ai003DashActive)).is_false()
		possessed.AdvanceAi003FighterForTest(1)
		assert_float(float(possessed.Health.KnockbackResistance)).is_equal_approx(0.55, 0.001)
		# No wall nearby: moving without a wall does not bounce (use non-zero
		# horizontal velocity to avoid the generic first-tick rest hop).
		_place_fighter(possessed, base_x - 2.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = possessed.global_position + Vector3(3.0, 0.0, 0.0)
		possessed.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(0.2, 0.0, 0.0), Vector3.RIGHT)
		var jumps_without_wall := int(possessed.Ai003Jumps)
		possessed.AdvanceAi003FighterForTest(1)
		assert_int(int(possessed.Ai003Jumps)).is_equal(jumps_without_wall)
		assert_float(float(possessed.Ai003VelocityPx.y)).is_equal_approx(0.0, 0.001)
		await _free_enemy(possessed)

	# Eyezor 251: life-scaled speed, 75-tick cooldown fire, Projectile 83 EyeLaser.
	var eyezor = _spawn_fighter(world, "Eyezor",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(eyezor).is_not_null()
	if eyezor != null:
		assert_bool(bool(eyezor.Ai003HasEyezor)).is_true()
		assert_bool(bool(eyezor.Ai003DoorPushAllowed)).is_false()
		eyezor.Ai003AttackRollOverride = 60 # threshold 60*1 + 15 = 75 at full life
		world.SetWorldDifficulty("Classic")
		_place_fighter(eyezor, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = eyezor.global_position + Vector3(-4.0, 0.0, 0.0)
		eyezor.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		var eyezor_start: Vector3 = eyezor.global_position
		var before_eye_proj := {}
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				before_eye_proj[node.get_instance_id()] = true
		eyezor.AdvanceAi003FighterForTest(1)
		assert_float(float(eyezor.Ai003VelocityPx.x)).is_equal_approx(-0.28, 0.01)
		eyezor.AdvanceAi003FighterForTest(74)
		assert_int(int(eyezor.Ai003EyezorShotsFired)).override_failure_message(
			"Eyezor should fire Projectile 83 on tick 75 at full life").is_equal(1)
		assert_int(int(eyezor.Ai003EyezorLastShotDamage)).is_equal(30)
		assert_float(float(eyezor.Ai003VelocityPx.x)).is_equal_approx(-1.0, 0.03)
		assert_float(eyezor.global_position.x).is_less(eyezor_start.x - 1.0)
		var eyezor_last_speed_px: float = eyezor.Ai003EyezorLastShotVelocityPx.length()
		assert_float(eyezor_last_speed_px).is_equal_approx(15.0, 0.05)
		var eye_shot := []
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node) and not before_eye_proj.has(node.get_instance_id()):
				eye_shot.append(node)
		assert_int(eye_shot.size()).is_equal(1)
		if eye_shot.size() == 1:
			var proj = eye_shot[0]
			assert_str(str(proj.SpriteName)).is_equal("Projectile_83")
			assert_int(int(proj.Damage)).is_equal(30)
			assert_float(proj.Velocity.length()).is_equal_approx(45.0 * 0.03125 * 60.0, 0.5)
			assert_float(float(proj.LifeSeconds)).is_equal_approx(600.0 / 180.0, 0.01)
			assert_float(float(proj.Velocity.x)).is_less(0.0)
			proj.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		# Expert/Master hostile projectile damage scaling: 30 -> 60 / 90.
		world.SetWorldDifficulty("Expert")
		_place_fighter(eyezor, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = eyezor.global_position + Vector3(-4.0, 0.0, 0.0)
		eyezor.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		eyezor.AdvanceAi003FighterForTest(75)
		assert_int(int(eyezor.Ai003EyezorShotsFired)).is_equal(1)
		assert_int(int(eyezor.Ai003EyezorLastShotDamage)).is_equal(60)
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				node.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		world.SetWorldDifficulty("Master")
		_place_fighter(eyezor, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = eyezor.global_position + Vector3(-4.0, 0.0, 0.0)
		eyezor.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		eyezor.AdvanceAi003FighterForTest(75)
		assert_int(int(eyezor.Ai003EyezorShotsFired)).is_equal(1)
		assert_int(int(eyezor.Ai003EyezorLastShotDamage)).is_equal(90)
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				node.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		world.SetWorldDifficulty("Classic")
		await _free_enemy(eyezor)

	# IceGolem 243: 60-tick cooldown fire, Projectile 257 FrostBeam with Chilled/Frozen.
	var ice_golem = _spawn_fighter(world, "IceGolem",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(ice_golem).is_not_null()
	if ice_golem != null:
		assert_bool(bool(ice_golem.Ai003HasIceGolem)).is_true()
		assert_bool(bool(ice_golem.Ai003DoorPushAllowed)).is_false()
		ice_golem.Ai003AttackRollOverride = 30 # threshold 30*1 + 30 = 60 at full life
		world.SetWorldDifficulty("Classic")
		player.RemoveBuff("Frozen")
		_place_fighter(ice_golem, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = ice_golem.global_position + Vector3(-4.0, 0.0, 0.0)
		ice_golem.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		var ice_start: Vector3 = ice_golem.global_position
		var before_ice_proj := {}
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				before_ice_proj[node.get_instance_id()] = true
		ice_golem.AdvanceAi003FighterForTest(1)
		assert_float(float(ice_golem.Ai003VelocityPx.x)).is_equal_approx(-0.27, 0.01)
		ice_golem.AdvanceAi003FighterForTest(59)
		assert_int(int(ice_golem.Ai003IceGolemShotsFired)).override_failure_message(
			"IceGolem should fire Projectile 257 on tick 60 at full life").is_equal(1)
		assert_int(int(ice_golem.Ai003IceGolemLastShotDamage)).is_equal(32)
		assert_float(float(ice_golem.Ai003VelocityPx.x)).is_equal_approx(-1.0, 0.03)
		assert_float(ice_golem.global_position.x).is_less(ice_start.x - 1.0)
		var ice_last_speed_px: float = ice_golem.Ai003IceGolemLastShotVelocityPx.length()
		assert_float(ice_last_speed_px).is_equal_approx(15.0, 0.05)
		var ice_shot := []
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node) and not before_ice_proj.has(node.get_instance_id()):
				ice_shot.append(node)
		assert_int(ice_shot.size()).is_equal(1)
		if ice_shot.size() == 1:
			var proj = ice_shot[0]
			assert_str(str(proj.SpriteName)).is_equal("Projectile_257")
			assert_int(int(proj.Damage)).is_equal(32)
			assert_float(proj.Velocity.length()).is_equal_approx(30.0 * 0.03125 * 60.0, 0.5)
			assert_float(float(proj.LifeSeconds)).is_equal_approx(600.0 / 120.0, 0.01)
			assert_float(float(proj.Velocity.x)).is_less(0.0)
			assert_str(str(proj.HitBuffId)).is_equal("Chilled")
			assert_float(float(proj.HitBuffDurationSeconds)).is_equal_approx(45.0, 0.01)
			assert_str(str(proj.SecondaryHitBuffId)).is_equal("Frozen")
			assert_float(float(proj.SecondaryHitBuffDurationSeconds)).is_equal_approx(1.0, 0.01)
			assert_float(float(proj.SecondaryHitBuffChance)).is_equal_approx(0.2, 0.001)
			proj.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		# Expert/Master hostile projectile damage scaling: 32 -> 64 / 96.
		world.SetWorldDifficulty("Expert")
		player.RemoveBuff("Frozen")
		_place_fighter(ice_golem, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = ice_golem.global_position + Vector3(-4.0, 0.0, 0.0)
		ice_golem.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		ice_golem.AdvanceAi003FighterForTest(60)
		assert_int(int(ice_golem.Ai003IceGolemShotsFired)).is_equal(1)
		assert_int(int(ice_golem.Ai003IceGolemLastShotDamage)).is_equal(64)
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				node.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		world.SetWorldDifficulty("Master")
		player.RemoveBuff("Frozen")
		_place_fighter(ice_golem, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = ice_golem.global_position + Vector3(-4.0, 0.0, 0.0)
		ice_golem.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		ice_golem.AdvanceAi003FighterForTest(60)
		assert_int(int(ice_golem.Ai003IceGolemShotsFired)).is_equal(1)
		assert_int(int(ice_golem.Ai003IceGolemLastShotDamage)).is_equal(96)
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				node.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		world.SetWorldDifficulty("Classic")
		await _free_enemy(ice_golem)

	# GraniteGolem 482: justHit charge, stone timer -120, DamageImmune, exit kick.
	var granite = _spawn_fighter(world, "GraniteGolem",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(granite).is_not_null()
	if granite != null:
		assert_bool(bool(granite.Ai003HasGraniteGolem)).is_true()
		assert_bool(bool(granite.Ai003DoorPushAllowed)).is_false()
		world.SetWorldDifficulty("Classic")
		_place_fighter(granite, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = granite.global_position + Vector3(-4.0, 0.0, 0.0)
		granite.SetAi003FighterStateForTest(0.0, 0.0, 290.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		granite.OnDamage(1, Vector3.ZERO, 0.0)
		granite.AdvanceAi003FighterForTest(1)
		assert_float(float(granite.Ai003Ai2)).is_equal_approx(306.0, 0.01)
		assert_float(float(granite.Ai003VelocityPx.x)).is_equal_approx(-0.27, 0.01)
		assert_bool(bool(granite.DamageImmune)).is_false()
		# Next grounded tick enters stone (-120) and continues normal AI that tick.
		granite.AdvanceAi003FighterForTest(1)
		assert_float(float(granite.Ai003Ai2)).is_equal_approx(-120.0, 0.01)
		assert_float(float(granite.Ai003VelocityPx.x)).is_equal_approx(-0.34, 0.01)
		assert_bool(bool(granite.DamageImmune)).is_false()
		# Next tick sets DamageImmune=true and runs stone deceleration early-return.
		granite.AdvanceAi003FighterForTest(1)
		assert_bool(bool(granite.DamageImmune)).is_true()
		assert_float(float(granite.Ai003Ai2)).is_equal_approx(-119.0, 0.01)
		assert_float(float(granite.Ai003VelocityPx.x)).is_equal_approx(-0.306, 0.01)
		var granite_hp := int(granite.Health.CurrentHealth)
		granite.TakeDamage(10, Vector3.LEFT, 1.0, 0)
		assert_int(int(granite.Health.CurrentHealth)).override_failure_message(
			"GraniteGolem stone form must block damage").is_equal(granite_hp)
		# 119 more ticks reach ai2=0 with exit kick -0.3 (heading left).
		granite.AdvanceAi003FighterForTest(119)
		assert_float(float(granite.Ai003Ai2)).is_equal_approx(0.0, 0.01)
		assert_float(float(granite.Ai003VelocityPx.x)).is_equal_approx(-0.301, 0.02)
		assert_bool(bool(granite.DamageImmune)).is_true()
		granite.AdvanceAi003FighterForTest(1)
		assert_bool(bool(granite.DamageImmune)).is_false()
		assert_float(float(granite.Ai003Ai2)).is_equal_approx(1.0, 0.01)
		await _free_enemy(granite)

	# Clown 109: timer >60 throws HappyBomb 75 (fuse 300, 80 damage) or spawns 378.
	var clown = _spawn_fighter(world, "Clown",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(clown).is_not_null()
	if clown != null:
		assert_bool(bool(clown.Ai003HasClown)).is_true()
		assert_bool(bool(clown.Ai003DoorPushAllowed)).is_false()
		world.SetWorldDifficulty("Classic")
		clown.Ai003ClownAttackRollOverride = 1 # force bomb branch
		_place_fighter(clown, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = clown.global_position + Vector3(-4.0, 0.0, 0.0)
		clown.SetAi003FighterStateForTest(0.0, 0.0, 60.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		var before_clown_proj := {}
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				before_clown_proj[node.get_instance_id()] = true
		clown.AdvanceAi003FighterForTest(1)
		assert_int(int(clown.Ai003ClownBombsThrown)).is_equal(1)
		assert_int(int(clown.Ai003ClownTeethSpawned)).is_equal(0)
		assert_float(float(clown.Ai003Ai2)).is_equal_approx(0.0, 0.01)
		var clown_projectiles := []
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node) and not before_clown_proj.has(node.get_instance_id()):
				clown_projectiles.append(node)
		assert_int(clown_projectiles.size()).is_equal(1)
		if clown_projectiles.size() == 1:
			var bomb = clown_projectiles[0]
			assert_str(str(bomb.SpriteName)).is_equal("Projectile_75")
			assert_int(int(bomb.TreeShakeProjectileId)).is_equal(75)
			assert_int(int(bomb.TreeShakeTimeLeftTicks)).is_equal(300)
			assert_int(int(bomb.TreeShakeConfiguredBaseDamage)).is_equal(80)
			var bomb_px_speed: Vector3 = bomb.Velocity / (0.03125 * 60.0)
			assert_float(bomb_px_speed.x).is_less(-2.9)
			assert_float(bomb_px_speed.x).is_greater(-7.1)
			assert_float(bomb_px_speed.y).is_greater(5.9)
			assert_float(bomb_px_speed.y).is_less(8.1)
			bomb.AdvanceTreeShakeForTest(300)
			assert_bool(bool(bomb.TreeShakeExploded)).is_true()
			assert_int(int(bomb.TreeShakeLastExplosionBaseDamage)).is_equal(80)
			if is_instance_valid(bomb) and not bomb.is_queued_for_deletion():
				bomb.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		# 1/5 roll with no 378 spawns ChatteringTeethBomb and sets ai2=-120.
		clown.Ai003ClownAttackRollOverride = 0
		_place_fighter(clown, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = clown.global_position + Vector3(-4.0, 0.0, 0.0)
		clown.SetAi003FighterStateForTest(0.0, 0.0, 60.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		clown.AdvanceAi003FighterForTest(1)
		assert_int(int(clown.Ai003ClownTeethSpawned)).is_equal(1)
		assert_int(int(clown.Ai003ClownBombsThrown)).is_equal(0)
		assert_float(float(clown.Ai003Ai2)).is_equal_approx(-120.0, 0.01)
		var teeth = _find_enemy("ChatteringTeethBomb")
		assert_object(teeth).override_failure_message(
			"Clown 1/5 roll should spawn ChatteringTeethBomb 378").is_not_null()
		if teeth != null:
			teeth.set_physics_process(false)
		# Existing 378 forces bomb branch even when the roll is 0.
		var proj_count_before := 0
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				proj_count_before += 1
		clown.SetAi003FighterStateForTest(0.0, 0.0, 60.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		clown.AdvanceAi003FighterForTest(1)
		assert_int(int(clown.Ai003ClownBombsThrown)).is_equal(1)
		assert_int(int(clown.Ai003ClownTeethSpawned)).is_equal(1)
		assert_float(float(clown.Ai003Ai2)).is_equal_approx(0.0, 0.01)
		var proj_count_after := 0
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				proj_count_after += 1
		assert_int(proj_count_after).is_greater(proj_count_before)
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				node.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		# Out-of-range >910px resets ai2=0 without spawning.
		clown.Ai003ClownAttackRollOverride = 1
		_place_fighter(clown, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = clown.global_position + Vector3(35.0, 0.0, 0.0)
		clown.SetAi003FighterStateForTest(0.0, 0.0, 60.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		clown.AdvanceAi003FighterForTest(1)
		assert_float(float(clown.Ai003Ai2)).is_equal_approx(0.0, 0.01)
		assert_int(int(clown.Ai003ClownBombsThrown)).is_equal(0)
		assert_int(int(clown.Ai003ClownTeethSpawned)).is_equal(0)
		# Expert/Master bomb damage override scales 160 / 240.
		player.global_position = clown.global_position + Vector3(-4.0, 0.0, 0.0)
		world.SetWorldDifficulty("Expert")
		_place_fighter(clown, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = clown.global_position + Vector3(-4.0, 0.0, 0.0)
		clown.SetAi003FighterStateForTest(0.0, 0.0, 60.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		clown.AdvanceAi003FighterForTest(1)
		var expert_bomb = null
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node) and str(node.SpriteName) == "Projectile_75":
				expert_bomb = node
		assert_object(expert_bomb).is_not_null()
		if expert_bomb != null:
			assert_int(int(expert_bomb.TreeShakeConfiguredBaseDamage)).is_equal(160)
			expert_bomb.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		world.SetWorldDifficulty("Master")
		_place_fighter(clown, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = clown.global_position + Vector3(-4.0, 0.0, 0.0)
		clown.SetAi003FighterStateForTest(0.0, 0.0, 60.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		clown.AdvanceAi003FighterForTest(1)
		var master_bomb = null
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node) and str(node.SpriteName) == "Projectile_75":
				master_bomb = node
		assert_object(master_bomb).is_not_null()
		if master_bomb != null:
			assert_int(int(master_bomb.TreeShakeConfiguredBaseDamage)).is_equal(240)
			master_bomb.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		world.SetWorldDifficulty("Classic")
		if teeth != null and is_instance_valid(teeth):
			await _free_enemy(teeth)
		await _free_enemy(clown)

	# Crab 67: slow .5 speed, day-immune chase, flag8=false.
	var crab = _spawn_fighter(world, "Crab",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(crab).is_not_null()
	if crab != null:
		assert_bool(bool(crab.Ai003HasCrab)).is_true()
		assert_bool(bool(crab.Ai003DoorPushAllowed)).is_false()
		world.DayCycleNode.SetMinutes(600.0)
		_place_fighter(crab, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		player.global_position = crab.global_position + Vector3(-3.0, 0.0, 0.0)
		crab.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		var crab_start: Vector3 = crab.global_position
		crab.AdvanceAi003FighterForTest(1)
		assert_float(float(crab.Ai003VelocityPx.x)).is_equal_approx(-0.23, 0.01)
		crab.AdvanceAi003FighterForTest(39)
		assert_float(absf(float(crab.Ai003VelocityPx.x))).is_equal_approx(0.5, 0.02)
		assert_float(crab.global_position.x).is_less(crab_start.x - 0.25)
		assert_bool(bool(crab.Ai003DespawnEncouraged)).override_failure_message(
			"Crab is NotDiscouraged during daytime").is_false()
		world.DayCycleNode.SetMinutes(0.0)
		await _free_enemy(crab)

	# SwampThing 166: ambush wait state, 0.9 decay, 0.1 exit kick, cancel rules.
	var swamp = _spawn_fighter(world, "SwampThing",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(swamp).is_not_null()
	if swamp != null:
		assert_bool(bool(swamp.Ai003HasSwampThing)).is_true()
		assert_bool(bool(swamp.Ai003DoorPushAllowed)).is_false()
		world.SetWorldDifficulty("Classic")
		_place_fighter(swamp, base_x - 1.5, base_z, floor_y, Vector3.LEFT)
		# Put target below the arena floor so center ray LOS is blocked.
		player.global_position = swamp.global_position + Vector3(3.0, -3.0, 0.0)
		swamp.Ai003SwampAmbushRollOverride = 0
		swamp.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-0.5, 0.0, 0.0), Vector3.LEFT)
		swamp.AdvanceAi003FighterForTest(1)
		assert_float(float(swamp.Ai003Ai2)).is_less(-58.0)
		assert_float(float(swamp.Ai003Ai2)).is_greater(-481.0)
		assert_float(float(swamp.Ai003VelocityPx.x)).is_equal_approx(-0.45, 0.01)
		assert_float(float(swamp.Ai003Heading.x)).is_greater(0.9)
		assert_float(float(swamp.Ai003VelocityPx.y)).is_equal_approx(0.0, 0.001)
		# Next tick without new roll keeps decaying and advances timer by 1.
		swamp.Ai003SwampAmbushRollOverride = 1
		var ambush_before := float(swamp.Ai003Ai2)
		swamp.AdvanceAi003FighterForTest(1)
		assert_float(float(swamp.Ai003Ai2)).is_equal_approx(ambush_before + 1.0, 0.01)
		assert_float(float(swamp.Ai003VelocityPx.x)).is_equal_approx(-0.405, 0.01)
		# Reaching 0 on exit tick sets velocity 0.1 toward facing (right).
		swamp.SetAi003FighterStateForTest(0.0, 0.0, -1.0, 0.0,
			Vector3(-0.2, 0.0, 0.0), Vector3.LEFT)
		swamp.AdvanceAi003FighterForTest(1)
		assert_float(float(swamp.Ai003Ai2)).is_equal_approx(0.0, 0.01)
		assert_float(float(swamp.Ai003VelocityPx.x)).is_equal_approx(0.1, 0.01)
		assert_float(float(swamp.Ai003Heading.x)).is_greater(0.9)
		# justHit cancels ambush and normal AI + reversal x.99 run same tick:
		# (-.5 * .99) + .07 = -.425 toward facing right.
		swamp.SetAi003FighterStateForTest(0.0, 0.0, -100.0, 0.0,
			Vector3(-0.5, 0.0, 0.0), Vector3.LEFT)
		swamp.OnDamage(1, Vector3.ZERO, 0.0)
		swamp.AdvanceAi003FighterForTest(1)
		assert_float(float(swamp.Ai003Ai2)).is_equal_approx(0.0, 0.01)
		assert_float(float(swamp.Ai003VelocityPx.x)).is_equal_approx(-0.425, 0.02)
		assert_float(float(swamp.Ai003Heading.x)).is_greater(0.9)
		swamp.Ai003SwampAmbushRollOverride = -1
		await _free_enemy(swamp)

	# Frankenstein 162: speed 2, day-discouraged surface walk, night chase.
	var frank = _spawn_fighter(world, "Frankenstein",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(frank).is_not_null()
	if frank != null:
		assert_bool(bool(frank.Ai003HasFrankenstein)).is_true()
		assert_bool(bool(frank.Ai003DoorPushAllowed)).is_true()
		world.SetWorldDifficulty("Classic")
		world.DayCycleNode.SetMinutes(600.0)
		_place_fighter(frank, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = frank.global_position + Vector3(-3.0, 0.0, 0.0)
		var frank_day_start: Vector3 = frank.global_position
		frank.AdvanceAi003FighterForTest(30)
		assert_bool(bool(frank.Ai003DespawnEncouraged)).override_failure_message(
			"Day surface Frankenstein must raise EncourageDespawn").is_true()
		assert_float(frank.Ai003VelocityPx.x).is_equal_approx(2.0, 0.02)
		assert_float(frank.global_position.x).is_greater(frank_day_start.x + 0.1)
		world.DayCycleNode.SetMinutes(0.0)
		_place_fighter(frank, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = frank.global_position + Vector3(4.0, 0.0, 0.0)
		frank.AdvanceAi003FighterForTest(30)
		assert_bool(bool(frank.Ai003DespawnEncouraged)).is_false()
		assert_float(frank.Ai003VelocityPx.x).is_equal_approx(2.0, 0.02)
		await _free_enemy(frank)

	# FaceMonster 181: speed 1.5 and NotDiscouraged daytime target chase.
	# Keep runtime actors on the untouched left half of the arena (the right
	# half had temporary wall/step voxels whose collision mesh can lag under
	# heavy parallel test load).
	var face = _spawn_fighter(world, "FaceMonster",
		Vector3(base_x - 0.5, floor_y + 1.2, base_z))
	assert_object(face).is_not_null()
	if face != null:
		assert_bool(bool(face.Ai003HasFaceMonster)).is_true()
		assert_bool(bool(face.Ai003DoorPushAllowed)).is_true()
		world.DayCycleNode.SetMinutes(600.0)
		_place_fighter(face, base_x - 0.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = face.global_position + Vector3(-4.0, 0.0, 0.0)
		var face_start: Vector3 = face.global_position
		face.AdvanceAi003FighterForTest(30)
		assert_bool(bool(face.Ai003DespawnEncouraged)).override_failure_message(
			"FaceMonster is NotDiscouraged during daytime").is_false()
		assert_float(face.Ai003Heading.x).is_less(-0.9)
		assert_float(face.Ai003VelocityPx.x).is_equal_approx(-1.5, 0.03)
		assert_float(face.global_position.x).is_less(face_start.x - 0.1)
		await _free_enemy(face)

	# LihzahrdCrawler 199: speed 4, grounded reversal x.8, day-immune chase.
	var crawler = _spawn_fighter(world, "LihzahrdCrawler",
		Vector3(base_x - 0.25, floor_y + 1.2, base_z))
	assert_object(crawler).is_not_null()
	if crawler != null:
		assert_bool(bool(crawler.Ai003HasLihzahrdCrawler)).is_true()
		assert_bool(bool(crawler.Ai003DoorPushAllowed)).is_false()
		world.DayCycleNode.SetMinutes(600.0)
		_place_fighter(crawler, base_x - 0.25, base_z, floor_y, Vector3.RIGHT)
		player.global_position = crawler.global_position + Vector3(-4.5, 0.0, 0.0)
		var crawler_start: Vector3 = crawler.global_position
		crawler.AdvanceAi003FighterForTest(40)
		assert_bool(bool(crawler.Ai003DespawnEncouraged)).override_failure_message(
			"LihzahrdCrawler is NotDiscouraged during daytime").is_false()
		assert_float(crawler.Ai003Heading.x).is_less(-0.9)
		assert_float(crawler.Ai003VelocityPx.x).is_equal_approx(-4.0, 0.03)
		assert_float(crawler.global_position.x).is_less(crawler_start.x - 0.5)
		# Over-speed >4 at Y==0 drags by x0.8: 5 -> 4.
		_place_fighter(crawler, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = crawler.global_position + Vector3(4.0, 0.0, 0.0)
		crawler.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(5.0, 0.0, 0.0), Vector3.RIGHT)
		crawler.AdvanceAi003FighterForTest(1)
		assert_float(crawler.Ai003VelocityPx.x).is_equal_approx(4.0, 0.02)
		# Grounded reversal x0.8 before +0.1: -1 -> -0.7.
		crawler.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(-1.0, 0.0, 0.0), Vector3.RIGHT)
		crawler.AdvanceAi003FighterForTest(1)
		assert_float(crawler.Ai003VelocityPx.x).is_equal_approx(-0.7, 0.02)
		world.DayCycleNode.SetMinutes(0.0)
		await _free_enemy(crawler)

	# Lihzahrd 198 -> LihzahrdCrawler 199 at <=55% life: same entity, stats,
	# sprite/model swapped, and crawler speed starts on the transform tick.
	var lihz = _spawn_fighter(world, "Lihzahrd",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(lihz).is_not_null()
	if lihz != null:
		assert_bool(bool(lihz.Ai003HasLihzahrd)).is_true()
		assert_bool(bool(lihz.Ai003HasLihzahrdCrawler)).is_false()
		assert_bool(bool(lihz.Ai003DoorPushAllowed)).is_true()
		world.SetWorldDifficulty("Classic")
		world.DayCycleNode.SetMinutes(600.0)
		_place_fighter(lihz, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = lihz.global_position + Vector3(4.0, 0.0, 0.0)
		# 221/400 > 55%: stays Lihzahrd.
		lihz.Health.CurrentHealth = 221
		lihz.AdvanceAi003FighterForTest(1)
		assert_str(str(lihz.TypeId)).is_equal("Lihzahrd")
		assert_bool(bool(lihz.Ai003HasLihzahrd)).is_true()
		assert_int(int(lihz.Ai003LihzahrdTransforms)).is_equal(0)
		assert_int(int(lihz.Health.CurrentHealth)).is_equal(221)
		# 220/400 == 55%: Transform(199) resets ai and continues as crawler.
		var lihz_id := lihz.get_instance_id()
		lihz.Health.CurrentHealth = 220
		lihz.SetAi003FighterStateForTest(2.0, 5.0, 30.0, 45.0,
			Vector3(1.0, 0.0, 0.0), Vector3.RIGHT)
		lihz.AdvanceAi003FighterForTest(1)
		assert_bool(is_instance_valid(lihz)).is_true()
		assert_int(lihz.get_instance_id()).is_equal(lihz_id)
		assert_str(str(lihz.TypeId)).is_equal("LihzahrdCrawler")
		assert_bool(bool(lihz.Ai003HasLihzahrd)).is_false()
		assert_bool(bool(lihz.Ai003HasLihzahrdCrawler)).is_true()
		assert_bool(bool(lihz.Ai003DoorPushAllowed)).is_false()
		assert_bool(bool(lihz.Ai003DayDiscouragedImmune)).is_true()
		assert_float(float(lihz.Ai003BaseMaxSpeedPx)).is_equal_approx(4.0, 0.001)
		assert_int(int(lihz.Ai003LihzahrdTransforms)).is_equal(1)
		assert_float(float(lihz.Ai003VelocityPx.x)).is_equal_approx(1.1, 0.02)
		assert_float(float(lihz.Ai003Ai1)).is_equal_approx(0.0, 0.001)
		assert_float(float(lihz.Ai003Ai2)).is_equal_approx(0.0, 0.001)
		assert_int(int(lihz.Health.MaxHealth)).is_equal(400)
		assert_int(int(lihz.Health.CurrentHealth)).is_equal(220)
		assert_int(int(lihz.Health.Defense)).is_equal(30)
		assert_float(float(lihz.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
		assert_int(int(lihz.ContactDamage)).is_equal(60)
		var lihz_sprite = lihz.get_node_or_null("Hd2dSprite")
		assert_object(lihz_sprite).is_not_null()
		if lihz_sprite != null:
			assert_str(str(lihz_sprite.SpriteName)).is_equal("NPC_199")
			assert_int(int(lihz_sprite.TotalFrames)).is_equal(8)
		var model_count := 0
		for child in lihz.get_children():
			if str(child.name) == "Enemy3dModel":
				model_count += 1
		assert_int(model_count).is_equal(1)
		# No retrigger once crawler; transform counter stays one.
		lihz.AdvanceAi003FighterForTest(2)
		assert_int(int(lihz.Ai003LihzahrdTransforms)).is_equal(1)
		assert_str(str(lihz.TypeId)).is_equal("LihzahrdCrawler")
		world.DayCycleNode.SetMinutes(0.0)
		await _free_enemy(lihz)

	# Chaos Elemental 120: ai3>=180 teleports to a valid floor cell, ai3=-120;
	# next AI tick clears velocity/ai3 and resumes normal acceleration.
	var chaos = _spawn_fighter(world, "ChaosElemental",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(chaos).is_not_null()
	if chaos != null:
		assert_bool(bool(chaos.Ai003HasChaosElemental)).is_true()
		assert_bool(bool(chaos.Ai003DoorPushAllowed)).is_false()
		world.SetWorldDifficulty("Classic")
		world.DayCycleNode.SetMinutes(600.0)
		_place_fighter(chaos, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = chaos.global_position + Vector3(3.0, 0.0, 0.0)
		var teleport_floor_cell := Vector3i(cx - 4, fy, cz)
		chaos.Ai003ChaosTeleportFloorCellOverride = teleport_floor_cell
		chaos.SetAi003FighterStateForTest(0.0, 25.0, 0.0, 180.0,
			Vector3.ZERO, Vector3.RIGHT)
		chaos.AdvanceAi003FighterForTest(1)
		assert_int(int(chaos.Ai003ChaosTeleports)).is_equal(1)
		assert_float(float(chaos.Ai003Ai3)).is_equal_approx(-120.0, 0.01)
		var expected_top: Vector3 = terrain.to_global(
			Vector3(teleport_floor_cell.x + 0.5, fy + 1.0, teleport_floor_cell.z + 0.5))
		var expected_center := expected_top + Vector3.UP * (
			_collider_half_height(chaos) + 0.02)
		assert_bool(chaos.global_position.distance_to(expected_center) < 0.15).override_failure_message(
			"Chaos Elemental should teleport onto chosen floor cell, got %s expected %s" % [
				str(chaos.global_position), str(expected_center)]).is_true()
		# Next tick consumes the -120 cleanup state and resumes at .07 accel.
		chaos.AdvanceAi003FighterForTest(1)
		assert_float(float(chaos.Ai003Ai3)).is_equal_approx(0.0, 0.01)
		assert_float(float(chaos.Ai003VelocityPx.x)).is_equal_approx(0.07, 0.03)
		assert_int(int(chaos.Ai003ChaosTeleports)).is_equal(1)
		chaos.Ai003ChaosTeleportFloorCellOverride = Vector3i(-2147483648, 0, 0)
		world.DayCycleNode.SetMinutes(0.0)
		await _free_enemy(chaos)

	# Medusa 480: trigger (-200), windup 20 ticks to -180, gaze tick applies
	# Stoned 156 for 239 ticks; already-Stoned/facing-away/godmode gates.
	var medusa = _spawn_fighter(world, "Medusa",
		Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(medusa).is_not_null()
	if medusa != null:
		assert_bool(bool(medusa.Ai003HasMedusa)).is_true()
		assert_bool(bool(medusa.Ai003DoorPushAllowed)).is_false()
		world.SetWorldDifficulty("Classic")
		world.DayCycleNode.SetMinutes(0.0)
		_place_fighter(medusa, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = medusa.global_position + Vector3(2.0, 0.0, 0.0)
		player.UseAimOverrideForTest = true
		player.AimOverrideForTest = (
			medusa.global_position - player.global_position).normalized()
		player.Godmode = false
		player.ClearAllBuffsForTest()
		await get_tree().process_frame
		# Nonzero horizontal speed avoids the first-tick rest hop (which jumps
		# to Y=5 and would interrupt windup on vy>4, matching vanilla flag5).
		medusa.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0,
			Vector3(0.5, 0.0, 0.0), Vector3.RIGHT)
		medusa.AdvanceAi003FighterForTest(1)
		assert_float(float(medusa.Ai003Ai2)).is_equal_approx(-200.0, 0.01)
		assert_bool(player.HasBuff("Stoned")).is_false()
		medusa.AdvanceAi003FighterForTest(20)
		assert_float(float(medusa.Ai003Ai2)).is_equal_approx(-180.0, 0.01)
		assert_bool(player.HasBuff("Stoned")).is_false()
		medusa.AdvanceAi003FighterForTest(1)
		assert_float(float(medusa.Ai003Ai2)).is_equal_approx(-179.0, 0.01)
		assert_bool(bool(medusa.Ai003MedusaGazeApplied)).is_true()
		assert_int(int(medusa.Ai003MedusaLastGazeDurationTicks)).is_equal(239)
		assert_bool(player.HasBuff("Stoned")).override_failure_message(
			"Medusa gaze should apply Stoned 156").is_true()
		var remaining_before := float(player.GetBuffRemainingTime("Stoned"))
		assert_float(remaining_before).is_equal_approx(239.0 / 60.0, 0.1)
		# Already Stoned: no refresh, but charge velocity still decays x.9.
		medusa.SetAi003FighterStateForTest(0.0, 0.0, -180.0, 0.0,
			Vector3(5.0, 0.0, 0.0), Vector3.RIGHT)
		medusa.AdvanceAi003FighterForTest(1)
		assert_bool(bool(medusa.Ai003MedusaGazeApplied)).is_false()
		assert_float(float(medusa.Ai003Ai2)).is_equal_approx(-179.0, 0.01)
		assert_float(float(medusa.Ai003VelocityPx.x)).is_equal_approx(4.5, 0.02)
		assert_float(float(player.GetBuffRemainingTime("Stoned"))).is_equal_approx(
			remaining_before, 0.05)
		# Player looking away from Medusa: no Stoned.
		player.RemoveBuff("Stoned")
		await get_tree().process_frame
		assert_bool(player.HasBuff("Stoned")).is_false()
		player.AimOverrideForTest = Vector3.RIGHT
		medusa.SetAi003FighterStateForTest(0.0, 0.0, -180.0, 0.0,
			Vector3(5.0, 0.0, 0.0), Vector3.RIGHT)
		medusa.AdvanceAi003FighterForTest(1)
		assert_bool(bool(medusa.Ai003MedusaGazeApplied)).is_false()
		assert_bool(player.HasBuff("Stoned")).is_false()
		# Creative/Journey godmode bypass.
		player.AimOverrideForTest = (
			medusa.global_position - player.global_position).normalized()
		player.Godmode = true
		medusa.SetAi003FighterStateForTest(0.0, 0.0, -180.0, 0.0,
			Vector3(5.0, 0.0, 0.0), Vector3.RIGHT)
		medusa.AdvanceAi003FighterForTest(1)
		assert_bool(bool(medusa.Ai003MedusaGazeApplied)).is_false()
		assert_bool(player.HasBuff("Stoned")).is_false()
		player.Godmode = false
		player.UseAimOverrideForTest = false
		player.RemoveBuff("Stoned")
		player.ClearAllBuffsForTest()
		world.DayCycleNode.SetMinutes(0.0)
		await _free_enemy(medusa)

	# Nailhead 463: justHit + roll -> 3..5 Projectile 498 nails with 30-tick cooldown.
	var nailhead = _spawn_fighter(world, "Nailhead", Vector3(base_x - 2.0, floor_y + 1.2, base_z))
	assert_object(nailhead).is_not_null()
	if nailhead != null:
		_place_fighter(nailhead, base_x - 2.0, base_z, floor_y, Vector3.RIGHT)
		assert_bool(bool(nailhead.Ai003HasNailheadVolley)).is_true()
		nailhead.Ai003NailheadRollOverride = 0
		player.global_position = nailhead.global_position + Vector3(3.0, 0.0, 0.0)
		var before_proj := {}
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				before_proj[node.get_instance_id()] = true
		nailhead.OnDamage(1, Vector3.ZERO, 0.0)
		nailhead.AdvanceAi003FighterForTest(1)
		var volley_count := int(nailhead.Ai003NailheadLastVolleyCount)
		assert_int(volley_count).is_greater_equal(3)
		assert_int(volley_count).is_less_equal(5)
		assert_int(int(nailhead.Ai003NailheadShotsFired)).is_equal(volley_count)
		assert_int(int(nailhead.Ai003NailheadLastShotDamage)).is_equal(15)
		var volley_projectiles := []
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node) and not before_proj.has(node.get_instance_id()):
				volley_projectiles.append(node)
		assert_int(volley_projectiles.size()).is_equal(volley_count)
		for proj in volley_projectiles:
			assert_str(str(proj.SpriteName)).is_equal("Projectile_498")
			assert_int(int(proj.Damage)).is_equal(15)
			assert_float(float(proj.ArcGravity)).is_equal_approx(16.875, 0.01)
			assert_float(float(proj.ArcGravityDelaySeconds)).is_equal_approx(50.0 / 60.0, 0.001)
			assert_float(float(proj.DragStartSeconds)).is_equal_approx(50.0 / 60.0, 0.001)
			assert_float(float(proj.DragPerSecond)).is_greater(1.0)
			var speed_px: float = proj.Velocity.length() / (0.03125 * 60.0)
			assert_float(speed_px).is_greater_equal(7.99)
			assert_float(speed_px).is_less_equal(12.01)
			proj.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		# Cooldown blocks an immediate second hit; after 30 ticks a new hit fires.
		nailhead.OnDamage(1, Vector3.ZERO, 0.0)
		nailhead.AdvanceAi003FighterForTest(1)
		assert_int(int(nailhead.Ai003NailheadShotsFired)).is_equal(volley_count)
		nailhead.AdvanceAi003FighterForTest(29)
		nailhead.OnDamage(1, Vector3.ZERO, 0.0)
		nailhead.AdvanceAi003FighterForTest(1)
		assert_int(int(nailhead.Ai003NailheadShotsFired)).is_greater(volley_count)
		for node in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(node):
				node.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		await _free_enemy(nailhead)

	# Door: flag25 Zombie resets progress on normal night; Blood Moon opens it.
	var door_cell := Vector3i(cx + 3, fy + 1, cz)
	_fill_box(tool, Vector3i(door_cell.x - 1, fy + 1, door_cell.z - 1),
		Vector3i(door_cell.x + 2, fy + 5, door_cell.z + 2), 0)
	tool.set_voxel(door_cell + Vector3i(0, 3, 0), stone)
	tool.set_voxel(door_cell + Vector3i(1, 3, 0), stone)
	await _settle_voxels()
	var door_anchor_world: Vector3 = terrain.to_global(
		Vector3(door_cell.x + 0.5, door_cell.y + 1.0, door_cell.z + 0.5))
	player.global_position = door_anchor_world + Vector3(1.0, 0.0, 1.0)
	player.ClearMainInventory()
	player.GiveItem("EbonwoodDoor", 1)
	assert_bool(player.SelectItemById("EbonwoodDoor")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(door_cell)).override_failure_message(
		"Failed to place test WoodenDoor").is_true()
	await get_tree().process_frame
	var doors = get_tree().get_nodes_in_group("placed_doors")
	var door = doors.back() if doors.size() > 0 else null
	assert_object(door).is_not_null()
	if door != null:
		door.set_physics_process(false) # disable Smart Doors auto-open so only AI push opens it
		await get_tree().physics_frame
		var door_x: float = door.global_position.x + 0.25
		var door_z: float = door.global_position.z
		var pusher = _spawn_fighter(world, "Zombie",
			Vector3(door_x, floor_y + 1.2, door_z - 0.8))
		assert_object(pusher).is_not_null()
		if pusher != null:
			_place_fighter(pusher, door_x, door_z - 0.8, floor_y, Vector3.BACK)
			player.global_position = Vector3(door_x, pusher.global_position.y - 0.1, door_z + 2.0)
			pusher.AdvanceAi003FighterForTest(120)
			assert_int(int(pusher.Ai003DoorInteractions)).override_failure_message(
				"Normal-night flag25 Zombie must not open the door").is_equal(0)
			assert_bool(bool(door.IsOpen)).is_false()
			assert_float(float(pusher.Ai003Ai1)).is_equal_approx(5.0, 0.01)
			await _free_enemy(pusher)

		# Blood Moon (flag28 false) lets the same Zombie accumulate 5+5 and open.
		world.WorldEvents.StartBloodMoon()
		await get_tree().process_frame
		pusher = _spawn_fighter(world, "Zombie", Vector3(door_x, floor_y + 1.2, door_z - 0.8))
		assert_object(pusher).is_not_null()
		if pusher != null:
			_place_fighter(pusher, door_x, door_z - 0.8, floor_y, Vector3.BACK)
			player.global_position = Vector3(door_x, pusher.global_position.y - 0.1, door_z + 2.0)
			pusher.AdvanceAi003FighterForTest(120)
			assert_int(int(pusher.Ai003DoorInteractions)).override_failure_message(
				"Blood Moon Zombie should open door after 120 push ticks").is_greater_equal(1)
			assert_bool(bool(door.IsOpen)).is_true()
			await _free_enemy(pusher)

		# Armed zombies have flag8=false: never push/open doors even on Blood Moon.
		door.ApplyDoorState(false, 1, false)
		await get_tree().physics_frame
		var armed_doors = _spawn_fighter(world, "ArmedZombie",
			Vector3(door_x, floor_y + 1.2, door_z - 0.8))
		assert_object(armed_doors).is_not_null()
		if armed_doors != null:
			_place_fighter(armed_doors, door_x, door_z - 0.8, floor_y, Vector3.BACK)
			player.global_position = Vector3(door_x, armed_doors.global_position.y - 0.1, door_z + 2.0)
			armed_doors.AdvanceAi003FighterForTest(120)
			assert_bool(bool(door.IsOpen)).is_false()
			assert_int(int(armed_doors.Ai003DoorInteractions)).is_equal(0)
			await _free_enemy(armed_doors)

		# Locked door on Blood Moon: AI requests after 120 ticks but the door stays
		# shut and never consumes the player's items / handshake.
		door.ApplyDoorState(false, 1, false)
		door.ApplyDoorLocked(true)
		await get_tree().physics_frame
		var locked_pusher = _spawn_fighter(world, "Zombie",
			Vector3(door_x, floor_y + 1.2, door_z - 0.8))
		assert_object(locked_pusher).is_not_null()
		if locked_pusher != null:
			_place_fighter(locked_pusher, door_x, door_z - 0.8, floor_y, Vector3.BACK)
			player.global_position = Vector3(door_x, locked_pusher.global_position.y - 0.1, door_z + 2.0)
			locked_pusher.AdvanceAi003FighterForTest(120)
			assert_bool(bool(door.IsOpen)).is_false()
			assert_int(int(locked_pusher.Ai003DoorInteractions)).is_equal(0)
			assert_float(float(locked_pusher.Ai003Ai3)).is_equal_approx(60.0, 0.1)
			await _free_enemy(locked_pusher)
		# Butcher 460 forces flag29 on its first 60-tick door push: breaks the
		# door and drops the door item instead of opening after two pushes.
		door.ApplyDoorLocked(false)
		door.ApplyDoorState(false, 1, false)
		await get_tree().physics_frame
		var butcher_door = _spawn_fighter(world, "Butcher",
			Vector3(door_x, floor_y + 1.2, door_z - 0.8))
		assert_object(butcher_door).is_not_null()
		if butcher_door != null:
			_place_fighter(butcher_door, door_x, door_z - 0.8, floor_y, Vector3.BACK)
			player.global_position = Vector3(door_x, butcher_door.global_position.y - 0.1, door_z + 2.0)
			assert_bool(bool(butcher_door.Ai003DoorPushAllowed)).is_true()
			butcher_door.AdvanceAi003FighterForTest(59)
			assert_int(int(butcher_door.Ai003DoorInteractions)).is_equal(0)
			assert_bool(bool(butcher_door.Ai003DoorBreakRequested)).is_false()
			assert_bool(is_instance_valid(door)).is_true()
			butcher_door.AdvanceAi003FighterForTest(1)
			assert_int(int(butcher_door.Ai003DoorInteractions)).override_failure_message(
				"Butcher should break the door on its first 60-tick push").is_equal(1)
			assert_bool(bool(butcher_door.Ai003DoorBreakRequested)).is_true()
			assert_bool(door.is_queued_for_deletion()).is_true()
			door = null
			await _free_enemy(butcher_door)
		world.WorldEvents.EndBloodMoon()
		world.DayCycleNode.SetMinutes(0.0)

	# Integrated _PhysicsProcess branch (real engine physics frames, not manual Advance):
	# auto-ticked zombie chases at night and leaves Velocity zeroed for OnDamage safety.
	world.DayCycleNode.SetMinutes(0.0)
	var auto_zombie = _spawn_fighter(world, "Zombie", Vector3(base_x - 1.5, floor_y + 1.2, base_z))
	assert_object(auto_zombie).is_not_null()
	if auto_zombie != null:
		_place_fighter(auto_zombie, base_x - 1.5, base_z, floor_y, Vector3.RIGHT)
		player.global_position = auto_zombie.global_position + Vector3(4.0, 0.0, 0.0)
		var auto_start: Vector3 = auto_zombie.global_position
		auto_zombie.set_physics_process(true)
		for _i in range(30):
			await get_tree().physics_frame
		auto_zombie.set_physics_process(false)
		assert_float(auto_zombie.global_position.x).override_failure_message(
			"Auto _PhysicsProcess AI_003 zombie should chase toward player +X").is_greater(auto_start.x + 0.2)
		assert_float(auto_zombie.velocity.length()).is_less(0.001)
		await _free_enemy(auto_zombie)

	# Damage folds knockback into AI velocity and justHit resets stuck counter.
	var hurt = _spawn_fighter(world, "Zombie", Vector3(base_x, floor_y + 1.2, base_z))
	assert_object(hurt).is_not_null()
	if hurt != null:
		_place_fighter(hurt, base_x, base_z, floor_y, Vector3.RIGHT)
		player.global_position = hurt.global_position + Vector3(0.0, 0.0, 3.0)
		hurt.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 50.0, Vector3.ZERO, Vector3.RIGHT)
		hurt.TakeDamage(1, Vector3.LEFT, 2.0, 0)
		assert_float(hurt.Ai003VelocityPx.x).override_failure_message(
			"OnDamage knockback should fold into AI_003 velocity").is_less(0.0)
		hurt.AdvanceAi003FighterForTest(1)
		assert_float(hurt.Ai003Ai3).override_failure_message(
			"justHit must reset ai[3]").is_equal_approx(0.0, 0.01)
		await _free_enemy(hurt)

	await _free_combat()
	await Helper.dispose_world(self, world)


func test_stoned_buff_runtime_damage_controls_icon_and_expiry() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message(
		"Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.ClearAllBuffsForTest()
	player.Godmode = false
	player.HealthMax = 100
	player.Health = 100
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Normal movement works before Stoned.
	var x0 := float(player.global_position.x)
	Input.action_press("move_right")
	for _i in range(15):
		await get_tree().physics_frame
	Input.action_release("move_right")
	for _i in range(18):
		await get_tree().physics_frame
	assert_bool(float(player.global_position.x) - x0 > 0.05).override_failure_message(
		"Player should move right before Stoned").is_true()

	# Applying Stoned triggers 20*EnemyDamageMultiplier burst (Classic 20
	# through defense), shows Buff_156 icon, and raises transition count.
	var health_before := int(player.Health)
	var expected_burst: int = maxi(1, int(20.0 - float(player.EffectiveDefense) * 0.5))
	var transitions_before := int(player.StonedTransitions)
	player.ApplyBuff("Stoned", 3.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Stoned")).is_true()
	assert_int(int(player.StonedTransitions)).is_equal(transitions_before + 1)
	assert_int(health_before - int(player.Health)).is_equal(expected_burst)
	assert_int(int(ui.VisibleBuffSlotCount)).is_greater_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_156.png")

	# Stoned locks movement, jumping, healing and held item use.
	var x_block := float(player.global_position.x)
	Input.action_press("move_right")
	for _i in range(15):
		await get_tree().physics_frame
	Input.action_release("move_right")
	assert_bool(absf(float(player.global_position.x) - x_block) < 0.03).override_failure_message(
		"Stoned player must not move from input").is_true()
	var y_block := float(player.global_position.y)
	Input.action_press("jump")
	for _i in range(4):
		await get_tree().physics_frame
	Input.action_release("jump")
	assert_bool(float(player.velocity.y) <= 0.05).override_failure_message(
		"Stoned player must not jump").is_true()
	assert_bool(absf(float(player.global_position.y) - y_block) < 0.05).is_true()
	player.Health = 50
	player.GiveItem("LesserHealingPotion", 1)
	var potions_before := int(player.CountInventoryItem("LesserHealingPotion"))
	assert_bool(player.QuickHeal()).is_false()
	assert_int(int(player.CountInventoryItem("LesserHealingPotion"))).is_equal(potions_before)
	assert_bool(player.ProcessHeldUseForTest()).is_false()

	# Removing Stoned restores movement and allows a fresh burst next time.
	player.RemoveBuff("Stoned")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Stoned")).is_false()
	await get_tree().physics_frame
	var x_resume := float(player.global_position.x)
	Input.action_press("move_right")
	for _i in range(15):
		await get_tree().physics_frame
	Input.action_release("move_right")
	assert_bool(float(player.global_position.x) - x_resume > 0.05).override_failure_message(
		"Movement should resume after Stoned removal").is_true()
	for _i in range(20):
		await get_tree().physics_frame
	player.Health = 100
	health_before = int(player.Health)
	transitions_before = int(player.StonedTransitions)
	player.ApplyBuff("Stoned", 0.25)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.StonedTransitions)).is_equal(transitions_before + 1)
	assert_int(health_before - int(player.Health)).is_equal(expected_burst)
	await get_tree().create_timer(0.45).timeout
	assert_bool(player.HasBuff("Stoned")).override_failure_message(
		"Stoned should expire after its custom duration").is_false()
	var x_after_expiry := float(player.global_position.x)
	Input.action_press("move_right")
	for _i in range(15):
		await get_tree().physics_frame
	Input.action_release("move_right")
	assert_bool(float(player.global_position.x) - x_after_expiry > 0.05).override_failure_message(
		"Movement should resume after Stoned expires").is_true()
	player.ClearAllBuffsForTest()
	await Helper.dispose_world(self, world)
