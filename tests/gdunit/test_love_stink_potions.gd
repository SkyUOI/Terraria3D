extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-LOVE-STINK-BATCH:
# - Items 2352 LovePotion (Projectile 370) / 2353 StinkPotion (Projectile 371) are thrown consumables.
# - Vanilla Projectile 370/371: 14x14 hitbox, shootSpeed 9, no gravity for 15 ticks then +0.3px/tick^2
#   and x0.98 drag, 60s lifetime; on terrain/NPC/enemy/expiry Kill applies buff 119 Lovestruck or
#   120 Stinky for 1800 ticks (30s) to players/NPCs within 80px (2.5 units).
# - Buff icons Buff_119/Buff_120 + localized tooltips; Stinky is removed when wet.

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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _find_projectile(node_name: String) -> Node:
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.name).contains(node_name):
			return node
	return null

func _assert_active_icon(ui: Control, expected_slots: int, icon_name: String, buff_key: String, desc_key: String) -> void:
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(expected_slots)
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
		assert_bool(buff_tip_text.contains(_tr(buff_key))).override_failure_message(
			"Buff tooltip missing name %s: %s" % [buff_key, buff_tip_text]).is_true()
		assert_bool(buff_tip_text.contains(_tr(desc_key))).override_failure_message(
			"Buff tooltip missing description %s: %s" % [desc_key, buff_tip_text]).is_true()

func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String, offset: Vector3, exclude: Node = null) -> Node:
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion(type_id, player.global_position + offset)
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and node != exclude and str(node.TypeId) == type_id:
			if node.has_node("Ai"):
				node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			return node
	return null

