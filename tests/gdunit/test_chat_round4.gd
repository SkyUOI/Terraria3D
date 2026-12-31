extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const SERVER_MESSAGE := Color8(255, 240, 20)
const DARKNESS_DANGER := Color8(200, 50, 50)
const DARKNESS_SAFE := Color8(50, 200, 50)


func _spawn_world(disable_player_physics: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var state: Dictionary = await Helper.spawn_clean_world(self, disable_player_physics)
	var world: Node = state["world"]
	var player: CharacterBody3D = state["player"]
	var ui: Control = world.get_node("MainGameUI")
	get_tree().current_scene = world
	world.SetWorldDifficulty("Classic")
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]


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


func _place_item(player: CharacterBody3D, item_id: String, cell: Vector3i) -> bool:
	if player.CountInventoryItem(item_id) < 1:
		player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))


func _find_furniture(furniture_id: String) -> Node3D:
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.FurnitureId) == furniture_id:
			return node
	return null


func _spawn_ball_with_item(player: CharacterBody3D, item_id: String) -> Node:
	player.ResetItemUseCooldownForTest()
	if player.CountInventoryItem(item_id) < 1:
		player.GiveItem(item_id, 2)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	var before: int = get_tree().get_nodes_in_group("golf_ball_projectile").size()
	player.UseSelectedItem()
	assert_int(get_tree().get_nodes_in_group("golf_ball_projectile").size()).is_equal(before + 1)
	for node in get_tree().get_nodes_in_group("golf_ball_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.Sunk):
			return node
	return null


func test_dontstarve_darkness_seed_flags_messages_damage_and_death() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	# Vanilla WorldSeedOption_DontStarve SpecialSeedNames + Everything dependency.
	for seed_text in ["the constant", "constant", "eye4aneye", "eye for an eye", "get fixed boi"]:
		var info := str(world.CreateAndReadDontStarveSeedFlagForTest("DarkProbe", str(seed_text)))
		assert_bool(info.begins_with("1:")).override_failure_message(
			"Seed '%s' must enable DontStarveWorld, got %s" % [str(seed_text), info]).is_true()
	var normal_info := str(world.CreateAndReadDontStarveSeedFlagForTest("DarkProbeNormal", "12345"))
	assert_bool(normal_info.begins_with("0:")).override_failure_message(
		"Normal seed must not enable DontStarveWorld, got %s" % normal_info).is_true()

	# Localized vanilla keys must resolve (not fall back to raw keys).
	for key in ["Main.Game.DarknessDanger", "Main.Game.DarknessSafe", "Main.Game.SpectateSinglePlayer",
			"Main.Game.SpectateNoTargets", "Main.Game.BallBounceResultGolf_Single",
			"Main.Game.BallBounceResultGolf_Plural", "Main.Game.BedTooCloseToWorldEdge",
			"Main.DeathText.DiedInTheDark", "Projectiles.ProjectileName.DirtGolfBall"]:
		assert_bool(_tr(key) != key).override_failure_message("Missing localization key " + key).is_true()

	world.SetDontStarveTestControls(true, true, false)
	world.SetDontStarveWorldForTest(true)
	world.SetGetGoodWorldForTest(false)
	ui.ClearChatMonitor()
	await get_tree().process_frame

	# Safe: timer stays -1 and nothing is printed.
	world.AdvanceDontStarveDarknessTicksForTest(61)
	assert_int(world.DontStarveDarknessTimerForTest).is_equal(-1)
	assert_int(int(ui.StatusFeedCount)).is_equal(0)

	# Darkness: original dealer checks >= 60 before incrementing, so the 62nd dark
	# tick prints Game.DarknessDanger in (200, 50, 50).
	world.SetDontStarveTestControls(false, true, false)
	world.AdvanceDontStarveDarknessTicksForTest(61)
	assert_int(world.DontStarveDarknessTimerForTest).is_equal(60)
	assert_bool(bool(world.DontStarveSaidMessageForTest)).is_false()
	assert_int(int(ui.StatusFeedCount)).is_equal(0)
	world.AdvanceDontStarveDarknessTicksForTest(1)
	assert_bool(bool(world.DontStarveSaidMessageForTest)).is_true()
	assert_int(int(world.DontStarveDangerMessagesForTest)).is_equal(1)
	assert_str(_last_text(ui)).is_equal(_tr("Main.Game.DarknessDanger"))
	assert_bool(_last_color(ui).is_equal_approx(DARKNESS_DANGER)).override_failure_message(
		"Game.DarknessDanger must use (200, 50, 50)").is_true()

	# Timer clamps at 120; hit timer starts incrementing, then >60 deals 250 damage
	# through normal defense/difficulty math.
	player.Health = 1000
	player.ResetDamageInvincibilityForTest()
	world.AdvanceDontStarveDarknessTicksForTest(59)
	assert_int(world.DontStarveDarknessTimerForTest).is_equal(120)
	assert_int(world.DontStarveDarknessHitTimerForTest).is_equal(1)
	assert_float(float(player.Health)).is_equal(1000.0)
	world.AdvanceDontStarveDarknessTicksForTest(60)
	assert_int(world.DontStarveDamageHitsForTest).is_equal(1)
	assert_float(float(player.Health)).is_equal(750.0)
	assert_int(int(ui.StatusFeedCount)).is_equal(1)

	# Back in light: Game.DarknessSafe (50, 200, 50) once, timers cleared.
	world.SetDontStarveTestControls(true, true, false)
	world.AdvanceDontStarveDarknessTicksForTest(1)
	assert_int(int(world.DontStarveSafeMessagesForTest)).is_equal(1)
	assert_int(world.DontStarveDarknessTimerForTest).is_equal(-1)
	assert_bool(bool(world.DontStarveSaidMessageForTest)).is_false()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Game.DarknessSafe"))
	assert_bool(_last_color(ui).is_equal_approx(DARKNESS_SAFE)).override_failure_message(
		"Game.DarknessSafe must use (50, 200, 50)").is_true()

	# Fatal darkness hit uses PlayerDeathReason.ByOther(17) -> DeathText.DiedInTheDark.
	world.SetDontStarveWorldForTest(true)
	world.SetDontStarveTestControls(false, true, false)
	ui.ClearChatMonitor()
	player.Health = 100
	player.HealthMax = 100
	player.ResetDamageInvincibilityForTest()
	world.AdvanceDontStarveDarknessTicksForTest(181)
	assert_str(str(player.LastDeathTextKeyForTest)).is_equal("Main.DeathText.DiedInTheDark")
	assert_str(_last_text(ui)).is_equal(_fmt("Main.DeathText.DiedInTheDark", [str(player.PlayerName)]))
	assert_float(float(player.Health)).is_equal(100.0)

	# For the Worthy suppresses both darkness lines but still tracks timers.
	world.SetGetGoodWorldForTest(true)
	world.SetDontStarveWorldForTest(true)
	world.SetDontStarveTestControls(false, true, false)
	ui.ClearChatMonitor()
	world.AdvanceDontStarveDarknessTicksForTest(62)
	assert_bool(bool(world.DontStarveSaidMessageForTest)).is_true()
	assert_int(int(world.DontStarveDangerMessagesForTest)).is_equal(0)
	assert_int(int(ui.StatusFeedCount)).is_equal(0)
	world.SetDontStarveTestControls(true, true, false)
	world.AdvanceDontStarveDarknessTicksForTest(1)
	assert_bool(bool(world.DontStarveSaidMessageForTest)).is_false()
	assert_int(int(world.DontStarveSafeMessagesForTest)).is_equal(0)
	assert_int(int(ui.StatusFeedCount)).is_equal(0)

	# Real lighting sample: open-sky daytime is safe, midnight is dark.
	world.SetGetGoodWorldForTest(false)
	world.SetDontStarveWorldForTest(true)
	world.ClearDontStarveSafeOverrideForTest()
	var saved_pos := player.global_position
	player.global_position += Vector3.UP * 30.0
	world.DayCycleNode.SetMinutes(600.0)
	world.Lighting.RebuildNow()
	assert_bool(world.IsDontStarvePlayerSafeForTest()).override_failure_message(
		"Daytime surface should be safe under vanilla lighting threshold").is_true()
	world.DayCycleNode.SetMinutes(0.0)
	world.Lighting.RebuildNow()
	var dbg_cell := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var dbg_local: Color = world.Lighting.GetLocalLightAtCell(dbg_cell)
	var dbg_sun: float = world.Lighting.GetSunlightAtCell(dbg_cell)
	var dbg_energy: float = float(world.DayCycleNode.CurrentSunEnergy)
	var dbg_inside: bool = bool(world.Lighting.IsCellInsideLightGrid(dbg_cell))
	assert_bool(world.IsDontStarvePlayerSafeForTest()).override_failure_message(
		"Midnight surface should be dark under vanilla lighting threshold (cell=%s local=%s exposure=%s energy=%s inside=%s)" % [
			str(dbg_cell), str(dbg_local), str(dbg_sun), str(dbg_energy), str(dbg_inside)]).is_false()
	player.global_position = saved_pos

	# Multiplayer host identity payload includes DontStarveWorld and client matching /
	# isolated cache transfer / legacy reset all preserve it.
	world.SetGetGoodWorldForTest(false)
	world.SetDontStarveWorldForTest(true)
	var dark_json := str(world.Network.BuildWorldIdentityJsonForTest())
	var dark_parsed = JSON.parse_string(dark_json)
	assert_bool(dark_parsed is Dictionary).is_true()
	if dark_parsed is Dictionary:
		assert_bool(bool(dark_parsed.get("DontStarveWorld", false))).override_failure_message(
			"Host world identity JSON must include DontStarveWorld=true").is_true()
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(dark_json))).override_failure_message(
		"Host identity with DontStarveWorld=true must match Constant local world").is_true()
	assert_bool(str(world.Network.ProbeClientCacheIdentityTransferForTest(
		"__mpcache_chat_darkprobe", dark_json)).begins_with("1:0:")).override_failure_message(
			"ToWldData must carry DontStarveWorld into PrepareClientCacheWorld").is_true()
	assert_bool(str(world.Network.ResetLegacyWorldFromIdentityForTest(
		"DarkWorldResetProbe", dark_json)).begins_with("1:0:")).override_failure_message(
			"ToWldData must carry DontStarveWorld into ResetWorldForMultiplayer").is_true()
	world.SetDontStarveWorldForTest(false)
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(dark_json))).override_failure_message(
		"Non-Constant local world must reject host DontStarveWorld=true identity").is_false()
	var light_json := str(world.Network.BuildWorldIdentityJsonForTest())
	var light_parsed = JSON.parse_string(light_json)
	assert_bool(light_parsed is Dictionary).is_true()
	if light_parsed is Dictionary:
		assert_bool(bool(light_parsed.get("DontStarveWorld", true))).is_false()
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(light_json))).is_true()
	var legacy_json := light_json.replace(",\"DontStarveWorld\":false", "")
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(legacy_json))).override_failure_message(
		"Old identity payloads without DontStarveWorld must default to false").is_true()
	world.SetDontStarveWorldForTest(false)

	await Helper.dispose_world(self, world)


