class_name TestMoonLordMechanics
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for vanilla 1.4.6.2 Moon Lord attack fidelity (COM-05):
# - Moon Leech Clot (456) latches, applies Moon Bite (buff 145, 840/960 ticks) and drains
#   back to the Cosmic Head over 90 ticks, healing Head -> Core -> left Hand -> right Hand
#   up to 1000 total missing HP.
# - True Eyes (400) spawn with their 1200-tick attack cycle phase-synchronized to the Head:
#   start = (HeadLoopTicks - (188 + 400 + 400 * existingEyes)) mod 1200.
# - Authentic sprites for 452 Phantasmal Eye / 454 Phantasmal Sphere / 456 Moon Leech /
#   462 Phantasmal Bolt, and Phantasmal Spheres hover unarmed before being redirected.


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
	player.Health = 1000000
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


func test_moon_leech_applies_moon_bite_and_heals_parts_in_vanilla_order() -> void:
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
	var heads := _parts_of("MoonLordHead")
	var lefts := _parts_of("MoonLordHandLeft")
	var rights := _parts_of("MoonLordHandRight")
	assert_int(heads.size()).is_equal(1)
	assert_int(lefts.size()).is_equal(1)
	assert_int(rights.size()).is_equal(1)
	var head = heads[0]
	var left = lefts[0]
	var right = rights[0]

	# Missing life: Head 500, Core 100, left Hand 2000, right Hand 1000.
	head.Health.CurrentHealth = head.Health.MaxHealth - 500
	ml.Health.CurrentHealth = ml.Health.MaxHealth - 100
	left.Health.CurrentHealth = left.Health.MaxHealth - 2000
	right.Health.CurrentHealth = right.Health.MaxHealth - 1000

	# Moon Bite asset/localization/registration sanity.
	assert_bool(ResourceLoader.exists("res://resources/images/Buff_145.png")).is_true()
	player.ApplyBuff("MoonBite", 5.0)
	assert_bool(player.HasBuff("MoonBite")).is_true()
	assert_bool(player.MoonLeechActive).is_true()
	player.RemoveBuff("MoonBite")
	var name_key := "Game.BuffName.MoonLeech"
	assert_bool(TranslationServer.translate(name_key) != name_key).is_true()
	var desc_key := "Game.BuffDescription.MoonLeech"
	assert_bool(TranslationServer.translate(desc_key) != desc_key).is_true()

	var leech = world.SpawnManager.SpawnMoonLeechClot(
		player.global_position + Vector3(2.2, 1.4, 0.0), Vector3(-2.0, 0.0, 0.0), ml, head, player)
	assert_object(leech).is_not_null()
	if leech == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(leech.Damage).is_equal(0)
	assert_bool(leech.get_node_or_null("LeechSprite") != null).is_true()
	var clot_sprite = leech.get_node_or_null("ClotSprite")
	assert_object(clot_sprite).is_not_null()
	if clot_sprite != null:
		assert_bool(clot_sprite.visible).override_failure_message(
			"Leech clot model should stay hidden until latching").is_false()
		assert_object(clot_sprite.get_node_or_null("Enemy3dModel")).override_failure_message(
			"MoonLordLeechBlob 3D model missing on ClotSprite").is_not_null()
		var clot_quad = clot_sprite.get_node_or_null("Hd2dQuad")
		assert_object(clot_quad).is_not_null()
		if clot_quad != null:
			assert_bool(clot_quad.visible).override_failure_message(
				"NPC_401 billboard quad must be hidden by the 3D leech blob model").is_false()

	# Homes to the player, latches and applies Moon Bite (840 ticks = 14 s Classic).
	var deadline := Time.get_ticks_msec() + 2500
	while Time.get_ticks_msec() < deadline and not player.HasBuff("MoonBite"):
		await get_tree().create_timer(0.05).timeout
	assert_bool(player.HasBuff("MoonBite")).override_failure_message("Moon Leech Clot did not apply Moon Bite").is_true()
	assert_bool(player.MoonLeechActive).is_true()
	var remaining: float = float(player.GetBuffRemainingTime("MoonBite"))
	assert_bool(remaining > 12.5 and remaining <= 14.05).override_failure_message(
		"Classic Moon Bite should last 14s, got %.2f" % remaining).is_true()
	if is_instance_valid(leech):
		assert_bool(leech.HasLatched).is_true()
		var latched_clot = leech.get_node_or_null("ClotSprite")
		assert_object(latched_clot).is_not_null()
		if latched_clot != null:
			assert_bool(latched_clot.visible).override_failure_message(
				"Latched Moon Leech Clot must reveal the 3D clot model").is_true()
			assert_object(latched_clot.get_node_or_null("Enemy3dModel")).is_not_null()
	var latched_frame: int = Engine.get_physics_frames()
	var healed_seen := false
	var max_wait_frames := 300
	while Engine.get_physics_frames() - latched_frame < max_wait_frames:
		if not is_instance_valid(leech):
			healed_seen = true
			break
		await get_tree().physics_frame
	if is_instance_valid(leech):
		healed_seen = int(leech.HealedAfterDrain) == 1000
		leech.queue_free()
	assert_bool(healed_seen).override_failure_message("Moon Leech Clot did not finish its 90-tick drain").is_true()
	var drain_frames := Engine.get_physics_frames() - latched_frame
	assert_bool(drain_frames >= 78 and drain_frames <= 110).override_failure_message(
		"Moon Leech drain should take 90 physics ticks, took %d ticks" % drain_frames).is_true()

	# Head +500 -> full, Core +100 -> full, left Hand +400 (1600 still missing), right Hand untouched.
	assert_int(head.Health.CurrentHealth).is_equal(head.Health.MaxHealth)
	assert_int(ml.Health.CurrentHealth).is_equal(ml.Health.MaxHealth)
	assert_int(left.Health.CurrentHealth).is_equal(left.Health.MaxHealth - 1600)
	assert_int(right.Health.CurrentHealth).is_equal(right.Health.MaxHealth - 1000)

	# Expert/Master duration is 960 ticks = 16 s.
	player.RemoveBuff("MoonBite")
	player.ApplyMoonBite(true)
	var expert_remaining: float = float(player.GetBuffRemainingTime("MoonBite"))
	assert_bool(expert_remaining > 15.5 and expert_remaining <= 16.05).override_failure_message(
		"Expert Moon Bite should last 16s, got %.2f" % expert_remaining).is_true()

	await Helper.dispose_world(self, world)


