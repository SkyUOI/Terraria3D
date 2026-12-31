extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func test_ai126_statue_mimic_disguise_immunity_emergence_jump_sounds_and_teleport() -> void:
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
	world.WorldEvents.set_process(false)
	await _clear_enemies()

	var spawn_pos: Vector3 = player.global_position + Vector3(0.0, 8.0, 0.0)
	var mimic = world.SpawnManager.SpawnMinionEntity("StatueMimic", spawn_pos)
	assert_object(mimic).override_failure_message(
		"Statue Mimic 690 should spawn via SpawnMinionEntity").is_not_null()
	if mimic == null:
		await Helper.dispose_world(self, world)
		return
	mimic.set_physics_process(false)
	await get_tree().process_frame
	assert_bool(bool(mimic.IsAi126StatueMimic)).is_true()
	assert_int(int(mimic.Health.MaxHealth)).is_equal(400)
	assert_int(int(mimic.Health.Defense)).is_equal(10)
	assert_int(int(mimic.ContactDamage)).is_equal(40)
	assert_str(str(mimic.TypeId)).is_equal("StatueMimic")
	var sprite = mimic.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_690")
		assert_int(int(sprite.TotalFrames)).is_equal(1)
	assert_object(mimic.get_node_or_null("Enemy3dModel")).is_not_null()
	assert_int(int(mimic.Ai126StateCode)).is_equal(0)
	assert_bool(bool(mimic.Immortal)).is_true()
	assert_bool(bool(mimic.DamageImmune)).is_true()
	assert_bool(bool(mimic.Ai126Immortal)).is_true()
	assert_bool(bool(mimic.Ai126DontTakeDamage)).is_true()
	assert_int(int(mimic.Ai126TimeLeft)).is_equal(60)

	# Disguised statue ignores damage and keeps timeLeft=60 while far away.
	var hp0 := int(mimic.Health.CurrentHealth)
	mimic.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(mimic.Health.CurrentHealth)).is_equal(hp0)
	mimic.PlaceAi126ForTest(player.global_position + Vector3(0.0, 8.0, 0.0),
		true, 1, 7)
	mimic.AdvanceAi126ForTest(1)
	assert_int(int(mimic.Ai126StateCode)).is_equal(0)
	assert_int(int(mimic.Ai126LocalAi1)).is_equal(1)
	var style := int(mimic.Ai126StatueStyle)
	assert_bool(style >= 0 and style <= 82).is_true()
	assert_bool(style < 43 or style > 49).override_failure_message(
		"Statue style must exclude 43..49").is_true()
	assert_int(int(mimic.Ai126TimeLeft)).is_equal(60)
	assert_int(int(mimic.Ai126Direction)).is_equal(1)
	assert_int(int(mimic.Ai126EmergenceCount)).is_equal(0)

	# Within 96 px and with clear line of sight: hidden tick sets ai[0]=1;
	# the next tick clears immortality, plays the scare cue and launches a jump.
	var near_pos: Vector3 = player.global_position + Vector3.UP * 0.85 + Vector3.RIGHT * 1.5
	mimic.PlaceAi126ForTest(near_pos, true, 1, 7)
	mimic.AdvanceAi126ForTest(1)
	assert_int(int(mimic.Ai126StateCode)).is_equal(1)
	assert_int(int(mimic.Ai126EmergenceCount)).is_equal(1)
	assert_bool(bool(mimic.Ai126Immortal)).is_true()
	assert_bool(bool(mimic.DamageImmune)).is_true()
	assert_float(float(mimic.Ai126CenterXPx)).is_equal_approx(
		near_pos.x / 0.03125, 0.01)
	var before_emerge: Vector3 = mimic.global_position
	mimic.AdvanceAi126ForTest(1)
	assert_int(int(mimic.Ai126ScareSoundCount)).is_equal(1)
	var sm = world.SoundManagerNode
	assert_str(str(sm.LastSpatialSound)).is_equal("statuemimic_scare")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.8, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	assert_bool(absf(float(sm.LastPlayedPitchOffset)) <= 0.05 + 0.0001).is_true()
	assert_bool(bool(mimic.Immortal)).is_false()
	assert_bool(bool(mimic.DamageImmune)).is_false()
	assert_bool(bool(mimic.Ai126Immortal)).is_false()
	assert_bool(bool(mimic.Ai126DontTakeDamage)).is_false()
	assert_int(int(mimic.Ai126Direction)).is_equal(-1)
	assert_float(float(mimic.Ai126Ai2)).is_equal_approx(20.0, 0.001)
	assert_float(float(mimic.Ai126VelocityYPx)).is_equal_approx(-9.01, 0.01)
	assert_float(float(mimic.Ai126VelocityXPx)).is_less(-4.0)
	assert_bool(bool(mimic.Ai126NoTileCollide)).is_true()
	assert_float(mimic.global_position.x).is_less(before_emerge.x)
	assert_float(mimic.global_position.y).is_greater(before_emerge.y)
	assert_int(int(mimic.Ai126ScareSoundCount)).is_equal(1)
	mimic.AdvanceAi126ForTest(1)
	assert_int(int(mimic.Ai126ScareSoundCount)).is_equal(1)

	# Emerged mimic is damageable.
	var hp_before_hit := int(mimic.Health.CurrentHealth)
	mimic.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(mimic.Health.CurrentHealth)).is_less(hp_before_hit)

	# Rising jump ignores gravity and terrain until it descends.
	var rise_pos: Vector3 = mimic.global_position
	mimic.AdvanceAi126ForTest(3)
	assert_float(mimic.global_position.y).is_greater(rise_pos.y)
	assert_float(float(mimic.Ai126VelocityYPx)).is_equal_approx(-9.01, 0.01)
	assert_bool(bool(mimic.Ai126NoTileCollide)).is_true()
	var h_before_land := int(mimic.Ai126JumpSoundCount)
	mimic.AdvanceAi126ForTest(150)
	assert_int(int(mimic.Ai126TicksProcessed)).is_greater(150)
	assert_bool(is_finite(mimic.global_position.x) and
		is_finite(mimic.global_position.y) and
		is_finite(mimic.global_position.z)).is_true()
	assert_int(int(mimic.Ai126JumpSoundCount)).is_greater_equal(h_before_land)

	# Hidden far away: every 10 ticks searches unobserved statue spots around
	# the player; real terrain should yield at least one closer relocation.
	var far_pos: Vector3 = player.global_position + Vector3(40.0, 0.0, 0.0)
	mimic.PlaceAi126ForTest(far_pos, true, 1, 7)
	var teleports_before := int(mimic.Ai126TeleportCount)
	mimic.AdvanceAi126ForTest(80)
	assert_int(int(mimic.Ai126TeleportCount)).is_greater(teleports_before)
	assert_int(int(mimic.Ai126StateCode)).is_equal(0)
	assert_int(int(mimic.Ai126TimeLeft)).is_equal(60)
	var dx_after: float = mimic.global_position.x - player.global_position.x
	assert_float(absf(dx_after)).is_less(40.0)

	await _clear_enemies()
	await Helper.dispose_world(self, world)
