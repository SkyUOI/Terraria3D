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

	events.InvasionApproachSideOverrideForTest = 0
	var rows := [
		["GoblinArmy", "Legacy.LegacyMisc.3", "Legacy.LegacyMisc.0", "Legacy.LegacyMisc.1"],
		["FrostLegion", "Legacy.LegacyMisc.7", "Legacy.LegacyMisc.4", "Legacy.LegacyMisc.5"],
		["PirateInvasion", "Legacy.LegacyMisc.27", "Legacy.LegacyMisc.24", "Legacy.LegacyMisc.25"],
		["MartianMadness", "Legacy.LegacyMisc.41", "Legacy.LegacyMisc.42", ""],
	]
	for row in rows:
		ui.ClearChatMonitor()
		events.StartInvasion(str(row[0]))
		await get_tree().process_frame
		await get_tree().process_frame
		if str(row[3]) != "":
			assert_bool(_has_line_with_color(ui, _tr(str(row[3])), BOSS_OR_EVENT)).override_failure_message(
				"%s must print directional approach warning %s before arrival; feed: %s" % [
					str(row[0]), str(row[3]), _feed_dump(ui)]).is_true()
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
	# Vanilla DD2Event.StartInvasion holds wave 1 spawning/text for 300 ticks (5 s).
	assert_bool(bool(events.OldOnesArmyInitialHoldActive)).is_true()
	assert_bool(_has_line_with_color(ui, wave_one, DD2_WAVE)).override_failure_message(
		"Wave 1 roster must wait for the 5 s DD2 initial spawning hold").is_false()
	events.SkipOldOnesArmyInitialHoldForTest()
	await get_tree().process_frame
	await get_tree().process_frame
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
	events.SkipOldOnesArmyInitialHoldForTest()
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
	events.SkipOldOnesArmyInitialHoldForTest()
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
	# Enclosed 9x5x9 bedroom (vanilla Player.CheckSpawn StartRoomCheck): 405 interior cells.
	var room_origin := base + Vector3i(-4, 1, -4)
	var room_size := Vector3i(9, 5, 9)
	for x in range(room_origin.x - 1, room_origin.x + room_size.x + 1):
		for y in range(room_origin.y - 1, room_origin.y + room_size.y + 1):
			for z in range(room_origin.z - 1, room_origin.z + room_size.z + 1):
				var inside: bool = x >= room_origin.x and x < room_origin.x + room_size.x \
					and y >= room_origin.y and y < room_origin.y + room_size.y \
					and z >= room_origin.z and z < room_origin.z + room_size.z
				tool.set_voxel(Vector3i(x, y, z), 0 if inside else stone)
	await get_tree().process_frame
	await get_tree().process_frame
	# House wall panels on the room boundary faces (vanilla house walls).
	var bedroom_walls := [
		[room_origin + Vector3i(-1, 2, 4), Vector3i.RIGHT],
		[room_origin + Vector3i(room_size.x, 2, 4), Vector3i.LEFT],
		[room_origin + Vector3i(4, 2, -1), Vector3i.BACK],
		[room_origin + Vector3i(4, 2, room_size.z), Vector3i.FORWARD],
	]
	for entry in bedroom_walls:
		assert_bool(world.Walls.PlaceWall(entry[0], entry[1], "WoodWall")).is_true()
	var bed_cell := room_origin + Vector3i(4, 0, 4)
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
	player.SetThirdPersonView(false)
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
	assert_bool(bool(player.IsDead)).override_failure_message(
		"Player must enter IsDead state after drowning").is_true()
	player.CompleteRespawnForTest()
	for _i in range(5):
		await get_tree().process_frame
	assert_bool(player.global_position.distance_to(saved_spawn) < 1.0).override_failure_message(
		"Player did not respawn at the bed spawn point; pos=%s spawn=%s" % [
			str(player.global_position), str(saved_spawn)]).is_true()
	assert_bool(bool(player.HasBedSpawnPoint)).is_true()

	# Vanilla Player.CheckSpawn bedroom failure lines (ChatColors.ServerMessage).
	player.ClearBedSpawnPoint(false)
	var natural_cell := room_origin + Vector3i(-1, 2, 3)
	assert_bool(world.Walls.PlaceWall(natural_cell, Vector3i.RIGHT, "CaveWallUnsafe")).is_true()
	await get_tree().process_frame
	ui.ClearChatMonitor()
	assert_bool(player.TryUseChairAt(click_point)).is_true()
	assert_bool(bool(player.HasBedSpawnPoint)).is_false()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Game.BedRoomHasUnsafeWalls"))
	assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()
	assert_bool(world.Walls.RemoveWall(natural_cell, Vector3i.RIGHT)).is_true()
	for entry in bedroom_walls:
		assert_bool(world.Walls.RemoveWall(entry[0], entry[1])).is_true()
	await get_tree().process_frame
	ui.ClearChatMonitor()
	assert_bool(player.TryUseChairAt(click_point)).is_true()
	assert_bool(bool(player.HasBedSpawnPoint)).is_false()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Game.BedRoomHasHolesInWall"))
	assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()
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

	# Vanilla UnspawnTravelNPC keeps the merchant while the player is inside its
	# no-despawn rectangle (1920x1200 px -> 32 m x 20 m in 3D).
	ui.ClearChatMonitor()
	cycle.SetMinutes(1081.0)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(merchant) and not merchant.is_queued_for_deletion()).override_failure_message(
		"Travelling Merchant must not depart while the player is nearby").is_true()

	# Moving out of range after vanilla 18:00 (time > 48600) departs with LegacyMisc.35.
	player.global_position += Vector3(0.0, 40.0, 0.0)
	ui.ClearChatMonitor()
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
	player2.DeathTextRollOverrideForTest = 2
	player2.Breath = 0.0
	player2.Health = 1
	player2.ApplyDrowningDamage(5)
	await get_tree().process_frame
	assert_bool(bool(player2.IsDead)).is_true()
	player2.CompleteRespawnForTest()
	assert_str(_last_text(ui2)).override_failure_message(
		"Player drowning death must print DeathText.Drowned_2").is_equal(
			_fmt("Main.DeathText.Drowned_2", [str(player2.PlayerName)]))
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


