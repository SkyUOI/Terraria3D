extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# PLAYER-DEATH-DROP-ITEMS-COINS runtime coverage (vanilla Player.DropItems/DropCoins):
# - Classic/Softcore: only Large*Gems drop; inventory/equipment kept; trash cleared;
#   cursor item returned to inventory; half coin stacks drop by coin type (world Classic)
# - Expert drops 3/4 of each coin stack; Master drops every coin stack
# - Mediumcore/Hardcore: inventory (with PrefixId), coin and ammo stacks, active and
#   inactive loadout equipment all drop; old starter tools are discarded; trash is
#   cleared; cursor item is returned; fresh CopperShortsword/Pickaxe/Axe are granted

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.get_node("SpawnManager").set_physics_process(false)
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
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.DeathTombstoneRoll6ForTest = 0
	player.DeathTombstoneRichRollForTest = 0
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _reset_player(world: Node, player: CharacterBody3D) -> void:
	await _clear_drops()
	player.HealthMax = 100000
	player.Health = 100000
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	player.SetTrashForTest("", 0, 0)
	player.SetCursorHeldForTest("", 0, 0)
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)
	player.ClearEquippedGear()
	player.ChangeLoadout(0)
	player.SetPlayerDifficultyForTest("Classic")
	world.SetWorldDifficulty("Classic")

func _kill_player(player: CharacterBody3D) -> void:
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.Health = 1
	player.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
	assert_bool(bool(player.IsDead)).override_failure_message(
		"Player must enter IsDead state after lethal damage").is_true()
	# Death drops spawn at the death point; keep them from being vacuumed back up
	# (normal pickup delay starts once the first frame renders) while the test inspects them.
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			node.PickupDelay = 999.0
	await get_tree().process_frame
	await get_tree().process_frame
	player.CompleteRespawnForTest()

func _drops_of(item_id: String) -> Array:
	var out := []
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			out.append(node)
	return out

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in _drops_of(item_id):
		total += int(node.Amount)
	return total

func _drop_prefix(item_id: String) -> int:
	for node in _drops_of(item_id):
		return int(node.PrefixId)
	return -1

func test_classic_gems_coins_and_expert_master_coin_scaling() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _reset_player(world, player)

	# Classic / Softcore.
	player.SetPlayerDifficultyForTest("Classic")
	player.GiveItemWithPrefixForTest("WoodenSword", 1, 4)
	player.GiveItemWithPrefixForTest("LargeRuby", 3, 0)
	player.GiveItemWithPrefixForTest("DirtBlock", 17, 0)
	player.GiveItemWithPrefixForTest("Shackle", 1, 0)
	assert_bool(player.EquipAccessoryWithPrefix("Shackle", 20)).is_true()
	player.SetTrashForTest("Gel", 5, 0)
	player.SetCursorHeldForTest("Gel", 7, 0)
	player.SetCoinPurseCopper(250) # 2 Silver + 50 Copper -> Classic keeps 1 Silver + 25 Copper
	await _kill_player(player)

	assert_bool(bool(player.LastDeathDroppedAllItems)).is_false()
	assert_int(int(player.LastDeathCoinsOwned)).is_equal(250)
	assert_int(int(player.LastDeathLostCoins)).is_equal(125)
	assert_int(_drop_total("LargeRuby")).override_failure_message(
		"Classic death must drop LargeRuby (1526)").is_equal(3)
	assert_int(_drop_total("SilverCoin")).override_failure_message(
		"Classic death must drop half Silver coin stack (1)").is_equal(1)
	assert_int(_drop_total("CopperCoin")).override_failure_message(
		"Classic death must drop half Copper coin stack (25)").is_equal(25)
	assert_int(_drop_total("WoodenSword")).override_failure_message(
		"Classic death must keep normal inventory").is_equal(0)
	assert_int(_drop_total("DirtBlock")).is_equal(0)
	assert_int(_drop_total("Gel")).override_failure_message(
		"Trash and returned cursor item must not drop").is_equal(0)
	assert_int(_drop_total("Shackle")).is_equal(0)
	assert_int(int(player.CountInventoryItem("WoodenSword"))).is_equal(1)
	assert_int(int(player.GetInventoryItemPrefix("WoodenSword"))).is_equal(4)
	assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(17)
	assert_int(int(player.CountInventoryItem("Gel"))).override_failure_message(
		"Cursor item must return to inventory after death").is_equal(7)
	assert_int(int(player.CountInventoryItem("LargeRuby"))).is_equal(0)
	assert_bool(player.HasEquippedAccessoryForTest("Shackle")).is_true()
	assert_int(int(player.GetEquippedAccessoryPrefixForTest("Shackle"))).is_equal(20)
	assert_str(str(player.GetTrashItemIdForTest())).override_failure_message(
		"Trash slot must be cleared on every death").is_equal("")
	assert_int(int(player.TotalCopperCoins)).is_equal(125)
	assert_int(int(player.CountInventoryItem("CopperShortsword"))).is_equal(0)

	# Expert: 8 Silver -> keeps 2, drops 6.
	await _reset_player(world, player)
	player.SetPlayerDifficultyForTest("Classic")
	world.SetWorldDifficulty("Expert")
	player.SetCoinPurseCopper(800)
	await _kill_player(player)
	assert_int(int(player.LastDeathLostCoins)).override_failure_message(
		"Expert death must drop 3/4 of coin stack value").is_equal(600)
	assert_int(_drop_total("SilverCoin")).is_equal(6)
	assert_int(int(player.TotalCopperCoins)).is_equal(200)

	# Master: 9 Silver -> keeps 0, drops all 9.
	await _reset_player(world, player)
	player.SetPlayerDifficultyForTest("Classic")
	world.SetWorldDifficulty("Master")
	player.SetCoinPurseCopper(900)
	await _kill_player(player)
	assert_int(int(player.LastDeathLostCoins)).override_failure_message(
		"Master death must drop the entire coin stack").is_equal(900)
	assert_int(_drop_total("SilverCoin")).is_equal(9)
	assert_int(int(player.TotalCopperCoins)).is_equal(0)

	await Helper.dispose_world(self, world)

