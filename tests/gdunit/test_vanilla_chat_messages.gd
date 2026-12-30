extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const BOSS_OR_EVENT := Color8(175, 75, 255)
const WORLD := Color8(50, 255, 130)
const SERVER_MESSAGE := Color8(255, 240, 20)
const DEATH := Color8(255, 25, 25)
const PLAYER_DEATH := Color8(225, 25, 25)
const PARTY := Color8(255, 0, 160)
const DD2_WAVE := Color8(175, 55, 255)
const DD2_FAILURE := Color8(255, 0, 0)


func _spawn_world(events_enabled: bool = false) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var state: Dictionary = await Helper.spawn_clean_world(self, true)
	var world: Node = state["world"]
	var player: CharacterBody3D = state["player"]
	get_tree().current_scene = world
	world.WorldEvents.set_process(events_enabled)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.get_node("MainGameUI")]


func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))


func _fmt(key: String, args: Array) -> String:
	return _tr(key).format(args)


func _last_text(ui: Node) -> String:
	var count := int(ui.StatusFeedCount)
	return str(ui.StatusFeedText(count - 1)) if count > 0 else ""


func _last_color(ui: Node) -> Color:
	var count := int(ui.StatusFeedCount)
	return ui.ChatVisibleLineColor(count - 1) if count > 0 else Color.TRANSPARENT


func _has_line_with_color(ui: Node, text: String, color: Color) -> bool:
	for i in range(0, int(ui.StatusFeedCount)):
		if str(ui.StatusFeedText(i)) == text and (ui.ChatVisibleLineColor(i) as Color).is_equal_approx(color):
			return true
	return false


func _feed_dump(ui: Node) -> String:
	var lines: Array[String] = []
	for i in range(0, int(ui.StatusFeedCount)):
		lines.append("%s @ %s" % [str(ui.StatusFeedText(i)), str(ui.ChatVisibleLineColor(i))])
	return " | ".join(lines)


func test_world_event_chat_messages_and_removed_nonvanilla_lines() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = holder[2]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	ui.ClearChatMonitor()
	await get_tree().process_frame

	# Rain, thunderstorm, blizzard, windy day and sandstorm never print chat in vanilla.
	events.SetWindForTest(0.8, 0.8)
	events.SetRain(true)
	events.SetBlizzardForTest(true)
	await get_tree().process_frame
	events.StartSandstorm()
	await get_tree().process_frame
	events.StopSandstorm()
	events.SetBlizzardForTest(false)
	events.SetRain(false)
	events.SetWindForTest(0.0, 0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Weather transitions must not print non-vanilla status lines").is_equal(0)

	# Blood Moon: ChatColors.World LegacyMisc.8 on start only; no end line.
	events.StartBloodMoon()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.8"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).override_failure_message(
		"Blood Moon must use ChatColors.World, got %s" % str(_last_color(ui))).is_true()
	var blood_count := int(ui.StatusFeedCount)
	events.EndBloodMoon()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Vanilla Blood Moon has no end-of-night chat line").is_equal(blood_count)
	cycle.SetMinutes(600.0)
	await get_tree().process_frame

	# Solar Eclipse: ChatColors.World LegacyMisc.20 on start only.
	events.HardmodeOverrideForTest = 1
	ui.ClearChatMonitor()
	events.StartEclipse()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.20"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	var eclipse_count := int(ui.StatusFeedCount)
	events.StopEclipse()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Vanilla solar eclipse has no end chat line").is_equal(eclipse_count)
	events.HardmodeOverrideForTest = -1

	# Meteor landing and meteor shower: ChatColors.World LegacyWorldGen.59 / 92.
	ui.ClearChatMonitor()
	assert_bool(events.DropMeteor()).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Legacy.LegacyWorldGen.59"), WORLD)).override_failure_message(
		"Meteor landing must print LegacyWorldGen.59 in ChatColors.World").is_true()
	cycle.SetMinutes(1200.0)
	ui.ClearChatMonitor()
	assert_bool(events.StartMeteorShower()).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Legacy.LegacyWorldGen.92"), WORLD)).override_failure_message(
		"Meteor shower must print LegacyWorldGen.92 in ChatColors.World").is_true()
	events.StopMeteorShower()
	cycle.SetMinutes(600.0)

	# Slime Rain: vanilla 7 s slimeWarningDelay then LegacyWorldGen.74 / 75 in ChatColors.World.
	ui.ClearChatMonitor()
	events.StartSlimeRain()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).is_equal(0)
	ui.AdvanceChatTimersForTest(7.1)
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyWorldGen.74"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	events.StopSlimeRain()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).is_equal(1)
	ui.AdvanceChatTimersForTest(7.1)
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyWorldGen.75"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()

	# Manual party start and toggle-off are silent; night/CheckNight prints
	# LegacyMisc.99 in (255, 0, 160).
	ui.ClearChatMonitor()
	assert_bool(events.StartParty()).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Manual StartParty has no vanilla chat line").is_equal(0)
	events.ToggleParty()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Manual party toggle-off has no vanilla chat line").is_equal(0)
	assert_bool(events.StartParty()).is_true()
	events.StopParty()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.99"))
	assert_bool(_last_color(ui).is_equal_approx(PARTY)).is_true()

	await Helper.dispose_world(self, world)


