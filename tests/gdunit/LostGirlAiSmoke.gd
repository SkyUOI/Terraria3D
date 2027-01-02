extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemies(type_id: String) -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			result.append(node)
	return result

func _free_all_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_lost_girl_ai042_trigger_and_health_scaled_nymph_transform() -> void:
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _free_all_enemies()
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)

	world.SpawnManager.SpawnMinion("LostGirl", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame
	var girls: Array = _find_enemies("LostGirl")
	assert_int(girls.size()).override_failure_message("Failed to spawn LostGirl").is_equal(1)
	if girls.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var girl: Node = girls[0]
	girl.set_physics_process(false)
	assert_bool(bool(girl.IsLostGirl)).is_true()
	assert_float(girl.global_position.y).override_failure_message(
		"Lost Girl must use normal gravity while waiting (falls from arena height)").is_less(arena.y - 0.001)
	assert_bool(bool(girl.IsFlying)).override_failure_message(
		"LostGirl IsFlying must remain registry value false while AI_042 is stationary").is_false()
	assert_int(int(girl.Health.MaxHealth)).is_equal(250)
	assert_int(int(girl.Health.Defense)).is_equal(30)
	assert_int(int(girl.ContactDamage)).is_equal(10)

	# Far player: stands still without triggering.
	player.global_position = arena + Vector3(20.0, -0.85, 0.0)
	girl.ResetLostGirlStateForTest()
	girl.AdvanceLostGirlForTest(1)
	assert_float(float(girl.LostGirlAi0)).is_equal(0.0)
	assert_bool(bool(girl.LostGirlTransformed)).is_false()

	# Within 200 px with line of sight: trigger, then 21-tick countdown transforms to Nymph.
	player.global_position = arena + Vector3(4.0, -0.85, 0.0)
	girl.AdvanceLostGirlForTest(1)
	assert_float(float(girl.LostGirlAi0)).override_failure_message(
		"Player 128 px away should set ai[0]=1").is_equal(1.0)
	assert_bool(bool(girl.LostGirlTransformed)).is_false()
	girl.AdvanceLostGirlForTest(19)
	assert_float(float(girl.LostGirlAi0)).is_equal(20.0)
	assert_bool(bool(girl.LostGirlTransformed)).is_false()
	assert_int(_find_enemies("Nymph").size()).is_equal(0)
	var girl_id: int = girl.get_instance_id()
	girl.AdvanceLostGirlForTest(1)
	assert_bool(bool(girl.LostGirlTransformed)).override_failure_message(
		"AI_042 ai[0]>=21 must transform Lost Girl").is_true()
	assert_int(int(girl.LostGirlTransformCount)).is_equal(1)
	assert_bool(is_instance_valid(girl)).override_failure_message(
		"Transform(196) must mutate the same NPC entity in place").is_true()
	assert_int(girl.get_instance_id()).is_equal(girl_id)
	assert_str(str(girl.TypeId)).is_equal("Nymph")
	assert_bool(bool(girl.IsLostGirl)).is_false()
	assert_bool(bool(girl.IsAi003Fighter)).override_failure_message(
		"In-place Nymph must activate AI_003 fighter runtime").is_true()
	assert_int(_find_enemies("LostGirl").size()).is_equal(0)
	var nymphs: Array = _find_enemies("Nymph")
	assert_int(nymphs.size()).override_failure_message(
		"Transformation must not spawn a duplicate Nymph").is_equal(1)
	var first_nymph: Node = girl
	if first_nymph != null:
		first_nymph.set_physics_process(false)
		assert_int(int(first_nymph.Health.MaxHealth)).is_equal(300)
		assert_int(int(first_nymph.Health.Defense)).is_equal(16)
		assert_int(int(first_nymph.ContactDamage)).is_equal(35)
		assert_int(int(first_nymph.Health.CurrentHealth)).override_failure_message(
			"Full-health Lost Girl should become full-health Nymph (250 -> 300)").is_equal(300)
		var first_sprite = first_nymph.get_node_or_null("Hd2dSprite")
		assert_object(first_sprite).is_not_null()
		if first_sprite != null:
			assert_str(str(first_sprite.SpriteName)).is_equal("NPC_196")
			assert_int(int(first_sprite.TotalFrames)).is_equal(14)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(girl) and not girl.is_queued_for_deletion()).override_failure_message(
		"Transformed Nymph must remain alive after Transform(196)").is_true()

	# Damaged Lost Girl triggers with player far away and preserves health ratio to Nymph.
	var arena2: Vector3 = arena + Vector3(0.0, 5.0, 0.0)
	world.SpawnManager.SpawnMinion("LostGirl", arena2)
	await get_tree().process_frame
	await get_tree().process_frame
	var girls2: Array = _find_enemies("LostGirl")
	assert_int(girls2.size()).is_equal(1)
	if girls2.size() == 1:
		var hurt_girl: Node = girls2[0]
		hurt_girl.set_physics_process(false)
		player.global_position = arena2 + Vector3(20.0, -0.85, 0.0)
		hurt_girl.Health.CurrentHealth = 125
		hurt_girl.ResetLostGirlStateForTest()
		var hurt_id: int = hurt_girl.get_instance_id()
		hurt_girl.AdvanceLostGirlForTest(1)
		assert_float(float(hurt_girl.LostGirlAi0)).override_failure_message(
			"Damaged Lost Girl (life != lifeMax) must trigger even with player >200 px away").is_equal(1.0)
		hurt_girl.AdvanceLostGirlForTest(19)
		assert_float(float(hurt_girl.LostGirlAi0)).is_equal(20.0)
		hurt_girl.velocity = Vector3(2.0, 0.0, 0.0)
		hurt_girl.AdvanceLostGirlForTest(1)
		assert_bool(bool(hurt_girl.LostGirlTransformed)).is_true()
		assert_bool(is_instance_valid(hurt_girl)).is_true()
		assert_int(hurt_girl.get_instance_id()).is_equal(hurt_id)
		assert_str(str(hurt_girl.TypeId)).is_equal("Nymph")
		assert_int(_find_enemies("Nymph").size()).override_failure_message(
			"In-place transform should leave exactly two Nymphs").is_equal(2)
		if is_instance_valid(hurt_girl):
			hurt_girl.set_physics_process(false)
			assert_int(int(hurt_girl.Health.CurrentHealth)).override_failure_message(
				"Health ratio should be preserved: 125/250 * 300 = 150").is_equal(150)
			assert_float(float(hurt_girl.Ai003VelocityPx.x)).override_failure_message(
				"Transform(196) must preserve velocity (2 wu/s = 1.0667 px/tick)").is_equal_approx(1.066667, 0.001)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(is_instance_valid(hurt_girl)).is_true()
	if first_nymph != null:
		assert_bool(is_instance_valid(first_nymph)).is_true()

	await _free_all_enemies()
	await Helper.dispose_world(self, world)