func test_true_eye_cycles_are_synchronized_to_the_head_loop_timer() -> void:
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
	# Let the Head advance into its 1200-tick loop so the sync offset is non-zero.
	await get_tree().create_timer(0.55).timeout
	var head = _parts_of("MoonLordHead")[0]
	var left = _parts_of("MoonLordHandLeft")[0]
	var right = _parts_of("MoonLordHandRight")[0]
	var head_loop: int = int(head.LoopTicks)
	assert_bool(head_loop > 0).override_failure_message("Head loop timer did not advance").is_true()

	# 1st True Eye (Head down, existingEyes = 0).
	var expected_first := posmod(head_loop - 588, 1200)
	head.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	var eyes := _parts_of("MoonLordTrueEye")
	assert_int(eyes.size()).is_equal(1)
	if eyes.size() == 1:
		var eye1 = eyes[0]
		assert_int(eye1.EyeSlot).is_equal(0)
		assert_int(eye1.LoopTicks).override_failure_message(
			"First True Eye should start at (head - 588) mod 1200").is_equal(expected_first)
		var expected_state := -1
		var pattern_ids := [0, 1, 0, 2, 0, 3, 0, 4, 0, 2]
		var pattern_ticks := [53, 90, 53, 135, 53, 200, 53, 375, 53, 135]
		var cumulative := 0
		for i in pattern_ids.size():
			if expected_first < cumulative + pattern_ticks[i]:
				expected_state = pattern_ids[i]
				break
			cumulative += pattern_ticks[i]
		assert_int(eye1.AttackState).override_failure_message(
			"True Eye initial attack state should match its synced cycle").is_equal(expected_state)

	# Head is down and its timer is frozen; second and third eyes shift by -400 ticks each.
	var frozen_head_loop: int = int(head.LoopTicks)
	var expected_second := posmod(frozen_head_loop - 588 - 400, 1200)
	left.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	eyes = _parts_of("MoonLordTrueEye")
	assert_int(eyes.size()).is_equal(2)
	for eye in eyes:
		if int(eye.EyeSlot) == 1:
			assert_int(eye.LoopTicks).override_failure_message(
				"Second True Eye should start 400 ticks earlier in the cycle").is_equal(expected_second)

	var expected_third := posmod(frozen_head_loop - 588 - 800, 1200)
	right.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	eyes = _parts_of("MoonLordTrueEye")
	assert_int(eyes.size()).is_equal(3)
	for eye in eyes:
		if int(eye.EyeSlot) == 2:
			assert_int(eye.LoopTicks).override_failure_message(
				"Third True Eye should start 800 ticks earlier in the cycle").is_equal(expected_third)

	await Helper.dispose_world(self, world)


