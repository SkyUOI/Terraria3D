extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-ENEMY-LEGACY-CUE-MIGRATION:
# Enemy/boss helpers formerly fell back to SoundManager.Play(sound, negativeDb,
# 0.04f) for non-NPC cues. They now resolve SoundID legacy/trackable cues through
# LegacySoundPlayer rules (source volume, pitch jitter, restart/single-instance,
# variant rolls) while preserving the entity world position as the 3D cue origin.
# Vanilla references: NPC.cs HitEffect/AI sound calls, Projectile.cs type 240
# Item14, SoundID.cs NPCHit*/NPCDeath*/Item*/Roar*/DD2_Drakin*.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func _clear_enemies() -> void:
	var seen := {}
	for group in ["enemy", "boss", "moon_event_boss", "blood_moon_boss",
			"martian_saucer_part", "pirate_ship_cannon", "blood_moon_projectile",
			"moon_projectile", "martian_projectile", "pirate_projectile",
			"dropped_item", "martian_boss_dust", "pirate_boss_dust"]:
		for node in get_tree().get_nodes_in_group(group):
			if not is_instance_valid(node) or node.is_queued_for_deletion():
				continue
			if seen.has(node):
				continue
			seen[node] = true
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _unlock_first_kill(world: Node) -> void:
	var player: Node3D = world.get_node("Player")
	world.SpawnManager.SpawnMinion("Wolf", player.global_position + Vector3(3.0, 4.0, -3.0))
	await get_tree().process_frame
	await get_tree().process_frame
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) == "Wolf":
			enemy.set_physics_process(false)
			enemy.Health.Kill()
			break
	await get_tree().process_frame
	await _clear_enemies()

func _assert_legacy_cue(sm, sound: String, volume_db: float, jitter: float, pos: Vector3) -> void:
	assert_str(str(sm.LastSpatialSound)).override_failure_message(
		"Expected legacy cue %s, got %s" % [sound, str(sm.LastSpatialSound)]).is_equal(sound)
	assert_float(float(sm.LastSpatialVolumeDb)).override_failure_message(
		"Volume dB mismatch for %s" % sound).is_equal_approx(volume_db, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).override_failure_message(
		"Pitch jitter mismatch for %s" % sound).is_equal_approx(jitter, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).override_failure_message(
		"Spatial position mismatch for %s" % sound).is_true()

func test_enemy_wrappers_resolve_vanilla_legacy_cues() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var events = world.WorldEvents
	await _unlock_first_kill(world)
	var base: Vector3 = player.global_position + Vector3(4.0, 4.0, -3.0)

	# Frost Legion Gangsta Santa (NPC 143): vanilla HitSound NPCHit11 / DeathSound NPCDeath15.
	var frost = events.SpawnFrostEnemyForTest(143, base)
	await get_tree().process_frame
	assert_object(frost).is_not_null()
	if frost != null:
		frost.set_physics_process(false)
		var pos: Vector3 = frost.global_position
		frost.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		_assert_legacy_cue(sm, "NPC_Hit_11", 0.0, 0.1, pos)
		frost.Health.Kill()
		_assert_legacy_cue(sm, "NPC_Killed_15", 0.0, 0.1, pos)
	await _clear_enemies()

	# Martian Grunt (NPC 385): NPCHit39 / NPCDeath57 legacy styles use 0.5 volume
	# (LegacySoundPlayer types 3/4 styles 20..56 / 23..57) and 0.10 pitch jitter.
	var martian = events.SpawnMartianEnemyForTest(385, base)
	await get_tree().process_frame
	assert_object(martian).is_not_null()
	if martian != null:
		martian.set_physics_process(false)
		var pos: Vector3 = martian.global_position
		martian.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		_assert_legacy_cue(sm, "NPC_Hit_39", linear_to_db(0.5), 0.1, pos)
		martian.Health.Kill()
		_assert_legacy_cue(sm, "NPC_Killed_57", linear_to_db(0.5), 0.1, pos)
	await _clear_enemies()

	# Mothron (NPC 477): NPCHit44 / NPCDeath46 legacy styles also use 0.5 volume.
	var mothron = events.SpawnMothronEnemyForTest(477, base)
	await get_tree().process_frame
	assert_object(mothron).is_not_null()
	if mothron != null:
		mothron.set_physics_process(false)
		var pos: Vector3 = mothron.global_position
		mothron.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		_assert_legacy_cue(sm, "NPC_Hit_44", linear_to_db(0.5), 0.1, pos)
		mothron.Health.Kill()
		_assert_legacy_cue(sm, "NPC_Killed_46", linear_to_db(0.5), 0.1, pos)
	await _clear_enemies()

	# Pirate Deckhand (NPC 212): NPCHit1 / NPCDeath1 full volume, 0.10 jitter.
	var pirate = events.SpawnPirateEnemyForTest(212, base)
	await get_tree().process_frame
	assert_object(pirate).is_not_null()
	if pirate != null:
		pirate.set_physics_process(false)
		var pos: Vector3 = pirate.global_position
		pirate.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		_assert_legacy_cue(sm, "NPC_Hit_1", 0.0, 0.1, pos)
		pirate.Health.Kill()
		_assert_legacy_cue(sm, "NPC_Killed_1", 0.0, 0.1, pos)
	await _clear_enemies()

	# Pirate Ghost (NPC 662) spawn cue remains legacy NPCHit6 at its position.
	var ghost = events.SpawnPirateEnemyForTest(662, base)
	assert_object(ghost).is_not_null()
	if ghost != null:
		ghost.set_physics_process(false)
		await get_tree().process_frame
		var pos: Vector3 = ghost.global_position
		ghost.AdvancePirateGhostForTest(0)
		assert_int(int(ghost.GhostSpawnSoundCount)).is_equal(1)
		_assert_legacy_cue(sm, "NPC_Hit_6", 0.0, 0.1, pos)
	await _clear_enemies()

	await Helper.dispose_world(self, world)