func test_mediumcore_and_hardcore_drop_prefix_inventory_equipment_and_restore_starters() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Mediumcore drops inventory, ammo/coins, equipment and all loadouts with PrefixId.
	await _reset_player(world, player)
	player.SetPlayerDifficultyForTest("Mediumcore")
	player.SetMainSlotForTest(0, "CopperShortsword", 1, 0)
	player.SetMainSlotForTest(1, "WoodenSword", 1, 4)
	player.SetMainSlotForTest(2, "LargeRuby", 2, 0)
	player.SetMainSlotForTest(10, "DirtBlock", 17, 0)
	player.SetAmmoSlotForTest(0, "WoodenArrow", 7, 0)
	player.GiveItemWithPrefixForTest("Shackle", 1, 0)
	assert_bool(player.EquipAccessoryWithPrefix("Shackle", 20)).is_true()
	player.ChangeLoadout(1)
	player.GiveItemWithPrefixForTest("Aglet", 1, 0)
	assert_bool(player.EquipAccessoryWithPrefix("Aglet", 21)).is_true()
	player.ChangeLoadout(0)
	player.SetTrashForTest("Gel", 5, 0)
	player.SetCursorHeldForTest("Gel", 7, 0)
	player.SetCoinPurseCopper(1000) # 10 Silver
	await _kill_player(player)

	assert_bool(bool(player.LastDeathDroppedAllItems)).is_true()
	assert_int(int(player.LastDeathLostCoins)).is_equal(0)
	assert_int(_drop_total("WoodenSword")).is_equal(1)
	assert_int(_drop_prefix("WoodenSword")).override_failure_message(
		"Dropped inventory item must preserve PrefixId 4").is_equal(4)
	assert_int(_drop_total("DirtBlock")).is_equal(17)
	assert_int(_drop_total("LargeRuby")).is_equal(2)
	assert_int(_drop_total("WoodenArrow")).override_failure_message(
		"Mediumcore must drop ammo stacks").is_equal(7)
	assert_int(_drop_total("SilverCoin")).override_failure_message(
		"Mediumcore drops full coin stack as world items").is_equal(10)
	assert_int(_drop_total("Shackle")).is_equal(1)
	assert_int(_drop_prefix("Shackle")).override_failure_message(
		"Active loadout accessory drop must preserve PrefixId 20").is_equal(20)
	assert_int(_drop_total("Aglet")).override_failure_message(
		"Inactive loadout gear must also drop on death").is_equal(1)
	assert_int(_drop_prefix("Aglet")).override_failure_message(
		"Inactive loadout accessory drop must preserve PrefixId 21").is_equal(21)
	assert_int(_drop_total("CopperShortsword")).override_failure_message(
		"Old starter Copper tools must TurnToAir without dropping").is_equal(0)
	assert_int(_drop_total("Gel")).override_failure_message(
		"Trash and cursor stack must not drop").is_equal(0)

	assert_int(int(player.CountInventoryItem("CopperShortsword"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("CopperPickaxe"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("CopperAxe"))).is_equal(1)
	assert_int(int(player.GetInventoryItemPrefix("CopperShortsword"))).is_between(1, 81)
	assert_int(int(player.GetInventoryItemPrefix("CopperPickaxe"))).is_between(1, 81)
	assert_int(int(player.GetInventoryItemPrefix("CopperAxe"))).is_between(1, 81)
	assert_int(int(player.CountInventoryItem("WoodenSword"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("LargeRuby"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("Gel"))).override_failure_message(
		"Cursor item returns to the fresh inventory after Mediumcore drops").is_equal(7)
	assert_int(int(player.TotalCopperCoins)).is_equal(0)
	assert_bool(player.HasEquippedAccessoryForTest("Shackle")).is_false()
	player.ChangeLoadout(1)
	assert_bool(player.HasEquippedAccessoryForTest("Aglet")).override_failure_message(
		"All loadouts must be cleared by death drop").is_false()
	player.ChangeLoadout(0)
	assert_str(str(player.GetTrashItemIdForTest())).is_equal("")

	# Hardcore uses the same all-item drop branch (permanent death penalty itself is not modeled).
	await _reset_player(world, player)
	player.SetPlayerDifficultyForTest("Hardcore")
	player.SetMainSlotForTest(4, "WoodenSword", 1, 7)
	player.SetMainSlotForTest(5, "DirtBlock", 3, 0)
	player.SetCoinPurseCopper(500) # 5 Silver
	await _kill_player(player)
	assert_bool(bool(player.LastDeathDroppedAllItems)).is_true()
	assert_int(_drop_prefix("WoodenSword")).is_equal(7)
	assert_int(_drop_total("DirtBlock")).is_equal(3)
	assert_int(_drop_total("SilverCoin")).is_equal(5)
	assert_int(int(player.CountInventoryItem("CopperShortsword"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("CopperPickaxe"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("CopperAxe"))).is_equal(1)

	await Helper.dispose_world(self, world)
