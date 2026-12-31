extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-PLAYER-MANA-RECALL-TIMING:
# - Magic weapons with insufficient mana return false, play no UseSound, and do not
#   fall through to a melee swing (MagicMissile/MagicWeaponSpec, SpaceGun/catalog,
#   BatScepter/moon-event path).
# - RecallPotion/PotionOfReturn use vanilla two-stage timing: Item_3 at use start,
#   then Item_6 + teleport/consume at itemTime == 20 (10 ticks = 1/6 s later).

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
	world.get_node("SpawnManager").set_process(false)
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
	player.Health = 100000
	player.HealthMax = 100000
	player.ManaMax = 100
	player.set_physics_process(false)
	player.set_process(false)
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
	player.ResetUseCooldownForTest()

func test_magic_weapon_mana_failure_is_silent_and_no_melee_fallthrough() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	player.Mana = 1

	# Direct returns for spec (MagicMissile), catalog (SpaceGun) and moon-event (BatScepter).
	assert_bool(player.TryCastMagicWeaponForTest("MagicMissile", 20)).is_false()
	assert_bool(player.TryCastMagicWeaponForTest("SpaceGun", 20)).is_false()
	assert_bool(player.TryCastMagicWeaponForTest("BatScepter", 20)).is_false()
	assert_bool(player.CastCatalogMagicWeaponForTest("SpaceGun", 20)).is_false()
	assert_int(int(player.Mana)).is_equal(1)

	# UseSelectedItem path: no UseSound, no projectile/melee fallthrough, no cooldown.
	for item_id in ["MagicMissile", "BatScepter"]:
		_select_item(player, item_id)
		player.Mana = 1
		var played_before := int(sm.PlayedCount)
		var spatial_before := int(sm.SpatialPlayedCount)
		var children_before := world.get_child_count()
		player.UseSelectedItem()
		assert_int(int(sm.PlayedCount)).override_failure_message(
			item_id + " insufficient mana must not play UseSound").is_equal(played_before)
		assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before)
		assert_int(world.get_child_count()).override_failure_message(
			item_id + " insufficient mana must not spawn a projectile").is_equal(children_before)
		assert_int(int(player.Mana)).is_equal(1)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			item_id + " insufficient mana must not start item time").is_zero()

	await Helper.dispose_world(self, world)

func test_recall_potion_two_stage_item3_then_delayed_item6() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	_select_item(player, "RecallPotion")
	player.global_position = player.global_position + Vector3(25.0, 8.0, 25.0)
	var fire_pos: Vector3 = player.global_position
	player.Mana = 10

	var played_before := int(sm.PlayedCount)
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).override_failure_message(
		"RecallPotion start must play SoundID.Item3").is_equal("Item_3")
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
	assert_bool(bool(player.PendingRecallPotionUse)).is_true()
	assert_float(float(player.PendingPotionUseRemaining)).is_equal_approx(10.0 / 60.0, 0.001)
	assert_int(int(player.CountInventoryItem("RecallPotion"))).is_equal(1)
	assert_int(int(player.RecallPotionUses)).is_equal(0)
	assert_float(float(player.global_position.distance_to(fire_pos))).is_less(0.01)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(30.0 / 60.0, 0.001)

	# Halfway to itemTime==20: still only stage 1.
	player.AdvancePotionUseForTest(5.0 / 60.0)
	assert_bool(bool(player.PendingRecallPotionUse)).is_true()
	assert_float(float(player.PendingPotionUseRemaining)).is_equal_approx(5.0 / 60.0, 0.001)
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
	assert_int(int(player.CountInventoryItem("RecallPotion"))).is_equal(1)
	assert_int(int(player.RecallPotionUses)).is_equal(0)

	# Stage 2 at 10/60s: Item_6, teleport home, consume one.
	player.AdvancePotionUseForTest(6.0 / 60.0)
	assert_str(str(sm.LastSpatialSound)).override_failure_message(
		"RecallPotion itemTime==20 must play HeldItem.UseSound Item_6").is_equal("Item_6")
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 2)
	assert_str(str(player.PendingPotionUseItemId)).is_empty()
	assert_int(int(player.CountInventoryItem("RecallPotion"))).is_equal(0)
	assert_int(int(player.RecallPotionUses)).is_equal(1)
	assert_bool(player.global_position.distance_to(fire_pos) > 10.0).is_true()
	await Helper.dispose_world(self, world)

