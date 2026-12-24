extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-BANNER-CLAIM-SLOT-CONTEXT-35-TEXTURES:
# Vanilla BannerClaimingUI draws cells with ItemSlot.Draw context 35:
# - normal cell: Inventory_Back2 with color2 = Main.inventoryBack (60 Hz byte pulse)
# - new banner (DrawNewAndShinyHighlightOverride): Inventory_Back15
# - focused list cell (DrawGoldBGForCraftingMaterial): Inventory_Back14 white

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
	return [world, player]

func _enemy_for(world: Node, player: CharacterBody3D, id: String) -> Node:
	var enemy = load("res://src/entities/enemies/green_slime.tscn").instantiate()
	enemy.TypeId = id
	enemy.Player = player
	enemy.position = player.global_position + Vector3.UP * 5
	world.add_child(enemy)
	enemy.set_physics_process(false)
	enemy.Ai.set_physics_process(false)
	return enemy

func _gray(byte_value: int) -> Color:
	var v := byte_value / 255.0
	return Color(v, v, v, v)

func _slot_bg(ui: Control, slot_name: String) -> TextureRect:
	var slot := ui.find_child(slot_name, true, false) as Control
	if slot == null:
		return null
	return slot.find_child("Bg", true, false) as TextureRect

func test_banner_claim_context_35_back2_back15_and_pulse() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")
	player.ClearMainInventory()
	for _i in range(50):
		var zombie := _enemy_for(world, player, "Zombie")
		zombie.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	for _i in range(10):
		var bones := _enemy_for(world, player, "DoctorBones")
		bones.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	assert_int(player.BannerClaims("ZombieBanner")).is_equal(1)
	assert_int(player.BannerClaims("DoctorBonesBanner")).is_equal(1)

	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var toggle := ui.find_child("BannerToggle", true, false) as BaseButton
	assert_object(toggle).override_failure_message("Missing visible BannerToggle").is_not_null()
	if toggle == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(toggle.visible).is_true()
	toggle.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(ui.BannerPageOpen).is_true()
	toggle.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(ui.BannerGridOpen).is_true()
	assert_int(ui.BannerClaimableCount).is_equal(2)

	var selected_bg := _slot_bg(ui, "BannerClaim_0")
	var new_bg := _slot_bg(ui, "BannerClaim_1")
	assert_object(selected_bg).is_not_null()
	assert_object(new_bg).is_not_null()
	if selected_bg == null or new_bg == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(selected_bg.texture.resource_path)).override_failure_message(
		"Focused banner cell should use Inventory_Back14").contains("Inventory_Back14.png")
	assert_bool(selected_bg.modulate.is_equal_approx(Color.WHITE)).is_true()
	assert_str(str(new_bg.texture.resource_path)).override_failure_message(
		"New banner cell should use Inventory_Back15").contains("Inventory_Back15.png")

	# Pulse trough 180, mid 219, peak 240 updates unselected banner cell modulate.
	ui.set_process(false)
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(180)
	assert_bool(new_bg.modulate.is_equal_approx(_gray(180))).override_failure_message(
		"New banner modulate %s != pulse 180" % str(new_bg.modulate)).is_true()
	assert_bool(selected_bg.modulate.is_equal_approx(Color.WHITE)).is_true()
	ui.AdvanceInventoryPulseForTest(200.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(219)
	assert_bool(new_bg.modulate.is_equal_approx(_gray(219))).override_failure_message(
		"New banner modulate %s != pulse 219" % str(new_bg.modulate)).is_true()

	# Hover clears BannerSystem.IsNewBanner -> normal context 35 Inventory_Back2 + pulse.
	var first_cell := ui.find_child("BannerClaim_1", true, false) as Control
	assert_object(first_cell).is_not_null()
	if first_cell != null:
		first_cell.mouse_entered.emit()
		await get_tree().process_frame
	assert_str(str(new_bg.texture.resource_path)).override_failure_message(
		"Hovered/cleared banner cell should use Inventory_Back2").contains("Inventory_Back2.png")
	assert_bool(new_bg.modulate.is_equal_approx(_gray(219))).override_failure_message(
		"Normal banner modulate %s != pulse 219" % str(new_bg.modulate)).is_true()
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(240)
	assert_bool(new_bg.modulate.is_equal_approx(_gray(240))).override_failure_message(
		"Normal banner modulate %s != pulse 240" % str(new_bg.modulate)).is_true()

	ui.set_process(true)
	await Helper.dispose_world(self, world)