func test_invasion_old_ones_army_and_moon_event_chat_messages() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = holder[2]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	ui.ClearChatMonitor()

	var rows := [
		["GoblinArmy", "Legacy.LegacyMisc.3", "Legacy.LegacyMisc.0"],
		["FrostLegion", "Legacy.LegacyMisc.7", "Legacy.LegacyMisc.4"],
		["PirateInvasion", "Legacy.LegacyMisc.27", "Legacy.LegacyMisc.24"],
		["MartianMadness", "Legacy.LegacyMisc.41", "Legacy.LegacyMisc.42"],
	]
	for row in rows:
		ui.ClearChatMonitor()
		events.StartInvasion(str(row[0]))
		await get_tree().process_frame
		await get_tree().process_frame
		assert_str(_last_text(ui)).override_failure_message(
			"%s start line" % str(row[0])).is_equal(_tr(str(row[1])))
		assert_bool(_last_color(ui).is_equal_approx(BOSS_OR_EVENT)).override_failure_message(
			"%s start must use ChatColors.BossOrEvent" % str(row[0])).is_true()
		events.AdvanceInvasion(100)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_str(_last_text(ui)).override_failure_message(
			"%s defeat line" % str(row[0])).is_equal(_tr(str(row[2])))
		assert_bool(_last_color(ui).is_equal_approx(BOSS_OR_EVENT)).override_failure_message(
			"%s defeat must use ChatColors.BossOrEvent" % str(row[0])).is_true()

	# Old One's Army start + wave 1, WaveCompleteFirst, wave 2, loss and win lines.
	events.set_process(true)
	ui.ClearChatMonitor()
	events.StartInvasion("OldOnesArmy")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Main.DungeonDefenders2.InvasionStart"), WORLD)).override_failure_message(
		"Old One's Army start must print DD2Event.InvasionStart in World").is_true()
	var wave_one := _fmt("Main.Game.InvasionWave_Type1",
		[_tr("Main.Game.FirstWave"), _tr("NPCs.NPCName.DD2GoblinT1")])
	assert_str(_last_text(ui)).is_equal(wave_one)
	assert_bool(_last_color(ui).is_equal_approx(DD2_WAVE)).is_true()
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_last_text(ui)).override_failure_message(
		"Wave clear must use vanilla DungeonDefenders2.WaveCompleteFirst").is_equal(
			_tr("Main.DungeonDefenders2.WaveCompleteFirst"))
	assert_bool(_last_color(ui).is_equal_approx(DD2_WAVE)).is_true()
	events.SkipOldOnesArmyWaveDelayForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	# Tier-1 wave 2 is Etherian Goblin (552) + Etherian Goblin Bomber (555).
	var wave_two := _fmt("Main.Game.InvasionWave_Type2", [
		_tr("Main.Game.Wave").format([2]),
		_tr("NPCs.NPCName.DD2GoblinT1"),
		_tr("NPCs.NPCName.DD2GoblinBomberT1"),
	])
	assert_str(_last_text(ui)).override_failure_message(
		"Wave 2 must print the vanilla DD2Event roster text; got '%s', want '%s', feed: %s" % [
			_last_text(ui), wave_two, _feed_dump(ui)]).is_equal(wave_two)
	events.CancelInvasion()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_tr("Main.DungeonDefenders2.InvasionLose"))
	assert_bool(_last_color(ui).is_equal_approx(DD2_FAILURE)).override_failure_message(
		"DD2 loss must use (255, 0, 0), got %s" % str(_last_color(ui))).is_true()
	ui.ClearChatMonitor()
	events.StartInvasion("OldOnesArmy")
	await get_tree().process_frame
	await get_tree().process_frame
	events.AdvanceInvasion(100)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Main.DungeonDefenders2.InvasionWin"), WORLD)).override_failure_message(
		"DD2 victory must print DungeonDefenders2.InvasionWin in World").is_true()
	events.set_process(false)

	# Tier 2/3 wave rosters contain {$NPCName.*} aliases that must resolve to the
	# base localized enemy names, not leak raw reference syntax into chat.
	world.SetHardmodeForTest(true)
	world.MarkBossDefeated("TheDestroyer")
	ui.ClearChatMonitor()
	events.StartInvasion("OldOnesArmy")
	await get_tree().process_frame
	var tier2_wave_one := _fmt("Main.Game.InvasionWave_Type2", [
		_tr("Main.Game.FirstWave"),
		_tr("NPCs.NPCName.DD2GoblinT1"),
		_tr("NPCs.NPCName.DD2JavelinstT1"),
	])
	assert_str(_last_text(ui)).override_failure_message(
		"Tier 2 wave 1 must resolve DD2GoblinT2/DD2JavelinstT2 aliases; feed: %s" % _feed_dump(ui)
	).is_equal(tier2_wave_one)
	events.CancelInvasion()
	world.MarkBossDefeated("Golem")
	ui.ClearChatMonitor()
	events.StartInvasion("OldOnesArmy")
	await get_tree().process_frame
	var tier3_wave_one := _fmt("Main.Game.InvasionWave_Type3", [
		_tr("Main.Game.FirstWave"),
		_tr("NPCs.NPCName.DD2GoblinT1"),
		_tr("NPCs.NPCName.DD2GoblinBomberT1"),
		_tr("NPCs.NPCName.DD2JavelinstT1"),
	])
	assert_str(_last_text(ui)).override_failure_message(
		"Tier 3 wave 1 must resolve DD2GoblinT3/BomberT3/JavelinstT3 aliases; feed: %s" % _feed_dump(ui)
	).is_equal(tier3_wave_one)
	events.CancelInvasion()
	world.SetHardmodeForTest(false)

	# Pumpkin Moon: LegacyMisc.31 World, wave 1/2 boss-or-event lines, exact next-wave roster.
	cycle.SetMinutes(1200.0)
	ui.ClearChatMonitor()
	events.StartPumpkinMoon()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Legacy.LegacyMisc.31"), WORLD)).is_true()
	var pumpkin_wave_one := _fmt("Main.Game.InvasionWave_Type1",
		[_tr("Main.Game.FirstWave"), _tr("NPCs.NPCName.Scarecrow1")])
	assert_str(_last_text(ui)).is_equal(pumpkin_wave_one)
	assert_bool(_last_color(ui).is_equal_approx(BOSS_OR_EVENT)).is_true()
	events.CompleteMoonEventWaveForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_last_text(ui).contains(_tr("Main.Game.Wave").format([2]))).is_true()
	assert_bool(_last_text(ui).contains(_tr("NPCs.NPCName.Splinterling"))).is_true()
	assert_bool(_last_text(ui).contains(_tr("NPCs.NPCName.Scarecrow1"))).is_true()
	assert_bool(_last_color(ui).is_equal_approx(BOSS_OR_EVENT)).is_true()
	events.ForceStopMoonEventForTest()

	# Frost Moon: LegacyMisc.34 World, first wave Zombie Elf/Gingerbread Man, score BossOrEvent.
	ui.ClearChatMonitor()
	events.StartFrostMoon()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Legacy.LegacyMisc.34"), WORLD)).is_true()
	var frost_wave_one := _fmt("Main.Game.InvasionWave_Type2", [
		_tr("Main.Game.FirstWave"),
		_tr("NPCs.NPCName.ZombieElf"),
		_tr("NPCs.NPCName.GingerbreadMan"),
	])
	assert_str(_last_text(ui)).is_equal(frost_wave_one)
	events.CompleteMoonEventWaveForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	var expected_score := int(events.MoonEventTotalPoints)
	ui.ClearChatMonitor()
	events.StopMoonEvent(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_fmt("Main.Misc.FrostMoonScore", [expected_score]))
	assert_bool(_last_color(ui).is_equal_approx(BOSS_OR_EVENT)).override_failure_message(
		"Frost Moon score must use ChatColors.BossOrEvent").is_true()

	await Helper.dispose_world(self, world)


