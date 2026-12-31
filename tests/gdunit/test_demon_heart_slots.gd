extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Demon Heart (3335) + Expert/Master extra accessory slots:
# - Consumable useTime 30 ticks, UseSound Item_4, only usable once in Expert/Master worlds.
# - Sets Player.extraAccessory (persisted in .plr).
# - 5 base accessory slots + slot 5 Demon Heart (extraAccessory && Expert/Master)
#   + slot 6 Master Mode (Master worlds automatically).
# - Locked extra slots retain saved items but grant no stats/flags; UI shows packed extra rows.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	world.SetWorldDifficulty("Classic")
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetDemonHeartForTest()
	player.ResetUseCooldownForTest()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _give_and_use(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"SelectItemById failed for " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame

func _equip_one(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"EquipAccessory failed for " + item_id).is_true()

func _close(actual: float, expected: float, message: String, epsilon: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.3f, got %.3f" % [message, expected, actual]).is_true()

func test_demon_heart_consumable_gating_and_extra_slot_unlocks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_int(player.AccessorySlotCapacityForTest).is_equal(7)
	assert_int(player.VanityAccessorySlotCapacityForTest).is_equal(7)
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(5)
	assert_bool(player.IsAccessorySlotUsableForTest(5)).is_false()
	assert_bool(player.IsAccessorySlotUsableForTest(6)).is_false()

	# Classic world: Demon Heart cannot be used and is not consumed.
	_give_and_use(player, "DemonHeart")
	assert_bool(bool(player.ExtraAccessory)).is_false()
	assert_int(int(player.CountInventoryItem("DemonHeart"))).is_equal(1)
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(5)

	# Expert without Demon Heart: slot 5/6 still locked, Demon Heart now usable once.
	world.SetWorldDifficulty("Expert")
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(5)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(bool(player.ExtraAccessory)).override_failure_message(
		"Demon Heart should be consumed in Expert world").is_true()
	assert_int(int(player.CountInventoryItem("DemonHeart"))).is_equal(0)
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(6)
	assert_bool(player.IsAccessorySlotUsableForTest(5)).is_true()
	assert_bool(player.IsAccessorySlotUsableForTest(6)).is_false()
	assert_bool(float(player.UseCooldownRemaining) > 0.35 and float(player.UseCooldownRemaining) <= 0.5).override_failure_message(
		"DemonHeart useTime 30 ticks cooldown").is_true()

	# Already consumed: another Demon Heart is left untouched.
	await _give_and_use(player, "DemonHeart")
	assert_int(int(player.CountInventoryItem("DemonHeart"))).is_equal(1)
	assert_bool(bool(player.ExtraAccessory)).is_true()

	# Classic locks the Demon Heart slot again (flag remains for Expert/Master).
	world.SetWorldDifficulty("Classic")
	assert_bool(bool(player.ExtraAccessory)).is_true()
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(5)
	assert_bool(player.IsAccessorySlotUsableForTest(5)).is_false()

	# Master Mode automatically unlocks the 6th slot (armor slot 9) without Demon Heart.
	player.ResetDemonHeartForTest()
	world.SetWorldDifficulty("Master")
	assert_bool(bool(player.ExtraAccessory)).is_false()
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(6)
	assert_bool(player.IsAccessorySlotUsableForTest(5)).is_false()
	assert_bool(player.IsAccessorySlotUsableForTest(6)).is_true()

	# Consuming Demon Heart in Master unlocks slot 5 too -> all 7 slots.
	await _give_and_use(player, "DemonHeart")
	assert_bool(bool(player.ExtraAccessory)).is_true()
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(7)
	assert_bool(player.IsAccessorySlotUsableForTest(5)).is_true()
	assert_bool(player.IsAccessorySlotUsableForTest(6)).is_true()

	# Extra Demon Heart in Master is also not consumed a second time.
	await _give_and_use(player, "DemonHeart")
	assert_int(int(player.CountInventoryItem("DemonHeart"))).is_equal(1)

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_extra_slot_effects_master_slot_persistence_and_appearance() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Expert + Demon Heart: 6 accessories, the 6th lands in slot 5 and grants +8 defense.
	world.SetWorldDifficulty("Expert")
	await _give_and_use(player, "DemonHeart")
	player.ClearMainInventory()
	player.ClearEquippedGear()
	for item_id in ["HermesBoots", "CloudInABottle", "BandOfRegeneration", "FeralClaws", "TitanGlove"]:
		_equip_one(player, item_id)
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(6)
	_equip_one(player, "FleshKnuckles")
	assert_str(str(player.EquippedAccessoryItemForTest(5, false))).is_equal("FleshKnuckles")
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"6th accessory in Demon Heart slot should grant its +8 defense").is_equal(8)
	assert_bool(bool(player.HasEquippedAccessoryForTest("FleshKnuckles"))).is_true()

	# Classic world: item stays saved in slot 5 but grants no effect.
	world.SetWorldDifficulty("Classic")
	assert_str(str(player.EquippedAccessoryItemForTest(5, false))).is_equal("FleshKnuckles")
	assert_int(int(player.EffectiveDefense)).is_equal(0)
	assert_bool(bool(player.HasEquippedAccessoryForTest("FleshKnuckles"))).is_false()

	# Back to Expert: slot 5 active again.
	world.SetWorldDifficulty("Expert")
	assert_int(int(player.EffectiveDefense)).is_equal(8)
	assert_bool(bool(player.HasEquippedAccessoryForTest("FleshKnuckles"))).is_true()

	# .plr round trip preserves extraAccessory and slot 5 item.
	assert_bool(bool(player.VerifyExtraAccessorySaveRoundTripForTest("demon_heart_roundtrip_test"))).override_failure_message(
		".plr save/load should preserve extraAccessory and 6th accessory slot").is_true()
	assert_bool(bool(player.ExtraAccessory)).is_true()
	assert_str(str(player.EquippedAccessoryItemForTest(5, false))).is_equal("FleshKnuckles")
	assert_int(int(player.EffectiveDefense)).is_equal(8)

	# Master Mode without Demon Heart: 6th accessory fills slot 6 (slot 5 stays locked).
	player.ResetDemonHeartForTest()
	world.SetWorldDifficulty("Master")
	player.ClearMainInventory()
	player.ClearEquippedGear()
	for item_id in ["HermesBoots", "CloudInABottle", "BandOfRegeneration", "FeralClaws", "TitanGlove"]:
		_equip_one(player, item_id)
	_equip_one(player, "FleshKnuckles")
	assert_str(str(player.EquippedAccessoryItemForTest(5, false))).is_equal("")
	assert_str(str(player.EquippedAccessoryItemForTest(6, false))).is_equal("FleshKnuckles")
	assert_int(int(player.EffectiveDefense)).is_equal(8)
	# With Master slot active, consuming Demon Heart opens slot 5 for a 7th accessory.
	await _give_and_use(player, "DemonHeart")
	_equip_one(player, "MagicCuffs")
	assert_str(str(player.EquippedAccessoryItemForTest(5, false))).is_equal("MagicCuffs")
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Master slot 6 + Demon Heart slot 5 both grant defense").is_equal(10)

	# Loadout switching preserves slot usability flags for extra slots.
	player.ChangeLoadout(1)
	assert_bool(player.IsAccessorySlotUsableForTest(5)).is_true()
	assert_bool(player.IsAccessorySlotUsableForTest(6)).is_true()
	assert_int(int(player.UsableAccessorySlotCountForTest)).is_equal(7)
	player.ChangeLoadout(0)

	# Vanity extra slots respect the same unlock state.
	player.ClearEquippedGear()
	for item_id in ["AnkhShield", "HermesBoots", "CloudInABottle", "FeralClaws", "TitanGlove"]:
		player.GiveItem(item_id, 1)
		assert_bool(player.EquipVanityAccessory(item_id)).override_failure_message(
			"EquipVanityAccessory failed for " + item_id).is_true()
	player.GiveItem("ObsidianShield", 1)
	assert_bool(player.EquipVanityAccessory("ObsidianShield")).is_true()
	assert_str(str(player.EquippedAccessoryItemForTest(5, true))).is_equal("ObsidianShield")
	world.SetWorldDifficulty("Classic")
	player.GiveItem("Shackle", 1)
	assert_bool(player.EquipVanityAccessory("Shackle", 5)).is_false()

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_equipment_hud_extra_accessory_rows_and_layout() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await get_tree().process_frame
	await get_tree().process_frame

	var slot7 := ui.find_child("EquipSlot_7", true, false) as Control
	var slot8 := ui.find_child("EquipSlot_8", true, false) as Control
	var slot9 := ui.find_child("EquipSlot_9", true, false) as Control
	assert_object(slot7).is_not_null()
	assert_object(slot8).is_not_null()
	assert_object(slot9).is_not_null()
	assert_bool(slot7.is_visible_in_tree()).is_true()

	# Classic: extra rows hidden, standard layout intact.
	assert_bool(slot8.is_visible_in_tree()).is_false()
	assert_bool(slot9.is_visible_in_tree()).is_false()

	# Expert + Demon Heart: only row 8 (Demon Heart slot) visible below row 7.
	world.SetWorldDifficulty("Expert")
	player.RestoreExtraAccessory(true)
	ui.RefreshAllHud()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(slot8.is_visible_in_tree()).override_failure_message(
		"Demon Heart slot row 8 should be visible in Expert").is_true()
	assert_bool(slot9.is_visible_in_tree()).override_failure_message(
		"Master slot row 9 must stay hidden outside Master Mode").is_false()
	var r8 := slot8.get_global_rect()
	assert_bool(slot8.position.y > slot7.position.y + 30.0).is_true()
	var view := get_tree().root.get_visible_rect()
	assert_bool(view.encloses(r8)).override_failure_message(
		"Row 8 %s out of viewport %s" % [str(r8), str(view)]).is_true()
	var badge := ui.find_child("DefenseBadge", true, false) as Control
	assert_object(badge).is_not_null()
	if badge != null:
		assert_bool(view.encloses(badge.get_global_rect())).is_true()
	for prefix in ["EquipSlot_", "VanitySlot_", "DyeSlot_"]:
		var col := ui.find_child(prefix + "8", true, false) as Control
		assert_object(col).override_failure_message("Missing " + prefix + "8").is_not_null()
		assert_bool(col.is_visible_in_tree()).is_true()
	var eye5 := ui.find_child("ShowAccessory_5", true, false) as Control
	var eye6 := ui.find_child("ShowAccessory_6", true, false) as Control
	assert_object(eye5).is_not_null()
	assert_object(eye6).is_not_null()
	assert_bool(eye5.is_visible_in_tree()).is_true()
	assert_bool(eye6.is_visible_in_tree()).is_false()

	# Master without Demon Heart: only row 9 visible, packed immediately below row 7 (no gap).
	player.ResetDemonHeartForTest()
	world.SetWorldDifficulty("Master")
	ui.RefreshAllHud()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(slot8.is_visible_in_tree()).is_false()
	assert_bool(slot9.is_visible_in_tree()).is_true()
	var mr7 := slot7.get_global_rect()
	var mr9 := slot9.get_global_rect()
	var row_step := slot9.position.y - slot7.position.y
	assert_bool(row_step > 35.0 and row_step < 60.0).override_failure_message(
		"Master-only extra row should pack one row below row 7, step=%.2f" % row_step).is_true()
	for prefix in ["EquipSlot_", "VanitySlot_", "DyeSlot_"]:
		var col := ui.find_child(prefix + "9", true, false) as Control
		assert_object(col).override_failure_message("Missing " + prefix + "9").is_not_null()
		assert_bool(col.is_visible_in_tree()).is_true()
	assert_bool(eye6.is_visible_in_tree()).is_true()

	# Master + Demon Heart: both rows visible; 7 accessories land in slots 5 and 6.
	player.RestoreExtraAccessory(true)
	ui.RefreshAllHud()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(slot8.is_visible_in_tree()).is_true()
	var r9b := slot9.get_global_rect()
	assert_bool(slot9.position.y > slot8.position.y + 30.0).is_true()
	assert_bool(view.encloses(r9b)).override_failure_message(
		"Row 9 %s out of viewport %s" % [str(r9b), str(view)]).is_true()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	for item_id in ["HermesBoots", "CloudInABottle", "BandOfRegeneration", "FeralClaws", "TitanGlove",
			"FleshKnuckles", "MagicCuffs"]:
		_equip_one(player, item_id)
	assert_str(str(player.EquippedAccessoryItemForTest(5, false))).is_equal("FleshKnuckles")
	assert_str(str(player.EquippedAccessoryItemForTest(6, false))).is_equal("MagicCuffs")
	ui.RefreshAllHud()
	await get_tree().process_frame
	await get_tree().process_frame
	for row in [8, 9]:
		var col := ui.find_child("EquipSlot_" + str(row), true, false) as Control
		var icon := col.find_child("Icon", true, false) as TextureRect
		assert_object(icon).override_failure_message("Missing icon on EquipSlot_" + str(row)).is_not_null()
		assert_bool(icon.visible and icon.texture != null).override_failure_message(
			"Extra slot row %d should render its equipped accessory icon" % row).is_true()

	ui.SetPlayerInventoryOpen(false)
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
