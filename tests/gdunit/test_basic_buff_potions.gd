extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 baseline buff potions:
# - RegenerationPotion (Item 289) -> buff 2 Regeneration, 28800 ticks = 480s.
# - SwiftnessPotion (Item 290) -> buff 3 Swiftness, 480s.
# - IronskinPotion (Item 292) -> buff 5 Ironskin, 480s.
# - ManaRegenerationPotion (Item 293) -> buff 6 ManaRegeneration, 480s.
# All: Consumable maxStack 30, useStyle 9, useTime/useAnimation 17 ticks,
# UseSound Item_3, no Potion Sickness, QuickBuff consumes them too.
# Effects: Swiftness +25% move speed, Ironskin +8 defense, Regeneration +2 HP/s
# continuous approximation, ManaRegeneration +2 mana/s continuous approximation.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.HealthMax = 100
	player.Health = 100
	player.ManaMax = 100
	player.Mana = 100
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetUseCooldownForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	await get_tree().process_frame
	await get_tree().process_frame
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	return [world, player, sm]

func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.ResetUseCooldownForTest()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func test_potion_metadata_use_timing_sound_duration_refresh_and_quick_buff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var specs := [
		["RegenerationPotion", "Regeneration", 289],
		["SwiftnessPotion", "Swiftness", 290],
		["IronskinPotion", "Ironskin", 292],
		["ManaRegenerationPotion", "ManaRegeneration", 293],
	]
	var expected_uses := 0
	for raw in specs:
		var item_id := str(raw[0])
		var buff_id := str(raw[1])
		var icon_id := int(raw[2])
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % icon_id)).override_failure_message(
			"Missing vanilla icon for " + item_id).is_true()
		player.ClearAllBuffsForTest()
		player.ClearMainInventory()
		player.Health = 100
		player.Mana = 100
		_select(player, item_id, 2)
		assert_int(int(player.SelectedItemCategoryForTest)).override_failure_message(
			item_id + " must be ItemCategory.Consumable (4)").is_equal(4)
		assert_bool(bool(player.SelectedItemIsConsumableForTest)).override_failure_message(
			item_id + " must set isConsumable").is_true()
		assert_int(int(player.SelectedItemMaxStackForTest)).override_failure_message(
			item_id + " maxStack").is_equal(30)
		var played_before := int(sm.SpatialPlayedCount)
		player.UseSelectedItem()
		expected_uses += 1
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			item_id + " should consume one item").is_equal(1)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			item_id + " should set vanilla useTime 17 tick cooldown").is_equal_approx(17.0 / 60.0, 0.002)
		assert_bool(bool(player.HasBuff(buff_id))).override_failure_message(
			item_id + " should apply buff " + buff_id).is_true()
		assert_float(float(player.GetBuffRemainingTime(buff_id))).override_failure_message(
			item_id + " buff duration must be 28800 ticks = 480s").is_equal_approx(480.0, 0.05)
		assert_bool(bool(player.HasBuff("PotionSickness"))).override_failure_message(
			item_id + " is not a healing potion and must not apply Potion Sickness").is_false()
		assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")
		assert_int(int(sm.SpatialPlayedCount)).is_greater(played_before)
		assert_int(int(player.BasicBuffPotionUsesForTest)).is_equal(expected_uses)
		# Reuse after the 17-tick cooldown refreshes to 480s instead of stacking.
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
		expected_uses += 1
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(0)
		assert_float(float(player.GetBuffRemainingTime(buff_id))).is_equal_approx(480.0, 0.05)
		assert_int(int(player.BasicBuffPotionUsesForTest)).is_equal(expected_uses)

	# QuickBuff consumes all four body buffs and applies the full 480s duration.
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ResetUseCooldownForTest()
	for raw in specs:
		player.GiveItem(str(raw[0]), 1)
	assert_bool(player.QuickBuff()).is_true()
	for raw in specs:
		var item_id := str(raw[0])
		var buff_id := str(raw[1])
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"QuickBuff should consume " + item_id).is_equal(0)
		assert_bool(bool(player.HasBuff(buff_id))).override_failure_message(
			"QuickBuff should apply " + buff_id).is_true()
		assert_float(float(player.GetBuffRemainingTime(buff_id))).override_failure_message(
			item_id + " QuickBuff duration").is_equal_approx(480.0, 0.05)
	assert_bool(bool(player.HasBuff("PotionSickness"))).is_false()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")

	await Helper.dispose_world(self, world)

