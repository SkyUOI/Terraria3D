extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_combat() -> void:
	for group in ["ambient_critters", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_ai067_snails_scale_climb_modes_lights_and_real_floor() -> void:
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
	await _clear_combat()

	var floor_point: Vector3 = player.global_position - Vector3.UP * float(player.FeetOffsetY)
	var floor_y: float = floor_point.y

	# Snail 359: random .80..1.10 scale resizes integer body to floor(12*scale);
	# on real terrain noGravity mode0 crawls toward the player (left) at .3
	# px/tick and sits on the floor without falling through.
	var snail = world.SpawnManager.SpawnAmbientCritterForTest(
		"Snail", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(snail).is_not_null()
	if snail != null:
		snail.set_physics_process(false)
		assert_bool(bool(snail.IsAi067ForTest)).is_true()
		assert_int(int(snail.Health.MaxHealth)).is_equal(5)
		var sprite = snail.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_359")
			assert_int(int(sprite.TotalFrames)).is_equal(6)
		snail.AdvanceAi067ForTest(24)
		var scale: float = float(snail.Ai067Scale)
		assert_float(scale).is_greater_equal(0.80)
		assert_float(scale).is_less(1.10)
		assert_int(int(snail.Ai067BodyWidthPx)).is_equal(int(12.0 * scale))
		assert_int(int(snail.Ai067BodyHeightPx)).is_equal(int(12.0 * scale))
		assert_float(snail.global_position.y).override_failure_message(
			"Snail fell through floor y=%.2f floor=%.2f" % [
				snail.global_position.y, floor_y]).is_greater(floor_y - 0.15)
		assert_int(int(snail.Ai067Direction)).is_equal(-1)
		assert_float(float(snail.Ai067VelocityXPx)).is_equal_approx(-0.3, 0.001)
		assert_bool(bool(snail.Ai067LightEmitting)).is_false()
		var x_before: float = snail.global_position.x
		snail.AdvanceAi067ForTest(10)
		assert_float(snail.global_position.x).is_less(x_before - 0.05)
		assert_float(snail.global_position.y).is_greater(floor_y - 0.15)
		snail.queue_free()
		await get_tree().process_frame

	# GlowingSnail 360: fixed 14px body, speed .6, exact light (0.1,0.2,0.7).
	var glow = world.SpawnManager.SpawnAmbientCritterForTest(
		"GlowingSnail", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(glow).is_not_null()
	if glow != null:
		glow.set_physics_process(false)
		assert_bool(bool(glow.IsAi067ForTest)).is_true()
		var gsprite = glow.get_node_or_null("Hd2dSprite")
		assert_object(gsprite).is_not_null()
		if gsprite != null:
			assert_str(str(gsprite.SpriteName)).is_equal("NPC_360")
			assert_int(int(gsprite.TotalFrames)).is_equal(6)
		glow.AdvanceAi067ForTest(24)
		assert_float(float(glow.Ai067BodyWidthPx)).is_equal(14.0)
		assert_float(float(glow.Ai067BodyHeightPx)).is_equal(14.0)
		assert_float(float(glow.Ai067VelocityXPx)).is_equal_approx(-0.6, 0.001)
		assert_bool(bool(glow.Ai067LightEmitting)).is_true()
		assert_float(float(glow.Ai067LightR)).is_equal_approx(0.1, 0.00001)
		assert_float(float(glow.Ai067LightG)).is_equal_approx(0.2, 0.00001)
		assert_float(float(glow.Ai067LightB)).is_equal_approx(0.7, 0.00001)
		assert_bool(bool(glow.Ai067LightNodeVisible)).is_true()
		assert_float(glow.global_position.y).is_greater(floor_y - 0.15)
		glow.queue_free()
		await get_tree().process_frame

	# MagmaSnail 655: catalog alternate, NPC_655 sheet, fixed light
	# (0.6,0.3,0.1) and speed .6.
	var magma = world.SpawnManager.SpawnAmbientCritterForTest(
		"MagmaSnail", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(magma).override_failure_message(
		"MagmaSnail 655 should spawn via CritterCatalog alternate").is_not_null()
	if magma != null:
		magma.set_physics_process(false)
		assert_bool(bool(magma.IsAi067ForTest)).is_true()
		var msprite = magma.get_node_or_null("Hd2dSprite")
		assert_object(msprite).is_not_null()
		if msprite != null:
			assert_str(str(msprite.SpriteName)).is_equal("NPC_655")
			assert_int(int(msprite.TotalFrames)).is_equal(6)
		magma.AdvanceAi067ForTest(24)
		assert_float(float(magma.Ai067BodyWidthPx)).is_equal(14.0)
		assert_float(float(magma.Ai067VelocityXPx)).is_equal_approx(-0.6, 0.001)
		assert_bool(bool(magma.Ai067LightEmitting)).is_true()
		assert_float(float(magma.Ai067LightR)).is_equal_approx(0.6, 0.00001)
		assert_float(float(magma.Ai067LightG)).is_equal_approx(0.3, 0.00001)
		assert_float(float(magma.Ai067LightB)).is_equal_approx(0.1, 0.00001)
		assert_bool(bool(magma.Ai067LightNodeVisible)).is_true()
		assert_float(magma.global_position.y).is_greater(floor_y - 0.15)
		magma.queue_free()
		await get_tree().process_frame

	# Mode 2 real gravity/collision: falling MagmaSnail lands on the floor,
	# floor-behind probe decrements ai2 twice back to normal climbing mode
	# (noGravity true) without falling through terrain.
	var faller = world.SpawnManager.SpawnAmbientCritterForTest(
		"MagmaSnail", floor_point + Vector3(3.0, 0.0, 0.0))
	assert_object(faller).is_not_null()
	if faller != null:
		faller.set_physics_process(false)
		faller.SetAi067StateForTest(
			1.0, 0.0, 2.0, 1.0, 1, 1, 0.0, 0.0, false, false, 0.0)
		faller.AdvanceAi067ForTest(40)
		assert_float(faller.global_position.y).override_failure_message(
			"Falling MagmaSnail fell through floor y=%.2f floor=%.2f" % [
				faller.global_position.y, floor_y]).is_greater(floor_y - 0.15)
		assert_float(float(faller.Ai067Ai2)).is_equal(0.0)
		assert_bool(bool(faller.Ai067NoGravity)).is_true()
		faller.queue_free()
		await get_tree().process_frame

	# Real runtime physics loop: auto GlowingSnail advances AI_067, crawls
	# along the real floor and remains above it.
	var auto_snail = world.SpawnManager.SpawnAmbientCritterForTest(
		"GlowingSnail", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(auto_snail).is_not_null()
	if auto_snail != null:
		auto_snail.SetAi067StateForTest(
			1.0, 0.0, 0.0, 1.0, -1, 1, 0.0, 0.0, false, false, 0.0)
		var auto_x0: float = auto_snail.global_position.x
		for _i in range(30):
			await get_tree().physics_frame
		assert_int(int(auto_snail.Ai067TicksProcessed)).is_greater(0)
		assert_float(auto_snail.global_position.x).is_less(auto_x0 - 0.05)
		assert_float(auto_snail.global_position.y).override_failure_message(
			"Auto GlowingSnail fell through floor y=%.2f floor=%.2f" % [
				auto_snail.global_position.y, floor_y]).is_greater(floor_y - 0.15)
	await _clear_combat()
	await Helper.dispose_world(self, world)