func test_invasion_boss_cues_and_moon_boss_silence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var events = world.WorldEvents
	var base: Vector3 = player.global_position + Vector3(4.0, 6.0, -4.0)

	# Martian Saucer (NPC 392/393/394): vanilla NPC.cs AI_097 turret fires Item12
	# and cannon/scrap fire Item39 through legacy type2 (full volume, 0.06 jitter).
	var saucer = events.SpawnMartianSaucerForTest(base)
	await get_tree().physics_frame
	assert_object(saucer).is_not_null()
	if saucer != null:
		saucer.set_physics_process(false)
		var pos: Vector3 = saucer.global_position
		saucer.ForceMartianSaucerAttack("Turret")
		_assert_legacy_cue(sm, "Item_12", 0.0, 0.06, pos)
		saucer.ForceMartianSaucerAttack("Cannon")
		_assert_legacy_cue(sm, "Item_39", 0.0, 0.06, pos)
	await _clear_enemies()

	# Flying Dutchman (NPC 491): Projectile 240 cannonball first tick plays Item14.
	var ship = events.SpawnPirateShipForTest(base)
	for _i in range(3):
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_object(ship).is_not_null()
	if ship != null:
		ship.set_physics_process(false)
		ship.ForcePirateShipAttack("Cannonball")
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_str(str(sm.LastSpatialSound)).is_equal("Item_14")
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
		var found_cannon_origin := false
		for proj in get_tree().get_nodes_in_group("pirate_projectile"):
			if is_instance_valid(proj) and bool(proj.SpawnSoundPlayed) and \
					bool(proj.SpawnSoundPosition.is_equal_approx(sm.LastSpatialPosition)):
				found_cannon_origin = true
				break
		assert_bool(found_cannon_origin).override_failure_message(
			"Pirate cannonball Item_14 should play at a spawned projectile origin").is_true()
	await _clear_enemies()

	# Vanilla Moon Event boss AIs 57-61 have no standalone attack SoundEngine calls;
	# ForceMoonEventAttack must not synthesize a spatial Item_/Roar_ cue.
	for moon_row in [
		["SantaNK1", "Missiles"],
		["Pumpking", "Charge"],
		["Everscream", "Volley"],
	]:
		var moon_boss = events.SpawnMoonEventBossForTest(str(moon_row[0]), base)
		await get_tree().process_frame
		assert_object(moon_boss).is_not_null()
		if moon_boss != null:
			moon_boss.set_physics_process(false)
			var spatial_before := int(sm.SpatialPlayedCount)
			moon_boss.ForceMoonEventAttack(str(moon_row[1]))
			assert_int(int(moon_boss.MoonEventAttackSoundCount)).override_failure_message(
				str(moon_row[0]) + " must not play a synthetic attack sound").is_equal(0)
			assert_int(int(sm.SpatialPlayedCount)).override_failure_message(
				str(moon_row[0]) + " attack should stay silent").is_equal(spatial_before)
		await _clear_enemies()

	# Moon Event boss hit/death cues remain vanilla NPC_Hit_/NPC_Killed_ legacy types.
	var santa_hit = events.SpawnMoonEventBossForTest("SantaNK1", base)
	await get_tree().process_frame
	assert_object(santa_hit).is_not_null()
	if santa_hit != null:
		santa_hit.set_physics_process(false)
		var pos: Vector3 = santa_hit.global_position
		santa_hit.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		_assert_legacy_cue(sm, "NPC_Hit_4", 0.0, 0.1, pos)
	await _clear_enemies()

	await Helper.dispose_world(self, world)

