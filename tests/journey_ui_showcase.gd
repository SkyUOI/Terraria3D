extends SceneTree

# Rendered Vulkan showcase for the vanilla-style Journey Mode Creative Powers UI:
# 01: Main left-edge Infinite_Powers icon strip + hint panel + close button.
# 02: Research window with search/filter tabs, item grid, vanilla cogs/slot/pistons
#     and Research confirm button reflecting inventory count.
# 03: Research complete state (100/100) with gold progress bar and tooltip text.
# 04: Duplication window listing researched items with amount slider and Duplicate button.
# 05: Time powers sub-strip with vanilla time-speed vertical slider open.
# 06: Weather powers sub-strip (rain / freeze rain) + world events buttons.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(720.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	await process_frame
	await process_frame

	var ui = world.get_node("MainGameUI")
	ui.ToggleJourneyMenu()
	await process_frame
	await process_frame
	var menu = ui.JourneyPowersMenu

	menu.OpenCategory("none")
	await shot("01_journey_main_strip")

	player.ClearMainInventory()
	player.GiveItem("Torch", 80)
	menu.OpenCategory("research")
	menu.SetSearchText("")
	await process_frame
	await shot("02_journey_research_menu")

	menu.SetSearchText("Torch")
	menu.SelectResearchItem("Torch")
	menu.SacrificeItemForResearch("Torch")
	player.GiveItem("Torch", 30)
	menu.SacrificeItemForResearch("Torch")
	menu.ResearchItem("WoodenSword")
	menu.ResearchItem("Gel")
	menu.SelectResearchItem("Torch")
	await create_timer(0.15).timeout
	await shot("03_journey_research_complete")

	menu.OpenCategory("duplication")
	menu.SetSearchText("")
	menu.SelectDuplicateItem("Torch")
	menu.SetDuplicateAmount(10)
	await process_frame
	await shot("04_journey_duplication_menu")

	menu.OpenCategory("time")
	var speed_button := menu.find_child("JourneyTimeSpeedButton", true, false) as Button
	if speed_button != null:
		speed_button.emit_signal("pressed")
	var speed_slider := menu.find_child("TimeSpeedSlider", true, false) as VSlider
	if speed_slider != null:
		speed_slider.value = 12.0
	await process_frame
	await shot("05_journey_time_powers")

	menu.OpenCategory("weather")
	world.WorldEvents.SetRain(true)
	await create_timer(0.25).timeout
	await shot("06_journey_weather_powers")

	print("Journey UI showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
