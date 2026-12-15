class_name TestMoonLordDeathray
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-12 Phantasmal Deathray (vanilla 1.4.8.5 Projectile 455 / aiStyle 84):
# - Authentic Projectile_455 head, Extra_21 body strip and Extra_22 cap textures.
# - 180-tick continuous sweeping beam (starts 60 degrees off-target, passes aim at tick 90),
#   20-tick no-damage grace, head 75 damage / 1x width, True Eye 50 damage / 0.4x width.
# - Stops at solid terrain via a voxel raycast (continuous tile-scanning beam).
# - Naturally spawned by Moon Lord Head attack state 1 and True Eye state 4 after 180-tick charge.


func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	return [world, player]


func _parts_of(kind: String) -> Array:
	var result := []
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.PartKind == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result


func _freeze_boss(ml: Node) -> void:
	ml.set_physics_process(false)
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)


func _clear_parts() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "phantasmal_deathray"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func test_head_deathray_visual_sweep_and_damage() -> void:
	Engine.time_scale = 2.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for tex in ["Projectile_455", "Extra_21", "Extra_22"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % tex)).override_failure_message(
			"Missing authentic Deathray texture " + tex).is_true()

	var ml = world.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(ml).is_not_null()
	if ml == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	_freeze_boss(ml)
	var heads := _parts_of("MoonLordHead")
	assert_int(heads.size()).is_equal(1)
	if heads.is_empty():
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	var head = heads[0]
	var health_before: int = player.Health
	var beam = head.ForceSpawnDeathray()
	assert_object(beam).override_failure_message("ForceSpawnDeathray did not create a beam").is_not_null()
	if beam == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	await get_tree().process_frame

	assert_int(int(beam.Damage)).is_equal(75)
	assert_bool(bool(beam.IsHeadBeam)).is_true()
	assert_bool(beam.is_in_group("phantasmal_deathray")).is_true()
	assert_int(int(head.DeathraysSpawned)).is_equal(1)
	assert_float(float(beam.AgeTicks)).is_less(20.0)

	# Visual nodes use the three authentic vanilla beam textures.
	var rig = beam.get_node_or_null("BeamRig")
	assert_object(rig).is_not_null()
	if rig != null:
		for node_name in ["HeadA", "HeadB", "BodyA", "BodyB", "CapA", "CapB"]:
			assert_object(rig.get_node_or_null(node_name)).override_failure_message(
				"Missing Deathray visual node " + node_name).is_not_null()
		var body = rig.get_node_or_null("BodyA") as MeshInstance3D
		var head_mesh = rig.get_node_or_null("HeadA") as MeshInstance3D
		var cap = rig.get_node_or_null("CapA") as MeshInstance3D
		if body != null and body.material_override is StandardMaterial3D and body.material_override.albedo_texture != null:
			assert_str(body.material_override.albedo_texture.resource_path).contains("Extra_21")
		else:
			assert_bool(false).override_failure_message("Beam body missing Extra_21 material").is_true()
		if head_mesh != null and head_mesh.material_override is StandardMaterial3D and head_mesh.material_override.albedo_texture != null:
			assert_str(head_mesh.material_override.albedo_texture.resource_path).contains("Projectile_455")
		else:
			assert_bool(false).override_failure_message("Beam head missing Projectile_455 material").is_true()
		if cap != null and cap.material_override is StandardMaterial3D and cap.material_override.albedo_texture != null:
			assert_str(cap.material_override.albedo_texture.resource_path).contains("Extra_22")
		else:
			assert_bool(false).override_failure_message("Beam cap missing Extra_22 material").is_true()

	# Starts 60 degrees off-target in the sweep plane (XY around the Z axis) and the
	# continuous sweep reaches AimDirection near tick 90.
	var cur_xy := Vector3(float(beam.CurrentDirection.x), float(beam.CurrentDirection.y), 0.0)
	var aim_xy := Vector3(float(beam.AimDirection.x), float(beam.AimDirection.y), 0.0)
	var start_angle := absf(cur_xy.angle_to(aim_xy)) if cur_xy.length() > 0.001 and aim_xy.length() > 0.001 else 0.0
	var age_now := float(beam.AgeTicks)
	var expected_angle := deg_to_rad(maxf(0.0, 60.0 - 120.0 * age_now / 180.0))
	assert_bool(absf(start_angle - expected_angle) < 0.12).override_failure_message(
		"Deathray sweep-plane angle mismatch at age %.1f ticks: got %.3f expected %.3f rad" % [age_now, start_angle, expected_angle]).is_true()
	var aligned_dot := 0.0
	var saw_hit := false
	var grace_ok := true
	var deadline: int = Engine.get_physics_frames() + 320
	while Engine.get_physics_frames() < deadline and not (saw_hit and float(beam.AgeTicks) >= 100.0):
		if is_instance_valid(beam):
			if float(beam.AgeTicks) < 20.0 and int(beam.HitCount) > 0:
				grace_ok = false
			if float(beam.AgeTicks) >= 85.0 and float(beam.AgeTicks) <= 96.0:
				aligned_dot = float(beam.CurrentDirection.dot(beam.AimDirection))
			if int(beam.HitCount) > 0:
				saw_hit = true
		else:
			break
		await get_tree().physics_frame
	assert_bool(grace_ok).override_failure_message(
		"Deathray damaged the player during its 20-tick startup grace").is_true()
	assert_bool(aligned_dot > 0.95).override_failure_message(
		"Deathray sweep did not align with the player near tick 90 (dot=%.3f)" % aligned_dot).is_true()
	assert_bool(saw_hit).override_failure_message(
		"Head Deathray did not damage the player while sweeping through them").is_true()
	assert_bool(player.Health < health_before).override_failure_message(
		"Player health did not decrease from Deathray hit").is_true()
	if is_instance_valid(beam):
		assert_int(int(beam.HitCount)).is_greater_equal(1)
		assert_bool(float(beam.BeamScale) > 0.75).override_failure_message(
			"Head Deathray scale should reach near 1.0 mid-sweep").is_true()
		assert_bool(float(beam.BeamLength) > 1.0).override_failure_message(
			"Deathray terrain scan length invalid").is_true()

	# Beam expires after exactly 180 ticks and removes itself.
	Engine.time_scale = 3.0
	var expire_deadline: int = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < expire_deadline and is_instance_valid(beam) and not beam.is_queued_for_deletion():
		await get_tree().physics_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(beam) and not beam.is_queued_for_deletion()).override_failure_message(
		"Deathray did not despawn after its 180-tick lifetime").is_false()
	assert_int(get_tree().get_nodes_in_group("phantasmal_deathray").size()).is_equal(0)

	Engine.time_scale = 1.0
	beam = null
	head = null
	ml = null
	await Helper.dispose_world(self, world)