func test_love_stink_items_throw_vanilla_projectiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()

	# LovePotion: consumed, spawns Projectile_370 shatter projectile immediately.
	player.GiveItem("LovePotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	var love_proj: Node = _find_projectile("LovePotionProjectile")
	assert_int(int(player.CountInventoryItem("LovePotion"))).is_equal(0)
	assert_object(love_proj).is_not_null()
	if love_proj != null:
		assert_str(str(love_proj.ShatterStatusBuffId)).is_equal("Lovestruck")
		assert_str(str(love_proj.SpriteName)).is_equal("Projectile_370")
		assert_bool(absf(float(love_proj.ShatterRadius) - 2.5) < 0.001).is_true()
		assert_bool(absf(float(love_proj.ShatterDuration) - 30.0) < 0.001).is_true()
		assert_bool(absf(float(love_proj.GravityDelaySeconds) - 0.25) < 0.001).is_true()
		assert_bool(absf(float(love_proj.AirDragPerTick) - 0.98) < 0.001).is_true()
		assert_bool(absf(float(love_proj.CollisionRadius) - 0.21875) < 0.001).is_true()
		assert_bool(absf(float(love_proj.LifeSeconds) - 60.0) < 0.001).is_true()
		assert_bool(absf(float(love_proj.MaxFallSpeed) - 60.0) < 0.001).is_true()
		love_proj.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

	# StinkPotion: consumed, spawns Projectile_371 shatter projectile immediately.
	player.ClearMainInventory()
	player.GiveItem("StinkPotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	var stink_proj: Node = _find_projectile("StinkPotionProjectile")
	assert_int(int(player.CountInventoryItem("StinkPotion"))).is_equal(0)
	assert_object(stink_proj).is_not_null()
	if stink_proj != null:
		assert_str(str(stink_proj.ShatterStatusBuffId)).is_equal("Stinky")
		assert_str(str(stink_proj.SpriteName)).is_equal("Projectile_371")
		assert_bool(absf(float(stink_proj.ShatterRadius) - 2.5) < 0.001).is_true()
		stink_proj.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_love_stink_shatter_aoe_buffs_icons_and_wet_removal() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	player.ClearMainInventory()

	var near_enemy: Node = await _spawn_enemy(world, player, "GreenSlime", Vector3(1.2, 0.2, 0.0))
	var far_enemy: Node = await _spawn_enemy(world, player, "GreenSlime", Vector3(4.5, 0.2, 0.0), near_enemy)
	assert_object(near_enemy).is_not_null()
	assert_object(far_enemy).is_not_null()
	if near_enemy == null or far_enemy == null:
		return
	var impact: Vector3 = near_enemy.global_position
	# Player is ~1.25 units from impact (inside 80 px), far_enemy ~3.3 units away (outside).
	assert_bool(player.global_position.distance_to(impact) < 2.5).is_true()
	assert_bool(far_enemy.global_position.distance_to(impact) > 2.5).is_true()

	# --- LovePotion burst: Lovestruck (buff 119) 30s to owner + nearby entity, not far entity. ---
	var love_proj = player.ThrowAffectionPotionForTest("LovePotion", impact, Vector3.ZERO)
	assert_object(love_proj).is_not_null()
	if love_proj != null:
		var love_center: Vector3 = love_proj.global_position
		var love_spatial_before := int(sm.SpatialPlayedCount)
		var love_played_before := int(sm.PlayedCount)
		love_proj.ShatterStatusPotion()
		assert_bool(love_proj.StatusPotionShattered).is_true()
		assert_int(int(love_proj.StatusPotionBursts)).is_equal(1)
		assert_int(int(sm.SpatialPlayedCount)).is_equal(love_spatial_before + 1)
		assert_int(int(sm.PlayedCount)).is_equal(love_played_before + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("Item_4")
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(love_center))).is_true()
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
		love_proj.ShatterStatusPotion()
		assert_int(int(love_proj.StatusPotionBursts)).is_equal(1)
		assert_int(int(sm.PlayedCount)).is_equal(love_played_before + 1)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Lovestruck")).is_true()
	var love_remaining := float(player.GetBuffRemainingTime("Lovestruck"))
	assert_bool(love_remaining > 29.0 and love_remaining <= 30.0).is_true()
	assert_bool(near_enemy.HasDebuff("Lovestruck")).is_true()
	var enemy_love := float(near_enemy.GetDebuffRemaining("Lovestruck"))
	assert_bool(enemy_love > 29.0 and enemy_love <= 30.0).is_true()
	assert_bool(far_enemy.HasDebuff("Lovestruck")).is_false()
	assert_int(get_tree().get_nodes_in_group("love_potion_burst").size()).is_greater_equal(1)
	await _assert_active_icon(ui, 1, "Buff_119.png", "Game.BuffName.Lovestruck", "Game.BuffDescription.Lovestruck")

	# Periodic hearts around affected entity.
	near_enemy.AdvanceDebuffsForTest(0.31)
	assert_int(int(near_enemy.StatusVfxPulses)).is_greater_equal(1)
	assert_int(get_tree().get_nodes_in_group("flask_lovestruck_vfx").size()).is_greater_equal(1)

	player.RemoveBuff("Lovestruck")
	near_enemy.ClearEntityDebuffsForTest()
	await get_tree().process_frame
	await get_tree().process_frame

	# --- StinkPotion burst: Stinky (buff 120) 30s; Buff_120 icon/tooltip. ---
	var stink_proj = player.ThrowAffectionPotionForTest("StinkPotion", impact, Vector3.ZERO)
	assert_object(stink_proj).is_not_null()
	if stink_proj != null:
		var stink_center: Vector3 = stink_proj.global_position
		var stink_spatial_before := int(sm.SpatialPlayedCount)
		var stink_played_before := int(sm.PlayedCount)
		stink_proj.ShatterStatusPotion()
		assert_bool(stink_proj.StatusPotionShattered).is_true()
		assert_int(int(stink_proj.StatusPotionBursts)).is_equal(1)
		assert_int(int(sm.SpatialPlayedCount)).is_equal(stink_spatial_before + 2)
		assert_int(int(sm.PlayedCount)).is_equal(stink_played_before + 2)
		assert_str(str(sm.PreviousSpatialSound)).is_equal("Shatter")
		assert_str(str(sm.LastSpatialSound)).is_equal("Item_16")
		assert_bool(bool(sm.PreviousSpatialPosition.is_equal_approx(stink_center))).is_true()
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(stink_center))).is_true()
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Stinky")).is_true()
	var stink_remaining := float(player.GetBuffRemainingTime("Stinky"))
	assert_bool(stink_remaining > 29.0 and stink_remaining <= 30.0).is_true()
	assert_bool(near_enemy.HasDebuff("Stinky")).is_true()
	assert_bool(far_enemy.HasDebuff("Stinky")).is_false()
	assert_int(get_tree().get_nodes_in_group("stink_potion_burst").size()).is_greater_equal(1)
	await _assert_active_icon(ui, 1, "Buff_120.png", "Game.BuffName.Stinky", "Game.BuffDescription.Stinky")
	near_enemy.AdvanceDebuffsForTest(0.31)
	assert_int(get_tree().get_nodes_in_group("flask_stinky_vfx").size()).is_greater_equal(1)

	# Vanilla Player.cs cancels Stinky when wet.
	world.FluidSystem.AddFluidBox("StinkTestWater", 1, player.global_position + Vector3.UP * 0.2, Vector3(1.2, 0.8, 1.2))
	world.FluidSystem.ProcessPlayerFluid(player, 0.016)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Stinky")).is_false()

	near_enemy.ClearEntityDebuffsForTest()
	far_enemy.ClearEntityDebuffsForTest()
	near_enemy.queue_free()
	far_enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_projectile_named_finish_cue_is_positional() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	var projectile = load("res://src/items/MagicProjectile.cs").new()
	projectile.FinishSoundName = "Item_4"
	world.add_child(projectile)
	var probe_pos: Vector3 = player.global_position + Vector3(4.5, 2.0, -3.5)
	projectile.global_position = probe_pos
	var spatial_before := int(sm.SpatialPlayedCount)
	projectile.FinishProjectile()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_4")
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(probe_pos))).override_failure_message(
		"Projectile finish cue should play at the projectile, got %s vs %s" % [
			str(sm.LastSpatialPosition), str(probe_pos)]).is_true()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_love_potion_real_terrain_impact_applies_buff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.RemoveBuff("Lovestruck")
	await get_tree().process_frame
	var proj = player.ThrowAffectionPotionForTest("LovePotion",
		player.global_position + Vector3.UP * 1.6, Vector3.DOWN * 3.0)
	assert_object(proj).is_not_null()
	await get_tree().create_timer(1.2).timeout
	await get_tree().process_frame
	assert_bool(player.HasBuff("Lovestruck")).override_failure_message(
		"Thrown Love Potion should hit terrain near the player and apply Lovestruck").is_true()
	if proj != null and is_instance_valid(proj):
		assert_bool(proj.StatusPotionShattered).is_true()
	player.RemoveBuff("Lovestruck")
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