func test_authentic_projectile_sprites_and_sphere_redirection() -> void:
	# Accelerate game time (4x) so the natural 7s hand/eye attack timeline finishes quickly
	# under the gdUnit headless runner.
	Engine.time_scale = 4.0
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
	var seen_452 := false
	var seen_454 := false
	var seen_462 := false
	var valid_452_sprite := false
	var valid_462_sprite := false
	var saw_leech := false
	var saw_unarmed_sphere := false
	var saw_redirected_sphere := false
	var deadline_frame: int = Engine.get_physics_frames() + 700
	while Engine.get_physics_frames() < deadline_frame:
		for proj in get_tree().get_nodes_in_group("boss_projectile"):
			if not is_instance_valid(proj) or proj.is_queued_for_deletion():
				continue
			var sprite_name: String = str(proj.SpriteName)
			if sprite_name == "Projectile_452":
				seen_452 = true
				var vis = proj.get_node_or_null("HazardSprite")
				if vis != null and str(vis.SpriteName) == "Projectile_452" and int(vis.TotalFrames) == 1:
					valid_452_sprite = true
			elif sprite_name == "Projectile_462":
				seen_462 = true
				var vis = proj.get_node_or_null("HazardSprite")
				if vis != null and str(vis.SpriteName) == "Projectile_462" and int(vis.TotalFrames) == 5:
					valid_462_sprite = true
			elif sprite_name == "Projectile_454":
				seen_454 = true
				if not bool(proj.Armed):
					saw_unarmed_sphere = true
				elif float(proj.Velocity.length()) >= 9.0:
					saw_redirected_sphere = true
			if proj.get_node_or_null("LeechSprite") != null:
				saw_leech = true
		if saw_leech and saw_unarmed_sphere and saw_redirected_sphere and seen_452 and seen_454 and seen_462 \
				and valid_452_sprite and valid_462_sprite:
			break
		await get_tree().physics_frame

	assert_bool(seen_452).override_failure_message("Phantasmal Eye (452) projectile not observed").is_true()
	assert_bool(seen_454).override_failure_message("Phantasmal Sphere (454) projectile not observed").is_true()
	assert_bool(seen_462).override_failure_message("Phantasmal Bolt (462) projectile not observed").is_true()
	assert_bool(saw_leech).override_failure_message("Moon Leech Clot (456) visual not observed").is_true()
	assert_bool(valid_452_sprite).override_failure_message("Projectile_452 should render its single-frame HazardSprite").is_true()
	assert_bool(valid_462_sprite).override_failure_message("Projectile_462 should render its 5-frame HazardSprite").is_true()
	assert_bool(saw_unarmed_sphere).override_failure_message("Phantasmal Spheres should hover unarmed before redirection").is_true()
	assert_bool(saw_redirected_sphere).override_failure_message("Phantasmal Spheres were not redirected toward the player").is_true()
	var redirected_total := 0
	for part in _parts_of("MoonLordHandLeft") + _parts_of("MoonLordTrueEye"):
		redirected_total += int(part.SpheresRedirected)
	assert_int(redirected_total).override_failure_message("No hand/True Eye reported sphere redirection").is_greater(0)

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)
