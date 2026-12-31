extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2:
# - Volatile Gelatin (4987): counter increments only while equipped, fires on 41st tick;
#   nearest chaseable hostile within 640px with Collision.CanHit line of sight; spawns
#   Projectile 937 from player center: velocity SafeNormalize(target-center)*12 px/tick
#   with Y -= 1.3 px/tick (upward bias), damage 65, knockback 7, pierce 3, static
#   immunity 10 ticks, gravity 0.07 px/tick^2 after 5 ticks, 60s lifetime.
# - Gravity Globe (1131, gravControl2): reverse_gravity flips gravity while not mounted;
#   losing the accessory resets gravity.

func _spawn_world(disable_player_physics: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	if disable_player_physics:
		player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetVolatileGelatinStateForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip(player: CharacterBody3D, ids: Array) -> void:
	player.ClearEquippedGear()
	for item_id in ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"EquipAccessory failed for " + str(item_id)).is_true()
		player.ClearMainInventory()

func _close(actual: float, expected: float, message: String, epsilon: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _spawn_enemy(world: Node, player: CharacterBody3D, offset: Vector3) -> Node:
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion("GreenSlime", player.global_position + offset)
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			if node.has_node("Ai"):
				node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			node.global_position = player.global_position + offset
			node.velocity = Vector3.ZERO
			return node
	return null

func _clear_gelatin_projectiles(player: CharacterBody3D) -> void:
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.OwnerPlayer == player \
				and str(node.SpriteName) == "Projectile_937":
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _gelatin_projectiles(player: CharacterBody3D) -> Array:
	var out := []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.OwnerPlayer == player \
				and str(node.SpriteName) == "Projectile_937":
			out.append(node)
	return out

func test_volatile_gelatin_timing_range_los_and_projectile_properties() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ResetVolatileGelatinStateForTest()
	var enemy: Node = await _spawn_enemy(world, player, Vector3(3.0, 0.0, 0.0))
	assert_object(enemy).is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	var health = enemy.get_node("Health")
	health.MaxHealth = 100000
	health.CurrentHealth = 100000

	# First shot fires exactly on the 41st equipped tick (counter > 40).
	_equip(player, ["VolatileGelatin"])
	player.ResetVolatileGelatinStateForTest()
	assert_bool(bool(player.HasVolatileGelatinEquipped)).is_true()
	player.AdvanceVolatileGelatinForTest(40.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).is_equal(0)
	assert_int(_gelatin_projectiles(player).size()).is_equal(0)
	player.AdvanceVolatileGelatinForTest(1.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).is_equal(1)
	var shots := _gelatin_projectiles(player)
	assert_int(shots.size()).is_equal(1)
	if shots.size() == 1:
		var ball = shots[0]
		assert_str(str(ball.name)).is_equal("VolatileGelatinBall")
		assert_str(str(ball.SourceItemId)).is_equal("VolatileGelatin")
		assert_int(int(ball.Damage)).is_equal(65)
		assert_int(int(ball.PierceRemaining)).is_equal(3)
		_close(float(ball.Knockback), 7.0, "Volatile Gelatin knockback")
		assert_bool(bool(ball.UsesStaticNPCImmunity)).is_true()
		assert_str(str(ball.ImmunityKey)).is_equal("VolatileGelatin937")
		_close(float(ball.StaticHitCooldownSeconds), 10.0 / 60.0, "10-tick static immunity")
		var expected_gravity := 0.07 * (1.0 / 32.0) * 3600.0 / 9.8
		_close(float(ball.GravityScale), expected_gravity, "0.07 px/tick^2 gravity", 0.003)
		_close(float(ball.GravityDelaySeconds), 5.0 / 60.0, "gravity after 5 ticks")
		_close(float(ball.LifeSeconds), 60.0, "Projectile 937 3600-tick lifetime", 0.01)
		_close(float(ball.SpritePixelWorldSize), 1.0 / 32.0, "Projectile 937 sprite pixel scale")
		# Target to the +X: direction (1,0,0) * 12 px/tick = 22.5 m/s, +1.3 px/tick upward = 2.4375 m/s.
		var vel: Vector3 = ball.Velocity
		_close(vel.x, 22.5, "Volatile Gelatin horizontal velocity px/tick conversion", 0.15)
		_close(vel.y, 2.4375, "Volatile Gelatin Y -= 1.3 px/tick upward bias", 0.15)
		_close(vel.z, 0.0, "Volatile Gelatin Z velocity", 0.15)
		var center: Vector3 = player.global_position + Vector3.UP * 0.7
		assert_bool(ball.global_position.distance_to(center) < 0.05).override_failure_message(
			"Volatile Gelatin should spawn at player center").is_true()

	# Counter is preserved while unequipped (39 + 1 + 1 ticks).
	await _clear_gelatin_projectiles(player)
	player.ResetVolatileGelatinStateForTest()
	_equip(player, ["VolatileGelatin"])
	player.AdvanceVolatileGelatinForTest(39.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).is_equal(0)
	_equip(player, [])
	player.AdvanceVolatileGelatinForTest(100.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).is_equal(0)
	_equip(player, ["VolatileGelatin"])
	player.AdvanceVolatileGelatinForTest(1.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).is_equal(0)
	player.AdvanceVolatileGelatinForTest(1.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).is_equal(1)

	# 640px = 20m range gate (voxel LOS disabled to isolate range).
	await _clear_gelatin_projectiles(player)
	player.ResetVolatileGelatinStateForTest()
	player.VolatileGelatinLosRequiredForTest = false
	_equip(player, ["VolatileGelatin"])
	enemy.global_position = player.global_position + Vector3(21.0, 0.0, 0.0)
	player.AdvanceVolatileGelatinForTest(41.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).override_failure_message(
		"Enemy beyond 640px should not be targeted").is_equal(0)
	enemy.global_position = player.global_position + Vector3(19.0, 0.0, 0.0)
	player.AdvanceVolatileGelatinForTest(41.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).override_failure_message(
		"Enemy within 640px should be targeted").is_equal(1)

	# Voxel wall line-of-sight blockage blocks targeting.
	await _clear_gelatin_projectiles(player)
	player.ResetVolatileGelatinStateForTest()
	enemy.global_position = player.global_position + Vector3(3.0, 0.0, 0.0)
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var local_player: Vector3 = terrain.to_local(player.global_position)
	var base := Vector3i(local_player.floor())
	var feet_y := int(floor(local_player.y - float(player.FeetOffsetY) / 0.5))
	var wall_local_x := int(floor(local_player.x + 3.0 / 0.5 / 2.0))
	var stone := int(world.GetBlockModel("Stone"))
	for dy in range(-2, 28):
		for dz in range(-2, 3):
			tool.set_voxel(Vector3i(wall_local_x, feet_y + dy, base.z + dz), stone)
	tool = null
	player.AdvanceVolatileGelatinForTest(41.0 / 60.0)
	assert_int(int(player.VolatileGelatinShotsForTest)).override_failure_message(
		"Solid voxel wall should block Volatile Gelatin line of sight").is_equal(0)

	enemy.ClearEntityDebuffsForTest()
	enemy.queue_free()
	await _clear_gelatin_projectiles(player)
	player.ClearMainInventory()
	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)

