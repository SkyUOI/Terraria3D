extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const RED_DEBUFFS := ["Poisoned", "Darkness", "Cursed", "OnFire", "Bleeding", "Confused", "Slow", "Weak", "Silenced", "BrokenArmor", "Suffocation"]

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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func test_wormhole_and_red_potion_effects() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()

	# Wormhole in single-player: no teammate -> unconsumed and no teleport.
	player.GiveItem("WormholePotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("WormholePotion"))).is_equal(1)
	assert_int(int(player.WormholePotionUses)).is_equal(0)

	# With a teammate target: consumes and teleports.
	var target: Vector3 = player.global_position + Vector3(3.0, 0.0, 0.0)
	player.SetWormholeTargetForTest(target)
	player.UseSelectedItem()
	player.ClearWormholeTargetForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("WormholePotion"))).is_equal(0)
	assert_int(int(player.WormholePotionUses)).is_equal(1)
	assert_bool(player.global_position.distance_to(target) < 0.05).override_failure_message(
		"Wormhole Potion should teleport to teammate target").is_true()
	assert_bool(player.velocity.length() < 0.01).is_true()

	# Red Potion: all 11 normal-world debuffs for 3600s and 11 visible HUD icons.
	player.ClearMainInventory()
	player.GiveItem("RedPotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("RedPotion"))).is_equal(0)
	assert_int(int(player.RedPotionUses)).is_equal(1)
	for buff_id in RED_DEBUFFS:
		assert_bool(player.HasBuff(buff_id)).override_failure_message(
			"Red Potion missing debuff " + buff_id).is_true()
		var remaining := float(player.GetBuffRemainingTime(buff_id))
		assert_bool(remaining > 3598.0 and remaining <= 3600.0).override_failure_message(
			"Red Potion duration for %s expected ~3600s, got %.2f" % [buff_id, remaining]).is_true()
	assert_bool(int(ui.VisibleBuffSlotCount) >= 11).override_failure_message(
		"Red Potion should show all 11 debuff icons").is_true()
	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon0).is_not_null()
	if icon0 != null:
		var tex := icon0.find_child("Icon", true, false) as TextureRect
		assert_object(tex).is_not_null()
		if tex != null and tex.texture != null:
			assert_str(str(tex.texture.resource_path)).ends_with("Buff_20.png")
		_push_motion(icon0.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(tip.is_visible_in_tree()).is_true()
		var tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(tip_text.contains(str(TranslationServer.translate("Game.BuffName.Poisoned")))).is_true()
		assert_bool(tip_text.contains(str(TranslationServer.translate("Game.BuffDescription.Poisoned")))).is_true()

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
