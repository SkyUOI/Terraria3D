extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _reset_state() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)

func _spawn_world() -> Array:
	_reset_state()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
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
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.WorldEvents.EclipseNaturalRollOverrideForTest = -1.0
	world.WorldEvents.BloodMoonSpawnTypeOverrideForTest = ""
	world.WorldEvents.EclipseSpawnTypeOverrideForTest = ""
	world.TorchGod.set_physics_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _clear_combat() -> void:
	for group in ["mothron_enemy", "mothron_young", "mothron_dust", "enemy",
			"boss_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_mothron_egg_hatch_charge_and_baby_ai() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	cycle.SetMinutes(600.0)
	assert_bool(bool(events.StartEclipse())).override_failure_message(
		"Mothron tests require daytime Solar Eclipse").is_true()
	var base: Vector3 = player.global_position

	# SpawnManager routes the eclipse roster to the dedicated Mothron AI class.
	world.SpawnManager.SpawnMinion("Mothron", base + Vector3(0.0, 7.0, 7.0))
	await get_tree().process_frame
	var mothron = null
	for node in get_tree().get_nodes_in_group("mothron_enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "Mothron":
			mothron = node
			break
	assert_object(mothron).override_failure_message("Failed to spawn Mothron").is_not_null()
	if mothron == null:
		await Helper.dispose_world(self, world)
		return
	var health = mothron.get_node("Health")
	assert_int(int(health.MaxHealth)).is_equal(6000)
	assert_int(int(health.Defense)).is_equal(30)
	assert_int(int(mothron.ContactDamage)).is_equal(80)
	assert_float(float(health.KnockbackResistance)).is_equal_approx(0.20, 0.001)
	assert_bool(bool(mothron.IsFlying)).is_true()
	var sprite = mothron.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).is_equal("NPC_477")
	assert_int(int(sprite.TotalFrames)).is_equal(6)
	assert_str(str(mothron.StateName)).is_equal("Hover")

	# AI_088 charge state: half contact damage while accelerating toward the player.
	mothron.ForceMothronAttackForTest("Charge")
	assert_str(str(mothron.StateName)).is_equal("Charge")
	assert_int(int(mothron.RawStateCode)).is_equal(2)
	assert_int(int(mothron.ChargeCount)).is_greater_equal(1)
	assert_int(int(mothron.ContactDamage)).is_equal(40)
	for _i in range(25):
		await get_tree().physics_frame
	assert_float(mothron.velocity.length()).override_failure_message(
		"Mothron charge should build velocity toward the player").is_greater(2.0)

	# AI_088 swoop -> 3.1 prep -> 3.2 dash pass (1.3x contact damage).
	mothron.ForceMothronAttackForTest("Hover")
	mothron.ForceMothronAttackForTest("Swoop")
	assert_str(str(mothron.StateName)).is_equal("Swoop")
	var saw_dash := false
	for _i in range(260):
		await get_tree().physics_frame
		if int(mothron.SwoopDashCount) >= 1:
			saw_dash = true
			break
	assert_bool(saw_dash).override_failure_message(
		"Mothron should complete its swoop prep into a dash").is_true()
	assert_int(int(mothron.SwoopDashCount)).is_greater_equal(1)

	# AI_088 egg-laying state: flies to a nearby ground spot and spawns NPC 478.
	mothron.ForceMothronAttackForTest("LayEgg")
	assert_str(str(mothron.StateName)).is_equal("EggSearch")
	for _i in range(480):
		await get_tree().physics_frame
		if int(mothron.EggsLaidCount) >= 1:
			break
	assert_int(int(mothron.EggsLaidCount)).override_failure_message(
		"Mothron should lay a Mothron Egg during the eclipse").is_greater_equal(1)
	var egg = null
	for node in get_tree().get_nodes_in_group("mothron_young"):
		if is_instance_valid(node) and str(node.TypeId) == "MothronEgg":
			egg = node
			break
	assert_object(egg).override_failure_message("Egg-laying did not spawn a MothronEgg").is_not_null()
	if egg != null:
		var egg_sprite = egg.get_node("Hd2dSprite")
		assert_str(str(egg_sprite.SpriteName)).is_equal("NPC_478")
		assert_int(int(egg.NpcId)).is_equal(478)
		assert_int(int(egg.ContactDamage)).is_equal(0)
		egg.set_physics_process(false)
		egg.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(egg.HurtSoundCount)).is_greater_equal(1)
		egg.queue_free()
	mothron.queue_free()
	await get_tree().process_frame
	await _clear_combat()

	# AI_089 Mothron Egg: hits reduce the hatch counter; 900 ticks hatch to 479.
	var egg2 = events.SpawnMothronEnemyForTest(478, base + Vector3(1.5, 0.5, 2.0))
	assert_object(egg2).is_not_null()
	if egg2 != null:
		egg2.set_physics_process(false)
		egg2.SetHatchTimerForTest(500.0)
		var timer_before := float(egg2.HatchTimerTicks)
		egg2.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_float(float(egg2.HatchTimerTicks)).override_failure_message(
			"Damaging a Mothron Egg should shorten its hatch timer").is_less(timer_before)
		egg2.SetHatchTimerForTest(895.0)
		egg2.set_physics_process(true)
		for _i in range(30):
			await get_tree().physics_frame
			if not is_instance_valid(egg2):
				break
			var found_spawn = false
			for node in get_tree().get_nodes_in_group("mothron_young"):
				if is_instance_valid(node) and str(node.TypeId) == "MothronSpawn":
					found_spawn = true
					break
			if found_spawn:
				break
	var baby = null
	for node in get_tree().get_nodes_in_group("mothron_young"):
		if is_instance_valid(node) and str(node.TypeId) == "MothronSpawn":
			baby = node
			break
	assert_object(baby).override_failure_message(
		"Mothron Egg should transform into Baby Mothron NPC 479").is_not_null()
	if baby != null:
		var baby_health = baby.get_node("Health")
		assert_int(int(baby_health.MaxHealth)).is_equal(700)
		assert_int(int(baby_health.Defense)).is_equal(14)
		assert_int(int(baby.ContactDamage)).is_equal(50)
		assert_bool(bool(baby.IsFlying)).is_true()
		assert_str(str(baby.get_node("Hd2dSprite").SpriteName)).is_equal("NPC_479")
		# AI_090 Baby Mothron charge -> dash at the player.
		baby.ForceMothronAttackForTest("Charge")
		assert_str(str(baby.StateName)).is_equal("Charge")
		for _i in range(10):
			await get_tree().physics_frame
		assert_str(str(baby.StateName)).is_equal("ChargeDash")
		assert_int(int(baby.SwoopDashCount)).is_greater_equal(1)
		assert_float(baby.velocity.length()).is_greater(6.0)
		baby.queue_free()
	await get_tree().process_frame

	# AI_090 without Eclipse: Baby Mothron escapes upward to despawn.
	events.StopEclipse()
	assert_bool(bool(events.IsSolarEclipse)).is_false()
	var escape_baby = events.SpawnMothronEnemyForTest(479, base + Vector3(-1.5, 4.0, 3.0))
	assert_object(escape_baby).is_not_null()
	if escape_baby != null:
		for _i in range(5):
			await get_tree().physics_frame
		assert_bool(bool(escape_baby.IsEscaping)).override_failure_message(
			"Baby Mothron should escape when the Solar Eclipse ends").is_true()
		escape_baby.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_blood_moon_fishing_polish_timings_and_eel_chain() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.StartBloodMoon()
	var base: Vector3 = player.global_position + Vector3(0.0, 1.5, 5.0)

	# AI_117 Dreadnautilus: 90-tick windup then a 180-tick 16px/tick charge (270 total).
	# Keep the boss >150 px from the target in the mapped X/Y plane.
	var dread = events.SpawnBloodMoonFishingEnemyForTest(618, base + Vector3(5.0, 2.0, 2.0))
	assert_object(dread).is_not_null()
	if dread != null:
		dread.ForceDreadnautilusAttackForTest("Charge")
		assert_int(int(dread.AIStateCode)).is_equal(1)
		for _i in range(95):
			await get_tree().physics_frame
		assert_float(dread.velocity.length()).override_failure_message(
			"Dreadnautilus should reach its 16 px/tick charge after the 90-tick windup").is_greater(20.0)
		for _i in range(180):
			await get_tree().physics_frame
		assert_int(int(dread.AIStateCode)).override_failure_message(
			"Dreadnautilus charge should end after 270 ticks total").is_not_equal(1)
		dread.set_physics_process(false)
		dread.queue_free()
	await get_tree().process_frame

	# NPC 621 Blood Eel: 15 body + 1 tail segments follow the moving head.
	var eel = events.SpawnBloodMoonFishingEnemyForTest(621, base + Vector3(2.0, 1.5, 0.0))
	assert_object(eel).is_not_null()
	if eel != null:
		assert_bool(bool(eel.IsBloodEelHead)).is_true()
		assert_int(int(eel.EelSegmentCount)).is_equal(16)
		var body = eel.get_node("EelBody_0") as Node3D
		var tail = eel.get_node("EelTail") as Node3D
		assert_object(body).is_not_null()
		assert_object(tail).is_not_null()
		var body_start: Vector3 = body.global_position
		var head_start: Vector3 = eel.global_position
		for _i in range(30):
			await get_tree().physics_frame
		assert_float(eel.global_position.distance_to(head_start)).is_greater(0.5)
		if body != null:
			assert_float(body.global_position.distance_to(body_start)).is_greater(0.1)
		eel.set_physics_process(false)
		eel.queue_free()
	await get_tree().process_frame
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_event_post_process_blood_moon_eclipse_and_blackout() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode

	# Baseline: no event -> no fog/adjustment/overlay post effect.
	cycle.AdvancePostProcessForTest(1.0)
	await get_tree().process_frame
	assert_bool(bool(cycle.PostProcessFogActive)).is_false()
	assert_float(float(cycle.BloodMoonFogBlend)).is_equal_approx(0.0, 0.001)
	assert_float(float(events.BloodMoonOverlayAlpha)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(events.WeatherOverlayVisible)).is_true()

	# Blood Moon red fog/post effect: red-dominant exponential fog + overlay + red sky.
	events.StartBloodMoon()
	assert_bool(bool(events.IsBloodMoon)).is_true()
	cycle.AdvancePostProcessForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(float(cycle.BloodMoonFogBlend)).is_greater_equal(0.9)
	assert_bool(bool(cycle.PostProcessFogActive)).override_failure_message(
		"Blood Moon should enable 3D scene fog").is_true()
	var fog: Color = cycle.PostProcessFogColor
	assert_bool(fog.r > fog.g * 3.0 and fog.r > fog.b * 3.0).override_failure_message(
		"Blood Moon fog should be crimson red, got %s" % str(fog)).is_true()
	assert_float(float(cycle.PostProcessFogDensity)).is_greater_equal(0.008)
	assert_float(float(events.BloodMoonOverlayAlpha)).override_failure_message(
		"Blood Moon should render the red screen overlay").is_greater_equal(0.9)
	assert_float(float(events.BloodMoonPostProcessAlpha)).is_greater_equal(0.9)
	var sky: Color = cycle.SkyTopColorForTest
	assert_bool(sky.r > sky.g and sky.r > sky.b).override_failure_message(
		"Blood Moon sky should stay red-tinted, got %s" % str(sky)).is_true()
	events.EndBloodMoon()
	cycle.SetMinutes(600.0)
	cycle.AdvancePostProcessForTest(2.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(float(cycle.BloodMoonFogBlend)).is_equal_approx(0.0, 0.01)
	assert_bool(bool(cycle.PostProcessFogActive)).is_false()

	# Solar Eclipse: dark sky/sun + dark fog + darkened screen overlay.
	cycle.SetMinutes(600.0)
	cycle.AdvancePostProcessForTest(1.0)
	await get_tree().process_frame
	var base_sun: float = float(cycle.CurrentSunEnergy)
	var base_sky: Color = cycle.SkyTopColorForTest
	assert_bool(bool(events.StartEclipse())).is_true()
	events.AdvanceEclipseForTest(1.0)
	cycle.AdvancePostProcessForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(float(events.EclipseLight)).is_greater_equal(0.9)
	assert_float(float(cycle.EclipseDarknessBlend)).is_greater_equal(0.9)
	assert_bool(bool(cycle.PostProcessFogActive)).override_failure_message(
		"Solar Eclipse should enable dark scene fog").is_true()
	assert_float(float(cycle.PostProcessFogDensity)).is_greater_equal(0.006)
	assert_float(float(cycle.PostProcessBrightness)).override_failure_message(
		"Solar Eclipse should darken Environment adjustments").is_less(0.93)
	assert_float(float(cycle.CurrentSunEnergy)).override_failure_message(
		"Solar Eclipse should dim the directional sunlight").is_less(base_sun * 0.65)
	var eclipse_sky: Color = cycle.SkyTopColorForTest
	assert_bool(eclipse_sky.r < base_sky.r * 0.5 or eclipse_sky.g < base_sky.g * 0.5).override_failure_message(
		"Solar Eclipse should darken sky colors (base=%s eclipse=%s)" % [str(base_sky), str(eclipse_sky)]).is_true()
	assert_float(float(events.EclipseOverlayAlpha)).override_failure_message(
		"Solar Eclipse should render darkened screen overlay").is_greater_equal(0.9)
	events.StopEclipse()
	events.AdvanceEclipseForTest(3.0)
	cycle.AdvancePostProcessForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(float(events.EclipseLight)).is_equal_approx(0.0, 0.01)
	assert_float(float(cycle.EclipseDarknessBlend)).is_equal_approx(0.0, 0.01)
	assert_bool(bool(cycle.PostProcessFogActive)).is_false()
	assert_float(float(cycle.PostProcessBrightness)).is_equal_approx(1.0, 0.01)

	# Torch God Blackout: screen vignette + dark fog + LightingEngine 0.85 decay.
	player.ApplyBuff("Blackout", 10.0)
	assert_bool(player.HasBuff("Blackout")).is_true()
	world.Lighting.RebuildNow()
	assert_bool(bool(world.Lighting.BlackoutApplied)).override_failure_message(
		"LightingSystem should apply vanilla blackout decay").is_true()
	assert_float(float(world.Lighting.LightDecayScale)).is_equal_approx(0.85, 0.001)
	cycle.AdvancePostProcessForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(float(cycle.BlackoutBlend)).is_greater_equal(0.9)
	assert_bool(bool(cycle.PostProcessFogActive)).is_true()
	assert_float(float(cycle.PostProcessFogDensity)).is_greater_equal(0.04)
	assert_float(float(cycle.PostProcessBrightness)).is_less(0.8)
	assert_float(float(events.BlackoutOverlayAlpha)).override_failure_message(
		"Blackout should draw the dark screen vignette").is_greater_equal(0.85)
	assert_bool(bool(events.BlackoutOverlayActive)).is_true()
	player.RemoveBuff("Blackout")
	assert_bool(player.HasBuff("Blackout")).is_false()
	world.Lighting.RebuildNow()
	assert_bool(bool(world.Lighting.BlackoutApplied)).is_false()
	assert_float(float(world.Lighting.LightDecayScale)).is_equal_approx(1.0, 0.001)
	cycle.AdvancePostProcessForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(float(cycle.BlackoutBlend)).is_equal_approx(0.0, 0.01)
	assert_bool(bool(cycle.PostProcessFogActive)).is_false()
	assert_float(float(events.BlackoutOverlayAlpha)).is_equal_approx(0.0, 0.01)
	assert_float(float(cycle.PostProcessBrightness)).is_equal_approx(1.0, 0.01)
	await Helper.dispose_world(self, world)
