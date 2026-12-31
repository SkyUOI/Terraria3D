extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-THORNS-TITAN-BATCH:
# - ThornsPotion 301 buff 14 Thorns 480s: melee contact attacker takes 100% raw contact damage back (max 1000, kb 10).
# - TitanPotion 2326 buff 108 Titan 480s: player melee/ranged/magic/summon knockback x1.5.
# - Buff icons Buff_14/Buff_108 and tooltips.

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

func _use_potion(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame

func _assert_active_icon(ui: Control, icon_name: String, buff_key: String, desc_key: String) -> void:
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with(icon_name)
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate(buff_key)))).is_true()
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate(desc_key)))).is_true()

func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(2.0, 0.5, 0.0))
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			if node.has_node("Ai"):
				node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			return node
	return null

func test_thorns_and_titan_potions_in_combat() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()

	# --- Thorns buff icon/tooltip and melee contact reflection ---
	await _use_potion(player, "ThornsPotion")
	assert_bool(player.HasBuff("Thorns")).is_true()
	assert_bool(bool(player.ThornsActive)).is_true()
	await _assert_active_icon(ui, "Buff_14.png", "Game.BuffName.Thorns", "Game.BuffDescription.Thorns")
	player.RemoveBuff("Thorns")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Thorns")).is_false()
	assert_bool(bool(player.ThornsActive)).is_false()

	var enemy: Node = await _spawn_enemy(world, player, "GreenSlime")
	assert_object(enemy).is_not_null()
	if enemy != null:
		var health = enemy.get_node("Health")
		var enemy_hp_before := int(health.CurrentHealth)
		# Without Thorns, contact damage hurts the player but not the attacker.
		player.Health = 100000
		enemy.DealContactDamageToPlayerForTest(player, 4.0)
		assert_int(int(player.Health)).is_less(100000)
		assert_int(int(health.CurrentHealth)).is_equal(enemy_hp_before)
		await get_tree().create_timer(0.8).timeout

		# With Thorns, the attacker takes the raw contact damage back.
		player.ApplyBuff("Thorns", 480.0)
		player.Health = 100000
		enemy_hp_before = int(health.CurrentHealth)
		enemy.DealContactDamageToPlayerForTest(player, 4.0)
		assert_int(int(player.Health)).is_less(100000)
		assert_int(int(health.CurrentHealth)).is_less(enemy_hp_before)
		player.RemoveBuff("Thorns")
		enemy.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	# --- Titan buff icon/tooltip, x1.5 knockback on player attacks ---
	player.ClearMainInventory()
	assert_bool(absf(float(player.KnockbackMultiplier) - 1.0) < 0.0001).is_true()
	var base_enemy: Node = await _spawn_enemy(world, player, "GreenSlime")
	assert_object(base_enemy).is_not_null()
	var base_kb := 0.0
	if base_enemy != null:
		# Slime AI folds incoming knockback into Ai001VelocityPx (pixels/tick).
		var kb_before := float(base_enemy.Ai001VelocityPx.x)
		base_enemy.TakeDamage(1, Vector3.RIGHT, 4.0, 0)
		base_kb = float(base_enemy.Ai001VelocityPx.x) - kb_before
		assert_bool(base_kb > 0.0).override_failure_message("Baseline knockback should be positive").is_true()
		base_enemy.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	await _use_potion(player, "TitanPotion")
	assert_bool(player.HasBuff("Titan")).is_true()
	assert_bool(bool(player.TitanActive)).is_true()
	assert_bool(absf(float(player.KnockbackMultiplier) - 1.5) < 0.0001).is_true()
	await _assert_active_icon(ui, "Buff_108.png", "Game.BuffName.Titan", "Game.BuffDescription.Titan")

	var titan_enemy: Node = await _spawn_enemy(world, player, "GreenSlime")
	assert_object(titan_enemy).is_not_null()
	if titan_enemy != null and base_kb > 0.0:
		var titan_before := float(titan_enemy.Ai001VelocityPx.x)
		titan_enemy.TakeDamage(1, Vector3.RIGHT, 4.0, 0)
		var titan_kb := float(titan_enemy.Ai001VelocityPx.x) - titan_before
		assert_bool(absf(titan_kb - base_kb * 1.5) < 0.01).override_failure_message(
			"Titan knockback expected %.3f, got %.3f" % [base_kb * 1.5, titan_kb]).is_true()
		titan_enemy.queue_free()

	player.RemoveBuff("Titan")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Titan")).is_false()
	assert_bool(absf(float(player.KnockbackMultiplier) - 1.0) < 0.0001).is_true()

	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
