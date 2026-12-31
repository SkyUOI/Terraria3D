extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-RETURN-MISC-BATCH:
# - LesserRestorationPotion 226: heal 90 + PotionSickness 45s (legacy 226->227 alias behavior).
# - GenderChangePotion 2756: toggles persisted Player.Profile.Male / IsMale.
# - TeleportationPotion 2351: teleports to a target destination, no buff.
# - PotionOfReturn 4870: recalls to spawn, creates home + exit portals, returns once via home portal.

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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _use_item(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	player.AdvancePotionUseForTest(0.2)
	await get_tree().process_frame
	await get_tree().process_frame

func test_return_misc_potion_effects() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	assert_bool(bool(player.IsMale)).is_true()

	# Lesser Restoration: heal 90 + PotionSickness 45s, blocked while sickness active.
	player.Health = 50
	await _use_item(player, "LesserRestorationPotion")
	assert_int(int(player.Health)).is_equal(140)
	assert_bool(player.HasBuff("PotionSickness")).is_true()
	var sickness := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_bool(sickness > 44.0 and sickness <= 45.0).is_true()
	assert_int(int(player.CountInventoryItem("LesserRestorationPotion"))).is_equal(0)
	player.GiveItem("LesserRestorationPotion", 1)
	player.SelectHotbarSlot(0)
	player.UseSelectedItem()
	assert_int(int(player.Health)).is_equal(140)
	assert_int(int(player.CountInventoryItem("LesserRestorationPotion"))).is_equal(1)
	player.RemoveBuff("PotionSickness")

	# Gender Change: toggles flag and consumes; second use toggles back.
	await _use_item(player, "GenderChangePotion")
	assert_bool(bool(player.IsMale)).is_false()
	assert_int(int(player.GenderChangeUses)).is_equal(1)
	await _use_item(player, "GenderChangePotion")
	assert_bool(bool(player.IsMale)).is_true()
	assert_int(int(player.GenderChangeUses)).is_equal(2)

	# Teleportation Potion: uses destination override, zero velocity, consumes.
	var tg: Vector3 = player.global_position + Vector3(4.0, 0.0, 0.0)
	player.SetTeleportationTargetForTest(tg)
	await _use_item(player, "TeleportationPotion")
	player.ClearTeleportationTargetForTest()
	assert_int(int(player.TeleportationPotionUses)).is_equal(1)
	assert_bool(player.global_position.distance_to(tg) < 0.05).override_failure_message(
		"Teleportation Potion should move player to selected destination").is_true()
	assert_bool(player.velocity.length() < 0.01).is_true()
	assert_int(int(player.CountInventoryItem("TeleportationPotion"))).is_equal(0)

	# Potion of Return: recall home + two portals; home portal interaction returns once, then clears.
	var original: Vector3 = player.global_position
	await _use_item(player, "PotionOfReturn")
	assert_bool(bool(player.PotionOfReturnActive)).is_true()
	assert_int(int(player.PotionOfReturnUses)).is_equal(1)
	assert_int(int(player.PotionOfReturnPortalCount)).is_equal(2)
	assert_bool(player.PotionOfReturnOriginalPositionForTest.distance_to(original) < 0.05).is_true()
	assert_bool(player.PotionOfReturnHomePositionForTest.distance_to(original) > 2.0).override_failure_message(
		"Potion of Return should recall player to spawn").is_true()
	assert_bool(player.global_position.distance_to(original) > 1.0).is_true()
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("potion_of_return_portal").size()).is_equal(2)
	# Far from home portal cannot return.
	player.global_position = player.PotionOfReturnHomePositionForTest + Vector3(12.0, 0.0, 0.0)
	assert_bool(player.TryUsePotionOfReturnPortal()).is_false()
	player.global_position = player.PotionOfReturnHomePositionForTest
	assert_bool(player.TryUsePotionOfReturnPortal()).is_true()
	assert_bool(bool(player.PotionOfReturnActive)).is_false()
	assert_int(int(player.PotionOfReturnPortalCount)).is_equal(0)
	assert_int(int(player.PotionOfReturnReturns)).is_equal(1)
	assert_bool(player.global_position.distance_to(original) < 0.05).is_true()
	assert_bool(player.TryUsePotionOfReturnPortal()).is_false()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("potion_of_return_portal").size()).is_equal(0)

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