func test_potion_buff_effect_values_and_expiry() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Swiftness: vanilla moveSpeed += 0.25 (25% increase).
	var base_speed := float(player.EffectiveSpeed)
	player.ClearAllBuffsForTest()
	_select(player, "SwiftnessPotion")
	player.UseSelectedItem()
	assert_float(player.EffectiveSpeed).override_failure_message(
		"Swiftness should be +25%% movement speed").is_equal_approx(base_speed * 1.25, 0.001)
	# Buff lasts 480 seconds, not the old 240s default.
	player.ProcessBuffsForTest(479.0)
	assert_bool(bool(player.HasBuff("Swiftness"))).override_failure_message(
		"Swiftness must still be active after 479s").is_true()
	player.ProcessBuffsForTest(2.0)
	assert_bool(bool(player.HasBuff("Swiftness"))).override_failure_message(
		"Swiftness must expire after 480s").is_false()
	assert_float(player.EffectiveSpeed).is_equal_approx(base_speed, 0.001)

	# Ironskin: vanilla statDefense += 8.
	player.ClearAllBuffsForTest()
	var base_defense := int(player.EffectiveDefense)
	_select(player, "IronskinPotion")
	player.UseSelectedItem()
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Ironskin should add +8 defense").is_equal(base_defense + 8)
	player.ProcessBuffsForTest(479.0)
	assert_bool(bool(player.HasBuff("Ironskin"))).is_true()
	player.ProcessBuffsForTest(2.0)
	assert_bool(bool(player.HasBuff("Ironskin"))).is_false()
	assert_int(int(player.EffectiveDefense)).is_equal(base_defense)

	# Regeneration: +2 HP/s continuous model for vanilla lifeRegen +4.
	player.ClearAllBuffsForTest()
	player.Health = 50
	_select(player, "RegenerationPotion")
	player.UseSelectedItem()
	player.ProcessBuffsForTest(1.0)
	assert_int(player.Health).override_failure_message(
		"Regeneration should heal 2 HP over 1s").is_equal(52)
	player.ProcessBuffsForTest(0.5)
	assert_int(player.Health).is_equal(53)
	# Clamp at max health.
	player.Health = 99
	player.ProcessBuffsForTest(1.0)
	assert_int(player.Health).is_equal(100)

	# Mana Regeneration: +2 mana/s continuous model for vanilla manaRegenBuff.
	player.ClearAllBuffsForTest()
	player.Mana = 10
	_select(player, "ManaRegenerationPotion")
	player.UseSelectedItem()
	player.ProcessBuffsForTest(1.0)
	assert_int(player.Mana).override_failure_message(
		"Mana Regeneration should restore 2 mana over 1s").is_equal(12)
	player.ProcessBuffsForTest(0.5)
	assert_int(player.Mana).is_equal(13)
	# Clamp at max mana.
	player.Mana = 99
	player.ProcessBuffsForTest(1.0)
	assert_int(player.Mana).is_equal(100)

	# Wrong old ManaRegeneration 120s default duration must not expire early.
	player.Mana = 10
	player.ProcessBuffsForTest(400.0)
	assert_bool(bool(player.HasBuff("ManaRegeneration"))).override_failure_message(
		"Mana Regeneration must still be active at 401s").is_true()
	player.ProcessBuffsForTest(80.0)
	assert_bool(bool(player.HasBuff("ManaRegeneration"))).is_false()

	await Helper.dispose_world(self, world)
