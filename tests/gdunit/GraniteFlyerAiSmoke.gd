extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_granite_flyer_ai091_line_of_sight_chase_and_expert_hit_invulnerability() -> void:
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
	await _free_enemies()
	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, 0.0)
	world.SpawnManager.SpawnMinion("GraniteFlyer", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var flyer: Node = _find_enemy("GraniteFlyer")
	assert_object(flyer).override_failure_message("Failed to spawn GraniteFlyer").is_not_null()
	if flyer == null:
		await Helper.dispose_world(self, world)
		return
	flyer.set_physics_process(false)
	assert_bool(bool(flyer.IsGraniteFlyer)).is_true()
	assert_bool(bool(flyer.IsFlying)).is_true()
	assert_int(int(flyer.collision_mask)).override_failure_message(
		"Granite Elemental normal state must collide with tiles").is_not_equal(0)
	assert_int(int(flyer.Health.MaxHealth)).is_equal(40)
	assert_int(int(flyer.Health.Defense)).is_equal(8)
	assert_int(int(flyer.ContactDamage)).is_equal(24)
	var sprite = flyer.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_483")
		assert_int(int(sprite.TotalFrames)).is_equal(22)
	var model = flyer.get_node_or_null("Enemy3dModel")
	assert_object(model).override_failure_message(
		"GraniteFlyer missing 3D model for FindFrame rotation").is_not_null()

	# Open-air player 96 px right at center height: tick 1 switches 0 -> 1
	# and returns without moving; tick 2 homes with desired 2+96/200 divided by 50.
	player.global_position = arena + Vector3(3.0, -0.8, 0.0)
	flyer.global_position = arena
	flyer.ResetGraniteFlyerStateForTest()
	var pos0: Vector3 = flyer.global_position
	flyer.AdvanceGraniteFlyerForTest(1)
	assert_float(float(flyer.GraniteFlyerAi0)).override_failure_message(
		"Line of sight should switch Granite Elemental to chase state 1").is_equal(1.0)
	assert_float(flyer.global_position.distance_to(pos0)).override_failure_message(
		"State 0 -> 1 tick returns before moving in vanilla").is_less(0.0001)
	flyer.AdvanceGraniteFlyerForTest(1)
	assert_float(float(flyer.GraniteFlyerAi0)).is_equal(1.0)
	assert_float(float(flyer.GraniteFlyerVelocityPx.x)).override_failure_message(
		"Chase desired speed at 96 px should be (2+96/200)/50 = 0.0496 px/tick").is_equal_approx(0.0496, 0.002)
	assert_float(flyer.global_position.x).is_greater(pos0.x)
	assert_float(float(flyer.GraniteFlyerRotationRadians)).override_failure_message(
		"FindFrame 483 normal rotation should be velocity.X * 0.1").is_equal_approx(0.00496, 0.0003)
	if model != null:
		assert_float(model.rotation.z).override_failure_message(
			"GraniteFlyer model roll should mirror -RotationRadians").is_equal_approx(-0.00496, 0.0003)

	# Vanilla AI() return only exits AI(); UpdateNPC still moves/collides and
	# FindFrame still sets rotation. State 0 -> 1 early return must move +1 px/tick.
	flyer.global_position = arena
	flyer.ResetGraniteFlyerStateForTest()
	flyer.SetGraniteFlyerStateForTest(0.0, Vector3(1.0, 0.0, 0.0), 0.0, 0.0, 0.0, 0.0)
	flyer.AdvanceGraniteFlyerForTest(1)
	assert_float(float(flyer.GraniteFlyerAi0)).is_equal(1.0)
	assert_float(flyer.global_position.x - arena.x).override_failure_message(
		"Early-return tick must still integrate UpdateNPC movement").is_equal_approx(0.03125, 0.001)
	assert_float(float(flyer.GraniteFlyerRotationRadians)).override_failure_message(
		"Early-return tick still runs FindFrame rotation").is_equal_approx(0.1, 0.001)
	if model != null:
		assert_float(model.rotation.z).is_equal_approx(-0.1, 0.001)
	flyer.ResetGraniteFlyerStateForTest()
	assert_float(float(flyer.GraniteFlyerRotationRadians)).is_equal(0.0)
	if model != null:
		assert_float(model.rotation.z).is_equal(0.0)

	# Classic justHit never starts the Expert invulnerability fall.
	flyer.ResetGraniteFlyerStateForTest()
	flyer.GraniteFlyerExpertRollOverride = 0
	flyer.TriggerGraniteFlyerHitForTest()
	flyer.AdvanceGraniteFlyerForTest(1)
	assert_bool(float(flyer.GraniteFlyerAi0) != -1.0).override_failure_message(
		"Classic hit must not enter Expert ai[0]=-1").is_true()
	assert_bool(bool(flyer.DamageImmune)).is_false()

	# Expert hit roll 0: 120 ticks invulnerable with 0.3 px/tick^2 gravity and X/Z damp.
	world.SetWorldDifficulty("Expert")
	flyer.global_position = arena
	flyer.ResetGraniteFlyerStateForTest()
	flyer.GraniteFlyerExpertRollOverride = 0
	flyer.TriggerGraniteFlyerHitForTest()
	var y0: float = flyer.global_position.y
	flyer.AdvanceGraniteFlyerForTest(1)
	assert_float(float(flyer.GraniteFlyerAi0)).is_equal(-1.0)
	assert_float(float(flyer.GraniteFlyerAi1)).is_equal(1.0)
	assert_bool(bool(flyer.DamageImmune)).override_failure_message(
		"Expert hit roll 0 must make Granite Elemental invulnerable").is_true()
	assert_float(float(flyer.GraniteFlyerVelocityPx.y)).is_equal_approx(-0.3, 0.0005)
	assert_bool(flyer.global_position.y < y0).override_failure_message(
		"Invulnerable state disables noGravity and falls").is_true()
	flyer.AdvanceGraniteFlyerForTest(118)
	assert_float(float(flyer.GraniteFlyerAi0)).is_equal(-1.0)
	assert_float(float(flyer.GraniteFlyerAi1)).is_equal(119.0)
	assert_bool(bool(flyer.DamageImmune)).is_true()
	flyer.AdvanceGraniteFlyerForTest(1)
	assert_float(float(flyer.GraniteFlyerAi0)).override_failure_message(
		"120th invulnerable tick resets ai[0]=0").is_equal(0.0)
	assert_float(float(flyer.GraniteFlyerAi1)).is_equal(0.0)
	assert_bool(bool(flyer.DamageImmune)).is_true()
	flyer.AdvanceGraniteFlyerForTest(1)
	assert_bool(bool(flyer.DamageImmune)).override_failure_message(
		"Tick 121 clears dontTakeDamage").is_false()

	await _free_enemies()
	await Helper.dispose_world(self, world)
