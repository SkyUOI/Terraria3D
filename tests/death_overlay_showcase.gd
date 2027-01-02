extends SceneTree

# Rendered Vulkan showcase for the vanilla death screen overlay (DrawInterface_35_YouDied):
# 01: Immediately after lethal damage with coins lost — crimson title, dropped coins,
#     countdown timer, and skip prompt hidden before 1.5s.
# 02: After >2.5s dead with no boss/event/danger — Space skip prompt faded in smoothly.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var start_ms := 0


func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")


func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.1).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))


func run() -> void:
	scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = scene.get_node("Player")
	ui = scene.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 30000:
		push_error("Death overlay showcase timed out waiting for player floor settle.")
		quit(1)
		return

	scene.get_node("SpawnManager/SpawnTimer").stop()
	scene.get_node("SpawnManager").set_physics_process(false)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()

	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(0.3).timeout

	# Classic drops half of each coin stack: 2g 50s 34c -> 1g 25s 17c lost.
	player.SetPlayerDifficultyForTest("Classic")
	player.SetCoinPurseCopper(25034)
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.DeathTombstoneRoll6ForTest = 0
	player.DeathTombstoneRichRollForTest = 0
	player.Health = 1
	player.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
	for _i in range(3):
		await process_frame

	print("Death overlay initial: visible=%s title='%s' coins='%s' countdown='%s' skip=%s" % [
		str(ui.DeathOverlayVisibleForTest),
		str(ui.DeathOverlayTitleTextForTest),
		str(ui.DeathOverlayCoinsTextForTest),
		str(ui.DeathOverlayCountdownTextForTest),
		str(ui.DeathOverlaySkipVisibleForTest),
	])
	await shot("01_death_overlay_countdown")

	# Wait past the 1.5s skip lock plus the 1.0s fade-in.
	await create_timer(2.6).timeout
	for _i in range(4):
		await process_frame
	print("Death overlay after 2.6s: visible=%s countdown='%s' skip=%s allowsSkip=%s deadElapsed=%.2f" % [
		str(ui.DeathOverlayVisibleForTest),
		str(ui.DeathOverlayCountdownTextForTest),
		str(ui.DeathOverlaySkipVisibleForTest),
		str(player.AllowsRespawnTimerSkip()),
		float(player.DeadElapsedSeconds),
	])
	await shot("02_death_overlay_skip_prompt")

	print("Death overlay showcase passed.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