func test_potion_of_return_two_stage_and_portal_creation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	_select_item(player, "PotionOfReturn")
	player.global_position = player.global_position + Vector3(24.0, 8.0, 24.0)
	var original: Vector3 = player.global_position

	var played_before := int(sm.PlayedCount)
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_3")
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
	assert_bool(bool(player.PendingPotionOfReturnUse)).is_true()
	assert_float(float(player.PendingPotionUseRemaining)).is_equal_approx(10.0 / 60.0, 0.001)
	assert_int(int(player.CountInventoryItem("PotionOfReturn"))).is_equal(1)
	assert_int(int(player.PotionOfReturnUses)).is_equal(0)
	assert_int(int(player.PotionOfReturnPortalCount)).is_equal(0)
	assert_bool(bool(player.PotionOfReturnActive)).is_false()

	player.AdvancePotionUseForTest(5.0 / 60.0)
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
	assert_int(int(player.PotionOfReturnPortalCount)).is_equal(0)

	player.AdvancePotionUseForTest(6.0 / 60.0)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_6")
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 2)
	assert_str(str(player.PendingPotionUseItemId)).is_empty()
	assert_int(int(player.CountInventoryItem("PotionOfReturn"))).is_equal(0)
	assert_int(int(player.PotionOfReturnUses)).is_equal(1)
	assert_int(int(player.PotionOfReturnPortalCount)).is_equal(2)
	assert_bool(bool(player.PotionOfReturnActive)).is_true()
	assert_bool(player.PotionOfReturnOriginalPositionForTest.distance_to(original) < 0.05).is_true()
	assert_bool(player.PotionOfReturnHomePositionForTest.distance_to(original) > 2.0).is_true()
	await Helper.dispose_world(self, world)

func test_potion_of_return_portal_plays_item6_at_old_and_new_positions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	_select_item(player, "PotionOfReturn")
	player.global_position = player.global_position + Vector3(20.0, 6.0, 20.0)
	var original: Vector3 = player.global_position
	player.UseSelectedItem()
	player.AdvancePotionUseForTest(0.2)
	assert_bool(bool(player.PotionOfReturnActive)).is_true()
	var home: Vector3 = player.PotionOfReturnHomePositionForTest
	assert_bool(home.distance_to(original) > 2.0).is_true()

	# Stand at the home portal to trigger the one-shot return teleport.
	player.global_position = home
	var played_before := int(sm.PlayedCount)
	var spatial_before := int(sm.SpatialPlayedCount)
	assert_bool(player.TryUsePotionOfReturnPortal()).is_true()
	assert_int(int(sm.PlayedCount)).override_failure_message(
		"Vanilla Teleport Style=8 plays Item_6 at old and new positions").is_equal(played_before + 2)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 2)
	assert_str(str(sm.PreviousSpatialSound)).is_equal("Item_6")
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_6")
	assert_bool(sm.PreviousSpatialPosition.distance_to(home) < 0.05).override_failure_message(
		"First Item_6 should play at the home portal (old) position").is_true()
	assert_bool(sm.LastSpatialPosition.distance_to(original) < 0.05).override_failure_message(
		"Second Item_6 should play at the return destination").is_true()
	assert_bool(player.global_position.distance_to(original) < 0.05).is_true()
	assert_int(int(player.PotionOfReturnReturns)).is_equal(1)
	await Helper.dispose_world(self, world)
