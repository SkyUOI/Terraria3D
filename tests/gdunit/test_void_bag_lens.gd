extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Void Bag (4131) / Closed Void Bag (5325) / Projectile 734 Void Lens:
# - Use launches Projectile 734: shootSpeed 4 px/tick, velocity *= 0.94/tick,
#   8-frame sheet advancing every 5 ticks, 10800-tick lifetime, purple light.
# - Right-click toggles 4131 <-> 5325.
# - Right-clicking the active Void Lens within TalkRange opens/closes Void Vault
#   bank container -5 via the shared ChestUI; expiry/despawn/replacement/range loss close it.
# - Open Void Bag (4131 in inventory) lets overflowing pickups enter Void Vault
#   (excluding DD2EnergyCrystal); closed bag or full vault leaves the drop in world.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.SpecialEquip.set_physics_process(false)
	player.SpecialEquip.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearMainInventory()
	player.ClearSharedBanksForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _select(player: CharacterBody3D, item_id: String, amount: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, amount)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func test_void_lens_projectile_animation_toggle_and_vault_interaction() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var spec = player.SpecialEquip
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_734.png")).is_true()

	_select(player, "VoidLens", 1)
	var played_before := int(sm.PlayedCount)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("VoidLens"))).override_failure_message(
		"Void Bag must not be consumed").is_equal(1)
	assert_int(int(player.VoidBagUsesForTest)).is_equal(1)
	assert_bool(bool(spec.VoidLensVisible)).is_true()
	assert_bool(bool(spec.VoidLensLightVisible)).is_true()
	assert_str(str(spec.VoidLensSpriteNameForTest)).is_equal("Projectile_734")
	assert_int(int(spec.VoidLensFrameCount)).is_equal(8)
	assert_int(int(spec.VoidLensTicksLeft)).is_equal(10800)
	assert_float(float(spec.VoidLensVelocityPx.length())).is_equal_approx(4.0, 0.001)
	assert_float(float(player.UseCooldownRemaining)).is_greater_equal(0.45)
	assert_int(int(sm.PlayedCount)).is_greater(played_before)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_130")
	var sprite = spec.VoidLensSpriteNode
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Projectile_734")
		assert_int(int(sprite.TotalFrames)).is_equal(8)
		assert_int(int(sprite.SheetRows)).is_equal(8)

	# AI_154: frame advances every 5 ticks, velocity decays *0.94 each tick.
	var start_pos: Vector3 = spec.VoidLensWorldCenter
	spec.AdvanceVoidLensTicksForTest(4)
	assert_int(int(spec.VoidLensFrame)).is_equal(0)
	spec.AdvanceVoidLensTicksForTest(1)
	assert_int(int(spec.VoidLensFrame)).is_equal(1)
	spec.AdvanceVoidLensTicksForTest(5)
	assert_int(int(spec.VoidLensFrame)).is_equal(2)
	assert_int(int(spec.VoidLensTicksLeft)).is_equal(10800 - 10)
	assert_bool(spec.VoidLensWorldCenter.distance_to(start_pos) > 0.1).is_true()
	assert_bool(absf(float(spec.VoidLensVelocityPx.length()) - 4.0 * pow(0.94, 10.0)) < 0.01).is_true()

	# Right-click toggle 4131 <-> 5325.
	spec.AdvanceVoidLensTicksForTest(100)
	assert_bool(player.UseAlternateItem()).is_true()
	assert_str(str(player.SelectedItemIdForTest)).is_equal("ClosedVoidBag")
	assert_int(int(player.VoidBagTogglesForTest)).is_equal(1)
	assert_bool(player.UseAlternateItem()).is_true()
	assert_str(str(player.SelectedItemIdForTest)).is_equal("VoidLens")
	assert_int(int(player.VoidBagTogglesForTest)).is_equal(2)

	# Closed Void Bag also launches Projectile 734 and is not consumed.
	player.UseAlternateItem()
	assert_str(str(player.SelectedItemIdForTest)).is_equal("ClosedVoidBag")
	var uses_before := int(player.VoidBagUsesForTest)
	player.UseSelectedItem()
	assert_int(int(player.VoidBagUsesForTest)).is_equal(uses_before + 1)
	assert_int(int(player.CountInventoryItem("ClosedVoidBag"))).is_equal(1)
	assert_bool(bool(spec.VoidLensVisible)).is_true()
	# A new use replaces the old lens with a fresh 10800-tick projectile.
	assert_int(int(spec.VoidLensTicksLeft)).is_equal(10800)
	player.UseAlternateItem()
	assert_str(str(player.SelectedItemIdForTest)).is_equal("VoidLens")

	# Right-click active Void Lens opens Void Vault container -5.
	spec.AdvanceVoidLensTicksForTest(60)
	var center: Vector3 = spec.VoidLensWorldCenter
	player.global_position = center + Vector3(0.0, 0.0, 0.5)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.fov = 60.0
	camera.global_position = center + Vector3(0.0, 0.35, 2.8)
	camera.look_at(center, Vector3.UP)
	camera.make_current()
	await get_tree().process_frame
	await get_tree().process_frame
	var click_point: Vector2 = camera.unproject_position(center)
	assert_bool(player.TryToggleFixture(click_point)).override_failure_message(
		"Right-clicking Void Lens should open Void Vault").is_true()
	await get_tree().process_frame
	assert_bool(ui.PlayerInventoryOpen).is_true()
	assert_int(int(ui.OpenBankContainerIndex)).is_equal(-5)
	assert_bool(bool(player.VoidLensChestOpen)).is_true()
	var title := ui.find_child("ChestTitle", true, false) as Label
	if title != null:
		assert_str(str(title.text)).is_equal(str(TranslationServer.translate("Items.ItemName.VoidVault")))
	# Closing the vault (Escape/UI close path) resets the lens-vault flag.
	assert_bool(player.ToggleVoidLensVault()).is_true()
	await get_tree().process_frame
	assert_bool(ui.PlayerInventoryOpen).is_false()
	assert_bool(bool(player.VoidLensChestOpen)).is_false()

	# Reopen, then moving out of range closes it on the next lens update.
	assert_bool(player.TryToggleFixture(click_point)).is_true()
	assert_bool(ui.PlayerInventoryOpen).is_true()
	player.global_position = center + Vector3(30.0, 0.0, 0.0)
	spec.AdvanceVoidLensTicksForTest(1)
	assert_bool(ui.PlayerInventoryOpen).is_false()
	assert_bool(bool(player.VoidLensChestOpen)).is_false()
	player.global_position = center + Vector3(0.0, 0.0, 0.5)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.TryToggleFixture(click_point)).is_true()
	assert_bool(ui.PlayerInventoryOpen).is_true()

	# Expiry closes the open vault and despawns sprite/light.
	var remaining := int(spec.VoidLensTicksLeft)
	spec.AdvanceVoidLensTicksForTest(remaining)
	assert_bool(bool(spec.VoidLensVisible)).is_false()
	assert_bool(bool(spec.VoidLensLightVisible)).is_false()
	assert_int(int(spec.VoidLensTicksLeft)).is_equal(0)
	assert_bool(ui.PlayerInventoryOpen).is_false()
	assert_bool(bool(player.VoidLensChestOpen)).is_false()

	# Explicit replacement while vault open closes it.
	spec.SpawnVoidLensForTest(center, Vector3.ZERO, 500)
	assert_bool(player.TryToggleFixture(click_point)).is_true()
	assert_bool(ui.PlayerInventoryOpen).is_true()
	spec.SpawnVoidLensForTest(center, Vector3.ZERO, 3)
	assert_bool(ui.PlayerInventoryOpen).is_false()
	spec.AdvanceVoidLensTicksForTest(2)
	assert_bool(bool(spec.VoidLensVisible)).is_true()
	assert_int(int(spec.VoidLensTicksLeft)).is_equal(1)
	spec.AdvanceVoidLensTicksForTest(1)
	assert_bool(bool(spec.VoidLensVisible)).is_false()
	camera.queue_free()
	await Helper.dispose_world(self, world)

