extends SceneTree

# Rendered showcase for UI-VANILLA-CHAT-INPUT-MONITOR:
# 01_chat_closed_feed: bottom-left RemadeChatMonitor messages visible while closed.
# 02_chat_open_input: vanilla Text_Back.png input bar open at (78, H-36) with history visible above.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control


func _initialize() -> void:
	call_deferred("run")


func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))


func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(600):
		await physics_frame
		if player.is_on_floor():
			break
	if world.has_node("SpawnManager/SpawnTimer"):
		world.get_node("SpawnManager/SpawnTimer").stop()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(0.5).timeout

	ui.ClearChatMonitor()
	ui.AddChatMessage("Guide has arrived!", Color("327dff"))
	ui.AddChatMessage("<Player> Ready to explore the 3D world!", Color.WHITE)
	ui.AddChatMessage("Eye of Cthulhu has awoken!", Color("af4bff"))
	await shot("01_chat_closed_feed")

	ui.OpenChatWithText("/item \"Terra Blade\" 1")
	await shot("02_chat_open_input")

	ui.CloseChatSilent()
	ui.ClearChatMonitor()
	ui.SetCommandPersistenceForTest(false)
	ui.ExecuteCommand("/i Torch 10")
	ui.ExecuteCommand("/pos")
	ui.ExecuteCommand("/serverinfo")
	ui.ExecuteCommand("/help 1")
	ui.OpenChatWithText("/spawnboss eoc 1")
	await shot("03_tshock_command_output")

	var ok := bool(ui.ChatOpen) and int(ui.StatusFeedCount) >= 5
	print("Chat input showcase complete: open=%s lines=%d rect=%s" % [
		str(ui.ChatOpen), int(ui.StatusFeedCount), str(ui.ChatInputBarRectForTest)
	])
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
