extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _half_height(enemy: Node) -> float:
	var collider = enemy.get_node_or_null("HitCollider")
	if collider != null and collider.shape != null:
		var shape = collider.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.75

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust",
			"placed_doors"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _settle_voxels() -> void:
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func test_vortex_soldier_429_ai003_day_chase_knockback_and_door_open() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message(
		"Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	await _clear_enemies()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	# Noon on the surface: type 429 is NotDiscouraged day-immune and must
	# still chase the player.
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	# Flat stone arena 20 m above the natural surface so the top is day
	# above world surface.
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
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 12),
		Vector3i(cx + 12, fy, cz + 12), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 12),
		Vector3i(cx + 12, fy + 16, cz + 12), 0)
	await _settle_voxels()
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(5.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame

	var soldier = world.SpawnManager.SpawnLunarEnemy(
		"Vortexian", floor_center + Vector3(-5.0, 0.9, 0.0), "VortexPillar")
	assert_object(soldier).override_failure_message(
		"Failed to spawn Vortexian 429").is_not_null()
	if soldier == null:
		await Helper.dispose_world(self, world)
		return
	soldier.global_position = Vector3(floor_center.x - 5.0,
		floor_center.y + _half_height(soldier) + 0.02, floor_center.z)
	soldier.velocity = Vector3.ZERO
	assert_bool(bool(soldier.IsLunarAi003VortexSoldier)).is_true()
	assert_bool(bool(soldier.IsFlying)).is_false()
	assert_bool(bool(soldier.LunarAi003SoldierDoorPushAllowed)).is_true()
	assert_float(float(soldier.LunarAi003SoldierMaxSpeedPx)).is_equal_approx(4.0, 0.001)
	assert_int(int(soldier.Health.MaxHealth)).is_equal(700)
	assert_int(int(soldier.Health.Defense)).is_equal(34)
	assert_int(int(soldier.ContactDamage)).is_equal(90)
	assert_float(float(soldier.Health.KnockbackResistance)).is_equal_approx(0.4, 0.001)
	var sprite = soldier.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_429")
		assert_int(int(sprite.TotalFrames)).is_equal(10)

	# Real _PhysicsProcess: standard speed-4 chase toward +X in daylight,
	# with no day discouragement or generic Charge dash.
	var x0: float = soldier.global_position.x
	for _i in range(80):
		await get_tree().physics_frame
	var vpx: Vector3 = soldier.LunarAi003SoldierVelocityPx
	assert_bool(bool(soldier.LunarAi003SoldierGrounded)).is_true()
	assert_float(vpx.x).override_failure_message(
		"Vortexian should accelerate to +4 px/tick toward +X player").is_equal_approx(4.0, 0.1)
	assert_float(vpx.y).is_equal_approx(0.0, 0.001)
	assert_bool(bool(soldier.LunarAi003SoldierDespawnEncouraged)).is_false()
	assert_float(soldier.global_position.x).override_failure_message(
		"Vortexian should chase the player in daylight").is_greater(x0 + 1.0)

	# OnDamage folds knockback: vanilla knockBackResist=.6 -> repo resistance
	# .4 -> kbScale .6 -> +3.0 world/s -> 3.0/(.03125*60)=+1.6 px/tick.
	var vx_before: float = Vector3(soldier.LunarAi003SoldierVelocityPx).x
	soldier.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(soldier.LunarAi003SoldierVelocityPx).x
	assert_float(vx_after - vx_before).override_failure_message(
		"Vortexian knockback should fold +1.6 px/tick").is_equal_approx(1.6, 0.02)
	assert_bool(bool(soldier.IsLunarAi003VortexSoldier)).is_true()
	soldier.set_physics_process(false)

	# Door: flag8=true and flag25=false. On a normal night/day surface with no
	# Blood Moon, two 60-tick pushes open a door (unlike flag25 zombies).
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
		"Failed to place test door").is_true()
	await get_tree().process_frame
	var doors = get_tree().get_nodes_in_group("placed_doors")
	var door = doors.back() if doors.size() > 0 else null
	assert_object(door).is_not_null()
	if door != null:
		door.set_physics_process(false)
		await get_tree().physics_frame
		var door_x: float = door.global_position.x + 0.25
		var door_z: float = door.global_position.z
		soldier.ResetLunarAi003SoldierStateForTest()
		soldier.global_position = Vector3(door_x,
			floor_center.y + _half_height(soldier) + 0.02, door_z - 0.8)
		soldier.velocity = Vector3.ZERO
		soldier.SetLunarAi003SoldierStateWithHeadingForTest(
			0, 0, 0, 0, Vector3.ZERO, Vector3.BACK)
		player.global_position = Vector3(door_x,
			soldier.global_position.y - 0.1, door_z + 2.0)
		soldier.AdvanceLunarAi003SoldierForTest(119)
		assert_int(int(soldier.LunarAi003SoldierDoorInteractions)).override_failure_message(
			"Vortexian must not open the door before the second 60-tick push").is_equal(0)
		assert_float(float(soldier.LunarAi003SoldierAi1)).is_equal_approx(5.0, 0.01)
		assert_bool(bool(door.IsOpen)).is_false()
		soldier.AdvanceLunarAi003SoldierForTest(1)
		assert_int(int(soldier.LunarAi003SoldierDoorInteractions)).override_failure_message(
			"flag25=false Vortexian should open the door on the 120th push tick").is_equal(1)
		assert_bool(bool(door.IsOpen)).is_true()
	await _clear_enemies()
	await Helper.dispose_world(self, world)