func test_open_void_bag_overflow_pickup_and_closed_or_full_vault_blocks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Fill all 50 main slots: slot 0 Void Bag, slots 1..49 unstackable pickaxes.
	player.ClearMainInventory()
	player.ClearSharedBanksForTest()
	player.SetMainSlotForTest(0, "VoidLens", 1, 0)
	for i in range(1, 50):
		player.SetMainSlotForTest(i, "IronPickaxe", 1, 0)
	assert_bool(bool(player.IsVoidBagOpenInInventory)).is_true()
	assert_bool(player.VoidVaultCanAcceptItem("StoneBlock", 0)).is_true()

	# Open Void Bag overflows a full inventory drop into Void Vault.
	var drop = world.SpawnManager.SpawnDroppedItem("StoneBlock", 5, player.global_position + Vector3(0.2, 0.3, 0.0))
	assert_object(drop).is_not_null()
	drop.PickupForTest()
	await get_tree().process_frame
	assert_int(player.CountBankItemForTest(-5, "StoneBlock")).is_equal(5)
	assert_int(player.CountInventoryItem("StoneBlock")).is_equal(0)
	assert_bool(is_instance_valid(drop)).is_false()
	assert_bool(player.HasItemInInventoryOrOpenVoidBag("StoneBlock", 5)).is_true()

	# Partial inventory fit: 4 fit the existing stack, 2 overflow to Void Vault.
	player.SetBankSlotForTest(-5, 0, "", 0, 0)
	player.SetMainSlotForTest(1, "StoneBlock", 995, 0)
	var partial = world.SpawnManager.SpawnDroppedItem("StoneBlock", 6, player.global_position + Vector3(0.2, 0.3, 0.0))
	partial.PickupForTest()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("StoneBlock")).is_equal(999)
	assert_int(player.CountBankItemForTest(-5, "StoneBlock")).is_equal(2)
	assert_bool(is_instance_valid(partial)).is_false()
	player.SetMainSlotForTest(1, "IronPickaxe", 1, 0)
	player.SetBankSlotForTest(-5, 0, "", 0, 0)

	# Closed Void Bag does not overflow pickups into the vault.
	player.SelectItemById("VoidLens")
	assert_bool(player.UseAlternateItem()).is_true()
	assert_bool(bool(player.IsVoidBagOpenInInventory)).is_false()
	var closed_drop = world.SpawnManager.SpawnDroppedItem("StoneBlock", 3, player.global_position + Vector3(0.2, 0.3, 0.0))
	closed_drop.PickupForTest()
	await get_tree().process_frame
	assert_int(player.CountBankItemForTest(-5, "StoneBlock")).is_equal(0)
	assert_bool(is_instance_valid(closed_drop)).is_true()
	assert_int(int(closed_drop.Amount)).is_equal(3)
	closed_drop.queue_free()
	await get_tree().process_frame

	# Reopen bag; DD2EnergyCrystal is excluded from Void Vault pickup overflow.
	assert_bool(player.UseAlternateItem()).is_true()
	assert_bool(bool(player.IsVoidBagOpenInInventory)).is_true()
	var dd2 = world.SpawnManager.SpawnDroppedItem("DD2EnergyCrystal", 1, player.global_position + Vector3(0.2, 0.3, 0.0))
	dd2.PickupForTest()
	await get_tree().process_frame
	assert_int(player.CountBankItemForTest(-5, "DD2EnergyCrystal")).is_equal(0)
	assert_bool(player.CanVoidVaultAccept("DD2EnergyCrystal")).is_false()
	assert_bool(is_instance_valid(dd2)).is_false()

	# Full 40-slot Void Vault blocks further overflow pickup.
	player.ClearSharedBanksForTest()
	for i in range(40):
		player.SetBankSlotForTest(-5, i, "IronPickaxe", 1, 0)
	var full_vault_drop = world.SpawnManager.SpawnDroppedItem("Gel", 1, player.global_position + Vector3(0.2, 0.3, 0.0))
	full_vault_drop.PickupForTest()
	await get_tree().process_frame
	assert_int(player.CountBankItemForTest(-5, "Gel")).is_equal(0)
	assert_bool(is_instance_valid(full_vault_drop)).is_true()
	assert_bool(player.CanVoidVaultAccept("Gel")).is_true()
	assert_bool(player.VoidVaultCanAcceptItem("Gel", 0)).is_false()
	full_vault_drop.queue_free()
	await Helper.dispose_world(self, world)
