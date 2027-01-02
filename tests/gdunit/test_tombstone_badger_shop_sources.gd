extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const GRAVESTONE_IDS := [
	"Tombstone", "GraveMarker", "CrossGraveMarker", "Headstone", "Gravestone", "Obelisk",
	"RichGravestone1", "RichGravestone2", "RichGravestone3", "RichGravestone4", "RichGravestone5",
]

# Regression for ITEM-STUB-GRAVESTONE-BADGERSHAT-CONFETTICANNON-SOURCES:
# - Player.DropTombstone drops a gravestone at the death location (Tombstone 321 when
#   coinsOwned <= 100000 and roll6 == 0; RichGravestone1..5 when richer).
# - NPC.DoDeathEvents_DropBossPotionsAndHearts drops Badger's Hat (5004) when EoC and
#   WoF die before night starts; StartNight resets the daily flags.
# - Chest.SetupShop case 13 Party Girl sells Confetti Cannon (3369) while Pirate (229)
#   exists.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.HardmodeOverrideForTest = 0
	world.WorldEvents.GolferScoreOverrideForTest = 0
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _find_npc(type_id: String) -> Node:
	return Helper.ensure_town_npc(get_tree(), type_id)

func _close_ui(ui: Control) -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _open_party_girl_shop(ui: Control, player: CharacterBody3D) -> bool:
	await _close_ui(ui)
	var npc := _find_npc("PartyGirl")
	if npc == null:
		return false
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
		return false
	var button := ui.find_child("Shop", true, false) as BaseButton
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func _shop_contains(ui: Control, item_id: String) -> bool:
	for i in range(40):
		if str(ui.ShopItemAt(i)) == item_id:
			return true
	return false

func _count_dropped(item_id: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += int(node.Amount)
	return count

func _kill_boss(world: Node, player: CharacterBody3D, type_id: String) -> bool:
	var boss = world.SpawnManager.SpawnBossAt(type_id, player.global_position + Vector3(0.0, 4.0, -9.0))
	if boss == null:
		return false
	await get_tree().physics_frame
	await get_tree().physics_frame
	boss.set_physics_process(false)
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await _clear_group("boss")
	return true

func _find_floor_model(item_id: String, cell: Vector3i) -> Node3D:
	for node in get_tree().get_nodes_in_group("floor_models"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.FurnitureId) != item_id:
			continue
		if node.VoxelPos.distance_to(cell) <= 8.0:
			return node
	return null

func test_party_girl_confetti_cannon_requires_pirate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.DayCycleNode.SetMinutes(600.0)
	player.ClearMainInventory()
	player.GiveItem("PartyGirlGrenade", 1)
	world.MarkBossDefeated("Golem")
	var pirate := _find_npc("Pirate")
	assert_object(pirate).override_failure_message("Default world should spawn Pirate NPC 229").is_not_null()
	if pirate == null:
		await Helper.dispose_world(self, world)
		return
	world.MarkBossDefeated("Golem")
	assert_bool(await _open_party_girl_shop(ui, player)).override_failure_message(
		"Could not open PartyGirl shop").is_true()
	if ui.ShopOpen:
		assert_bool(_shop_contains(ui, "ConfettiCannon")).override_failure_message(
			"PartyGirl stock should include ConfettiCannon while Pirate exists").is_true()
		var grenade_idx := -1
		var cannon_idx := -1
		var launcher_idx := -1
		for i in range(40):
			var id := str(ui.ShopItemAt(i))
			if id == "PartyGirlGrenade":
				grenade_idx = i
			elif id == "ConfettiCannon":
				cannon_idx = i
			elif id == "FireworksLauncher":
				launcher_idx = i
		assert_bool(grenade_idx >= 0 and grenade_idx < cannon_idx and cannon_idx < launcher_idx) \
			.override_failure_message(
				"ConfettiCannon order must be after PartyGirlGrenade and before FireworksLauncher (%d %d %d)" % [
					grenade_idx, cannon_idx, launcher_idx]).is_true()
	await _close_ui(ui)
	# NPC.AnyNPCs(229) false: ConfettiCannon disappears from the PartyGirl stock.
	pirate.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_bool(await _open_party_girl_shop(ui, player)).is_true()
	if ui.ShopOpen:
		assert_bool(_shop_contains(ui, "ConfettiCannon")).override_failure_message(
			"ConfettiCannon must not appear without Pirate NPC").is_false()
		assert_bool(_shop_contains(ui, "PartyGirlGrenade")).is_true()
		assert_bool(_shop_contains(ui, "FireworksLauncher")).is_true()
	await _close_ui(ui)
	await Helper.dispose_world(self, world)

func test_death_drops_vanilla_gravestones() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var tool = world.Terrain.get_voxel_tool()
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			tool.set_voxel(cell + Vector3i(dx, -1, dz), world.GetBlockModel("Stone"))
			for dy in range(0, 4):
				tool.set_voxel(cell + Vector3i(dx, dy, dz), 0)
	tool = null
	await get_tree().physics_frame

	# coinsOwned <= 100000, roll6 == 0 -> Tombstone (321).
	player.SetCoinPurseCopper(0)
	player.DeathTombstoneRoll6ForTest = 0
	player.DeathTombstoneRichRollForTest = 0
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.Health = 1
	player.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	var tombstone := _find_floor_model("Tombstone", cell)
	assert_object(tombstone).override_failure_message(
		"Player death with coinsOwned <= 100000 and roll6=0 must place Tombstone").is_not_null()
	assert_bool(bool(player.IsDead)).override_failure_message(
		"Player must remain dead until respawn completes").is_true()
	player.CompleteRespawnForTest()
	assert_bool(player.Health > 1).override_failure_message("Player should respawn after death").is_true()
	if tombstone != null:
		assert_bool(tombstone.VoxelPos.distance_to(cell) <= 2.0).override_failure_message(
			"Tombstone should be placed at the death location").is_true()
		tombstone.queue_free()
	await get_tree().process_frame

	# coinsOwned > 100000, richRoll5 == 2 -> RichGravestone3 (3231).
	player.SetCoinPurseCopper(100001)
	player.DeathTombstoneRoll6ForTest = 0
	player.DeathTombstoneRichRollForTest = 2
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.Health = 1
	player.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.IsDead)).override_failure_message(
		"Player must remain dead until respawn completes").is_true()
	player.CompleteRespawnForTest()
	var rich := _find_floor_model("RichGravestone3", cell)
	assert_object(rich).override_failure_message(
		"Player death with coinsOwned > 100000 and richRoll5=2 must place RichGravestone3").is_not_null()
	for id in GRAVESTONE_IDS:
		if id == "RichGravestone3":
			continue
		assert_object(_find_floor_model(id, cell)).override_failure_message(
			"Unexpected gravestone %s placed for rich roll" % id).is_null()
	player.DeathTombstoneRoll6ForTest = -1
	player.DeathTombstoneRichRollForTest = -1
	await Helper.dispose_world(self, world)

