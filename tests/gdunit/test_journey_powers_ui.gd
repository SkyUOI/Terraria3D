extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _spawn_world() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1280, 720)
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
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _open_journey(world: Node) -> Array:
	var ui: Node = world.get_node("MainGameUI")
	ui.ToggleJourneyMenu()
	await get_tree().process_frame
	await get_tree().process_frame
	return [ui, ui.JourneyPowersMenu]


func _assert_active_style(button: Button, active: bool, label: String) -> void:
	var style := button.get_theme_stylebox("normal") as StyleBoxTexture
	assert_object(style).override_failure_message(label + " missing vanilla PanelGrayscale style").is_not_null()
	var expected := Color(152.0 / 255.0, 175.0 / 255.0, 235.0 / 255.0, 1.0) if active else Color(
		63.0 / 255.0 * 0.7, 65.0 / 255.0 * 0.7, 158.0 / 255.0 * 0.7, 0.7)
	assert_bool(style.modulate_color.is_equal_approx(expected)).override_failure_message(
		"%s active style mismatch: %s" % [label, str(style.modulate_color)]).is_true()


func test_journey_strips_and_power_controls() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var opened: Array = await _open_journey(world)
	var ui: Node = opened[0]
	var menu: Control = opened[1]
	assert_bool(bool(ui.BlocksWorldInput)).override_failure_message(
		"Journey menu should block world input").is_true()

	for name in ["JourneyCategory_duplication", "JourneyCategory_research", "JourneyCategory_time",
			"JourneyCategory_weather", "JourneyCategory_personal"]:
		var button := menu.find_child(name, true, false) as Button
		assert_object(button).override_failure_message("Missing " + name).is_not_null()
		assert_int(int(button.custom_minimum_size.x)).is_equal(40)
		var atlas := button.icon as AtlasTexture
		assert_object(atlas).override_failure_message(name + " should use Infinite_Powers frame").is_not_null()
		assert_str(atlas.atlas.resource_path.get_file()).is_equal("Infinite_Powers.png")
	_assert_active_style(menu.find_child("JourneyCategory_time", true, false) as Button, false, "Time category")

	var time_strip := menu.find_child("TimePowerStrip", true, false) as Control
	var weather_strip := menu.find_child("WeatherPowerStrip", true, false) as Control
	var personal_strip := menu.find_child("PersonalPowerStrip", true, false) as Control
	assert_bool(time_strip.visible).is_false()
	menu.OpenCategory("time")
	await get_tree().process_frame
	assert_str(menu.ActiveCategory).is_equal("time")
	assert_bool(time_strip.visible).is_true()
	assert_bool(weather_strip.visible).is_false()
	assert_bool(personal_strip.visible).is_false()
	_assert_active_style(menu.find_child("JourneyCategory_time", true, false) as Button, true, "Time category active")

	var cycle = world.DayCycleNode
	var freeze := menu.find_child("JourneyFreezeTime", true, false) as Button
	var was_frozen: bool = cycle.TimeFrozen
	freeze.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(cycle.TimeFrozen).is_equal(not was_frozen)
	_assert_active_style(freeze, cycle.TimeFrozen, "FreezeTime toggle")
	freeze.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(cycle.TimeFrozen).is_equal(was_frozen)

	var times := {
		"JourneyDawn": 270.0,
		"JourneyNoon": 720.0,
		"JourneyDusk": 1170.0,
		"JourneyMidnight": 0.0,
	}
	for name in times:
		(menu.find_child(name, true, false) as Button).emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(absf(float(cycle.Minutes) - float(times[name])) < 0.01).override_failure_message(
			"%s should set minutes to %s" % [name, str(times[name])]).is_true()

	# Vanilla time rate slider: 1..24 multiplier through scroll wheel/slider.
	var speed_button := menu.find_child("JourneyTimeSpeedButton", true, false) as Button
	var speed_panel := menu.find_child("TimeSpeedPanel", true, false) as Control
	assert_bool(speed_panel.visible).is_false()
	speed_button.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(speed_panel.visible).is_true()
	_assert_active_style(speed_button, true, "TimeSpeed panel toggle")
	var speed_slider := menu.find_child("TimeSpeedSlider", true, false) as VSlider
	assert_object(speed_slider).is_not_null()
	speed_slider.value = 12.0
	await get_tree().process_frame
	assert_bool(absf(float(cycle.TimeSpeedMultiplier) - 12.0) < 0.01).is_true()
	assert_str((menu.find_child("TimeSpeedValue", true, false) as Label).text).is_equal("x12")
	var shortcut := menu.find_child("TimeSpeed_x24", true, false) as Button
	assert_object(shortcut).is_not_null()
	shortcut.emit_signal("pressed")
	await get_tree().process_frame
	assert_int(int(speed_slider.value)).is_equal(24)
	cycle.TimeSpeedMultiplier = 1.0

	menu.OpenCategory("weather")
	await get_tree().process_frame
	assert_bool(weather_strip.visible).is_true()
	assert_bool(time_strip.visible).is_false()
	assert_int(int(weather_strip.get_child_count())).is_equal(2)
	assert_object(menu.find_child("BloodMoonButton", true, false)).is_not_null()
	assert_object(menu.find_child("SlimeRainButton", true, false)).is_not_null()
	var events = world.WorldEvents
	var rain := menu.find_child("JourneyRain", true, false) as Button
	rain.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(bool(events.IsRaining)).is_true()
	_assert_active_style(rain, true, "Rain toggle")
	rain.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(bool(events.IsRaining)).is_false()
	_assert_active_style(rain, false, "Rain toggle off")

	var freeze_weather := menu.find_child("JourneyFreezeWeather", true, false) as Button
	var auto_before: bool = events.AutoWeatherEnabled
	freeze_weather.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(events.AutoWeatherEnabled).is_equal(not auto_before)
	_assert_active_style(freeze_weather, not events.AutoWeatherEnabled, "Freeze weather toggle")
	freeze_weather.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(events.AutoWeatherEnabled).is_equal(auto_before)

	menu.OpenCategory("personal")
	await get_tree().process_frame
	assert_bool(personal_strip.visible).is_true()
	var god := menu.find_child("JourneyGodmode", true, false) as Button
	var was_god: bool = player.Godmode
	god.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(player.Godmode).is_equal(not was_god)
	_assert_active_style(god, player.Godmode, "Godmode toggle")
	god.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(player.Godmode).is_equal(was_god)

	var close := menu.find_child("CloseJourney", true, false) as Button
	close.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(menu.visible).is_false()
	assert_bool(bool(ui.BlocksWorldInput)).is_false()

	await Helper.dispose_world(self, world)


