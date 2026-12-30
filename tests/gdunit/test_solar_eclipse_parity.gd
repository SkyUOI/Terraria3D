extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ECLIPSE_ENEMIES := {
	"Vampire": [750, "NPC_159"],
	"Frankenstein": [350, "NPC_162"],
	"SwampThing": [450, "NPC_166"],
	"Eyezor": [1000, "NPC_251"],
	"Reaper": [700, "NPC_253"],
	"Butcher": [700, "NPC_460"],
	"CreatureFromTheDeep": [400, "NPC_461"],
	"Fritz": [270, "NPC_462"],
	"Nailhead": [4000, "NPC_463"],
	"Psycho": [550, "NPC_466"],
	"DeadlySphere": [350, "NPC_467"],
	"DrManFly": [500, "NPC_468"],
	"ThePossessed": [600, "NPC_469"],
	"Mothron": [6000, "NPC_477"],
}


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.WorldEvents.EclipseNaturalRollOverrideForTest = -1.0
	world.WorldEvents.EclipseSpawnTypeOverrideForTest = ""
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _feed_contains(ui: Node, text: String) -> bool:
	var count := int(ui.StatusFeedCount)
	for i in range(0, count):
		if str(ui.StatusFeedText(i)).contains(text):
			return true
	return false


func test_solar_eclipse_trigger_daylight_light_overlay_and_status() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var ui = world.get_node("MainGameUI")

	events.HardmodeOverrideForTest = 0
	assert_bool(events.StartEclipse()).override_failure_message(
		"Solar Eclipse must require Hardmode").is_false()
	events.HardmodeOverrideForTest = 1
	assert_bool(events.StartEclipse()).is_true()
	assert_bool(bool(events.IsSolarEclipse)).is_true()
	assert_bool(events.StartEclipse()).override_failure_message(
		"StartEclipse should refuse while already active").is_false()
	await get_tree().create_timer(0.3).timeout
	assert_bool(float(events.EclipseLight) > 0.3).override_failure_message(
		"Eclipse light should ramp up while active").is_true()
	assert_bool(bool(events.WeatherOverlayVisible)).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_feed_contains(ui, str(TranslationServer.translate("Legacy.LegacyMisc.20")))).override_failure_message(
		"Status feed should announce the solar eclipse").is_true()
	var feed_after_start := int(ui.StatusFeedCount)
	assert_bool((ui.ChatVisibleLineColor(feed_after_start - 1) as Color).is_equal_approx(Color8(50, 255, 130))).override_failure_message(
		"Solar eclipse line must use vanilla ChatColors.World (50, 255, 130)").is_true()

	# Night ends the eclipse and the overlay light fades out. Vanilla has no end chat line.
	cycle.SetMinutes(100.0)
	await get_tree().create_timer(0.25).timeout
	assert_bool(bool(events.IsSolarEclipse)).override_failure_message(
		"Solar Eclipse must end at night").is_false()
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Vanilla solar eclipse has no end-of-eclipse chat line").is_equal(feed_after_start)
	var light_at_night: float = float(events.EclipseLight)
	await get_tree().create_timer(0.3).timeout
	assert_bool(float(events.EclipseLight) < light_at_night).is_true()

	# Natural start at dawn: hardmode + any mech boss + 1/20 roll.
	cycle.SetMinutes(600.0)
	events.StopEclipse()
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	events.EclipseNaturalRollOverrideForTest = 0.0
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.IsSolarEclipse)).override_failure_message(
		"Natural eclipse must require a defeated mechanical boss").is_false()
	world.MarkBossDefeated("TheDestroyer")
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	events.EclipseNaturalRollOverrideForTest = 0.9
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.IsSolarEclipse)).override_failure_message(
		"Natural eclipse must respect the 1/20 dawn roll").is_false()
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	events.EclipseNaturalRollOverrideForTest = 0.0
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.IsSolarEclipse)).override_failure_message(
		"Natural eclipse should start at dawn after a mech boss with roll 0").is_true()
	events.EclipseNaturalRollOverrideForTest = -1.0
	events.StopEclipse()
	assert_bool(bool(events.IsSolarEclipse)).is_false()

	await Helper.dispose_world(self, world)


func test_solar_eclipse_enemy_roster_and_surface_spawning() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	world.SpawnManager.MaxSpawns = 100

	for type_id in ECLIPSE_ENEMIES:
		# Vampire 159 reverts to VampireBat 158 beyond 300 px on its first AI
		# tick, so keep its spawn inside that radius for the roster check.
		var spawn_offset := Vector3(2.0, 1.0, 2.0) if type_id == "Vampire" else Vector3(8.0, 1.0, 8.0)
		world.SpawnManager.SpawnMinion(type_id, player.global_position + spawn_offset)
		await get_tree().process_frame
		var enemy: Node = null
		for node in get_tree().get_nodes_in_group("enemy"):
			if is_instance_valid(node) and str(node.TypeId) == type_id:
				enemy = node
				break
		assert_object(enemy).override_failure_message("Failed to spawn eclipse enemy " + type_id).is_not_null()
		assert_int(int(enemy.get_node("Health").MaxHealth)).override_failure_message(
			"Unexpected health for " + type_id).is_equal(int(ECLIPSE_ENEMIES[type_id][0]))
		assert_str(str(enemy.get_node("Hd2dSprite").SpriteName)).override_failure_message(
			"Unexpected sprite for " + type_id).is_equal(str(ECLIPSE_ENEMIES[type_id][1]))
		enemy.queue_free()
		await get_tree().process_frame

	# PickEclipseSpawnType only returns roster entries.
	for _i in range(30):
		assert_bool(ECLIPSE_ENEMIES.has(str(events.PickEclipseSpawnType()))).is_true()

	# Real SpawnManager eclipse branch spawns the forced override on the surface.
	cycle.SetMinutes(600.0)
	assert_bool(events.StartEclipse()).is_true()
	events.EclipseSpawnTypeOverrideForTest = "Mothron"
	var spawn_timer := world.get_node("SpawnManager/SpawnTimer") as Timer
	spawn_timer.wait_time = 0.05
	spawn_timer.start(0.05)
	var mothron: Node = null
	var deadline := Time.get_ticks_msec() + 4000
	while Time.get_ticks_msec() < deadline and mothron == null:
		await get_tree().process_frame
		for node in get_tree().get_nodes_in_group("enemy"):
			if is_instance_valid(node) and str(node.TypeId) == "Mothron":
				mothron = node
				break
	spawn_timer.stop()
	assert_object(mothron).override_failure_message(
		"Eclipse surface spawner should spawn Mothron when forced").is_not_null()
	events.EclipseSpawnTypeOverrideForTest = ""
	if mothron != null and is_instance_valid(mothron):
		mothron.queue_free()
	await get_tree().process_frame

	# After night falls the eclipse spawn branch is no longer active.
	cycle.SetMinutes(100.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.IsSolarEclipse)).is_false()

	await Helper.dispose_world(self, world)
