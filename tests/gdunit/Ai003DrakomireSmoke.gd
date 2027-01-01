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
	for group in ["lunar_enemy", "enemy", "dropped_item", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _settle_voxels() -> void:
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func _find_lunar(type_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.TypeId) == type_id:
			out.append(node)
	return out

func test_drakomire_rider_solar_flare_415_416_516() -> void:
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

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
	_fill_box(tool, Vector3i(cx - 14, fy - 1, cz - 14),
		Vector3i(cx + 14, fy, cz + 14), stone)
	_fill_box(tool, Vector3i(cx - 14, fy + 1, cz - 14),
		Vector3i(cx + 14, fy + 20, cz + 14), 0)
	await _settle_voxels()
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(3.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(ResourceLoader.exists(
		"res://resources/images/NPC_415.png")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://resources/images/NPC_416.png")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://resources/images/NPC_516.png")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://src/entities/enemies/models/SolarDrakomire.scn")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://src/entities/enemies/models/SolarDrakomireRider.scn")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://src/entities/enemies/models/SolarFlare.scn")).is_true()

	# --- Solar Drakomire 415 stats and AI_003 profile ---
	var drak = world.SpawnManager.SpawnLunarEnemy(
		"SolarDrakomire", floor_center + Vector3(-3.0, 1.2, 0.0),
		"SolarPillar")
	assert_object(drak).override_failure_message(
		"Failed to spawn SolarDrakomire 415").is_not_null()
	if drak == null:
		await Helper.dispose_world(self, world)
		return
	drak.set_physics_process(false)
	drak.global_position = Vector3(floor_center.x - 3.0,
		floor_center.y + _half_height(drak) + 0.02, floor_center.z)
	drak.velocity = Vector3.ZERO
	assert_bool(bool(drak.IsLunarAi003Drakomire)).is_true()
	assert_bool(bool(drak.IsFlying)).is_false()
	assert_bool(bool(drak.LunarAi003DrakomireDoorPushAllowed)).is_false()
	assert_float(float(drak.LunarAi003DrakomireMaxSpeedPx)).is_equal_approx(4.0, 0.001)
	assert_int(int(drak.Health.MaxHealth)).is_equal(800)
	assert_int(int(drak.Health.Defense)).is_equal(32)
	assert_int(int(drak.ContactDamage)).is_equal(55)
	# Classic knockBackResist .2 maps to inverted repo resistance .8.
	assert_float(float(drak.Health.KnockbackResistance)).is_equal_approx(0.8, 0.001)
	var drak_sprite = drak.get_node_or_null("Hd2dSprite")
	assert_object(drak_sprite).is_not_null()
	if drak_sprite != null:
		assert_str(str(drak_sprite.SpriteName)).is_equal("NPC_415")
		assert_int(int(drak_sprite.TotalFrames)).is_equal(10)

	# Pre-AI spawn tick: ai2 starts -17 -> decrements to -18 and creates 516
	# at Center + (spriteDirection*45, +8 screen-down) px = (45, -8) Godot.
	drak.ResetLunarAi003DrakomireStateForTest()
	drak.SetLunarAi003DrakomireStateWithHeadingForTest(
		0.0, 0.0, -17.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
	var before_flares := _find_lunar("SolarFlare").size()
	var spawn_origin: Vector3 = drak.global_position
	drak.AdvanceLunarAi003DrakomireForTest(1)
	assert_int(int(drak.LunarAi003DrakomireFlaresSpawned)).is_equal(1)
	assert_float(float(drak.LunarAi003DrakomireAi2)).is_equal_approx(-18.0, 0.001)
	var offset: Vector3 = drak.LunarAi003DrakomireLastFlareOffsetPx
	assert_float(offset.x).is_equal_approx(45.0, 0.001)
	assert_float(offset.y).is_equal_approx(-8.0, 0.001)
	var flares := _find_lunar("SolarFlare")
	assert_int(flares.size()).is_equal(before_flares + 1)
	if flares.size() > 0:
		var flare = flares[flares.size() - 1]
		var expected_pos: Vector3 = spawn_origin + offset * 0.03125
		assert_float(flare.global_position.distance_to(expected_pos)).is_less(0.08)
		# Stats/sprite for 516.
		assert_int(int(flare.Health.MaxHealth)).is_equal(1)
		assert_int(int(flare.Health.Defense)).is_equal(0)
		assert_int(int(flare.ContactDamage)).is_equal(100)
		assert_bool(bool(flare.IsFlying)).is_true()
		assert_float(float(flare.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
		assert_bool(bool(flare.IsLunarAi009SolarFlare)).is_true()
		var flare_sprite = flare.get_node_or_null("Hd2dSprite")
		assert_object(flare_sprite).is_not_null()
		if flare_sprite != null:
			assert_str(str(flare_sprite.SpriteName)).is_equal("NPC_516")
			assert_int(int(flare_sprite.TotalFrames)).is_equal(4)
			assert_int(int(flare_sprite.WalkFrameCount)).is_equal(3)

	# Cooldown roll at -42.
	drak.SetLunarAi003DrakomireStateWithHeadingForTest(
		0.0, 0.0, -41.0, 0.0, Vector3(1.0, 0.0, 0.0), Vector3.RIGHT)
	drak.SetLunarAi003DrakomireCooldownRollForTest(3)
	drak.AdvanceLunarAi003DrakomireForTest(1)
	assert_float(float(drak.LunarAi003DrakomireAi2)).is_equal_approx(270.0, 0.001)
	assert_int(int(drak.LunarAi003DrakomireCooldownRolls)).is_equal(1)

	# Charge trigger at ai2==0 when the player is on the facing side with LOS.
	drak.SetLunarAi003DrakomireStateWithHeadingForTest(
		0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
	var drak_before_triggers := int(drak.LunarAi003DrakomireChargeTriggers)
	drak.AdvanceLunarAi003DrakomireForTest(1)
	assert_int(int(drak.LunarAi003DrakomireChargeTriggers)).is_equal(
		drak_before_triggers + 1)
	assert_float(float(drak.LunarAi003DrakomireAi2)).is_equal_approx(-1.0, 0.001)
	# Reset to idle so later frame/check cleanup is deterministic.
	drak.SetLunarAi003DrakomireStateWithHeadingForTest(
		0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)

	# --- Drakomire Rider 416 spawns 415 mount and pins to it ---
	var rider = world.SpawnManager.SpawnLunarEnemy(
		"SolarDrakomireRider", floor_center + Vector3(-6.0, 1.2, 0.0),
		"SolarPillar")
	assert_object(rider).override_failure_message(
		"Failed to spawn SolarDrakomireRider 416").is_not_null()
	if rider == null:
		await Helper.dispose_world(self, world)
		return
	rider.set_physics_process(false)
	rider.global_position = Vector3(floor_center.x - 6.0,
		floor_center.y + _half_height(rider) + 0.02, floor_center.z)
	rider.velocity = Vector3.ZERO
	assert_bool(bool(rider.IsLunarAi075DrakomireRider)).is_true()
	assert_bool(bool(rider.IsFlying)).is_false()
	assert_int(int(rider.Health.MaxHealth)).is_equal(800)
	assert_int(int(rider.Health.Defense)).is_equal(28)
	assert_int(int(rider.ContactDamage)).is_equal(80)
	assert_float(float(rider.Health.KnockbackResistance)).is_equal_approx(0.8, 0.001)
	var rider_sprite = rider.get_node_or_null("Hd2dSprite")
	if rider_sprite != null:
		assert_str(str(rider_sprite.SpriteName)).is_equal("NPC_416")
		assert_int(int(rider_sprite.TotalFrames)).is_equal(10)
	rider.ResetLunarAi075StateForTest()
	rider.AdvanceLunarAi075ForTest(1)
	assert_int(int(rider.LunarAi075MountSpawns)).is_equal(1)
	assert_bool(bool(rider.LunarAi075Mounted)).is_true()
	assert_bool(bool(rider.LunarAi075MountedThisTick)).is_true()
	assert_int(int(rider.LunarAi075DiscourageDespawnRemaining)).is_equal(60)
	var mount = rider.LunarAi075Mount
	assert_object(mount).is_not_null()
	if mount != null:
		assert_bool(bool(mount.IsLunarAi003Drakomire)).is_true()
		assert_float(float(rider.LunarAi075MountId)).is_equal_approx(
			float(mount.LunarNpcRuntimeId), 0.001)
		var mount_offset: Vector3 = rider.LunarAi075LastMountOffsetPx
		assert_float(mount_offset.y).is_equal_approx(30.0, 0.001)
		assert_float(absf(mount_offset.x)).is_equal_approx(10.0, 0.001)
		var expected_rider: Vector3 = mount.global_position + mount_offset * 0.03125
		assert_float(rider.global_position.distance_to(expected_rider)).is_less(0.08)
		assert_float(rider.velocity.length()).is_less(0.001)
		# Real 415 AI tick applies the rider-driven hide: 415 not drawn while
		# an active 416 stores its runtime id in ai[0].
		mount.SetLunarAi003DrakomireStateWithHeadingForTest(
			0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		mount.AdvanceLunarAi003DrakomireForTest(1)
		assert_bool(bool(mount.LunarAi003DrakomireHidden)).override_failure_message(
			"415 should hide while owned by rider 416").is_true()
		var mount_sprite = mount.get_node_or_null("Hd2dSprite")
		if mount_sprite != null:
			assert_bool(bool(mount_sprite.visible)).is_false()
		# Remove the rider: 415 becomes visible on its next full AI tick.
		rider.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
		mount.SetLunarAi003DrakomireStateWithHeadingForTest(
			0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		mount.AdvanceLunarAi003DrakomireForTest(1)
		assert_bool(bool(mount.LunarAi003DrakomireHidden)).override_failure_message(
			"415 should reappear after its rider dies").is_false()
		if mount_sprite != null:
			assert_bool(bool(mount_sprite.visible)).is_true()

	# --- 416 without a mount transforms into Solar Drakanian 518 ---
	var orphan = world.SpawnManager.SpawnLunarEnemy(
		"SolarDrakomireRider", floor_center + Vector3(-9.0, 1.2, 0.0),
		"SolarPillar")
	assert_object(orphan).is_not_null()
	if orphan != null:
		orphan.set_physics_process(false)
		orphan.ResetLunarAi075StateForTest()
		orphan.Health.CurrentHealth = 400
		orphan.SetLunarAi075StateForTest(1.0, 999999.0)
		orphan.AdvanceLunarAi075ForTest(1)
		assert_bool(bool(orphan.IsLunarAi075DrakomireRider)).is_false()
		assert_bool(bool(orphan.IsLunarAi003Drakanian)).override_failure_message(
			"Rider 416 without mount should Transform(518)").is_true()
		assert_int(int(orphan.LunarAi075Transforms)).is_equal(1)
		assert_str(str(orphan.TypeId)).is_equal("SolarDrakanian")
		assert_int(int(orphan.Health.MaxHealth)).is_equal(1000)
		assert_int(int(orphan.Health.CurrentHealth)).is_equal(500)
		assert_int(int(orphan.Health.Defense)).is_equal(28)
		assert_int(int(orphan.ContactDamage)).is_equal(80)
		var transformed_sprite = orphan.get_node_or_null("Hd2dSprite")
		if transformed_sprite != null:
			assert_str(str(transformed_sprite.SpriteName)).is_equal("NPC_518")
			assert_int(int(transformed_sprite.TotalFrames)).is_equal(10)

	# --- Solar Flare 516 runtime initialization and explosion ---
	await _clear_enemies()
	var flare2 = world.SpawnManager.SpawnLunarEnemy(
		"SolarFlare", floor_center + Vector3(-4.0, 3.0, 0.0), "")
	assert_object(flare2).override_failure_message(
		"Failed to spawn SolarFlare 516").is_not_null()
	if flare2 != null:
		flare2.set_physics_process(false)
		flare2.ResetLunarAi009StateForTest()
		flare2.SetLunarAi009StateSimpleForTest(
			0.0, 0.0, 0.0, 1, Vector3.ZERO)
		flare2.global_position = Vector3(floor_center.x - 4.0,
			floor_center.y + 3.0, floor_center.z)
		player.global_position = Vector3(floor_center.x - 1.0,
			floor_center.y + 0.9, floor_center.z)
		await get_tree().physics_frame
		flare2.AdvanceLunarAi009ForTest(1)
		assert_float(float(flare2.LunarAi009Alpha)).is_equal_approx(40.0, 0.001)
		assert_float(float(flare2.LunarAi009Ai0)).is_equal_approx(1.0, 0.001)
		assert_float(float(flare2.LunarAi009LocalAi1)).is_equal_approx(1.0, 0.001)
		assert_int(int(flare2.LunarAi009EncourageDespawnCalls)).is_equal(1)
		var flare_vel: Vector3 = flare2.LunarAi009VelocityPx
		assert_float(flare_vel.length()).is_greater(5.0)
		# Within 20 px of the player center -> StrikeNPCNoInteraction(9999).
		# 20 px = 0.625 world.
		player.global_position = flare2.global_position + Vector3(0.4, 0.0, 0.0)
		await get_tree().physics_frame
		flare2.SetLunarAi009StateSimpleForTest(
			1.0, 1.0, 240.0, 1, Vector3(2.0, 0.0, 0.0))
		flare2.AdvanceLunarAi009ForTest(1)
		assert_int(int(flare2.LunarAi009Explosions)).is_equal(1)
		assert_bool(bool(flare2.Health.IsDead)).is_true()

	# --- Real _PhysicsProcess: 416 spawns and mounts 415 on its own ---
	await _clear_enemies()
	var real_rider = world.SpawnManager.SpawnLunarEnemy(
		"SolarDrakomireRider", floor_center + Vector3(0.0, 1.4, 0.0),
		"SolarPillar")
	assert_object(real_rider).is_not_null()
	if real_rider != null:
		for _i in range(6):
			await get_tree().physics_frame
		assert_int(int(real_rider.LunarAi075MountSpawns)).override_failure_message(
			"416 real _PhysicsProcess should spawn its 415 mount").is_equal(1)
		assert_bool(bool(real_rider.LunarAi075Mounted)).is_true()
		var real_mount = real_rider.LunarAi075Mount
		assert_object(real_mount).is_not_null()
		if real_mount != null:
			assert_bool(bool(real_mount.IsLunarAi003Drakomire)).is_true()
		real_rider.set_physics_process(false)
		if real_mount != null:
			real_mount.set_physics_process(false)
	await _clear_enemies()

	# --- 516 > 6 active cap on 415 charge readiness ---
	for i in range(7):
		world.SpawnManager.SpawnLunarEnemy(
			"SolarFlare",
			floor_center + Vector3(-8.0 + float(i) * 0.5, 3.0, 2.0), "")
	var capped = world.SpawnManager.SpawnLunarEnemy(
		"SolarDrakomire", floor_center + Vector3(-6.0, 1.2, 0.0),
		"SolarPillar")
	assert_object(capped).is_not_null()
	if capped != null:
		capped.set_physics_process(false)
		capped.ResetLunarAi003DrakomireStateForTest()
		capped.SetLunarAi003DrakomireStateWithHeadingForTest(
			0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		capped.AdvanceLunarAi003DrakomireForTest(1)
		assert_int(int(capped.LunarAi003DrakomireFlareCapHits)).is_equal(1)
		assert_float(float(capped.LunarAi003DrakomireAi2)).is_equal_approx(90.0, 0.001)

	await _clear_enemies()
	await Helper.dispose_world(self, world)