func test_true_eye_deathray_scale_terrain_scan_and_natural_spawn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ml = world.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(ml).is_not_null()
	if ml == null:
		await Helper.dispose_world(self, world)
		return
	_freeze_boss(ml)

	# Spawn a True Eye already 174 ticks into attack state 4 (375 ticks): its 180-tick
	# charge completes after 6 more ticks and naturally launches the 50-damage beam.
	var eye_pos: Vector3 = player.global_position + Vector3(0.0, 12.0, 0.0)
	var eye = world.SpawnManager.SpawnMoonLordTrueEye(ml, eye_pos, 637 + 174)
	assert_object(eye).override_failure_message("True Eye spawn failed").is_not_null()
	if eye == null:
		await Helper.dispose_world(self, world)
		return
	eye.global_position = eye_pos
	eye.set_physics_process(true)
	var deadline: int = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < deadline and int(eye.DeathraysSpawned) < 1:
		await get_tree().physics_frame
	assert_int(int(eye.DeathraysSpawned)).override_failure_message(
		"True Eye state 4 did not naturally spawn a Phantasmal Deathray after 180-tick charge").is_equal(1)
	await get_tree().process_frame
	var beams := get_tree().get_nodes_in_group("phantasmal_deathray")
	assert_int(beams.size()).override_failure_message("No active True Eye deathray found").is_equal(1)
	if beams.size() == 1:
		var beam = beams[0]
		assert_int(int(beam.Damage)).is_equal(50)
		assert_bool(bool(beam.IsHeadBeam)).is_false()
		# Vertical ray into terrain: tile scan must stop before the 60 m maximum.
		var length_registered := false
		var max_scale := 0.0
		var scale_deadline: int = Engine.get_physics_frames() + 180
		while Engine.get_physics_frames() < scale_deadline and is_instance_valid(beam) and not beam.is_queued_for_deletion():
			var length_now := float(beam.BeamLength)
			if length_now > 0.4 and length_now < 50.0:
				length_registered = true
			max_scale = maxf(max_scale, float(beam.BeamScale))
			if length_registered and max_scale > 0.3 and float(beam.AgeTicks) > 100.0:
				break
			await get_tree().physics_frame
		assert_bool(length_registered).override_failure_message(
			"True Eye Deathray did not stop at solid terrain via voxel raycast").is_true()
		assert_bool(max_scale > 0.25 and max_scale <= 0.41).override_failure_message(
			"True Eye Deathray max scale should be 0.4x Head width, got %.3f" % max_scale).is_true()

	# Owner part removal despawns an active beam immediately.
	eye.set_physics_process(false)
	var beam2 = eye.ForceSpawnDeathray()
	assert_object(beam2).is_not_null()
	await get_tree().physics_frame
	eye.queue_free()
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("phantasmal_deathray").size()).override_failure_message(
		"Deathray survived after its owning part was removed").is_equal(0)

	eye = null
	beam2 = null
	ml = null
	await Helper.dispose_world(self, world)


func test_head_attack_cycle_naturally_spawns_continuous_deathray() -> void:
	Engine.time_scale = 6.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ml = world.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(ml).is_not_null()
	if ml == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	var head = null
	var heads := _parts_of("MoonLordHead")
	if not heads.is_empty():
		head = heads[0]
	assert_object(head).is_not_null()
	if head == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	var saw_head_beam := false
	var deadline: int = Engine.get_physics_frames() + 360
	while Engine.get_physics_frames() < deadline and not saw_head_beam:
		if int(head.DeathraysSpawned) > 0:
			for beam in get_tree().get_nodes_in_group("phantasmal_deathray"):
				if is_instance_valid(beam) and bool(beam.IsHeadBeam) and int(beam.Damage) == 75:
					saw_head_beam = true
		await get_tree().physics_frame
	assert_bool(saw_head_beam).override_failure_message(
		"Head attack state 1 never spawned the continuous 75-damage Phantasmal Deathray").is_true()
	Engine.time_scale = 1.0
	head = null
	ml = null
	await Helper.dispose_world(self, world)