func test_player_death_text_causes_by_damage_source() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	player.Godmode = false
	player.DeathTextRollOverrideForTest = 2
	var player_name := str(player.PlayerName)
	var red := Color8(255, 0, 0)

	# Drowning (PlayerDeathReason.ByOther(1)): vanilla Drowned_1..7.
	ui.ClearChatMonitor()
	player.Health = 1
	player.Breath = 0.0
	player.ApplyDrowningDamage(5)
	await get_tree().process_frame
	assert_int(int(player.LastDeathCauseForTest)).is_equal(1)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Drowned_2")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Drowned_2", [player_name]))
	assert_bool(_last_color(ui).is_equal_approx(PLAYER_DEATH)).is_true()
	var death_lines := 0
	for i in range(int(ui.StatusFeedCount)):
		if str(ui.StatusFeedText(i)) == _fmt("Main.DeathText.Drowned_2", [player_name]):
			death_lines += 1
	assert_int(death_lines).override_failure_message(
		"Player death must print exactly one vanilla death chat line").is_equal(1)
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()

	# Suffocation (ByOther(7)): vanilla Suffocated_1..2.
	player.Health = 1
	player.Breath = 200.0
	player.ApplyBuff("Suffocation", 5.0)
	ui.ClearChatMonitor()
	player.ApplySuffocationDamage(5)
	await get_tree().process_frame
	assert_int(int(player.LastDeathCauseForTest)).is_equal(7)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Suffocated_2")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Suffocated_2", [player_name]))
	player.RemoveBuff("Suffocation")
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()

	# Lava (ByOther(2)): vanilla Lava_1..5.
	player.Health = 1
	player.Breath = 200.0
	player.SetFallStateForTest(false, player.global_position.y)
	player.ResetDamageInvincibilityForTest()
	var lava_cell := Vector3i(
		floori(player.global_position.x / 0.5),
		floori(player.global_position.y / 0.5),
		floori(player.global_position.z / 0.5))
	world.FluidSystem.SetSimulationCell(lava_cell, 2, 255)
	ui.ClearChatMonitor()
	player.TakeDamage(50, Vector3.ZERO, 0.0, 5)
	await get_tree().process_frame
	world.FluidSystem.ClearSimulation()
	assert_int(int(player.LastDeathCauseForTest)).is_equal(2)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Lava_2")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Lava_2", [player_name]))
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()

	# Fall (ByOther(0)): vanilla Fell_1..9.
	player.Health = 1
	player.Breath = 200.0
	player.ResetDamageInvincibilityForTest()
	player.SetFallStateForTest(true, player.global_position.y + 20.0)
	ui.ClearChatMonitor()
	player.TakeDamage(50, Vector3.ZERO, 0.0, 4)
	await get_tree().process_frame
	player.SetFallStateForTest(false, player.global_position.y)
	assert_int(int(player.LastDeathCauseForTest)).is_equal(0)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Fell_2")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Fell_2", [player_name]))
	assert_bool(_last_color(ui).is_equal_approx(PLAYER_DEATH)).is_true()
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()

	# OnFire/Frostburn DoT death -> ByOther(8) Burned_1..4.
	player.Health = 1
	player.Breath = 200.0
	player.SetFallStateForTest(false, player.global_position.y)
	player.ApplyBuff("OnFire", 5.0)
	ui.ClearChatMonitor()
	player.ApplyBuffDamage(6)
	await get_tree().process_frame
	player.RemoveBuff("OnFire")
	assert_int(int(player.LastDeathCauseForTest)).is_equal(8)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Burned_2")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Burned_2", [player_name]))
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()

	# Poisoned DoT death -> ByOther(9) DeathText.Poisoned.
	player.Health = 1
	player.ApplyBuff("Poisoned", 5.0)
	ui.ClearChatMonitor()
	player.ApplyBuffDamage(3)
	await get_tree().process_frame
	player.RemoveBuff("Poisoned")
	assert_int(int(player.LastDeathCauseForTest)).is_equal(9)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.Poisoned")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Poisoned", [player_name]))
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()

	# Generic contact damage has no mapped ByOther cause -> DeathText.Slain.
	player.Health = 1
	player.Breath = 200.0
	player.ResetDamageInvincibilityForTest()
	player.SetFallStateForTest(false, player.global_position.y)
	ui.ClearChatMonitor()
	player.TakeDamage(50, Vector3.ZERO, 0.0, 6)
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.Slain", [player_name]))
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()

	# NPC contact damage -> DeathSource.NPC using vanilla DeathTextGeneric + NPC name.
	player.DeathTextGenericRollOverrideForTest = 1
	var world_name := str(world.WorldDisplayName)
	if world_name.is_empty():
		world_name = str(world.WorldName)
	player.Health = 1
	player.Breath = 200.0
	player.ResetDamageInvincibilityForTest()
	player.SetFallStateForTest(false, player.global_position.y)
	var zombie = load("res://src/entities/enemies/green_slime.tscn").instantiate()
	zombie.TypeId = "Zombie"
	zombie.Player = player
	zombie.position = player.global_position + Vector3.UP * 5.0
	world.add_child(zombie)
	zombie.set_physics_process(false)
	zombie.Ai.set_physics_process(false)
	zombie.ContactDamage = 999
	ui.ClearChatMonitor()
	for child in zombie.get_children():
		if child is Area3D and child.name == "ContactArea":
			child.body_entered.emit(player)
	await get_tree().process_frame
	var zombie_name := _tr("NPCs.NPCName.Zombie")
	var generic_slain := _fmt("Main.DeathTextGeneric.Slain", [player_name, world_name])
	var expected_npc := _fmt("Main.DeathSource.NPC", [generic_slain, zombie_name])
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathSource.NPC")
	assert_int(int(player.LastDeathSourceKindForTest)).is_equal(1)
	assert_str(str(player.LastDeathNpcNameForTest)).is_equal(zombie_name)
	assert_str(str(player.LastDeathTextForTest)).is_equal(expected_npc)
	assert_str(_last_text(ui)).is_equal(expected_npc)
	assert_bool(_last_color(ui).is_equal_approx(PLAYER_DEATH)).is_true()
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()
	zombie.queue_free()
	await get_tree().process_frame

	# Hostile projectile damage -> DeathSource.Projectile with vanilla ProjectileName.
	player.Health = 1
	player.Breath = 200.0
	player.ResetDamageInvincibilityForTest()
	player.SetFallStateForTest(false, player.global_position.y)
	ui.ClearChatMonitor()
	var projectile = load("res://src/items/BossHazardProjectile.cs").new()
	projectile.Damage = 999
	projectile.TargetPlayer = player
	projectile.SpriteName = "Projectile_83"
	projectile.Radius = 1.5
	projectile.DisableTerrainCollision = true
	world.add_child(projectile)
	projectile.global_position = player.global_position + Vector3.UP * 0.7
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	var eye_laser := _tr("Projectiles.ProjectileName.EyeLaser")
	var expected_proj := _fmt("Main.DeathSource.Projectile", [generic_slain, eye_laser])
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathSource.Projectile")
	assert_int(int(player.LastDeathSourceKindForTest)).is_equal(2)
	assert_str(str(player.LastDeathProjectileNameForTest)).is_equal(eye_laser)
	assert_str(str(player.LastDeathTextForTest)).is_equal(expected_proj)
	assert_str(_last_text(ui)).is_equal(expected_proj)
	assert_bool(_last_color(ui).is_equal_approx(PLAYER_DEATH)).is_true()
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()

	# Unowned mechanism trap projectile (MagicProjectile) -> DeathSource.Projectile.
	player.Health = 1
	player.Breath = 200.0
	player.ResetDamageInvincibilityForTest()
	player.SetFallStateForTest(false, player.global_position.y)
	ui.ClearChatMonitor()
	var trap = load("res://src/items/MagicProjectile.cs").new()
	trap.name = "TrapProjectile_DartTrap"
	trap.OwnerPlayer = null
	trap.Damage = 999
	trap.CollisionRadius = 1.5
	trap.LifeSeconds = 2.0
	trap.Velocity = Vector3.ZERO
	trap.Kind = 1
	world.add_child(trap)
	trap.global_position = player.global_position + Vector3.UP * 0.7
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	var dart_name := _tr("Projectiles.ProjectileName.PoisonDart")
	var expected_trap := _fmt("Main.DeathSource.Projectile", [generic_slain, dart_name])
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathSource.Projectile")
	assert_int(int(player.LastDeathSourceKindForTest)).is_equal(2)
	assert_str(str(player.LastDeathProjectileNameForTest)).is_equal(dart_name)
	assert_str(str(player.LastDeathTextForTest)).is_equal(expected_trap)
	assert_str(_last_text(ui)).is_equal(expected_trap)
	assert_bool(_last_color(ui).is_equal_approx(PLAYER_DEATH)).is_true()
	assert_bool(bool(player.IsDead)).is_true()
	player.CompleteRespawnForTest()
	if is_instance_valid(trap) and not trap.is_queued_for_deletion():
		trap.queue_free()

	await Helper.dispose_world(self, world)