func test_badgers_hat_same_day_eoc_and_wof_drop_and_night_reset() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.ResetBadgerHatTime()
	await _clear_group("dropped_item")

	# Only EoC (or only WoF) does not drop Badger's Hat.
	assert_bool(await _kill_boss(world, player, "EyeOfCthulhu")).is_true()
	assert_int(_count_dropped("BadgersHat")).override_failure_message(
		"EoC alone must not drop Badger's Hat").is_equal(0)
	assert_bool(events.EoCKilledTodayForTest).is_true()
	assert_bool(events.WoFKilledTodayForTest).is_false()
	await _clear_group("dropped_item")
	assert_bool(await _kill_boss(world, player, "WallOfFlesh")).override_failure_message(
		"Could not kill Wall of Flesh").is_true()
	assert_int(_count_dropped("BadgersHat")).override_failure_message(
		"Killing WoF after EoC before night must drop exactly one Badger's Hat").is_equal(1)
	assert_bool(events.EoCKilledTodayForTest).override_failure_message(
		"Badger's Hat drop resets EoC flag").is_false()
	assert_bool(events.WoFKilledTodayForTest).override_failure_message(
		"Badger's Hat drop resets WoF flag").is_false()

	# Reset on StartNight (Main.UpdateTime_StartNight -> NPC.ResetBadgerHatTime).
	await _clear_group("dropped_item")
	assert_bool(await _kill_boss(world, player, "EyeOfCthulhu")).is_true()
	assert_bool(events.EoCKilledTodayForTest).is_true()
	world.DayCycleNode.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.01)
	world.DayCycleNode.SetMinutes(1200.0)
	events.AdvanceWeatherClock(0.01)
	assert_bool(events.EoCKilledTodayForTest).override_failure_message(
		"Night start must reset EoC killed-today flag").is_false()
	assert_bool(events.WoFKilledTodayForTest).is_false()
	if events.IsBloodMoon:
		events.EndBloodMoon()
	await _clear_group("dropped_item")
	assert_bool(await _kill_boss(world, player, "WallOfFlesh")).is_true()
	assert_int(_count_dropped("BadgersHat")).override_failure_message(
		"EoC before night + WoF after night must not drop Badger's Hat").is_equal(0)
	await Helper.dispose_world(self, world)