func test_scrying_orb_spectate_messages() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	player.GiveItem("ScryingOrb", 1)
	assert_bool(player.SelectItemById("ScryingOrb")).is_true()

	# Singleplayer with no target: Game.SpectateSinglePlayer in ServerMessage, no consume.
	world.Network.ForceSessionActiveForTest = false
	world.Network.SetForceClientModeForTest(false)
	player.ScryingOrbAnyoneOverrideForTest = 0
	ui.ClearChatMonitor()
	player.ResetItemUseCooldownForTest()
	player.UseSelectedItem()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Game.SpectateSinglePlayer"))
	assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()
	assert_int(int(player.CountInventoryItem("ScryingOrb"))).is_equal(1)

	# Someone to spectate: no chat line and no item use while cooldown runs.
	ui.ClearChatMonitor()
	player.ScryingOrbAnyoneOverrideForTest = 1
	player.ResetItemUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(ui.StatusFeedCount)).is_equal(0)

	# Multiplayer without targets: Game.SpectateNoTargets.
	ui.ClearChatMonitor()
	world.Network.ForceSessionActiveForTest = true
	world.Network.SetForceClientModeForTest(true)
	player.ScryingOrbAnyoneOverrideForTest = 0
	player.ResetItemUseCooldownForTest()
	player.UseSelectedItem()
	assert_str(_last_text(ui)).is_equal(_tr("Main.Game.SpectateNoTargets"))
	assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()

	world.Network.ForceSessionActiveForTest = false
	world.Network.SetForceClientModeForTest(false)
	player.ScryingOrbAnyoneOverrideForTest = -1
	await Helper.dispose_world(self, world)