func test_clock_right_click_prints_vanilla_time_line() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	player.ClearMainInventory()
	player.GiveItem("GrandfatherClock", 1)
	assert_bool(player.SelectItemById("GrandfatherClock")).is_true()
	var terrain = world.Terrain
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 3, 0)
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(base.x - 8, base.x + 9):
		for z in range(base.z - 8, base.z + 9):
			tool.set_voxel(Vector3i(x, base.y, z), stone)
			for y in range(base.y + 1, base.y + 8):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await get_tree().process_frame
	await get_tree().process_frame
	var clock_cell := base + Vector3i(2, 1, 2)
	assert_bool(player.PlaceSelectedBlockAt(clock_cell)).override_failure_message(
		"GrandfatherClock should place at test cell").is_true()
	var clock: Node3D = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "GrandfatherClock":
			clock = node
	assert_object(clock).is_not_null()
	if clock == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().process_frame
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(495.0) # 8:15 AM
	player.SitUp()
	player.rotation = Vector3.ZERO
	player.global_position = clock.global_position + Vector3(0.0, float(player.FeetOffsetY), 0.85)
	player.velocity = Vector3.ZERO
	await get_tree().process_frame
	await get_tree().process_frame
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).is_not_null()
	if camera != null:
		var click_point: Vector2 = camera.unproject_position(clock.global_position + Vector3(0.0, 1.25, 0.0))
		ui.ClearChatMonitor()
		assert_bool(player.TryUseChairAt(click_point)).override_failure_message(
			"Right-click clock should print the vanilla time line").is_true()
		await get_tree().process_frame
		var expected_time := "8:15 " + _tr("Main.GameUI.TimeAtMorning")
		assert_str(_last_text(ui)).is_equal(_fmt("Main.Game.Time", [expected_time]))
		assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()
	await Helper.dispose_world(self, world)


