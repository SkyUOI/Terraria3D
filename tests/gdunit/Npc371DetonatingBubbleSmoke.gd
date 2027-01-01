extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_hazards() -> void:
	for group in ["boss_projectile", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_npc371_detonating_bubble_ai070_real_scene() -> void:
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
	player.Health = 100000
	player.HealthMax = 100000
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
	await _clear_hazards()

	var ground: Vector3 = player.global_position
	var arena: Vector3 = ground + Vector3(0.0, 20.0, 0.0)
	var far_target: Vector3 = arena + Vector3(20.0, 0.0, 0.0)
	player.global_position = far_target

	var bubble = world.SpawnManager.SpawnHostileProjectile(
		arena, Vector3.ZERO, Color(0.25, 0.85, 0.95), 100, 0.5, 4.0,
		player, "NPC_371", 2, 0.035, 10.0, true, "", null)
	assert_object(bubble).override_failure_message(
		"Failed to spawn NPC_371 hostile hazard").is_not_null()
	if bubble == null:
		await Helper.dispose_world(self, world)
		return
	bubble.set_physics_process(false)
	bubble.ConfigureVanillaNpc371()
	assert_bool(bool(bubble.VanillaNpc371)).is_true()
	assert_int(int(bubble.Damage)).is_equal(100)
	var sprite = bubble.get_node_or_null("HazardSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_371")
		assert_int(int(sprite.TotalFrames)).is_equal(2)

	# First tick: random scale 0.8..1.2, velocity toward player, alpha 50,
	# ai1=1, hitbox 36, no invulnerability.
	bubble.global_position = arena
	player.global_position = far_target
	bubble.SetNpc371StateForTest(0.0, 0.0, 1.0, Vector3.ZERO, true)
	bubble.AdvanceNpc371ForTest(1)
	assert_float(float(bubble.Npc371Scale)).is_between(0.8, 1.2)
	assert_float(float(bubble.Npc371Alpha)).is_equal(50.0)
	assert_float(float(bubble.Npc371Ai1)).is_equal(1.0)
	assert_bool(bool(bubble.Npc371Invulnerable)).is_false()
	assert_float(float(bubble.Npc371HitboxWidthPx)).is_equal(36.0)
	assert_bool(float(bubble.Npc371VelocityPx.length()) > 5.0).is_true()

	# Player inside 40px-inflated bubble rect triggers ai0=1 ai1=3 same tick:
	# invulnerable, 100x100 body, EncourageDespawn(3).
	bubble.global_position = arena
	player.global_position = arena + Vector3(1.5, -0.8, 0.0)
	bubble.SetNpc371StateForTest(0.0, 10.0, 1.0, Vector3.ZERO, false)
	bubble.AdvanceNpc371ForTest(1)
	assert_float(float(bubble.Npc371Ai0)).is_equal(1.0)
	assert_float(float(bubble.Npc371Ai1)).is_equal(3.0)
	assert_bool(bool(bubble.Npc371Invulnerable)).is_true()
	assert_bool(bool(bubble.Npc371DespawnEncouraged)).is_true()
	assert_float(float(bubble.Npc371HitboxWidthPx)).is_equal(100.0)
	assert_float(float(bubble.Npc371HitboxHeightPx)).is_equal(100.0)

	# Fuse countdown reaches 0 -> Finished true and node queued for deletion.
	player.global_position = far_target
	bubble.SetNpc371StateForTest(1.0, 1.0, 1.0, Vector3.ZERO, false)
	bubble.AdvanceNpc371ForTest(1)
	assert_bool(bool(bubble.Npc371Finished)).is_true()
	assert_bool(bubble.is_queued_for_deletion()).is_true()
	await _clear_hazards()
	await Helper.dispose_world(self, world)
