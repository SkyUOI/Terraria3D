extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-BUILDER-BATCH:
# - Item 2325 BuilderPotion applies buff 107 Builder (2700s), Buff_107 icon/tooltip.
# - Builder grants +1 block placement reach and x1.25 placement speed (0.12s -> 0.096s cooldown).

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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func test_builder_potion_buff_icon_reach_and_placement_speed() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()

	assert_bool(absf(float(player.PlacementRangeBonusBlocks)) < 0.001).is_true()
	assert_bool(absf(float(player.TilePlacementSpeedMultiplier) - 1.0) < 0.001).is_true()
	assert_bool(absf(float(player.PlacementCooldownSeconds) - 0.12) < 0.001).is_true()

	# Baseline placement through the item-use path sets the 0.12s cooldown.
	player.GiveItem("StoneBlock", 2)
	assert_bool(player.SelectItemById("StoneBlock")).is_true()
	await get_tree().process_frame
	var cam: Camera3D = get_tree().root.get_camera_3d()
	assert_object(cam).is_not_null()
	cam.rotation_degrees = Vector3(-35.0, 0.0, 0.0)
	await get_tree().physics_frame
	var before_count := int(player.CountInventoryItem("StoneBlock"))
	player.UseSelectedItem()
	var cd_baseline := float(player.UseCooldownRemaining)
	assert_int(int(player.CountInventoryItem("StoneBlock"))).override_failure_message(
		"StoneBlock placement through UseSelectedItem should succeed").is_equal(before_count - 1)
	assert_bool(absf(cd_baseline - 0.12) < 0.001).override_failure_message(
		"Baseline block placement cooldown expected 0.12s, got %.4f" % cd_baseline).is_true()
	await get_tree().create_timer(0.25).timeout

	# Use BuilderPotion -> buff applied, icon/tooltip, +1 reach and x1.25 speed.
	player.ClearMainInventory()
	player.GiveItem("BuilderPotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("BuilderPotion"))).is_equal(0)
	assert_bool(player.HasBuff("Builder")).is_true()
	assert_bool(bool(player.BuilderActive)).is_true()
	var remaining := float(player.GetBuffRemainingTime("Builder"))
	assert_bool(remaining > 2698.0 and remaining <= 2700.0).is_true()
	assert_bool(absf(float(player.PlacementRangeBonusBlocks) - 1.0) < 0.001).is_true()
	assert_bool(absf(float(player.TilePlacementSpeedMultiplier) - 1.25) < 0.001).is_true()
	assert_bool(absf(float(player.PlacementCooldownSeconds) - 0.096) < 0.001).is_true()

	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_107.png")
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate("Game.BuffName.Builder")))).is_true()
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate("Game.BuffDescription.Builder")))).is_true()

	# Builder placement through UseSelectedItem sets the reduced cooldown (0.12 / 1.25 = 0.096s).
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 2)
	assert_bool(player.SelectItemById("StoneBlock")).is_true()
	await get_tree().process_frame
	cam = get_tree().root.get_camera_3d()
	cam.rotation_degrees = Vector3(-35.0, 0.0, 0.0)
	await get_tree().physics_frame
	before_count = int(player.CountInventoryItem("StoneBlock"))
	player.UseSelectedItem()
	var cd_builder := float(player.UseCooldownRemaining)
	assert_int(int(player.CountInventoryItem("StoneBlock"))).override_failure_message(
		"StoneBlock placement should succeed with Builder active").is_equal(before_count - 1)
	assert_bool(absf(cd_builder - 0.096) < 0.001).override_failure_message(
		"Builder placement cooldown expected 0.096s, got %.4f" % cd_builder).is_true()

	player.RemoveBuff("Builder")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Builder")).is_false()
	assert_bool(bool(player.BuilderActive)).is_false()
	assert_bool(absf(float(player.PlacementRangeBonusBlocks)) < 0.001).is_true()
	assert_bool(absf(float(player.TilePlacementSpeedMultiplier) - 1.0) < 0.001).is_true()

	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