func test_bed_spawn_point_chat_and_respawn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	player.ClearMainInventory()
	player.GiveItem("GoldenBed", 1)
	assert_bool(player.SelectItemById("GoldenBed")).is_true()
	var terrain = world.Terrain
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 3, 0)
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(base.x - 8, base.x + 9):
		for z in range(base.z - 8, base.z + 9):
			tool.set_voxel(Vector3i(x, base.y, z), stone)
			for y in range(base.y + 1, base.y + 8):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await get_tree().process_frame
	await get_tree().process_frame
	var bed_cell := base + Vector3i(2, 1, 2)
	assert_bool(player.PlaceSelectedBlockAt(bed_cell)).override_failure_message(
		"GoldenBed should place at test cell").is_true()
	var bed: Node3D = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "GoldenBed":
			bed = node
	assert_object(bed).is_not_null()
	if bed == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().process_frame
	player.SitUp()
	player.rotation = Vector3.ZERO
	player.global_position = bed.global_position + Vector3(0.0, float(player.FeetOffsetY), 0.85)
	player.velocity = Vector3.ZERO
	await get_tree().process_frame
	await get_tree().process_frame
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).is_not_null()
	if camera == null:
		await Helper.dispose_world(self, world)
		return
	var click_point: Vector2 = camera.unproject_position(bed.global_position + Vector3(0.0, 0.5, 0.0))

	ui.ClearChatMonitor()
	assert_bool(player.TryUseChairAt(click_point)).override_failure_message(
		"Right-click bed should set the spawn point").is_true()
	assert_bool(bool(player.HasBedSpawnPoint)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Game.SpawnPointSet"))
	assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()

	ui.ClearChatMonitor()
	assert_bool(player.TryUseChairAt(click_point)).override_failure_message(
		"Right-click same bed should remove the spawn point").is_true()
	assert_bool(bool(player.HasBedSpawnPoint)).is_false()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Game.SpawnPointRemoved"))
	assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()

	assert_bool(player.TryUseChairAt(click_point)).is_true()
	var saved_spawn: Vector3 = player.BedSpawnPosition
	ui.ClearChatMonitor()
	player.Health = 1
	player.ApplyDrowningDamage(5)
	for _i in range(5):
		await get_tree().process_frame
	assert_bool(player.global_position.distance_to(saved_spawn) < 1.0).override_failure_message(
		"Player did not respawn at the bed spawn point; pos=%s spawn=%s" % [
			str(player.global_position), str(saved_spawn)]).is_true()
	assert_bool(bool(player.HasBedSpawnPoint)).is_true()
	await Helper.dispose_world(self, world)


func test_travelling_merchant_and_homeless_departure_chat() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	var cycle = world.DayCycleNode
	var npc_travel_color := Color8(50, 125, 255)
	Helper.ensure_town_npc(get_tree(), "Merchant", world, 4, -6)
	Helper.ensure_town_npc(get_tree(), "Nurse", world, 6, -4)
	world.TravelMerchantRollOverrideForTest = 0
	await get_tree().process_frame
	await get_tree().process_frame

	cycle.SetMinutes(300.0)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.ClearChatMonitor()
	cycle.SetMinutes(300.1)
	await get_tree().process_frame
	await get_tree().process_frame
	var merchant: Node = null
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and str(node.TypeId) == "TravellingMerchant":
			merchant = node
	assert_object(merchant).override_failure_message(
		"Natural Travelling Merchant did not arrive in the morning window").is_not_null()
	if merchant == null:
		await Helper.dispose_world(self, world)
		return
	var merchant_full_name := _fmt("Main.Game.NPCTitle", [
		str(merchant.GivenName), _tr("NPCs.NPCName.TravellingMerchant")])
	assert_str(_last_text(ui)).is_equal(_fmt("Game.Announcement.HasArrived", [merchant_full_name]))
	assert_bool(_last_color(ui).is_equal_approx(npc_travel_color)).is_true()

	# Travelling Merchant departs after vanilla 18:00 (time > 48600).
	ui.ClearChatMonitor()
	cycle.SetMinutes(1081.0)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_fmt("Legacy.LegacyMisc.35", [merchant_full_name]))
	assert_bool(_last_color(ui).is_equal_approx(npc_travel_color)).is_true()
	assert_bool(not is_instance_valid(merchant) or merchant.is_queued_for_deletion()).is_true()

	# A newly arrived homeless NPC also prints the vanilla departure line at 18:00.
	world.TravelMerchantRollOverrideForTest = 1
	cycle.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	var existing_merchant: Node = null
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and str(node.TypeId) == "Merchant":
			existing_merchant = node
			break
	if existing_merchant != null:
		existing_merchant.queue_free()
		await get_tree().process_frame
	player.GiveItem("SilverCoin", 50)
	world.AdvanceTownNpcArrivalsForTest(20.0)
	await get_tree().process_frame
	var arrival: Node = null
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and str(node.TypeId) == "Merchant" and not node.is_queued_for_deletion():
			arrival = node
			break
	assert_object(arrival).override_failure_message(
		"Expected a fresh Merchant arrival for homeless departure test").is_not_null()
	if arrival != null:
		var arrival_full_name := _fmt("Main.Game.NPCTitle", [
			str(arrival.GivenName), _tr("NPCs.NPCName.Merchant")])
		assert_bool(bool(arrival.VanillaHomelessDespawn)).is_true()
		ui.ClearChatMonitor()
		cycle.SetMinutes(1081.0)
		await get_tree().process_frame
		await get_tree().process_frame
		await get_tree().process_frame
		assert_str(_last_text(ui)).is_equal(_fmt("Legacy.LegacyMisc.35", [arrival_full_name]))
		assert_bool(_last_color(ui).is_equal_approx(npc_travel_color)).is_true()
		assert_bool(not is_instance_valid(arrival) or arrival.is_queued_for_deletion()).is_true()
	await Helper.dispose_world(self, world)


