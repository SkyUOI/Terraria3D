extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ALL_DEBUFFS := ["Bleeding", "BrokenArmor", "Poisoned", "Darkness", "Slow",
	"Silenced", "Cursed", "Weak", "Confused", "Stoned", "Chilled"]

const IMMUNITY_MAP := {
	"AdhesiveBandage": ["Bleeding"],
	"ArmorPolish": ["BrokenArmor"],
	"Bezoar": ["Poisoned"],
	"Blindfold": ["Darkness"],
	"FastClock": ["Slow"],
	"Megaphone": ["Silenced"],
	"Nazar": ["Cursed"],
	"Vitamins": ["Weak"],
	"TrifoldMap": ["Confused"],
	"PocketMirror": ["Stoned"],
	"ArmorBracing": ["Weak", "BrokenArmor"],
	"MedicatedBandage": ["Bleeding", "Poisoned"],
	"ThePlan": ["Slow", "Confused"],
	"CountercurseMantra": ["Silenced", "Cursed"],
	"ReflectiveShades": ["Darkness", "Stoned"],
	"AnkhCharm": ["Bleeding", "BrokenArmor", "Poisoned", "Darkness", "Slow",
		"Silenced", "Cursed", "Weak", "Confused", "Stoned"],
	"AnkhShield": ["Bleeding", "BrokenArmor", "Poisoned", "Darkness", "Slow",
		"Silenced", "Cursed", "Weak", "Confused", "Stoned", "Chilled"],
}

func _spawn_world(disable_process: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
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
	player.HealthMax = 1000000
	player.Health = 1000000
	player.Godmode = false
	player.set_physics_process(false)
	if disable_process:
		player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip_list(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"Failed to equip " + str(item_id)).is_true()

func test_single_combined_and_ankh_immunity_mapping() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# No immunity accessory: every debuff applies.
	_equip_list(player, [])
	for debuff in ALL_DEBUFFS:
		assert_bool(player.IsImmuneToBuff(str(debuff))).is_false()
		player.ApplyBuff(str(debuff), 10.0)
		assert_bool(player.HasBuff(str(debuff))).override_failure_message(
			str(debuff) + " should apply without immunity accessory").is_true()
	player.ClearAllBuffsForTest()

	for item_id in IMMUNITY_MAP:
		_equip_list(player, [item_id])
		var immune: Array = IMMUNITY_MAP[item_id]
		for debuff in ALL_DEBUFFS:
			var expected_immune := immune.has(str(debuff))
			assert_bool(player.IsImmuneToBuff(str(debuff))).override_failure_message(
				"%s IsImmuneToBuff(%s) expected %s" % [item_id, str(debuff), str(expected_immune)]).is_equal(expected_immune)
			player.ApplyBuff(str(debuff), 10.0)
			assert_bool(player.HasBuff(str(debuff))).override_failure_message(
				"%s %s %s" % [item_id, str(debuff), "must be blocked" if expected_immune else "must apply"]).is_equal(not expected_immune)
		# BuffManager direct ApplyBuff also respects OwnerPlayer buffImmune (vanilla AddBuff).
		player.ClearAllBuffsForTest()
		for debuff in immune:
			player.ApplyBuffViaManagerForTest(str(debuff), 10.0)
			assert_bool(player.HasBuff(str(debuff))).override_failure_message(
				item_id + " BuffManager direct ApplyBuff must also block " + str(debuff)).is_false()
		player.ClearAllBuffsForTest()

	await Helper.dispose_world(self, world)

func test_equip_removes_active_immune_debuff_and_obsidian_skin_fire_immunity() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Equipping Bezoar removes active Poisoned immediately on the UpdateBuffs cleanup tick.
	_equip_list(player, [])
	player.ApplyBuff("Poisoned", 10.0)
	player.ApplyBuff("Bleeding", 10.0)
	player.ApplyBuff("Darkness", 10.0)
	player.GiveItem("Bezoar", 1)
	assert_bool(player.EquipAccessory("Bezoar")).is_true()
	player.ApplyDebuffImmunityCleanupForTest()
	assert_bool(player.HasBuff("Poisoned")).override_failure_message(
		"Equipping Bezoar must remove active Poisoned").is_false()
	assert_bool(player.HasBuff("Bleeding")).is_true()
	assert_bool(player.HasBuff("Darkness")).is_true()
	player.ApplyBuff("Poisoned", 10.0)
	assert_bool(player.HasBuff("Poisoned")).is_false()

	# Adding Adhesive Bandage removes Bleeding; Darkness remains.
	player.GiveItem("AdhesiveBandage", 1)
	assert_bool(player.EquipAccessory("AdhesiveBandage")).is_true()
	player.ApplyDebuffImmunityCleanupForTest()
	assert_bool(player.HasBuff("Bleeding")).is_false()
	assert_bool(player.HasBuff("Darkness")).is_true()

	# Removing accessories allows the debuff again.
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ApplyBuff("Poisoned", 10.0)
	assert_bool(player.HasBuff("Poisoned")).is_true()

	# Automatic per-frame cleanup in Player._Process (TickAccessoryFollowupEffects).
	player.set_process(true)
	player.ClearAllBuffsForTest()
	player.ApplyBuff("Cursed", 10.0)
	player.GiveItem("Nazar", 1)
	assert_bool(player.EquipAccessory("Nazar")).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Cursed")).override_failure_message(
		"Equipped Nazar should clear active Cursed on the next process frame").is_false()
	player.set_process(false)

	# Obsidian Skin (buff 1) blocks On Fire! and Burning (67).
	_equip_list(player, [])
	player.ApplyBuff("ObsidianSkin", 60.0)
	player.ApplyBuff("OnFire", 10.0)
	player.ApplyBuff("Burning", 10.0)
	assert_bool(player.HasBuff("OnFire")).is_false()
	assert_bool(player.HasBuff("Burning")).is_false()
	player.RemoveBuff("ObsidianSkin")
	player.ApplyBuff("Burning", 10.0)
	assert_bool(player.HasBuff("Burning")).is_true()

	await Helper.dispose_world(self, world)
