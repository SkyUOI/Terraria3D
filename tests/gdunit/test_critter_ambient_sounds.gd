extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-CRITTER-AMBIENT-SOUNDS-DOLPHIN:
# Vanilla NPC.UpdateNPC_CritterSounds (1.4.6.2) probabilities and legacy
# SoundID routing for critters: Owl 46, Seagull 44, Duck 30, Frog 31, bird /
# parrot 32 or 67/68/69 (morning Main.time < 18000), Mouse/Rat 33.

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_critters() -> void:
	for group in ["ambient_critters", "graveyard_critters"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame

func _spawn_critter(world: Node, type_id: String, pos: Vector3) -> Node:
	var critter = world.SpawnManager.SpawnAmbientCritterForTest(type_id, pos)
	assert_object(critter).override_failure_message(
		"Failed to spawn critter " + type_id).is_not_null()
	if critter != null:
		critter.set_physics_process(false)
		critter.velocity = Vector3.ZERO
	return critter

func test_critter_ambient_sound_rules_and_probabilities() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cycle = world.DayCycleNode
	var sm = world.SoundManagerNode
	var amb = sm.CritterAmbienceForTest
	assert_object(amb).override_failure_message(
		"SoundManager must own VanillaCritterAmbience").is_not_null()
	if amb == null:
		await Helper.dispose_world(self, world)
		return
	amb.set_physics_process(false)
	assert_bool(bool(amb.is_physics_processing())).override_failure_message(
		"VanillaCritterAmbience must be driven per critter, not by a central physics scan").is_false()
	sm.set_process(false)
	amb.ResetForTest()
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	var pos: Vector3 = player.global_position + Vector3(1.5, 0.8, 0.0)
	await _clear_critters()

	# Duck (362..365): daytime 1/200 -> legacy 30 (Zombie_10/11/12, volume 0.75).
	cycle.SetMinutes(600.0)
	amb.CritterSoundRollOverrideForTest = 0
	var duck = _spawn_critter(world, "Duck", pos)
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(1)
	assert_str(str(amb.LastCueKey)).is_equal("Duck")
	assert_bool(str(sm.LastSpatialSound) in ["Zombie_10", "Zombie_11", "Zombie_12"]).is_true()
	assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	# Wrong time: duck is silent at night.
	cycle.SetMinutes(1200.0)
	var count_before := int(amb.PlayedCueCount)
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(count_before)
	await _clear_critters()

	# Seagull (602/603): daytime 1/1200 -> legacy 44 (Zombie_106..108, volume 0.2).
	cycle.SetMinutes(600.0)
	_spawn_critter(world, "Seagull", pos)
	amb.TickForTest()
	assert_str(str(amb.LastCueKey)).is_equal("Seagull")
	assert_bool(str(sm.LastSpatialSound) in ["Zombie_106", "Zombie_107", "Zombie_108"]).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.2, 0.0001)
	await _clear_critters()

	# Bird (74): morning Main.time < 18000 (minutes < 570) 1/400; roll 0 picks style 18.
	cycle.SetMinutes(300.0)
	_spawn_critter(world, "Bird", pos)
	amb.TickForTest()
	assert_str(str(amb.LastCueKey)).is_equal("Bird74B")
	assert_str(str(sm.LastSpatialSound)).is_equal("Zombie_18")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.15, 0.0001)
	await _clear_critters()
	# Same bird after the morning window is silent.
	cycle.SetMinutes(700.0)
	_spawn_critter(world, "Bird", pos)
	count_before = int(amb.PlayedCueCount)
	var last_sound_before := str(sm.LastSpatialSound)
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(count_before)
	assert_str(str(sm.LastSpatialSound)).is_equal(last_sound_before)
	await _clear_critters()

	# Parrot (671/672): morning 1/400 -> legacy 68 (Zombie_126..128, volume 0.22).
	cycle.SetMinutes(300.0)
	_spawn_critter(world, "ScarletMacaw", pos)
	amb.TickForTest()
	assert_str(str(amb.LastCueKey)).is_equal("Macaw")
	assert_bool(str(sm.LastSpatialSound) in ["Zombie_126", "Zombie_127", "Zombie_128"]).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.22, 0.0001)
	await _clear_critters()

	# Owl (611/689): nighttime 1/700 -> legacy 46 (Zombie_110..114, volume 0.9).
	cycle.SetMinutes(1200.0)
	_spawn_critter(world, "Owl", pos)
	amb.TickForTest()
	assert_str(str(amb.LastCueKey)).is_equal("Owl")
	assert_bool(str(sm.LastSpatialSound) in ["Zombie_110", "Zombie_111", "Zombie_112", "Zombie_113", "Zombie_114"]).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.9, 0.0001)
	await _clear_critters()

	# Frog (361/445/687): at rest at night 1/200 -> legacy 31 (Zombie_13, volume 0.35).
	cycle.SetMinutes(1200.0)
	_spawn_critter(world, "Frog", pos)
	amb.TickForTest()
	assert_str(str(amb.LastCueKey)).is_equal("Frog")
	assert_str(str(sm.LastSpatialSound)).is_equal("Zombie_13")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.35, 0.0001)
	# Daytime surface frog is silent (top of hitbox is not below the surface row).
	cycle.SetMinutes(600.0)
	count_before = int(amb.PlayedCueCount)
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(count_before)
	await _clear_critters()

	# Daytime frog below Main.worldSurface row (mapped per column via the
	# playable surface height) still triggers, even just 3 blocks down.
	var events = world.WorldEvents
	var player_local: Vector3 = world.Terrain.to_local(player.global_position)
	var col_x := int(floor(player_local.x))
	var col_z := int(floor(player_local.z))
	var surface := int(events.SurfaceHeightAtColumnForTest(col_x, col_z))
	var below_pos: Vector3 = world.Terrain.to_global(
		Vector3(player_local.x, float(surface - 3), player_local.z))
	cycle.SetMinutes(600.0)
	amb.CritterSoundRollOverrideForTest = 0
	var below_frog = _spawn_critter(world, "Frog", below_pos)
	var below_before := int(amb.PlayedCueCount)
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(below_before + 1)
	assert_str(str(amb.LastCueKey)).is_equal("Frog")
	# Vanilla |velocity.X| < 0.5 px/tick maps to horizontal X/Z speed < 0.9375
	# world/s: Z-axis motion below the threshold still counts as at rest.
	sm.AdvanceSfxTimersForTest(100.0)
	below_frog.velocity = Vector3(0.0, 0.0, 0.6)
	below_before = int(amb.PlayedCueCount)
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(below_before + 1)
	below_frog.velocity = Vector3(0.0, 0.0, 1.1)
	below_before = int(amb.PlayedCueCount)
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(below_before)
	await _clear_critters()

	# Mouse (300): legacy 33 (Zombie_15, volume 0.2). Rat (610) shares it via graveyard group.
	cycle.SetMinutes(600.0)
	_spawn_critter(world, "Mouse", pos)
	amb.TickForTest()
	assert_str(str(amb.LastCueKey)).is_equal("Critter33")
	assert_str(str(sm.LastSpatialSound)).is_equal("Zombie_15")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.2, 0.0001)
	await _clear_critters()
	sm.AdvanceSfxTimersForTest(100.0)
	var rat = world.SpawnManager.SpawnGraveyardCritter("Rat", pos)
	assert_object(rat).is_not_null()
	if rat != null:
		rat.set_physics_process(false)
		rat.velocity = Vector3.ZERO
		amb.TickForTest()
		assert_str(str(amb.LastCueKey)).is_equal("Critter33")
		assert_str(str(sm.LastSpatialSound)).is_equal("Zombie_15")
	await _clear_critters()

	# Failed probability roll emits no cue.
	cycle.SetMinutes(600.0)
	amb.CritterSoundRollOverrideForTest = 1
	_spawn_critter(world, "Duck", pos)
	count_before = int(amb.PlayedCueCount)
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(count_before)
	await _clear_critters()

	# Dedicated server / vanilla Main.netMode == 2 returns before critter rolls.
	cycle.SetMinutes(600.0)
	amb.CritterSoundRollOverrideForTest = 0
	var gated_before := int(amb.PlayedCueCount)
	_spawn_critter(world, "Duck", pos)
	amb.DedicatedServerModeForTest = true
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(gated_before)
	amb.DedicatedServerModeForTest = false
	amb.TickForTest()
	assert_int(int(amb.PlayedCueCount)).is_equal(gated_before + 1)
	assert_str(str(amb.LastCueKey)).is_equal("Duck")
	await _clear_critters()

	# Runtime path: each critter calls TryPlayForCritter from its own physics
	# update (vanilla per-NPC UpdateNPC_CritterSounds call site).
	cycle.SetMinutes(600.0)
	amb.CritterSoundRollOverrideForTest = 0
	var runtime_duck = _spawn_critter(world, "Duck", pos)
	var runtime_before := int(amb.PlayedCueCount)
	runtime_duck.set_physics_process(true)
	await get_tree().physics_frame
	await get_tree().physics_frame
	runtime_duck.set_physics_process(false)
	assert_int(int(amb.PlayedCueCount)).override_failure_message(
		"Critter _PhysicsProcess must roll its own ambient cue").is_greater(runtime_before)
	assert_str(str(amb.LastCueKey)).is_equal("Duck")
	await _clear_critters()

	var runtime_rat = world.SpawnManager.SpawnGraveyardCritter("Rat", pos)
	assert_object(runtime_rat).is_not_null()
	if runtime_rat != null:
		runtime_rat.velocity = Vector3.ZERO
		var rat_before := int(amb.PlayedCueCount)
		runtime_rat.set_physics_process(true)
		await get_tree().physics_frame
		await get_tree().physics_frame
		runtime_rat.set_physics_process(false)
		assert_int(int(amb.PlayedCueCount)).override_failure_message(
			"GraveyardCritter _PhysicsProcess must roll its own ambient cue").is_greater(rat_before)
		assert_str(str(amb.LastCueKey)).is_equal("Critter33")
	await _clear_critters()
	await Helper.dispose_world(self, world)