func test_natural_night_boss_warnings_and_spawns() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = holder[2]
	var cycle = world.DayCycleNode
	world.NaturalBossIgnoreRequirementsForTest = true
	world.NaturalBossEyeRollOverrideForTest = 0
	world.NaturalBossMechRollOverrideForTest = 1

	# Natural dusk transition (small clock step) rolls the Eye of Cthulhu warning.
	cycle.SetMinutes(1169.5)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.ClearChatMonitor()
	cycle.SetMinutes(1170.2)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.NaturalEyePendingForTest)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.9"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	var eye_before: Node = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "EyeOfCthulhu":
			eye_before = node
	assert_object(eye_before).override_failure_message(
		"Eye warning must not spawn the boss before vanilla time 4860").is_null()

	# Crossing time > 4860 ticks (81 minutes into night) spawns the warned boss.
	cycle.SetMinutes(1251.5)
	await get_tree().process_frame
	await get_tree().process_frame
	var eye: Node = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "EyeOfCthulhu":
			eye = node
	assert_object(eye).override_failure_message("Natural Eye of Cthulhu did not spawn").is_not_null()
	assert_str(_last_text(ui)).is_equal(_fmt("Game.Announcement.HasAwoken", [_tr("NPCs.NPCName.EyeofCthulhu")]))
	if eye != null:
		eye.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame

	# Next natural dusk rolls the mechanical boss warning (Skeletron Prime).
	cycle.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	world.NaturalBossEyeRollOverrideForTest = 1
	world.NaturalBossMechRollOverrideForTest = 0
	world.NaturalBossMechChoiceOverrideForTest = 3
	cycle.SetMinutes(1169.5)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.ClearChatMonitor()
	cycle.SetMinutes(1170.2)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(world.NaturalMechPendingForTest)).is_equal("SkeletronPrime")
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.30"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	cycle.SetMinutes(1251.5)
	await get_tree().process_frame
	await get_tree().process_frame
	var prime: Node = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "SkeletronPrime":
			prime = node
	assert_object(prime).override_failure_message("Natural Skeletron Prime did not spawn").is_not_null()
	if prime != null:
		prime.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	await Helper.dispose_world(self, world)


