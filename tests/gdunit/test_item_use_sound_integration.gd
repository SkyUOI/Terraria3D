extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-PLAYER-ITEM-USESOUND-INTEGRATION:
# Player.PerformAttack / QuickHeal / QuickMana / QuickBuff now play the vanilla
# Item.UseSound metadata resolved through SoundManager.PlayItemUse. Covers
# melee/tool swings, bows, guns, magic, summon staves, DD2 trackable pools,
# generic fallback when UseSound is null, and potion/food/consumable paths.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for boss in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(boss):
			boss.queue_free()
	player.Health = 1000
	player.HealthMax = 1000
	player.set_physics_process(false)
	var cycle = world.DayCycleNode
	var events = world.WorldEvents
	world.SetWorldDifficulty("Classic")
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	cycle.BloodMoonActive = false
	cycle.RainActive = false
	cycle.BossActive = false
	cycle.CurrentDepth = 0
	cycle.set_process(false)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	if bool(events.IsBloodMoon):
		events.EndBloodMoon()
	if bool(events.IsSolarEclipse):
		events.StopEclipse()
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.AutoMusicRouting = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func _select_item(player: CharacterBody3D, item_id: String, amount: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, amount)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func test_weapons_tools_and_special_use_sounds() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]

	# Generic melee/tool swing uses vanilla Item style 1 (Item_1/18/19).
	_select_item(player, "CopperShortsword")
	player.UseSelectedItem()
	assert_bool(str(sm.LastSpatialSound) in ["Item_1", "Item_18", "Item_19"]).override_failure_message(
		"CopperShortsword use sound was " + str(sm.LastSpatialSound)).is_true()

	# Bug Net is a Tool with UseSound Item_1; swing sound plays even on a miss.
	_select_item(player, "BugNet")
	player.UseSelectedItem()
	assert_bool(str(sm.LastSpatialSound) in ["Item_1", "Item_18", "Item_19"]).override_failure_message(
		"BugNet use sound was " + str(sm.LastSpatialSound)).is_true()

	# Bows use Item_5 and consume WoodenArrow.
	_select_item(player, "WoodenBow")
	player.GiveItem("WoodenArrow", 10)
	player.SelectItemById("WoodenBow")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_5")

	# SDMG's vanilla UseSound is Item_40 (not the generic bow Item_5).
	_select_item(player, "SDMG")
	player.GiveItem("MusketBall", 10)
	player.SelectItemById("SDMG")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_40")

	# Celebration Mk2 has UseSound=null in Item.cs: the ranged path falls back to Item_5.
	_select_item(player, "Celeb2")
	player.GiveItem("RocketI", 10)
	player.SelectItemById("Celeb2")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_5")

	# Magic Missile's vanilla UseSound is Item_9.
	_select_item(player, "MagicMissile")
	player.Mana = 200
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_9")
	player.Mana = 200

	# Summon staves resolve their own UseSound: ImpStaff Item_77, Stardust Dragon Item_44.
	_select_item(player, "ImpStaff")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_77")
	_select_item(player, "StardustDragonStaff")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_44")

	# Trackable Item.UseSound pools: DD2 Squire's Betsy Sword has 3 variants at volume 0.5.
	_select_item(player, "DD2SquireBetsySword")
	player.UseSelectedItem()
	assert_bool(str(sm.LastSpatialSound).begins_with("dd2_sonic_boom_blade_slash_")).override_failure_message(
		"DD2SquireBetsySword use sound was " + str(sm.LastSpatialSound)).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	_select_item(player, "MonkStaffT1")
	player.UseSelectedItem()
	assert_bool(str(sm.LastSpatialSound).begins_with("dd2_monk_staff_swing_")).override_failure_message(
		"MonkStaffT1 use sound was " + str(sm.LastSpatialSound)).is_true()

	await Helper.dispose_world(self, world)

func test_consumable_and_quick_action_use_sounds() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	player.HealthMax = 100
	player.Health = 40
	player.ClearAllBuffsForTest()

	# Healing / mana / buff / Red potion consumables all resolve Item_3 except teleport Item_6.
	_select_item(player, "LesserHealingPotion")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")
	assert_bool(player.Health > 40).is_true()

	player.ClearAllBuffsForTest()
	player.ManaMax = 100
	player.Mana = 10
	_select_item(player, "LesserManaPotion")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")
	assert_bool(player.Mana > 10).is_true()

	player.ClearAllBuffsForTest()
	player.Health = 100
	_select_item(player, "RedPotion")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")
	assert_bool(player.HasBuff("Poisoned")).is_true()

	player.ClearAllBuffsForTest()
	player.Health = 100
	_select_item(player, "IronskinPotion")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")
	assert_bool(player.HasBuff("Ironskin")).is_true()

	# Strange Brew: ItemID 3001 UseSound Item_3 when consumed.
	player.ClearAllBuffsForTest()
	player.Health = 40
	player.StrangeBrewHealOverrideForTest = 80
	player.StrangeBrewDelayTicksOverrideForTest = 2400
	player.StrangeBrewImmuneRollOverrideForTest = 0.0
	_select_item(player, "StrangeBrew")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")
	assert_bool(player.HasBuff("PotionSickness")).is_true()

	# Teleportation Potion: Item_6 metadata through UseTeleportationPotion.
	player.ClearAllBuffsForTest()
	player.SetTeleportationTargetForTest(player.global_position)
	_select_item(player, "TeleportationPotion")
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_6")
	player.ClearTeleportationTargetForTest()

	# Quick Heal / Quick Mana / Quick Buff play the consumed item's vanilla UseSound.
	player.ClearAllBuffsForTest()
	player.Health = 40
	player.HealthMax = 100
	_select_item(player, "LesserHealingPotion")
	assert_bool(player.QuickHeal()).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")

	player.ClearAllBuffsForTest()
	player.ManaMax = 100
	player.Mana = 10
	_select_item(player, "LesserManaPotion")
	assert_bool(player.QuickMana()).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")

	player.ClearAllBuffsForTest()
	player.Health = 100
	_select_item(player, "IronskinPotion")
	assert_bool(player.QuickBuff()).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")

	await Helper.dispose_world(self, world)