func _find_world_shadow_orbs() -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and bool(node.IsWorldShadowOrb):
			result.append(node)
	return result


func test_announcement_box_pink_chat_and_shadow_orb_smash_lines() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	var pink := Color8(255, 175, 255)

	# Announcement Box (Wiring.cs tile 425): wire pulse prints MessageText in XNA Color.Pink.
	var wiring = world.Wiring
	var box_cell := Vector3i(0, 6, 0)
	wiring.AddDevice(box_cell, "AnnouncementBox")
	wiring.SetAnnouncementBoxText(box_cell, "Line One\nLine Two")
	var box_wire_source := box_cell + Vector3i.RIGHT
	wiring.PlaceWireColor(box_cell, 0)
	wiring.PlaceWireColor(box_wire_source, 0)
	ui.ClearChatMonitor()
	assert_bool(wiring.TriggerAtColor(box_wire_source, 0) > 0).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal("Line Two")
	assert_bool(_has_line_with_color(ui, "Line One", pink)).override_failure_message(
		"Announcement Box line 1 must use XNA Color.Pink; feed: %s" % _feed_dump(ui)).is_true()
	assert_bool(_has_line_with_color(ui, "Line Two", pink)).is_true()

	# Empty/whitespace box text is silent.
	wiring.SetAnnouncementBoxText(box_cell, "   ")
	ui.ClearChatMonitor()
	wiring.TriggerAtColor(box_wire_source, 0)
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).is_equal(0)

	# WorldGen.KillTile tile 31: first/second orb smash print LegacyMisc.10/11 in World;
	# third smash summons Eater of Worlds (Corruption world) and resets the count.
	var orbs := _find_world_shadow_orbs()
	assert_int(orbs.size()).override_failure_message(
		"World should contain 3 breakable Shadow Orbs / Crimson Hearts; found %d" % orbs.size()).is_greater_equal(3)
	if orbs.size() >= 3:
		var first: Node = orbs[0]
		var second: Node = orbs[1]
		var third: Node = orbs[2]
		var crimson := bool(first.WorldOrbCrimson)
		var boss_id := "BrainOfCthulhu" if crimson else "EaterOfWorlds"
		player.ClearMainInventory()
		player.GiveItem("Picksaw", 1)
		player.SelectItemById("Picksaw")
		ui.ClearChatMonitor()
		for _hit in range(4):
			if not is_instance_valid(first) or first.is_queued_for_deletion(): break
			player.HitVoxelWithTool(first.VoxelPos, "Picksaw")
			await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(not is_instance_valid(first) or first.is_queued_for_deletion()).override_failure_message(
			"Pickaxe must break the Shadow Orb furniture").is_true()
		assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.10"))
		assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
		assert_bool(bool(world.ShadowOrbSmashedForTest)).is_true()
		ui.ClearChatMonitor()
		for _hit in range(4):
			if not is_instance_valid(second) or second.is_queued_for_deletion(): break
			player.HitVoxelWithTool(second.VoxelPos, "Picksaw")
			await get_tree().process_frame
		await get_tree().process_frame
		assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.11"))
		assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
		# Third smash summons the evil boss and prints its vanilla awoken line; no 10/11 line.
		ui.ClearChatMonitor()
		for _hit in range(4):
			if not is_instance_valid(third) or third.is_queued_for_deletion(): break
			player.HitVoxelWithTool(third.VoxelPos, "Picksaw")
			await get_tree().process_frame
		await get_tree().process_frame
		var orb_boss: Node = null
		for node in get_tree().get_nodes_in_group("boss"):
			if is_instance_valid(node) and str(node.TypeId) == boss_id:
				orb_boss = node
				break
		assert_object(orb_boss).override_failure_message(
			"Third Shadow Orb smash must summon %s" % boss_id).is_not_null()
		assert_int(int(world.ShadowOrbSmashCountForTest)).is_equal(0)
		assert_bool(ui.StatusFeedCount == 0 or
			_last_text(ui) != _tr("Legacy.LegacyMisc.10") and _last_text(ui) != _tr("Legacy.LegacyMisc.11")).is_true()
	await Helper.dispose_world(self, world)