func test_temporary_season_victory_days_after_moon_wave_15() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = holder[2]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	events.set_process(false)

	# Pumpkin Moon wave 15 reached -> next dawn starts the temporary Halloween day.
	cycle.SetMinutes(1200.0)
	await get_tree().process_frame
	await get_tree().process_frame
	events.StartPumpkinMoon()
	assert_int(int(events.MoonEventWave)).is_equal(1)
	for _i in range(14):
		events.CompleteMoonEventWaveForTest()
	assert_int(int(events.MoonEventWave)).is_equal(15)
	assert_bool(bool(events.PumpkinMoonWave15ReachedForTest)).is_true()
	ui.ClearChatMonitor()
	cycle.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.TemporaryHalloweenDayActive)).override_failure_message(
		"Pumpkin Moon wave 15 must force Halloween for the next day").is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.StartedVictoryHalloween"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	events.StopMoonEvent(true)
	await get_tree().process_frame
	ui.ClearChatMonitor()

	# Following dawn ends the temporary Halloween day.
	cycle.SetMinutes(1200.0)
	await get_tree().process_frame
	await get_tree().process_frame
	cycle.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.TemporaryHalloweenDayActive)).is_false()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.EndedVictoryHalloween"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()

	# Frost Moon wave 15 reached -> next dawn starts the temporary Christmas day.
	cycle.SetMinutes(1200.0)
	await get_tree().process_frame
	await get_tree().process_frame
	events.StartFrostMoon()
	for _i in range(14):
		events.CompleteMoonEventWaveForTest()
	assert_int(int(events.MoonEventWave)).is_equal(15)
	assert_bool(bool(events.FrostMoonWave15ReachedForTest)).is_true()
	ui.ClearChatMonitor()
	cycle.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.TemporaryXmasDayActive)).override_failure_message(
		"Frost Moon wave 15 must force Christmas for the next day").is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.StartedVictoryXmas"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	events.StopMoonEvent(true)
	await get_tree().process_frame
	ui.ClearChatMonitor()

	# Following dawn ends the temporary Christmas day.
	cycle.SetMinutes(1200.0)
	await get_tree().process_frame
	await get_tree().process_frame
	cycle.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.TemporaryXmasDayActive)).is_false()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.EndedVictoryXmas"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()

	await Helper.dispose_world(self, world)


