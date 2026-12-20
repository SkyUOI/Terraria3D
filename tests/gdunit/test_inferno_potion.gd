extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-INFERNO-BATCH:
# - Item 2348 Inferno Potion applies buff 116 Inferno (240s), Buff_116 icon/tooltip.
# - Inferno ring/OmniLight visual appears and damages hostile entities within 200px (6.25 units)
#   for 20 damage per second; removing the buff hides visuals and stops damage.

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

func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(3.0, 0.5, 0.0))
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			if node.has_node("Ai"):
				node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			return node
	return null

func test_inferno_potion_buff_visual_and_radius_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()

	var enemy: Node = await _spawn_enemy(world, player, "GreenSlime")
	assert_object(enemy).is_not_null()
	var health = null
	var hp_before := 0
	if enemy != null:
		health = enemy.get_node("Health")
		hp_before = int(health.CurrentHealth)

	await get_tree().create_timer(1.1).timeout
	if enemy != null:
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"Inferno should not damage before the potion is used").is_equal(hp_before)

	player.ClearMainInventory()
	player.GiveItem("InfernoPotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("InfernoPotion"))).is_equal(0)
	assert_bool(player.HasBuff("Inferno")).is_true()
	assert_bool(bool(player.InfernoActive)).is_true()
	var remaining := float(player.GetBuffRemainingTime("Inferno"))
	assert_bool(remaining > 238.0 and remaining <= 240.0).is_true()
	assert_bool(bool(player.InfernoVisualActive)).override_failure_message(
		"Inferno ring visual should be visible while buff active").is_true()
	assert_bool(absf(float(player.InfernoRadius) - 6.25) < 0.001).is_true()

	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_116.png")
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate("Game.BuffName.Inferno")))).is_true()
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate("Game.BuffDescription.Inferno")))).is_true()

	await get_tree().create_timer(1.25).timeout
	await get_tree().process_frame
	if enemy != null:
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"Inferno should damage nearby hostile entity within 200px").is_less(hp_before)
	assert_int(int(player.InfernoDamageTicks)).is_greater_equal(1)

	var hp_after_tick := int(health.CurrentHealth) if health != null else 0
	player.RemoveBuff("Inferno")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Inferno")).is_false()
	assert_bool(bool(player.InfernoVisualActive)).override_failure_message(
		"Inferno ring visual should hide when buff removed").is_false()
	await get_tree().create_timer(1.25).timeout
	if enemy != null:
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"Inferno should stop damaging after buff removed").is_equal(hp_after_tick)

	if enemy != null:
		enemy.queue_free()
	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
