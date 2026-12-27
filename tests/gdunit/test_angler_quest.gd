extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-ANGLER-QUEST-FISHING-REWARDS-BATCH:
# - Angler dialogue Quest action, vanilla Town.AnglerQuestText quest/turn-in/no-quest lines,
#   quest fish turn-in (consumes fish, completed quest count, rewards + coins, daily lock),
#   angler_quest.json persistence and daily rollover test hook.
# - FishingLoot quest fish rules: Surface Dirtfish height 1/2, Honey Bumblebee Tuna.

const QUEST_FISH := [
	"Batfish", "BumblebeeTuna", "Catfish", "Cloudfish", "Cursedfish", "Dirtfish", "DynamiteFish",
	"EaterofPlankton", "FallenStarfish", "TheFishofCthulu", "Fishotron", "Harpyfish", "Hungerfish",
	"Ichorfish", "Jewelfish", "MirageFish", "MutantFlinxfin", "Pengfish", "Pixiefish", "Spiderfish",
	"TundraTrout", "UnicornFish", "GuideVoodooFish", "Wyverntail", "ZombieFish", "AmanitaFungifin",
	"Angelfish", "BloodyManowar", "Bonefish", "Bunnyfish", "CapnTunabeard", "Clownfish",
	"DemonicHellfish", "Derpfish", "Fishron", "InfectedScabbardfish", "Mudfish", "Slimefish",
	"TropicalBarracuda", "ScarabFish", "ScorpioFish",
]

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _quest_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/angler_quest.json")

func _delete_test_files() -> void:
	for path in [_state_path(), _quest_path()]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func _spawn_world() -> Array:
	_delete_test_files()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _expected_line(key: String, world: Node, angler_name: String) -> String:
	var text := _tr(key)
	var world_name := str(world.WorldName)
	if world_name.is_empty():
		world_name = "Terraria"
	return text.replace("{Angler}", angler_name).replace("{WorldName}", world_name)

