extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _nodes(group: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _clear_squids_and_markers() -> void:
	for node in _nodes("blood_moon_enemy"):
		if int(node.NpcId) == 619:
			node.queue_free()
	for node in _nodes("blood_moon_projectile"):
		if str(node.get("SpriteName")) == "Projectile_813":
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _projectiles_814() -> Array:
	var out: Array = []
	for node in _nodes("blood_moon_projectile"):
		if str(node.get("SpriteName")) == "Projectile_814":
			out.append(node)
	return out

func test_ai117_dreadnautilus_exact_state_machine_projectiles_and_squids() -> void:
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
	world.WorldEvents.StartBloodMoon()
	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust", "dropped_item"])

	var events = world.WorldEvents
	var spawn_pos: Vector3 = player.global_position + Vector3(0.0, 12.0, 0.0)
	var dread = events.SpawnBloodMoonFishingEnemyForTest(618, spawn_pos)
	assert_object(dread).override_failure_message(
		"Dreadnautilus 618 should spawn").is_not_null()
	if dread == null:
		await Helper.dispose_world(self, world)
		return
	dread.set_physics_process(false)
	assert_bool(bool(dread.IsDreadnautilus)).is_true()
	assert_bool(bool(dread.IsAi117Dreadnautilus)).is_true()
	assert_int(int(dread.Health.MaxHealth)).is_equal(7000)
	assert_int(int(dread.Health.Defense)).is_equal(24)
	assert_int(int(dread.ContactDamage)).is_equal(55)
	var sprite = dread.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_618")
		assert_int(int(sprite.TotalFrames)).is_equal(4)
	assert_int(int(dread.AIStateCode)).is_equal(-1)
	assert_int(int(dread.Ai117Alpha)).is_equal(255)
	assert_int(int(dread.Ai117TicksProcessed)).is_equal(0)

	# Emergence: tick 1 selects target and starts ai2 at direction+1, tick 6 starts
	# rising (-2.5 px/tick) and alpha fade, tick 22 spawns the dust ring, tick 49
	# enters hover state 0 at alpha 0.
	var start_y: float = dread.global_position.y
	dread.AdvanceAi117ForTest(1)
	assert_int(int(dread.AIStateCode)).is_equal(-1)
	assert_int(int(dread.Ai117Direction)).is_equal(1)
	assert_int(int(dread.Ai117SpriteDirection)).is_equal(1)
	assert_float(float(dread.Ai117Ai2)).is_equal_approx(2.0, 0.001)
	assert_int(int(dread.Ai117Alpha)).is_equal(255)
	dread.AdvanceAi117ForTest(5)
	assert_float(float(dread.Ai117Ai2)).is_equal_approx(7.0, 0.001)
	assert_int(int(dread.Ai117Alpha)).is_equal(245)
	assert_float(float(dread.Ai117VelocityYPx)).is_equal_approx(-2.5, 0.001)
	assert_float(dread.global_position.y).is_greater(start_y)
	dread.AdvanceAi117ForTest(15)
	assert_int(int(dread.Ai117Alpha)).is_equal(95)
	dread.AdvanceAi117ForTest(1)
	assert_int(int(dread.Ai117Alpha)).is_equal(85)
	assert_float(float(dread.Ai117Ai2)).is_equal_approx(23.0, 0.001)
	assert_int(int(dread.Ai117CallForHelpRequests)).is_equal(0)
	dread.AdvanceAi117ForTest(27)
	assert_int(int(dread.AIStateCode)).is_equal(0)
	assert_int(int(dread.Ai117Alpha)).is_equal(0)
	assert_float(float(dread.Ai117Ai1)).is_equal_approx(0.0, 0.001)
	assert_float(float(dread.Ai117Ai2)).is_equal_approx(0.0, 0.001)
	assert_float(dread.global_position.y).is_greater(start_y)

	# Hover: 61 ticks (ai[1] 0..60 then >60) selects ai[3]=0 even -> Barrage 2
	# with Item170 cue; ai[3] becomes 1.
	dread.AdvanceAi117ForTest(60)
	assert_int(int(dread.AIStateCode)).is_equal(0)
	assert_float(float(dread.Ai117Ai1)).is_equal_approx(60.0, 0.001)
	var sounds_before := int(dread.AttackSoundCount)
	var attacks_before := int(dread.AttackCount)
	dread.AdvanceAi117ForTest(1)
	assert_int(int(dread.AIStateCode)).is_equal(2)
	assert_float(float(dread.Ai117Ai1)).is_equal_approx(0.0, 0.001)
	assert_float(float(dread.Ai117Ai3)).is_equal_approx(1.0, 0.001)
	assert_int(int(dread.AttackCount)).is_equal(attacks_before + 1)
	assert_str(str(dread.LastAttackName)).is_equal("BloodBarrage")
	assert_int(int(dread.AttackSoundCount)).is_greater(sounds_before)

	# Barrage windup 90 ticks, then 3 bursts at ai1=90/120/150; no shot on tick 90.
	dread.AdvanceAi117ForTest(90)
	assert_int(int(dread.AIStateCode)).is_equal(2)
	assert_int(int(dread.BloodShotsFiredCount)).is_equal(0)
	dread.AdvanceAi117ForTest(1)
	assert_int(int(dread.Ai117BarrageBursts)).is_equal(1)
	assert_int(int(dread.BloodShotsFiredCount)).is_greater_equal(5)
	assert_int(int(dread.BloodShotsFiredCount)).is_less_equal(10)
	assert_int(int(dread.Ai117LastShotDamage)).is_equal(30)
	var shots := _projectiles_814()
	assert_int(shots.size()).is_equal(int(dread.BloodShotsFiredCount))
	if shots.size() > 0:
		var proj = shots[0]
		assert_str(str(proj.get("SpriteName"))).is_equal("Projectile_814")
		assert_int(int(proj.get("SpriteFrames"))).is_equal(1)
		assert_int(int(proj.get("Damage"))).is_equal(30)
		assert_float(float(proj.get("LifeSeconds"))).is_equal_approx(60.0, 0.001)
		assert_bool(bool(proj.get("DisableTerrainCollision"))).is_true()
		assert_float(float(proj.get("SpritePixelWorldSize"))).is_equal_approx(0.03125, 0.0001)
		var vel: Vector3 = proj.get("Velocity")
		var speed: float = vel.length()
		assert_float(speed).is_greater(0.5)
		assert_float(speed).is_less(40.0)
	dread.AdvanceAi117ForTest(30)
	assert_int(int(dread.Ai117BarrageBursts)).is_equal(2)
	dread.AdvanceAi117ForTest(30)
	assert_int(int(dread.Ai117BarrageBursts)).is_equal(3)
	assert_int(int(dread.BloodShotsFiredCount)).is_greater_equal(15)
	assert_int(int(dread.BloodShotsFiredCount)).is_less_equal(30)
	dread.AdvanceAi117ForTest(29)
	assert_int(int(dread.AIStateCode)).is_equal(0)

	# Charge: 90-tick windup (Item172 at tick 90, reflectsProjectiles true,
	# velocity still damped) + 180-tick 16 px/tick dash = 270 ticks total.
	dread.TeleportAi117ForTest(player.global_position + Vector3(0.0, 12.0, 0.0))
	dread.ForceDreadnautilusAttackForTest("Charge")
	assert_int(int(dread.AIStateCode)).is_equal(1)
	sounds_before = int(dread.AttackSoundCount)
	dread.AdvanceAi117ForTest(89)
	assert_int(int(dread.AIStateCode)).is_equal(1)
	assert_bool(bool(dread.Ai117ReflectsProjectiles)).is_true()
	assert_int(int(dread.AttackSoundCount)).is_equal(sounds_before)
	assert_float(dread.velocity.length()).is_less(0.01)
	dread.AdvanceAi117ForTest(1)
	assert_bool(bool(dread.Ai117ReflectsProjectiles)).is_true()
	assert_int(int(dread.AttackSoundCount)).is_greater(sounds_before)
	assert_float(dread.velocity.length()).is_less(0.01)
	dread.AdvanceAi117ForTest(1)
	assert_bool(bool(dread.Ai117ReflectsProjectiles)).is_false()
	assert_float(dread.velocity.length()).override_failure_message(
		"Dreadnautilus 16 px/tick charge should move >20 world/s").is_greater(20.0)
	dread.AdvanceAi117ForTest(89)
	assert_int(int(dread.AIStateCode)).is_equal(1)
	dread.AdvanceAi117ForTest(90)
	assert_int(int(dread.AIStateCode)).is_not_equal(1)

	# Summon state 3: 180 ticks, velocity forced zero, CallForHelp at ai1=10/20/30.
	await _clear_groups(["blood_moon_projectile", "blood_moon_enemy_dust"])
	await _clear_squids_and_markers()
	dread.TeleportAi117ForTest(player.global_position + Vector3(0.0, 12.0, 0.0))
	var squid_before := int(dread.DreadnautilusSquidsSummoned)
	dread.ForceDreadnautilusAttackForTest("Summon")
	assert_int(int(dread.AIStateCode)).is_equal(3)
	assert_str(str(dread.LastAttackName)).is_equal("CallForHelp")
	dread.AdvanceAi117ForTest(10)
	assert_int(int(dread.Ai117CallForHelpRequests)).is_equal(0)
	assert_int(int(dread.Ai117MarkersSpawned)).is_equal(0)
	dread.AdvanceAi117ForTest(1)
	assert_int(int(dread.Ai117CallForHelpRequests)).is_equal(1)
	assert_int(int(dread.Ai117MarkersSpawned)).is_greater_equal(1)
	dread.AdvanceAi117ForTest(10)
	assert_int(int(dread.Ai117CallForHelpRequests)).is_equal(2)
	dread.AdvanceAi117ForTest(10)
	assert_int(int(dread.Ai117CallForHelpRequests)).is_equal(3)
	assert_float(dread.velocity.length()).is_equal_approx(0.0, 0.0001)
	var markers := _nodes("blood_moon_spawn_marker")
	assert_int(markers.size()).is_equal(int(dread.Ai117MarkersSpawned))
	assert_int(markers.size()).is_greater_equal(1)
	if markers.size() > 0:
		var marker = markers[0]
		marker.set_physics_process(false)
		assert_str(str(marker.get("SpriteName"))).is_equal("Projectile_813")
		assert_int(int(marker.get("SpawnedNpcId"))).is_equal(619)
		assert_int(int(marker.get("Ai0"))).is_equal(0)
		assert_float(float(marker.get("MarkerScale"))).is_equal_approx(1.0, 0.001)
		assert_float(float(marker.get("MarkerAlpha"))).is_equal_approx(255.0, 0.001)
		var marker_node = marker.get_node_or_null("Hd2dSprite")
		assert_object(marker_node).is_not_null()
		if marker_node != null:
			assert_str(str(marker_node.SpriteName)).is_equal("Projectile_813")
		marker.AdvanceForTest(89)
		assert_bool(bool(marker.get("SquidSpawned"))).is_false()
		assert_int(int(dread.DreadnautilusSquidsSummoned)).is_equal(squid_before)
		marker.AdvanceForTest(1)
		assert_bool(bool(marker.get("SquidSpawned"))).is_true()
		assert_int(int(marker.get("Ai0"))).is_equal(90)
		assert_float(float(marker.get("MarkerScale"))).is_equal_approx(1.0, 0.001)
		assert_float(float(marker.get("MarkerAlpha"))).is_equal_approx(0.0, 0.001)
		assert_int(int(dread.DreadnautilusSquidsSummoned)).is_equal(squid_before + 1)
		var squid = null
		for node in _nodes("blood_moon_enemy"):
			if int(node.NpcId) == 619 and node.global_position.distance_to(marker.global_position) < 1.0:
				squid = node
				break
		assert_object(squid).override_failure_message(
			"Projectile 813 should spawn Blood Squid 619 at its center").is_not_null()
		if squid != null:
			assert_int(int(squid.Health.MaxHealth)).is_equal(750)
		marker.AdvanceForTest(89)
		assert_float(float(marker.get("MarkerScale"))).is_equal_approx(1.0 / 60.0, 0.001)
		assert_float(float(marker.get("MarkerAlpha"))).is_equal_approx(251.0, 0.001)
		marker.AdvanceForTest(1)
		assert_bool(not is_instance_valid(marker) or marker.is_queued_for_deletion()).is_true()

	# Expert: GetAttackDamage_ForProjectiles(30,25)=25 then
	# HostileProjectileDamageMultiplier Expert 2x = 50.
	await _clear_squids_and_markers()
	await _clear_groups(["blood_moon_projectile", "blood_moon_enemy_dust"])
	world.SetWorldDifficulty("Expert")
	dread.TeleportAi117ForTest(player.global_position + Vector3(0.0, 12.0, 0.0))
	var shots_before := int(dread.BloodShotsFiredCount)
	dread.ForceDreadnautilusAttackForTest("Barrage")
	dread.AdvanceAi117ForTest(90)
	assert_int(int(dread.BloodShotsFiredCount)).is_equal(shots_before)
	dread.AdvanceAi117ForTest(1)
	assert_int(int(dread.Ai117LastShotDamage)).is_equal(50)
	var expert_shots := _projectiles_814()
	assert_int(expert_shots.size()).is_greater_equal(5)
	for node in expert_shots:
		assert_int(int(node.get("Damage"))).is_equal(50)
		assert_str(str(node.get("SpriteName"))).is_equal("Projectile_814")

	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile",
		"blood_moon_enemy_dust", "blood_moon_spawn_marker", "dropped_item"])
	await Helper.dispose_world(self, world)
