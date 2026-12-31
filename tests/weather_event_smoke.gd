extends SceneTree

# Verifies automatic weather scheduling, dawn blood-moon cleanup, real Slime Rain kills
# summoning King Slime, and Goblin Army invasion spawning/kill progress with vanilla sprites.

var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func run_checks():
	var events = current_scene.WorldEvents
	var cycle = current_scene.DayCycleNode
	events.AutoWeatherEnabled = false
	player.Health = 100000
	player.HealthMax = 100000

	# 1. Vanilla automatic weather: natural roll StartRain/StopRain and cloudAlpha sky sync.
	events.StopRain(true)
	events.RainNaturalStartRollForTest = 0.0
	events.AdvanceWeatherClock(1.0)
	if not events.IsRaining:
		return fail("AdvanceWeatherClock natural roll did not start rain.")
	if float(events.RainTime) < 28800.0 or float(events.RainTime) > 210000.0:
		return fail("StartRain rainTime outside vanilla 8h..24h bounds: %.0f" % float(events.RainTime))
	if events.IsItRaining or cycle.RainActive:
		return fail("cloudAlpha must start at 0 before easing in (non-instant StartRain).")
	events.AdvanceWeatherAtmosphere(30.0)
	if not events.IsItRaining or not cycle.RainActive:
		return fail("cloudAlpha did not ease in and sync Cycle.RainActive.")
	events.StopRain(true)
	events.RainNaturalStartRollForTest = -1.0
	if events.IsRaining or events.IsItRaining or cycle.RainActive:
		return fail("StopRain(instant) did not clear rain state and sky.")

	# 2. Blood Moon ends automatically at dawn.
	cycle.SetMinutes(600.0)
	events.StartBloodMoon()
	if not events.IsBloodMoon or not cycle.BloodMoonActive:
		return fail("Blood Moon did not start.")
	cycle.SetMinutes(600.0)
	await process_frame
	await process_frame
	if events.IsBloodMoon or cycle.BloodMoonActive:
		return fail("Blood Moon did not end at dawn.")

	# 3. Slime Rain counts real enemy deaths and summons King Slime at 150 kills.
	events.SetRain(false)
	events.StartSlimeRain()
	var slime_threshold: int = events.SlimeRainKillThreshold
	for _i in range(slime_threshold - 1):
		events.RecordSlimeRainKill()
	if events.SlimeRainKills != slime_threshold - 1:
		return fail("Expected %d Slime Rain kills, got %d." % [slime_threshold - 1, events.SlimeRainKills])
	current_scene.SpawnManager.SpawnMinion("GreenSlime", player.global_position + Vector3(3.0, 1.0, 0.0))
	await process_frame
	var slime = null
	for enemy in get_nodes_in_group("enemy"):
		if enemy.TypeId == "GreenSlime":
			slime = enemy
			break
	if slime == null:
		return fail("Could not spawn GreenSlime for Slime Rain kill test.")
	slime.TakeDamage(1000, Vector3.ZERO, 0.0, 0)
	await process_frame
	await process_frame
	var expected_reset: int = -(slime_threshold / 2)
	if events.SlimeRainKills != expected_reset:
		return fail("Final Slime Rain kill did not reset kill count to -threshold/2.")
	var king := false
	for boss in get_nodes_in_group("boss"):
		if boss.TypeId == "KingSlime":
			king = true
			boss.queue_free()
	if not king:
		return fail("150th Slime Rain kill did not summon King Slime.")
	events.StopSlimeRain()

	# 4. Goblin Army invasion spawns goblins with their vanilla sprite sheets and kill progress.
	events.StartInvasion("GoblinArmy")
	var goblin = null
	var deadline := Time.get_ticks_msec() + 5000
	while Time.get_ticks_msec() < deadline and goblin == null:
		await process_frame
		for enemy in get_nodes_in_group("enemy"):
			if str(enemy.TypeId).begins_with("Goblin"):
				goblin = enemy
				break
	if goblin == null:
		return fail("Goblin invasion did not spawn any goblin enemy.")
	var expected_sprites := {"GoblinPeon": "NPC_26", "GoblinThief": "NPC_27", "GoblinWarrior": "NPC_28", "GoblinArcher": "NPC_111", "GoblinSorcerer": "NPC_29", "GoblinSummoner": "NPC_471"}
	var sprite_name: String = goblin.get_node("Hd2dSprite").SpriteName
	if sprite_name != expected_sprites.get(goblin.TypeId, ""):
		return fail("Unexpected goblin sprite %s for %s." % [sprite_name, goblin.TypeId])
	var before_progress: int = events.InvasionProgress
	goblin.TakeDamage(1000, Vector3.ZERO, 0.0, 0)
	await process_frame
	await process_frame
	if events.InvasionProgress <= before_progress:
		return fail("Killing goblin did not advance invasion progress.")
	events.AdvanceInvasion(100)
	if events.ActiveInvasion != "":
		return fail("Invasion did not end at 100%.")

	print("Weather, Blood Moon dawn, Slime Rain kills, and Goblin invasion passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("WEATHER_FAIL: " + reason)
	quit(1)