func _press_quest(ui: Control) -> bool:
	var button = ui.find_child("Quest", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _rolls() -> Array:
	var rolls: Array = []
	for _i in range(256):
		rolls.append(99)
	return rolls

func test_angler_quest_dialog_turn_in_rewards_persistence_and_fishing_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var angler := _find_npc("Angler")
	assert_object(angler).override_failure_message("Missing Angler NPC").is_not_null()
	if angler == null:
		await Helper.dispose_world(self, world)
		return
	var active_fish := str(world.AnglerActiveQuestFish)
	assert_bool(QUEST_FISH.has(active_fish)).override_failure_message(
		"Active Angler quest fish invalid: %s" % active_fish).is_true()
	assert_int(int(world.AnglerQuestFishIdForTest)).is_greater(0)
	assert_bool(bool(world.AnglerQuestFinishedToday)).is_false()
	assert_int(int(world.AnglerQuestsFinished)).is_equal(0)
	for fish_name in QUEST_FISH:
		var key := "Town.AnglerQuestText.Quest_" + str(fish_name)
		assert_bool(_tr(key) != key).override_failure_message("Missing Angler quest localization " + key).is_true()
	for i in range(1, 6):
		var key := "Town.AnglerQuestText.NoQuest_%d" % i
		assert_bool(_tr(key) != key).override_failure_message("Missing NoQuest localization " + key).is_true()
	for i in range(1, 4):
		var key := "Town.AnglerQuestText.TurnIn_%d" % i
		assert_bool(_tr(key) != key).override_failure_message("Missing TurnIn localization " + key).is_true()
	_park_all_npcs_far(player)
	await _close_ui(ui)
	var talked := await _talk_to(ui, player, "Angler")
	assert_object(talked).override_failure_message("Could not talk to Angler").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	var angler_name := _tr("Town.AnglerNames.Bobby")
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(angler_name)
	var portrait = ui.find_child("Portrait", true, false)
	assert_object(portrait.texture).is_not_null()
	if portrait.texture != null:
		assert_str(portrait.texture.resource_path.get_file()).is_equal("Portrait_Angler.png")
	var greeting := str(ui.find_child("Speech", true, false).text)
	assert_str(greeting).is_equal(_tr("Main.Terraria3D.Town.AnglerGreeting"))
	var quest_btn = ui.find_child("Quest", true, false)
	assert_object(quest_btn).override_failure_message("Angler missing Quest action").is_not_null()
	if quest_btn != null:
		assert_bool(quest_btn.is_visible_in_tree()).is_true()
		assert_str(str(quest_btn.text)).is_equal(_tr("Legacy.LegacyInterface.64"))
	var shop_btn = ui.find_child("Shop", true, false)
	assert_bool(shop_btn == null or not shop_btn.is_visible_in_tree()).override_failure_message(
		"Angler must not expose a Shop action").is_true()

	# Pressing Quest without the fish shows the active quest description.
	assert_bool(await _press_quest(ui)).is_true()
	var description := str(ui.find_child("Speech", true, false).text)
	assert_str(description).is_equal(_expected_line("Town.AnglerQuestText.Quest_" + active_fish, world, angler_name))
	assert_str(str(world.AnglerQuestDescriptionForTest())).is_equal(description)

	# Turning in the fish consumes it, advances quests, awards rewards/coins and locks the day.
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	player.GiveItem(active_fish, 1)
	assert_bool(await _press_quest(ui)).is_true()
	assert_int(int(world.AnglerQuestsFinished)).is_equal(1)
	assert_bool(bool(world.AnglerQuestFinishedToday)).is_true()
	assert_int(int(player.CountInventoryItem(active_fish))).is_equal(0)
	assert_bool(int(player.TotalCopperCoins) > 0).override_failure_message(
		"Angler money reward should add coins").is_true()
	var turn_in_speech := str(ui.find_child("Speech", true, false).text)
	var turn_in_lines: Array = []
	for i in range(1, 4):
		turn_in_lines.append(_expected_line("Town.AnglerQuestText.TurnIn_%d" % i, world, angler_name))
	assert_bool(turn_in_lines.has(turn_in_speech)).override_failure_message(
		"Unexpected Angler turn-in text: " + turn_in_speech).is_true()
	assert_bool(FileAccess.file_exists(_quest_path())).override_failure_message(
		"angler_quest.json should be persisted after turn-in").is_true()

	# A second Quest press the same day shows a NoQuest line and does not advance count.
	assert_bool(await _press_quest(ui)).is_true()
	var no_quest_speech := str(ui.find_child("Speech", true, false).text)
	var no_quest_lines: Array = []
	for i in range(1, 6):
		no_quest_lines.append(_expected_line("Town.AnglerQuestText.NoQuest_%d" % i, world, angler_name))
	assert_bool(no_quest_lines.has(no_quest_speech)).override_failure_message(
		"Unexpected Angler no-quest text: " + no_quest_speech).is_true()
	assert_int(int(world.AnglerQuestsFinished)).is_equal(1)

	# Quest fish catch rules: Dirtfish Surface height 1/2 and Bumblebee Tuna Honey.
	var fishing = world.Fishing
	var rolls := _rolls()
	assert_str(str(fishing.SelectCatchWithQuestForTest(
		false, "Forest", 1, 1, false, false, false, true, false, false, false,
		false, false, false, true, rolls, "Dirtfish"))).override_failure_message(
		"Dirtfish should be caught on Surface height 1").is_equal("Dirtfish")
	assert_bool(str(fishing.SelectCatchWithQuestForTest(
		false, "Forest", 3, 1, false, false, false, true, false, false, false,
		false, false, false, true, rolls, "Dirtfish")) != "Dirtfish").override_failure_message(
		"Dirtfish height 3 should not match").is_true()
	assert_bool(str(fishing.SelectCatchWithQuestForTest(
		false, "Forest", 1, 1, false, false, false, true, false, false, false,
		false, false, false, true, rolls, "")) != "Dirtfish").override_failure_message(
		"No active quest fish must not produce Dirtfish").is_true()
	assert_str(str(fishing.SelectCatchWithQuestForTest(
		false, "Forest", 1, 3, false, false, false, true, false, false, false,
		false, false, false, true, rolls, "BumblebeeTuna"))).override_failure_message(
		"Bumblebee Tuna should be caught in Honey").is_equal("BumblebeeTuna")

	# Daily rollover clears the finished-today lock while keeping quest count.
	assert_bool(bool(world.SetAnglerQuestForTest("Batfish"))).is_true()
	assert_str(str(world.AnglerActiveQuestFish)).is_equal("Batfish")
	world.AdvanceAnglerDayForTest()
	assert_bool(bool(world.AnglerQuestFinishedToday)).is_false()
	assert_int(int(world.AnglerQuestsFinished)).is_equal(1)
	assert_bool(QUEST_FISH.has(str(world.AnglerActiveQuestFish))).is_true()
	await _close_ui(ui)
	await Helper.dispose_world(self, world)
	_delete_test_files()
