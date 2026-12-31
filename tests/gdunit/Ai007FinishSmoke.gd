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

func _find_chair(cell: Vector3i) -> Node:
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "WoodenChair" and node.VoxelPos == cell:
			return node
	return null

func test_ai007_combat_books_state9_and_sitting_snap() -> void:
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
	player.global_position = Vector3(base_x + 5.0, floor_y + 2.0, base_z + 5.0)

	# Vanilla world flags for both Combat Books.
	world.CombatBookUsed = true
	world.CombatBookVolumeTwoUsed = true

	var guide = _find_npc("Guide")
	assert_object(guide).override_failure_message("Missing Guide").is_not_null()
	if guide == null:
		await Helper.dispose_world(self, world)
		return
	guide.set_physics_process(false)
	guide.global_position = Vector3(base_x, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	guide.HasMovedIn = true
	guide.HomePosition = guide.global_position
	guide.SetAi007HomeForTest(guide.global_position)

	var enemy = world.SpawnManager.SpawnMinionEntity("Zombie",
		Vector3(base_x + 2.5, stand_y, base_z))
	assert_object(enemy).override_failure_message("Could not spawn Zombie").is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	enemy.set_physics_process(false)
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	enemy.global_position = Vector3(base_x + 2.5, stand_y, base_z)
	enemy.Health.MaxHealth = 500
	enemy.Health.CurrentHealth = 500

	# Combat Books: +250 life and +8 defense each; num2=1.5, num3=1.28.
	guide.Ai007NextIntOverrideForTest = 0
	guide.ResetAi007ForTest(1)
	guide.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007CombatBooksApplied)).override_failure_message(
		"Both Combat Books should apply to AI_007 NPC").is_equal(2)
	assert_int(int(guide.Health.MaxHealth)).override_failure_message(
		"Combat Books should add +500 max health").is_equal(750)
	assert_int(int(guide.Health.CurrentHealth)).is_equal(750)
	assert_int(int(guide.Health.Defense)).is_equal(46)
	assert_float(float(guide.Ai007CombatDamageScale)).is_equal_approx(1.5, 0.0001)
	assert_float(float(guide.Ai007CombatChanceScale)).is_equal_approx(1.28, 0.0001)
	assert_int(int(guide.Ai007Ai0)).is_equal(12)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007RangedShots)).is_equal(1)
	assert_int(int(guide.Ai007LastSpawnedDamage)).override_failure_message(
		"Guide Arrow 12 * num2 1.5 should deal 18").is_equal(18)
	assert_int(get_tree().get_nodes_in_group("town_attack_projectile").size()).is_equal(1)
	for proj in get_tree().get_nodes_in_group("town_attack_projectile"):
		if is_instance_valid(proj):
			proj.queue_free()
	enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

	# Place a WoodenChair in the arena.
	var chair_cell := Vector3i(cx + 4, fy + 1, cz)
	player.GiveItem("WoodenChair", 1)
	assert_bool(player.SelectItemById("WoodenChair")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(chair_cell)).override_failure_message(
		"Could not place WoodenChair").is_true()
	await get_tree().process_frame
	var chair = _find_chair(chair_cell)
	assert_object(chair).override_failure_message("WoodenChair not found").is_not_null()
	if chair == null:
		await Helper.dispose_world(self, world)
		return
	var chair_pos: Vector3 = chair.global_position

	# TownDog (NPC 638, SittingNumberPositive false) enters state 9 when an
	# interactable furniture sits 10px ahead and Next(600)==0.
	var dog = world.SpawnManager.SpawnNpcAtPosition("TownDog",
		Vector3(chair_pos.x - 0.35, chair_pos.y + 0.96, chair_pos.z))
	assert_object(dog).override_failure_message("Could not spawn TownDog").is_not_null()
	if dog == null:
		await Helper.dispose_world(self, world)
		return
	dog.set_physics_process(false)
	dog.global_position = Vector3(chair_pos.x - 0.35, chair_pos.y + 0.96, chair_pos.z)
	dog.velocity = Vector3.ZERO
	dog.HasMovedIn = true
	dog.HomePosition = dog.global_position
	dog.SetAi007HomeForTest(dog.global_position)
	dog.Ai007NextIntOverrideForTest = 0
	dog.ResetAi007ForTest(1)
	dog.SetAi007StateForTest(1.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	dog.AdvanceAi007ForTest(1)
	assert_int(int(dog.Ai007Ai0)).override_failure_message(
		"TownDog should enter interactable state 9").is_equal(9)
	assert_int(int(dog.Ai007Ai1)).is_equal(40)
	assert_int(int(dog.Ai007Direction)).is_equal(1)
	dog.AdvanceAi007ForTest(1)
	assert_int(int(dog.Ai007Ai0)).is_equal(9)
	assert_int(int(dog.Ai007Ai1)).is_equal(39)

	# Guide forced to sit at the chair snaps to chair X + 2px facing direction.
	guide.Ai007NextIntOverrideForTest = 0
	guide.ResetAi007ForTest(1)
	guide.SetAi007StateForTest(1.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	guide.global_position = Vector3(chair_pos.x - 0.30, chair_pos.y + 0.96, chair_pos.z)
	guide.velocity = Vector3.ZERO
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007Ai0)).override_failure_message(
		"Guide should enter sitting state 5 at feet chair").is_equal(5)
	assert_int(int(guide.Ai007Direction)).is_equal(1)
	var expected_x := chair_pos.x + 2.0 / 32.0
	assert_float(float(guide.global_position.x)).override_failure_message(
		"Sitting X should snap to chair center +2px: got %f expected %f" %
		[float(guide.global_position.x), expected_x]).is_equal_approx(expected_x, 0.02)

	# Partner selection follows vanilla iteration/spawn order, not distance:
	# TownDog spawned before TownCat, cat is closer to Guide, but dog is picked.
	var guide_x := chair_pos.x + 1.2
	var stand_y_world := chair_pos.y + 0.96
	guide.global_position = Vector3(guide_x, stand_y_world, chair_pos.z)
	guide.Ai007NextIntOverrideForTest = 1
	guide.ResetAi007ForTest(1)
	guide.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	dog.global_position = Vector3(guide_x + 1.8, stand_y_world, chair_pos.z)
	dog.Ai007NextIntOverrideForTest = 1
	dog.ResetAi007ForTest(1)
	dog.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	var cat = world.SpawnManager.SpawnNpcAtPosition("TownCat",
		Vector3(guide_x + 0.8, stand_y_world, chair_pos.z))
	assert_object(cat).override_failure_message("Could not spawn TownCat").is_not_null()
	if cat != null:
		cat.set_physics_process(false)
		cat.global_position = Vector3(guide_x + 0.8, stand_y_world, chair_pos.z)
		cat.velocity = Vector3.ZERO
		cat.HasMovedIn = true
		cat.HomePosition = cat.global_position
		cat.SetAi007HomeForTest(cat.global_position)
		cat.ResetAi007ForTest(1)
		cat.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
		await get_tree().process_frame
		guide.AdvanceAi007ForTest(1)
		assert_object(guide.Ai007SocialPartnerCandidate).override_failure_message(
			"Social partner should be older TownDog by spawn/sibling order").is_equal(dog)
		assert_object(guide.Ai007SocialPartnerNonPetCandidate).is_null()

	await Helper.dispose_world(self, world)