func _use_item_by_id(player: CharacterBody3D, item_id: String) -> void:
	player.ResetItemUseCooldownForTest()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.UseSelectedItem()


func test_vanilla_unlock_books_satchel_and_pet_licenses_chat() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	var npc_travel := Color8(50, 125, 255)
	world.ResetVanillaWorldUnlocksForTest()

	# Advanced Combat Techniques (4382): first use sets NPC.combatBookWasUsed and
	# prints Misc.CombatBookUsed in ChatColors.World; later uses are silent and not consumed.
	ui.ClearChatMonitor()
	_use_item_by_id(player, "CombatBook")
	assert_bool(bool(world.CombatBookUsed)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.CombatBookUsed"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	assert_int(int(player.CountInventoryItem("CombatBook"))).is_equal(0)

	ui.ClearChatMonitor()
	_use_item_by_id(player, "CombatBook")
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Using an already-used Combat Book must be silent").is_equal(0)
	assert_int(int(player.CountInventoryItem("CombatBook"))).override_failure_message(
		"Already-used Combat Book must not be consumed").is_equal(1)

	# Volume Two (5336): Misc.CombatBookVolumeTwoUsed resolves {$Misc.CombatBookUsed}.
	ui.ClearChatMonitor()
	_use_item_by_id(player, "CombatBookVolumeTwo")
	assert_bool(bool(world.CombatBookVolumeTwoUsed)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.CombatBookUsed"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()

	# Peddler's Satchel (5343): sets NPC.peddlersSatchelWasUsed and prints Misc.PeddlersSatchelUsed.
	ui.ClearChatMonitor()
	_use_item_by_id(player, "PeddlersSatchel")
	assert_bool(bool(world.PeddlersSatchelUsed)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.PeddlersSatchelUsed"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	assert_int(int(player.CountInventoryItem("PeddlersSatchel"))).is_equal(0)

	# Cat License (4829): first use unlocks the cat and prints Misc.LicenseCatUsed;
	# the cat then moves in with the vanilla HasArrived line in ChatColors.NPCTravel.
	world.PetExchangeRollOverrideForTest = -1
	ui.ClearChatMonitor()
	_use_item_by_id(player, "LicenseCat")
	assert_bool(bool(world.BoughtCat)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.LicenseCatUsed"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	assert_int(int(player.CountInventoryItem("LicenseCat"))).is_equal(0)

	world.AdvanceTownNpcArrivalsForTest(20.0)
	await get_tree().process_frame
	var cat: Node = world.FindTownPet("TownCat")
	assert_object(cat).override_failure_message("Purchased TownCat did not arrive").is_not_null()
	if cat != null:
		var cat_full_name := _fmt("Main.Game.NPCTitle", [
			str(cat.GivenName), _tr("NPCs.NPCName.TownCat")])
		assert_str(_last_text(ui)).is_equal(_fmt("Game.Announcement.HasArrived", [cat_full_name]))
		assert_bool(_last_color(ui).is_equal_approx(npc_travel)).is_true()

		# Reusing the license with an existing pet rerolls its variation (PetExchangeSuccess).
		world.PetExchangeRollOverrideForTest = 1
		ui.ClearChatMonitor()
		_use_item_by_id(player, "LicenseCat")
		assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.PetExchangeSuccess"))
		assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
		assert_int(int(cat.TownPetVariationIndex)).is_equal(1)
		assert_str(str(cat.GivenName)).is_equal(_tr("Town.CatNames_Black.Luna"))

		# Same rolled variation fails (PetExchangeFail) and the license is still consumed.
		ui.ClearChatMonitor()
		_use_item_by_id(player, "LicenseCat")
		assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.PetExchangeFail"))
		assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
		assert_int(int(cat.TownPetVariationIndex)).is_equal(1)
		assert_int(int(player.CountInventoryItem("LicenseCat"))).is_equal(0)

	# Dog License (4830) and Bunny License (4910) print their vanilla unlock lines.
	ui.ClearChatMonitor()
	_use_item_by_id(player, "LicenseDog")
	assert_bool(bool(world.BoughtDog)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.LicenseDogUsed"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	# Bought flag set but dog not yet arrived: vanilla leaves a second license unused.
	ui.ClearChatMonitor()
	_use_item_by_id(player, "LicenseDog")
	assert_int(int(ui.StatusFeedCount)).is_equal(0)
	assert_int(int(player.CountInventoryItem("LicenseDog"))).is_equal(1)

	ui.ClearChatMonitor()
	_use_item_by_id(player, "LicenseBunny")
	assert_bool(bool(world.BoughtBunny)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Misc.LicenseBunnyUsed"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()

	await Helper.dispose_world(self, world)


func test_sign_multiline_editor_preserves_newlines_and_cancel() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 3, 0)
	for x in range(base.x - 4, base.x + 5):
		for z in range(base.z - 4, base.z + 5):
			tool.set_voxel(Vector3i(x, base.y, z), stone)
			for y in range(base.y + 1, base.y + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await get_tree().process_frame
	await get_tree().process_frame
	var sign_cell := base + Vector3i(0, 1, 2)
	player.ClearMainInventory()
	player.GiveItem("Sign", 1)
	assert_bool(player.SelectItemById("Sign")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(sign_cell)).is_true()
	var sign: Node3D = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Sign" and node.VoxelPos == sign_cell:
			sign = node
			break
	assert_object(sign).is_not_null()
	if sign == null:
		await Helper.dispose_world(self, world)
		return
	player.SitUp()
	player.rotation = Vector3.ZERO
	player.global_position = sign.global_position + Vector3(0.0, float(player.FeetOffsetY), 1.5)
	player.velocity = Vector3.ZERO
	player.SetThirdPersonView(false)
	await get_tree().process_frame
	await get_tree().process_frame
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).is_not_null()
	# Player faces -Z with the Sign 1.5 units ahead; the screen-center raycaster hits it.
	var click_point: Vector2 = get_tree().root.get_visible_rect().size * 0.5

	# Right-clicking a sign opens the multiline Sign.ReadSign editor; Save preserves
	# newlines, Cancel leaves the previous sign text untouched.
	ui.ClearChatMonitor()
	assert_bool(player.TryUseChairAt(click_point)).override_failure_message(
		"Clicking Sign should open the multiline editor").is_true()
	assert_bool(bool(ui.MultilinePromptOpen)).is_true()
	var edit := ui.find_child("MultilinePromptEdit", true, false) as TextEdit
	assert_object(edit).is_not_null()
	if edit != null:
		edit.text = "Line 1\nLine 2\nLine 3"
	var submit := ui.find_child("MultilinePromptSubmit", true, false)
	assert_object(submit).is_not_null()
	if submit != null:
		submit.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(bool(ui.MultilinePromptOpen)).is_false()
	assert_str(str(sign.SignText)).is_equal("Line 1\nLine 2\nLine 3")

	assert_bool(player.TryUseChairAt(click_point)).is_true()
	assert_bool(bool(ui.MultilinePromptOpen)).is_true()
	var edit2 := ui.find_child("MultilinePromptEdit", true, false) as TextEdit
	if edit2 != null:
		edit2.text = "Should not be saved"
	ui.HandleEscape()
	await get_tree().process_frame
	assert_bool(bool(ui.MultilinePromptOpen)).is_false()
	assert_str(str(sign.SignText)).is_equal("Line 1\nLine 2\nLine 3")
	await Helper.dispose_world(self, world)


func test_solar_tablet_bloody_tear_and_beach_ball_chat() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	events.HardmodeOverrideForTest = 1

	# Vanilla Player.ItemCheck_UseEventItems: Solar Tablet during the day starts the
	# eclipse and prints LegacyMisc.20 in ChatColors.World.
	cycle.SetMinutes(600.0)
	ui.ClearChatMonitor()
	_use_item_by_id(player, "SolarTablet")
	await get_tree().process_frame
	assert_bool(bool(events.IsSolarEclipse)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.20"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	assert_int(int(player.CountInventoryItem("SolarTablet"))).is_equal(0)

	# Already eclipsing: no duplicate line and the tablet is not consumed.
	ui.ClearChatMonitor()
	_use_item_by_id(player, "SolarTablet")
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).is_equal(0)
	assert_int(int(player.CountInventoryItem("SolarTablet"))).is_equal(1)
	events.StopEclipse()

	# Bloody Tear (Item 4271 "BloodMoonStarter") at night starts the Blood Moon and
	# prints LegacyMisc.8 in ChatColors.World.
	cycle.SetMinutes(1300.0)
	ui.ClearChatMonitor()
	_use_item_by_id(player, "BloodMoonStarter")
	await get_tree().process_frame
	assert_bool(bool(events.IsBloodMoon)).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMisc.8"))
	assert_bool(_last_color(ui).is_equal_approx(WORLD)).is_true()
	assert_int(int(player.CountInventoryItem("BloodMoonStarter"))).is_equal(0)

	# Already a Blood Moon: no duplicate line and the item is not consumed.
	ui.ClearChatMonitor()
	_use_item_by_id(player, "BloodMoonStarter")
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).is_equal(0)
	assert_int(int(player.CountInventoryItem("BloodMoonStarter"))).is_equal(1)
	events.EndBloodMoon()
	cycle.SetMinutes(600.0)
	events.HardmodeOverrideForTest = -1

	# Beach Ball (Item 859 -> Projectile 155): ai[1] > 10 on terrain contact broadcasts
	# Game.BallBounceResult in ChatColors.ServerMessage, then resets.
	_use_item_by_id(player, "BeachBall")
	await get_tree().process_frame
	var ball: Node = null
	for node in get_tree().get_nodes_in_group("beach_ball_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			ball = node
			break
	assert_object(ball).override_failure_message("Beach Ball use should spawn Projectile 155").is_not_null()
	assert_int(int(player.CountInventoryItem("BeachBall"))).is_equal(0)
	if ball != null:
		ui.ClearChatMonitor()
		for _i in range(10):
			ball.RegisterEntityHitForTest()
		ball.ContactTerrainForTest()
		await get_tree().process_frame
		assert_int(int(ui.StatusFeedCount)).override_failure_message(
			"10 hits must not broadcast BallBounceResult (vanilla requires >10)").is_equal(0)
		for _i in range(11):
			ball.RegisterEntityHitForTest()
		ball.ContactTerrainForTest()
		await get_tree().process_frame
		assert_str(_last_text(ui)).is_equal(_fmt("Main.Game.BallBounceResult", [
			_tr("Projectiles.ProjectileName.BeachBall"), 11]))
		assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).override_failure_message(
			"Game.BallBounceResult must use ChatColors.ServerMessage").is_true()

	await Helper.dispose_world(self, world)


func test_multiplayer_teleportation_potion_command_chat() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	var command_color := Color8(250, 250, 0)

	# No multiplayer session: Teleportation Potion prints nothing.
	ui.ClearChatMonitor()
	world.Network.NotifyLocalTeleportationPotion(player.global_position)
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).is_equal(0)

	# Host session with remote peers: MessageBuffer case 65 type 2 broadcasts
	# Game.HasTeleportedTo {user} {nearest other player} in ChatColors.Command.
	world.Network.SetupShowcaseSessionForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	var pa: Vector3 = world.Network.GetRemotePosition(2)
	var pb: Vector3 = world.Network.GetRemotePosition(3)
	var nearest_name := "Alice"
	if player.global_position.distance_squared_to(pb) < player.global_position.distance_squared_to(pa):
		nearest_name = "Bob"
	ui.ClearChatMonitor()
	world.Network.NotifyLocalTeleportationPotion(player.global_position)
	await get_tree().process_frame
	assert_str(_last_text(ui)).is_equal(_fmt("Main.Game.HasTeleportedTo", [
		str(player.PlayerName), nearest_name]))
	assert_bool(_last_color(ui).is_equal_approx(command_color)).override_failure_message(
		"Game.HasTeleportedTo must use ChatColors.Command (250,250,0)").is_true()

	await Helper.dispose_world(self, world)


func test_red_hat_skeletron_bench_taunts_and_death_line() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = holder[2]
	var terrain: VoxelTerrain = world.get_node("Terrarin")
	world.DayCycleNode.SetMinutes(1300.0)
	var red := Color8(255, 0, 0)

	# Build a flat arena so the Bench can be placed next to the player.
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var floor_cell := base + Vector3i(0, 3, 0)
	var tool := terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(floor_cell.x - 6, floor_cell.x + 7):
		for z in range(floor_cell.z - 6, floor_cell.z + 7):
			tool.set_voxel(Vector3i(x, floor_cell.y, z), stone)
			for y in range(floor_cell.y + 1, floor_cell.y + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await get_tree().process_frame

	var bench_cell := floor_cell + Vector3i(2, 1, 2)
	player.ClearMainInventory()
	player.GiveItem("Bench", 1)
	assert_bool(player.SelectItemById("Bench")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(bench_cell)).is_true()
	var bench: Node3D = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Bench" and node.VoxelPos == bench_cell:
			bench = node
			break
	assert_object(bench).override_failure_message("Bench placement missing").is_not_null()
	if bench == null:
		await Helper.dispose_world(self, world)
		return
	player.global_position = bench.global_position + Vector3(0.7, float(player.FeetOffsetY), 0.0)
	player.rotation = Vector3.ZERO
	player.velocity = Vector3.ZERO

	# Holding ClothierVoodooDoll with the Clothier nearby at night and sitting on a Bench
	# spawns Red Hat Skeletron (NPC.ai[3] = 1).
	Helper.ensure_town_npc(get_tree(), "Clothier", world, 6, -4)
	player.ClearMainInventory()
	player.GiveItem("ClothierVoodooDoll", 1)
	assert_bool(player.SelectItemById("ClothierVoodooDoll")).is_true()
	assert_bool(player.TrySitOnChair(bench)).is_true()
	ui.ClearChatMonitor()
	player.UpdateSittingForTest()
	await get_tree().process_frame
	var skeletron: Node = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Skeletron":
			skeletron = node
			break
	assert_object(skeletron).override_failure_message(
		"Bench + doll + Clothier at night must spawn Red Hat Skeletron").is_not_null()
	if skeletron != null:
		assert_bool(bool(skeletron.RedHatSkeletronMode)).is_true()
		skeletron.RedHatTauntRollOverrideForTest = 3
		ui.ClearChatMonitor()
		skeletron.SetSkeletronStateTimerForTest(799.0)
		for _i in range(4):
			await get_tree().physics_frame
		assert_bool(_has_line_with_color(ui, _tr("Game.SkeletronText.Taunt3"), red)).override_failure_message(
			"Red Hat Skeletron spin must print Taunt3 in (255,0,0); feed: %s" % _feed_dump(ui)).is_true()
		ui.ClearChatMonitor()
		skeletron.Health.Kill()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(_has_line_with_color(ui, _tr("Game.SkeletronText.Taunt1"), red)).override_failure_message(
			"Red Hat Skeletron death must print Taunt1 in (255,0,0); feed: %s" % _feed_dump(ui)).is_true()
	await Helper.dispose_world(self, world)