func test_boss_town_npc_player_death_housing_and_endgame_chat() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	var events = world.WorldEvents
	ui.ClearChatMonitor()

	# King Slime awakens + is defeated using vanilla Announcement keys/colour.
	var king = world.SpawnManager.SpawnBossNearPlayer("KingSlime")
	assert_object(king).is_not_null()
	await get_tree().process_frame
	var king_name := _tr("NPCs.NPCName.KingSlime")
	assert_str(_last_text(ui)).is_equal(_fmt("Game.Announcement.HasAwoken", [king_name]))
	assert_bool(_last_color(ui).is_equal_approx(BOSS_OR_EVENT)).is_true()
	king.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _fmt("Game.Announcement.HasBeenDefeated_Single", [king_name]), BOSS_OR_EVENT)).override_failure_message(
		"King Slime defeat line missing; feed: %s" % _feed_dump(ui)).is_true()

	# Twins: one "The Twins have awoken!" line, no defeat line for the first twin,
	# then plural "The Twins have been defeated!" for the last one.
	ui.ClearChatMonitor()
	var twins_lead = world.SpawnManager.SpawnBossNearPlayer("TheTwins")
	assert_object(twins_lead).is_not_null()
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Twins must announce exactly once, not once per eye").is_equal(1)
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.48"))
	var twins: Array = []
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) in ["Retinazer", "Spazmatism"]:
			twins.append(node)
	assert_int(twins.size()).is_equal(2)
	twins[0].Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"A surviving twin suppresses the defeat announcement").is_equal(1)
	twins[1].Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _fmt("Game.Announcement.HasBeenDefeated_Plural",
		[_tr("Main.Enemies.TheTwins")]), BOSS_OR_EVENT)).override_failure_message(
			"Twins defeat must use plural announcement in BossOrEvent").is_true()

	# Dungeon Guardian has no vanilla chat announcement (awaken or defeat).
	ui.ClearChatMonitor()
	var guardian = world.SpawnManager.SpawnBossNearPlayer("DungeonGuardian")
	assert_object(guardian).is_not_null()
	await get_tree().process_frame
	guardian.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Dungeon Guardian must stay silent").is_equal(0)

	# Moon Lord awake/defeat naming uses Enemies.MoonLord. A direct Celestial Sigil
	# summon emits ImpendingDoom first, then the awoken line.
	ui.ClearChatMonitor()
	var moon = world.SpawnManager.SpawnBossNearPlayer("MoonLord")
	assert_object(moon).is_not_null()
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Legacy.LegacyMisc.52"), WORLD)).override_failure_message(
		"Direct Moon Lord summon must print LegacyMisc.52 in World").is_true()
	assert_str(_last_text(ui)).is_equal(_fmt("Game.Announcement.HasAwoken", [_tr("Main.Enemies.MoonLord")]))
	moon.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _fmt("Game.Announcement.HasBeenDefeated_Single",
		[_tr("Main.Enemies.MoonLord")]), BOSS_OR_EVENT)).is_true()

	# Plantera first kill screams; hardmode mech trio completion line.
	ui.ClearChatMonitor()
	var plantera = world.SpawnManager.SpawnBossAt("Plantera", player.global_position + Vector3(0, 4, -8))
	assert_object(plantera).is_not_null()
	await get_tree().process_frame
	plantera.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Legacy.LegacyMisc.33"), WORLD)).override_failure_message(
		"First Plantera kill must print LegacyMisc.33 in World").is_true()

	world.SetHardmodeForTest(true)
	ui.ClearChatMonitor()
	for boss_id in ["TheDestroyer", "TheTwins", "SkeletronPrime"]:
		var spawned = null
		if str(boss_id) == "TheTwins":
			spawned = world.SpawnManager.SpawnBossNearPlayer("TheTwins")
		else:
			spawned = world.SpawnManager.SpawnBossAt(str(boss_id), player.global_position + Vector3(3, 5, -8))
		assert_object(spawned).override_failure_message("Could not spawn " + str(boss_id)).is_not_null()
		await get_tree().process_frame
		for node in get_tree().get_nodes_in_group("boss"):
			if is_instance_valid(node) and (str(node.TypeId) == str(boss_id) or (str(boss_id) == "TheTwins" and str(node.TypeId) in ["Retinazer", "Spazmatism"])):
				if not node.IsDead:
					node.Health.Kill()
		await get_tree().process_frame
		await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Legacy.LegacyMisc.32"), WORLD)).override_failure_message(
		"Last mechanical boss must print LegacyMisc.32 in World").is_true()

	# Lunatic Cultist defeat starts the Celestial invasion announcement.
	ui.ClearChatMonitor()
	var cultist = world.SpawnManager.SpawnBossAt("LunaticCultist", player.global_position + Vector3(0, 4, -8))
	assert_object(cultist).is_not_null()
	await get_tree().process_frame
	cultist.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _tr("Legacy.LegacyMisc.43"), BOSS_OR_EVENT)).override_failure_message(
		"Lunatic Cultist defeat must print LegacyMisc.43 in BossOrEvent").is_true()

	# Town NPC natural arrival (homeless variants) then death line.
	player.GiveItem("SilverCoin", 50)
	ui.ClearChatMonitor()
	world.AdvanceTownNpcArrivalsForTest(20.0)
	await get_tree().process_frame
	var merchant: Node = null
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and str(node.TypeId) == "Merchant":
			merchant = node
			break
	assert_object(merchant).override_failure_message("Merchant did not arrive").is_not_null()
	var full_name := _fmt("Main.Game.NPCTitle", [str(merchant.GivenName), _tr("NPCs.NPCName.Merchant")])
	var matched_arrival := false
	for i in range(6):
		if _last_text(ui) == _fmt("Game.Announcement.HomelessArrived_%d" % i, [full_name]):
			matched_arrival = true
			break
	assert_bool(matched_arrival).override_failure_message(
		"Town arrival must use vanilla HomelessArrived_0..5, got '%s'" % _last_text(ui)).is_true()
	assert_bool(_last_color(ui).is_equal_approx(Color8(50, 125, 255))).is_true()
	merchant.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui, _fmt("Legacy.LegacyMisc.19", [full_name]), DEATH)).override_failure_message(
		"Town NPC death must print LegacyMisc.19 in ChatColors.Death").is_true()
	await Helper.dispose_world(self, world)

	# Wall of Flesh Hardmode release + player death line in a fresh pre-Hardmode world.
	var holder2: Array = await _spawn_world()
	var world2: Node = holder2[0]
	var player2: CharacterBody3D = holder2[1]
	var ui2: Node = holder2[2]
	ui2.ClearChatMonitor()
	world2.StartMoonLordCountdown()
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui2, _tr("Legacy.LegacyMisc.52"), WORLD)).override_failure_message(
		"StartMoonLordCountdown must print LegacyMisc.52 in World").is_true()
	world2.SpawnManager.ClearPendingBossSpawn()
	ui2.ClearChatMonitor()
	var wof = world2.SpawnManager.SpawnBossNearPlayer("WallOfFlesh")
	assert_object(wof).is_not_null()
	await get_tree().process_frame
	wof.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_has_line_with_color(ui2, _tr("Legacy.LegacyMisc.15"), WORLD)).override_failure_message(
		"Wall of Flesh must print LegacyMisc.15 in World").is_true()
	assert_bool(_has_line_with_color(ui2, _fmt("Game.Announcement.HasBeenDefeated_Single",
		[_tr("NPCs.NPCName.WallofFlesh")]), BOSS_OR_EVENT)).override_failure_message(
			"Wall of Flesh defeat line missing; feed: %s" % _feed_dump(ui2)).is_true()

	ui2.ClearChatMonitor()
	player2.Health = 1
	player2.ApplyDrowningDamage(5)
	await get_tree().process_frame
	assert_str(_last_text(ui2)).override_failure_message(
		"Player death must print DeathText.Slain").is_equal(
			_fmt("Main.DeathText.Slain", [str(player2.PlayerName)]))
	assert_bool(_last_color(ui2).is_equal_approx(PLAYER_DEATH)).override_failure_message(
		"Player death chat must use (225, 25, 25)").is_true()

	# Housing failure feedback is ChatColors.ServerMessage, not custom green/red lines.
	ui2.ClearChatMonitor()
	var local_cell: Vector3i = Vector3i(world2.Terrain.to_local(player2.global_position).floor())
	var solid_cell := local_cell + Vector3i(0, -8, 0)
	for _i in range(40):
		if world2.GetVoxelModel(solid_cell) != 0:
			break
		solid_cell += Vector3i(0, -1, 0)
	var solid_world: Vector3 = world2.Terrain.to_global(Vector3(solid_cell) + Vector3(0.5, 0.5, 0.5))
	assert_bool(ui2.HousingQueryAtWorld(solid_world)).is_false()
	await get_tree().process_frame
	assert_str(_last_text(ui2)).is_equal(str(ui2.LastHousingMessage))
	assert_bool(_last_color(ui2).is_equal_approx(SERVER_MESSAGE)).override_failure_message(
		"Vanilla housing feedback uses ChatColors.ServerMessage").is_true()

	# Each defeated Celestial Pillar prints the next MessageLunarApocalypse line;
	# the fourth switches to StartImpendingDoom (LegacyMisc.52, World).
	ui2.ClearChatMonitor()
	var pillar_types := ["SolarPillar", "VortexPillar", "NebulaPillar", "StardustPillar"]
	var pillar_lines := ["Legacy.LegacyMisc.44", "Legacy.LegacyMisc.45", "Legacy.LegacyMisc.46"]
	for i in range(pillar_types.size()):
		var pillar = world2.SpawnManager.SpawnBossAt(pillar_types[i],
			player2.global_position + Vector3(7 + i * 2, 5, -9))
		assert_object(pillar).override_failure_message("Could not spawn " + pillar_types[i]).is_not_null()
		await get_tree().process_frame
		pillar.Health.Kill()
		await get_tree().process_frame
		await get_tree().process_frame
		if i < pillar_lines.size():
			assert_str(_last_text(ui2)).override_failure_message(
				"Pillar %d must print %s; feed: %s" % [i + 1, pillar_lines[i], _feed_dump(ui2)]
			).is_equal(_tr(pillar_lines[i]))
			assert_bool(_last_color(ui2).is_equal_approx(BOSS_OR_EVENT)).is_true()
		else:
			assert_str(_last_text(ui2)).override_failure_message(
				"Fourth pillar must print ImpendingDoom; feed: %s" % _feed_dump(ui2)
			).is_equal(_tr("Legacy.LegacyMisc.52"))
			assert_bool(_last_color(ui2).is_equal_approx(WORLD)).is_true()
	world2.SpawnManager.ClearPendingBossSpawn()

	await Helper.dispose_world(self, world2)