func test_golf_cup_chat_single_and_plural() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	var terrain = world.Terrain
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 3, 0)
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(base.x - 8, base.x + 9):
		for z in range(base.z - 8, base.z + 9):
			tool.set_voxel(Vector3i(x, base.y, z), stone)
			for y in range(base.y + 1, base.y + 9):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await get_tree().process_frame
	await get_tree().process_frame

	var cup_cell := base + Vector3i(2, 1, 2)
	var tee_cell := base + Vector3i(1, 1, 0)
	assert_bool(_place_item(player, "GolfCup", cup_cell)).override_failure_message(
		"GolfCup should place as a floor furniture item").is_true()
	assert_bool(_place_item(player, "GolfTee", tee_cell)).override_failure_message(
		"GolfTee should place as a floor furniture item").is_true()
	await get_tree().process_frame
	assert_object(_find_furniture("GolfCup")).is_not_null()
	assert_object(_find_furniture("GolfTee")).is_not_null()

	var ball_id := "GolfBall"
	var ball_name := _tr("Projectiles.ProjectileName.DirtGolfBall")
	var ball: Node = _spawn_ball_with_item(player, ball_id)
	assert_object(ball).is_not_null()
	if ball != null:
		# Using a ball near a placed GolfTee rests it on the tee (ai[1] = -1).
		assert_bool(bool(ball.OnTee)).override_failure_message(
			"Ball used near a placed GolfTee must rest on the tee").is_true()
		# First club hit: StrokeCount -1 -> 1, hole in one line.
		player.ResetItemUseCooldownForTest()
		player.ClearMainInventory()
		player.GiveItem("GolfClubIron", 1)
		assert_bool(player.SelectItemById("GolfClubIron")).is_true()
		player.UseSelectedItem()
		assert_int(int(ball.StrokeCount)).is_equal(1)
		assert_bool(bool(ball.OnTee)).is_false()

		ui.ClearChatMonitor()
		assert_bool(bool(ball.SinkIntoNearestCupForTest(world))).override_failure_message(
			"Ball at GolfCup hole should be captured").is_true()
		assert_str(_last_text(ui)).is_equal(_fmt("Main.Game.BallBounceResultGolf_Single", [
			str(player.PlayerName), ball_name]))
		assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).override_failure_message(
			"Golf single line must use ChatColors.ServerMessage").is_true()
		await get_tree().process_frame

	# Two strokes: Game.BallBounceResultGolf_Plural with stroke count 2.
	player.ClearMainInventory()
	var second: Node = _spawn_ball_with_item(player, ball_id)
	assert_object(second).is_not_null()
	if second != null:
		player.GiveItem("GolfClubIron", 1)
		for _hit in range(2):
			player.ResetItemUseCooldownForTest()
			assert_bool(player.SelectItemById("GolfClubIron")).is_true()
			player.UseSelectedItem()
		assert_int(int(second.StrokeCount)).is_equal(2)
		ui.ClearChatMonitor()
		assert_bool(bool(second.SinkIntoNearestCupForTest(world))).is_true()
		assert_str(_last_text(ui)).is_equal(_fmt("Main.Game.BallBounceResultGolf_Plural", [
			str(player.PlayerName), ball_name, 2]))
		assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()
		await get_tree().process_frame

	# Thrown ball rolling into the cup with 0 strokes prints nothing (vanilla numberOfHits != 0).
	var tee_node := _find_furniture("GolfTee")
	if tee_node != null:
		tee_node.queue_free()
		await get_tree().process_frame
	player.ClearMainInventory()
	var zero: Node = _spawn_ball_with_item(player, ball_id)
	assert_object(zero).is_not_null()
	if zero != null:
		assert_int(int(zero.StrokeCount)).is_equal(0)
		ui.ClearChatMonitor()
		assert_bool(bool(zero.SinkIntoNearestCupForTest(world))).is_true()
		assert_int(int(ui.StatusFeedCount)).override_failure_message(
			"Golf cup with 0 strokes must not print a chat line").is_equal(0)

	await Helper.dispose_world(self, world)