func test_gravity_globe_flips_without_buff_and_resets_on_removal() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.global_position = Vector3(320.0, 140.0, 320.0)
	player.velocity = Vector3.ZERO
	for _i in range(20):
		await get_tree().physics_frame
	assert_bool(player.is_on_floor()).is_false()
	assert_bool(player.HasBuff("Gravitation")).is_false()
	assert_bool(bool(player.GravityFlipped)).is_false()
	assert_int(int(player.GravityDirection)).is_equal(1)

	# Without Gravitation or Gravity Globe, reverse_gravity does nothing.
	Input.action_press("reverse_gravity")
	await get_tree().physics_frame
	Input.action_release("reverse_gravity")
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).is_false()
	assert_bool(bool(player.ToggleGravityFlipForTest())).is_false()

	# Gravity Globe (gravControl2) enables the reverse_gravity input flip without a buff.
	_equip(player, ["GravityGlobe"])
	assert_bool(bool(player.HasGravityGlobeAccessory)).is_true()
	Input.action_press("reverse_gravity")
	await get_tree().physics_frame
	Input.action_release("reverse_gravity")
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).override_failure_message(
		"Gravity Globe should flip gravity without Gravitation buff").is_true()
	assert_int(int(player.GravityDirection)).is_equal(-1)
	assert_bool(player.up_direction == Vector3.DOWN).is_true()
	player.velocity = Vector3.ZERO
	var y_flipped := float(player.global_position.y)
	for _i in range(24):
		await get_tree().physics_frame
	assert_bool(float(player.global_position.y) > y_flipped + 0.25).override_failure_message(
		"Gravity Globe flipped gravity should accelerate upward").is_true()

	# Removing Gravity Globe resets flipped gravity to normal.
	player.ClearEquippedGear()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).override_failure_message(
		"Removing Gravity Globe should reset flipped gravity").is_false()
	assert_int(int(player.GravityDirection)).is_equal(1)
	assert_bool(player.up_direction == Vector3.UP).is_true()

	# Toggle hook accepts Gravity Globe; buff itself is not required.
	_equip(player, ["GravityGlobe"])
	assert_bool(bool(player.ToggleGravityFlipForTest())).is_true()
	assert_bool(bool(player.GravityFlipped)).is_true()
	player.ClearEquippedGear()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).is_false()

	# Gravitation buff path still works independently and together with the globe.
	player.ApplyBuff("Gravitation", 180.0)
	assert_bool(bool(player.ToggleGravityFlipForTest())).is_true()
	player.RemoveBuff("Gravitation")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).is_false()

	Input.action_release("reverse_gravity")
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