func test_journey_research_consumes_inventory_and_unlocks_duplication() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var opened: Array = await _open_journey(world)
	var menu: Control = opened[1]

	# Vanilla Sacrifices.tsv counts mapped through ItemArt's ItemID table.
	assert_int(int(menu.ResearchRequirement("Torch"))).is_equal(100)
	assert_int(int(menu.ResearchRequirement("Gel"))).is_equal(99)
	assert_int(int(menu.ResearchRequirement("WoodenSword"))).is_equal(1)
	assert_int(int(menu.ResearchRequirement("LesserHealingPotion"))).is_equal(30)

	menu.OpenCategory("research")
	await get_tree().process_frame
	var window := menu.find_child("JourneyWindow", true, false) as Control
	assert_bool(window.visible).is_true()
	assert_bool(bool(menu.ShowingResearchWindow)).is_true()
	var viewport := get_tree().root.get_visible_rect()
	assert_bool(viewport.encloses(window.get_global_rect())).override_failure_message(
		"Journey research window must fit inside the viewport").is_true()
	assert_str((menu.find_child("WindowTitle", true, false) as Label).text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.Journey.ResearchTitle")))
	for i in 8:
		assert_object(menu.find_child("JourneyFilter_%d" % i, true, false) as TextureButton).is_not_null()

	var confirm := menu.find_child("ResearchConfirmButton", true, false) as Button
	assert_bool(confirm.disabled).override_failure_message(
		"Research confirm should start disabled without matching inventory").is_true()
	player.GiveItem("Torch", 30)
	menu.SelectResearchItem("Torch")
	await get_tree().process_frame
	assert_str(menu.SelectedResearchItem).is_equal("Torch")
	assert_bool(confirm.disabled).is_false()
	assert_str((menu.find_child("ResearchSelectedName", true, false) as Label).text).is_equal(
		str(TranslationServer.translate("Items.ItemName.Torch")))
	assert_str((menu.find_child("ResearchCountLabel", true, false) as Label).text).is_equal("(0/100)")

	confirm.emit_signal("pressed")
	await get_tree().process_frame
	assert_int(int(menu.GetResearchProgress("Torch"))).is_equal(30)
	assert_int(int(player.CountInventoryItem("Torch"))).is_equal(0)
	assert_bool(bool(menu.IsResearched("Torch"))).is_false()
	assert_bool(confirm.disabled).override_failure_message(
		"Nothing left to sacrifice should disable confirm").is_true()
	assert_str((menu.find_child("ResearchCountLabel", true, false) as Label).text).is_equal("(30/100)")

	player.GiveItem("Torch", 80)
	assert_bool(menu.SacrificeItemForResearch("Torch")).is_true()
	await get_tree().process_frame
	assert_int(int(menu.GetResearchProgress("Torch"))).is_equal(100)
	assert_bool(bool(menu.IsResearched("Torch"))).is_true()
	assert_int(int(menu.ResearchedCount)).is_greater(0)
	assert_int(int(player.CountInventoryItem("Torch"))).override_failure_message(
		"Only the remaining 70 torches should be consumed").is_equal(10)
	assert_bool(confirm.disabled).is_true()
	assert_str((menu.find_child("ResearchCountLabel", true, false) as Label).text).is_equal("(100/100)")
	assert_str((menu.find_child("ResearchStatusLabel", true, false) as Label).text).is_equal(
		str(TranslationServer.translate("Game.CreativePowers.ResearchButtonTooltip")))

	assert_bool(menu.ResearchItem("WoodenSword")).is_true()
	assert_bool(bool(menu.IsResearched("WoodenSword"))).is_true()

	var before_torches: int = int(player.CountInventoryItem("Torch"))
	assert_bool(menu.DuplicateItem("Torch", 10)).is_true()
	assert_int(int(player.CountInventoryItem("Torch"))).is_equal(before_torches + 10)

	menu.OpenCategory("duplication")
	await get_tree().process_frame
	assert_bool(window.visible).is_true()
	assert_bool(bool(menu.ShowingDuplicationWindow)).is_true()
	assert_str((menu.find_child("WindowTitle", true, false) as Label).text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.Journey.DuplicationTitle")))
	assert_object(menu.find_child("ItemSlot_Torch", true, false)).is_not_null()
	assert_object(menu.find_child("ItemSlot_WoodenSword", true, false)).is_not_null()
	assert_object(menu.find_child("ItemSlot_Gel", true, false)).is_null()
	menu.SelectDuplicateItem("Torch")
	menu.SetDuplicateAmount(5)
	await get_tree().process_frame
	assert_int(int(menu.DuplicateAmount)).is_equal(5)
	var count_before: int = int(player.CountInventoryItem("Torch"))
	var dup_confirm := menu.find_child("DuplicateConfirmButton", true, false) as Button
	dup_confirm.emit_signal("pressed")
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Torch"))).is_equal(count_before + 5)
	assert_str((menu.find_child("DuplicateStatusLabel", true, false) as Label).text).contains(
		str(TranslationServer.translate("Main.Terraria3D.Journey.DuplicateResult")).split("{")[0])

	# Search / filter updates the research grid and restores the full list.
	menu.OpenCategory("research")
	await get_tree().process_frame
	var total_visible: int = int(menu.VisibleResearchItemCount)
	assert_int(total_visible).is_greater(50)
	menu.ApplyFilter(0)  # Weapons
	await get_tree().process_frame
	var weapons_visible: int = int(menu.VisibleResearchItemCount)
	assert_int(weapons_visible).is_greater(0)
	assert_int(weapons_visible).is_less(total_visible)
	menu.ApplyFilter(-1)
	menu.SetSearchText("Torch")
	await get_tree().process_frame
	assert_object(menu.find_child("ItemSlot_Torch", true, false)).is_not_null()
	assert_int(int(menu.VisibleResearchItemCount)).is_less(total_visible)
	assert_int(int(menu.VisibleResearchItemCount)).is_greater(0)
	menu.SetSearchText("zzzz-no-such-item")
	await get_tree().process_frame
	assert_int(int(menu.VisibleResearchItemCount)).is_equal(0)
	assert_bool((menu.find_child("EmptyGridLabel", true, false) as Label).visible).is_true()
	menu.SetSearchText("")
	await get_tree().process_frame
	assert_int(int(menu.VisibleResearchItemCount)).is_equal(total_visible)

	await Helper.dispose_world(self, world)