func test_bed_world_edge_and_rps_vanilla_emote_bubble() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	# Vanilla WorldGen.StartRoomCheck TooCloseToWorldEdge -> Game.BedTooCloseToWorldEdge.
	# Force a bounded world profile for this probe even when the shared Test world is Infinite.
	var was_bounded := bool(world.WorldBoundedForTest)
	world.SetWorldBoundedForTest(true)
	var edge_cell: Vector3i = world.WorldBoundaryCellForTest()
	var edge_key := str(player.CheckBedroomFailureKeyForTest(edge_cell))
	assert_str(edge_key).override_failure_message(
		"Bed within 10 cells of world edge must use Game.BedTooCloseToWorldEdge, got %s at %s (bounded=%s)" % [
			edge_key, str(edge_cell), str(world.WorldBoundedForTest)]).is_equal(
			"Main.Game.BedTooCloseToWorldEdge")
	var center_key := str(player.CheckBedroomFailureKeyForTest(world.WorldInteriorCellForTest()))
	assert_bool(center_key != "Main.Game.BedTooCloseToWorldEdge").is_true()
	world.SetWorldBoundedForTest(was_bounded)

	# Vanilla /rps (Chat/Commands/RockPaperScissorsCommand): local emote bubble 36/37/38
	# for 360 ticks, no chat line broadcast.
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/rps"))).is_true()
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"/rps must not print non-vanilla chat output").is_equal(0)
	var emote_id := int(ui.PlayerEmoteIdForTest)
	assert_bool(emote_id == 36 or emote_id == 37 or emote_id == 38).override_failure_message(
		"/rps should show EmoteID 36/37/38, got %d" % emote_id).is_true()
	assert_float(float(ui.EmoteTimeForTest)).is_greater(5.9)

	# Vanilla /party: singleplayer or team 0 prints LegacyMultiplayer.10 in ServerMessage;
	# team chat prints raw "<name> text" in Main.teamColor[team] with no [Party] prefix.
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/party hello"))).is_true()
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMultiplayer.10"))
	assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()
	world.Network.ForceSessionActiveForTest = true
	world.Network.SetForceClientModeForTest(true)
	player.SetTeamForTest(0)
	ui.ClearChatMonitor()
	world.ExecuteCommandDirectForTest("/party hello")
	assert_str(_last_text(ui)).is_equal(_tr("Legacy.LegacyMultiplayer.10"))
	assert_bool(_last_color(ui).is_equal_approx(SERVER_MESSAGE)).is_true()
	player.SetTeamForTest(1)
	ui.ClearChatMonitor()
	world.ExecuteCommandDirectForTest("/party team hello")
	assert_str(_last_text(ui)).is_equal("<%s> team hello" % str(player.PlayerName))
	assert_bool(_last_color(ui).is_equal_approx(Color8(218, 59, 59))).override_failure_message(
		"/party team chat must use Main.teamColor[1] (218,59,59)").is_true()
	assert_bool(not str(_last_text(ui)).contains("[Party]")).is_true()
	player.SetTeamForTest(0)
	world.Network.ForceSessionActiveForTest = false
	world.Network.SetForceClientModeForTest(false)

	# Vanilla Chat/Commands/HelpCommand: 12 ChatCommandDescription lines in
	# ChatColors.ServerMessage, no TShock help header/usage/permission lines.
	var help_keys := [
		"Game.ChatCommandDescription.Party",
		"Game.ChatCommandDescription.Emote",
		"Game.ChatCommandDescription.Playing",
		"Game.ChatCommandDescription.Roll",
		"Game.ChatCommandDescription.Emoji",
		"Game.ChatCommandDescription.RPS",
		"Game.ChatCommandDescription.Death",
		"Game.ChatCommandDescription.PVPDeath",
		"Game.ChatCommandDescription.AllDeath",
		"Game.ChatCommandDescription.BossDamage",
		"Game.ChatCommandDescription.AllPVPDeath",
		"Game.ChatCommandDescription.Help",
	]
	for invocation in ["/help", "/help 2"]:
		ui.ClearChatMonitor()
		assert_bool(bool(ui.ExecuteCommand(str(invocation)))).is_true()
		assert_int(int(ui.ChatHistoryCount)).override_failure_message(
			"%s must print exactly the 12 vanilla ChatCommandDescription lines" % str(invocation)
		).is_equal(help_keys.size())
		for i in range(help_keys.size()):
			var expected: String = str(world.VanillaChatTextForTest(str(help_keys[i])))
			assert_str(str(ui.ChatHistoryText(i))).override_failure_message(
				"help line %d mismatch for %s" % [i, str(help_keys[i])]).is_equal(expected)
		var visible_count := int(ui.StatusFeedCount)
		assert_bool(visible_count > 0).is_true()
		for i in range(visible_count):
			assert_bool(ui.ChatVisibleLineColor(i).is_equal_approx(SERVER_MESSAGE)).override_failure_message(
				"help visible line %d must use ChatColors.ServerMessage" % i).is_true()
		assert_str(str(ui.StatusFeedText(visible_count - 1))).override_failure_message(
			"newest visible help line must be the Help description").is_equal(
				world.VanillaChatTextForTest("Game.ChatCommandDescription.Help"))

	# Vanilla Chat/Commands/EmojiCommand: /emoji <#|localized|English>, /e ..., and
	# /<EmojiName> aliases show the local emote with no chat line; invalid input is silent.
	var localized_heart := str(TranslationServer.translate("Game.EmojiName.EmotionLove"))
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/emoji 0"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(0)
	assert_float(float(ui.EmoteTimeForTest)).is_greater(5.9)
	assert_bool(bool(ui.ExecuteCommand("/e 36"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(36)
	assert_bool(bool(ui.ExecuteCommand("/emoji %s" % localized_heart))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(0)
	assert_bool(bool(ui.ExecuteCommand("/e %s" % localized_heart))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(0)
	assert_bool(bool(ui.ExecuteCommand("/%s" % localized_heart))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(0)
	# English EmojiName values are accepted by /emoji, /e and aliases in any locale.
	assert_bool(bool(ui.ExecuteCommand("/heart"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(0)
	assert_bool(bool(ui.ExecuteCommand("/e heart"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(0)
	# Duplicate localized names resolve to the first EmoteID in vanilla order (EmoteEating 94).
	var localized_eat := str(TranslationServer.translate("Game.EmojiName.EmoteEating"))
	assert_bool(bool(ui.ExecuteCommand("/emoji %s" % localized_eat))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(94)
	# Invalid / out-of-range / empty EmojiCommand input produces no chat line and no emote change.
	assert_bool(bool(ui.ExecuteCommand("/emoji 151"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(94)
	assert_bool(bool(ui.ExecuteCommand("/emoji not_an_emoji"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(94)
	assert_bool(bool(ui.ExecuteCommand("/e"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(94)
	assert_int(int(ui.ChatHistoryCount)).override_failure_message(
		"EmojiCommand must never print a chat line").is_equal(0)
	# Shared EmojiName aliases (rain/bloodmoon/eclipse) resolve to vanilla emote bubbles
	# on bare invocation; TShock's explicit on/off tokens still toggle world weather/events.
	assert_bool(bool(ui.ExecuteCommand("/e rain"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(4)
	assert_bool(bool(ui.ExecuteCommand("/rain"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(4)
	assert_bool(bool(world.WorldEvents.IsRaining)).is_false()
	assert_int(int(ui.ChatHistoryCount)).override_failure_message(
		"Bare /rain EmojiName alias must not print a chat line").is_equal(0)
	assert_bool(bool(ui.ExecuteCommand("/bloodmoon"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(18)
	assert_bool(bool(world.WorldEvents.IsBloodMoon)).is_false()
	assert_bool(bool(ui.ExecuteCommand("/eclipse"))).is_true()
	assert_int(int(ui.PlayerEmoteIdForTest)).is_equal(19)
	assert_bool(bool(world.WorldEvents.IsSolarEclipse)).is_false()
	assert_bool(bool(ui.ExecuteCommand("/rain on"))).is_true()
	assert_bool(bool(world.WorldEvents.IsRaining)).is_true()
	assert_bool(bool(ui.ExecuteCommand("/rain off"))).is_true()
	assert_bool(bool(world.WorldEvents.IsRaining)).is_false()

	# Legacy ClientWorldInfo (seed/evil/difficulty only) is disabled and cannot reset a world.
	var resets_before := int(world.Network.WorldResetCount)
	world.Network.ClientWorldInfo(1234567, "Corruption", "Classic", "OtherHostWorld")
	assert_int(int(world.Network.WorldResetCount)).override_failure_message(
		"Legacy ClientWorldInfo must not reset worlds without special seed flags").is_equal(resets_before)

	await Helper.dispose_world(self, world)


func test_tshock_command_chat_echo_remains_visible() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.PlayerName = "EchoTester"
	world.Network.SetPeerDisplayName(1, "EchoTester")

	# TShock /broadcast (and aliases) still echo as a global server announcement.
	for invocation in ["/broadcast Server announcement", "/bc Server announcement", "/say Server announcement"]:
		ui.ClearChatMonitor()
		assert_bool(bool(ui.ExecuteCommand(str(invocation)))).is_true()
		assert_str(_last_text(ui)).override_failure_message(
			"%s must echo to chat" % str(invocation)).is_equal("[Server] Server announcement")
		assert_bool(_last_color(ui).is_equal_approx(Color("ff5c8a"))).override_failure_message(
			"%s must keep TShock broadcast color" % str(invocation)).is_true()

	# TShock /whisper and /reply echo privately to the sender in chat.
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/whisper me private hello"))).is_true()
	assert_str(_last_text(ui)).is_equal(_fmt("Main.Terraria3D.Command.Whisper.To", ["EchoTester", "private hello"]))
	assert_bool(_last_color(ui).is_equal_approx(Color("ffb3ec"))).is_true()
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/reply reply body"))).is_true()
	assert_str(_last_text(ui)).is_equal(_fmt("Main.Terraria3D.Command.Whisper.To", ["EchoTester", "reply body"]))
	assert_bool(_last_color(ui).is_equal_approx(Color("ffb3ec"))).is_true()

	# TShock /annoy delivers its message and sender confirmation in chat.
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/annoy me ping!"))).is_true()
	assert_int(int(ui.ChatHistoryCount)).is_equal(2)
	assert_str(str(ui.ChatHistoryText(0))).is_equal("ping!")
	assert_str(str(ui.ChatHistoryText(1))).is_equal(
		_fmt("Main.Terraria3D.Command.Server.Annoyed", ["EchoTester"]))
	assert_bool(_last_color(ui).is_equal_approx(Color("82ff9e"))).is_true()

	# TShock /nick broadcasts the rename line and error feedback is visible too.
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/nick EchoRenamed"))).is_true()
	assert_str(_last_text(ui)).is_equal(_fmt("Main.Terraria3D.Command.Nick.Changed", ["EchoTester", "EchoRenamed"]))
	assert_bool(_last_color(ui).is_equal_approx(Color("82ff9e"))).is_true()
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/whisper Nobody hi"))).is_true()
	assert_int(int(ui.ChatHistoryCount)).is_equal(1)
	assert_str(_last_text(ui)).is_equal(_fmt("Main.Terraria3D.Command.Err.PlayerNotFound", ["Nobody"]))

	await Helper.dispose_world(self, world)


func test_chat_inline_color_tags_render_and_strip() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = holder[2]

	# Vanilla [c/HEX:...] markup: whole-line color tag (used by /bossdamage own row).
	ui.ClearChatMonitor()
	ui.AddChatMessage("[c/FFAF00:100%  500 Hero]", Color8(50, 255, 130))
	assert_int(int(ui.StatusFeedCount)).is_equal(1)
	assert_str(str(ui.StatusFeedText(0))).is_equal("100%  500 Hero")
	assert_bool(ui.ChatVisibleLineColor(0).is_equal_approx(Color8(255, 175, 0))).override_failure_message(
		"Whole-line color tag must apply FFAF00").is_true()

	# Inline multi-color runs render via per-run labels with markup stripped from text.
	ui.ClearChatMonitor()
	ui.AddChatMessage("A [c/FF0000:red] B [c/0000FF:blue] C", Color.WHITE)
	assert_int(int(ui.StatusFeedCount)).is_equal(1)
	assert_str(str(ui.StatusFeedText(0))).is_equal("A red B blue C")
	assert_bool(ui.ChatVisibleLineColor(0).is_equal_approx(Color.WHITE)).is_true()
	var primary = ui.find_child("StatusLine_0", true, false) as Label
	assert_bool(primary != null and not primary.visible).override_failure_message(
		"Mixed-color line hides the single-color primary label").is_true()
	var run0 = ui.find_child("StatusLine_0_Run_0", true, false) as Label
	var run1 = ui.find_child("StatusLine_0_Run_1", true, false) as Label
	var run2 = ui.find_child("StatusLine_0_Run_2", true, false) as Label
	var run3 = ui.find_child("StatusLine_0_Run_3", true, false) as Label
	var run4 = ui.find_child("StatusLine_0_Run_4", true, false) as Label
	assert_bool(run0 != null and run0.visible and run0.text == "A ").is_true()
	assert_bool(run1 != null and run1.visible and run1.text == "red").is_true()
	assert_bool(run2 != null and run2.visible and run2.text == " B ").is_true()
	assert_bool(run3 != null and run3.visible and run3.text == "blue").is_true()
	assert_bool(run4 != null and run4.visible and run4.text == " C").is_true()
	assert_bool(run1.self_modulate.is_equal_approx(Color8(255, 0, 0))).is_true()
	assert_bool(run3.self_modulate.is_equal_approx(Color8(0, 0, 255))).is_true()
	assert_bool(run0.position.x < run1.position.x and run1.position.x < run2.position.x).is_true()

	# Plain bracketed text is not a color tag and remains untouched.
	ui.ClearChatMonitor()
	ui.AddChatMessage("[Server] hello", Color.WHITE)
	assert_str(str(ui.StatusFeedText(0))).is_equal("[Server] hello")
	assert_int(int(ui.StatusFeedCount)).is_equal(1)

	# Long color-tagged text wraps while preserving the run color and stripping the markup.
	ui.ClearChatMonitor()
	ui.AddChatMessage("[c/FF0000:" + "word ".repeat(80).strip_edges() + "]", Color.WHITE)
	assert_int(int(ui.StatusFeedCount)).is_greater(1)
	for i in range(int(ui.StatusFeedCount)):
		assert_bool(str(ui.StatusFeedText(i)).contains("[c/")).override_failure_message(
			"Color tag leaked into wrapped line %d" % i).is_false()
		assert_bool(ui.ChatVisibleLineColor(i).is_equal_approx(Color8(255, 0, 0))).override_failure_message(
			"Wrapped colored line %d lost its run color" % i).is_true()

	await Helper.dispose_world(self, world)