func test_blood_moon_legacy_and_tracked_cues() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var events = world.WorldEvents
	await _unlock_first_kill(world)
	var base: Vector3 = player.global_position + Vector3(4.0, 6.0, -4.0)

	# Dreadnautilus (NPC 618) AI_117 barrage windup plays SoundID.Item170 and
	# charge windup at tick 90 plays SoundID.Item172 via legacy type2 (0 dB, 0.06).
	var dread = events.SpawnBloodMoonFishingEnemyForTest(618, base)
	await get_tree().process_frame
	assert_object(dread).is_not_null()
	if dread != null:
		dread.set_physics_process(false)
		var pos: Vector3 = dread.global_position
		dread.ForceDreadnautilusAttackForTest("Barrage")
		_assert_legacy_cue(sm, "Item_170", 0.0, 0.06, pos)
		dread.ForceDreadnautilusAttackForTest("Charge")
		var played_before := int(sm.SpatialPlayedCount)
		dread.AdvanceAi117ForTest(89)
		assert_int(int(sm.SpatialPlayedCount)).is_equal(played_before)
		dread.AdvanceAi117ForTest(1)
		_assert_legacy_cue(sm, "Item_172", 0.0, 0.06, pos)
	await _clear_enemies()

	# Wandering Eye Fish (NPC 587) keeps legacy NPCHit1/NPCDeath1 hit/death cues.
	var fish = events.SpawnBloodMoonFishingEnemyForTest(587, base)
	await get_tree().process_frame
	assert_object(fish).is_not_null()
	if fish != null:
		fish.set_physics_process(false)
		var pos: Vector3 = fish.global_position
		fish.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		_assert_legacy_cue(sm, "NPC_Hit_1", 0.0, 0.1, pos)
		fish.Health.Kill()
		_assert_legacy_cue(sm, "NPC_Killed_1", 0.0, 0.1, pos)
	await _clear_enemies()

	# Hemogoblin Shark (NPC 620) keeps DD2 Drakin tracked cues (3 variations).
	var shark = events.SpawnBloodMoonFishingEnemyForTest(620, base)
	await get_tree().process_frame
	assert_object(shark).is_not_null()
	if shark != null:
		shark.set_physics_process(false)
		var pos: Vector3 = shark.global_position
		shark.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_bool(str(sm.LastSpatialSound).begins_with("dd2_drakin_hurt_")).override_failure_message(
			"Unexpected shark hurt cue " + str(sm.LastSpatialSound)).is_true()
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).is_true()
		shark.Health.Kill()
		assert_bool(str(sm.LastSpatialSound).begins_with("dd2_drakin_death_")).override_failure_message(
			"Unexpected shark death cue " + str(sm.LastSpatialSound)).is_true()
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	await _clear_enemies()

	# Zombie Merman (NPC 586) leap cue uses legacy NPCHit18 at full volume.
	var merman = events.SpawnBloodMoonFishingEnemyForTest(586, base)
	await get_tree().process_frame
	assert_object(merman).is_not_null()
	if merman != null:
		merman.set_physics_process(false)
		var pos: Vector3 = merman.global_position
		merman.ForceAttackNowForTest()
		_assert_legacy_cue(sm, "NPC_Hit_18", 0.0, 0.1, pos)
	await _clear_enemies()

	await Helper.dispose_world(self, world)
