extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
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
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _select_item(player: CharacterBody3D, item_id: String, amount: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, amount)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _drops_of(world: Node, item_id: String) -> Array:
	var found := []
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id:
			found.append(node)
	return found

func test_bottled_honey_heals_80_honey_buff_potion_sickness_and_quick_heal() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_select_item(player, "BottledHoney", 3)
	var max_hp := int(player.EffectiveMaxHealth)
	player.Health = max_hp - 400
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.Health)).override_failure_message(
		"Bottled Honey must heal 80 life (Item 1134 healLife)").is_equal(max_hp - 320)
	assert_int(int(player.CountInventoryItem("BottledHoney"))).is_equal(2)
	assert_bool(player.HasBuff("Honey")).override_failure_message(
		"Bottled Honey must grant Honey buff 48").is_true()
	assert_bool(player.HasBuff("PotionSickness")).override_failure_message(
		"Bottled Honey is a potion and applies Potion Sickness").is_true()
	var honey_left := float(player.GetBuffRemainingTime("Honey"))
	assert_bool(honey_left > 14.0 and honey_left <= 15.0).override_failure_message(
		"Honey buff duration expected 15s, got %.2f" % honey_left).is_true()
	var sickness_left := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_bool(sickness_left > 59.0 and sickness_left <= 60.0).override_failure_message(
		"Potion Sickness expected 60s, got %.2f" % sickness_left).is_true()
	assert_int(int(player.BottledHoneyUsesForTest)).is_equal(1)

	# Potion Sickness blocks another Bottled Honey without consuming it.
	player.Health = max_hp - 400
	player.UseSelectedItem()
	assert_int(int(player.Health)).is_equal(max_hp - 400)
	assert_int(int(player.CountInventoryItem("BottledHoney"))).is_equal(2)

	# Quick Heal applies Honey + Potion Sickness and consumes one Bottled Honey.
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.GiveItem("BottledHoney", 1)
	player.Health = max_hp - 80
	assert_bool(player.QuickHeal()).override_failure_message(
		"QuickHeal should select BottledHoney as exact 80 heal").is_true()
	assert_int(int(player.Health)).is_equal(max_hp)
	assert_int(int(player.CountInventoryItem("BottledHoney"))).is_equal(0)
	assert_bool(player.HasBuff("Honey")).is_true()
	assert_bool(player.HasBuff("PotionSickness")).is_true()
	await Helper.dispose_world(self, world)

func test_encumbering_stone_blocks_pickups_toggle_and_ignored_restoratives() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Encumbering Stone in inventory blocks pickup magnet and direct pickup.
	_select_item(player, "EncumberingStone", 1)
	assert_bool(bool(player.PreventAllItemPickups)).is_true()
	assert_bool(player.CanAcceptItemFromWorld("Torch")).is_false()
	assert_bool(player.CanAcceptItemFromWorld("Heart")).is_true()
	assert_bool(player.CanAcceptItemFromWorld("ManaCloakStar")).is_true()
	assert_bool(player.CanAcceptItemFromWorld("NebulaPickup1")).is_true()
	var gel = world.SpawnManager.SpawnDroppedItem("Gel", 1, player.global_position + Vector3(0.2, 0.3, 0.0))
	assert_object(gel).is_not_null()
	gel.PickupForTest()
	await get_tree().process_frame
	assert_bool(is_instance_valid(gel)).is_true()
	assert_int(int(player.CountInventoryItem("Gel"))).is_equal(0)

	# Vanilla IgnoresEncumberingStone items still collect.
	var heart = world.SpawnManager.SpawnDroppedItem("Heart", 1, player.global_position + Vector3(0.2, 0.3, 0.0))
	assert_object(heart).is_not_null()
	player.Health = 50
	heart.PickupForTest()
	await get_tree().process_frame
	assert_int(int(player.Health)).is_equal(70)

	# Right-click toggle 4346 <-> 5391 unlocks and re-locks pickups.
	assert_bool(player.UseAlternateItem()).override_failure_message(
		"Encumbering Stone right-click should toggle").is_true()
	assert_str(str(player.SelectedItemIdForTest)).is_equal("UncumberingStone")
	assert_bool(bool(player.PreventAllItemPickups)).is_false()
	assert_int(int(player.EncumberingStoneTogglesForTest)).is_equal(1)
	assert_bool(player.CanAcceptItemFromWorld("Torch")).is_true()
	gel.PickupForTest()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Gel"))).is_equal(1)
	assert_bool(is_instance_valid(gel) and not gel.is_queued_for_deletion()).is_false()
	assert_bool(player.UseAlternateItem()).is_true()
	assert_str(str(player.SelectedItemIdForTest)).is_equal("EncumberingStone")
	assert_bool(bool(player.PreventAllItemPickups)).is_true()
	await Helper.dispose_world(self, world)

func test_paper_airplanes_trail_bob_and_drop_on_terrain() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))

	for item_id in ["PaperAirplaneA", "PaperAirplaneB"]:
		_select_item(player, item_id, 1)
		player.UseSelectedItem()
		var planes := get_tree().get_nodes_in_group("paper_airplane_projectile")
		assert_int(planes.size()).override_failure_message(
			item_id + " should spawn one paper airplane projectile").is_equal(1)
		var plane = planes[0]
		# Freeze automatic physics while inspecting and constructing a wall in the flight path.
		plane.set_physics_process(false)
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(0)
		assert_str(str(plane.SpriteName)).is_equal(
			"Projectile_762" if item_id == "PaperAirplaneB" else "Projectile_761")
		assert_str(str(plane.SourceItemId)).is_equal(item_id)
		assert_int(int(plane.Damage)).is_equal(4)
		var start_pos: Vector3 = plane.global_position
		var dir: Vector3 = plane.Velocity
		dir.y = 0.0
		dir = dir.normalized()
		var wall_cells := []
		var aim: Vector3 = start_pos + dir * 2.6
		for dx in range(-1, 2):
			for dy in range(-2, 3):
				for dz in range(-1, 2):
					var local: Vector3 = terrain.to_local(aim) + Vector3(dx, dy, dz)
					var cell := Vector3i(int(floor(local.x)), int(floor(local.y)), int(floor(local.z)))
					wall_cells.append(cell)
					tool.set_voxel(cell, stone)
		await get_tree().process_frame
		plane.AdvanceForTest(5)
		assert_int(int(plane.AgeTicks)).is_equal(5)
		assert_bool(plane.global_position.distance_to(start_pos) > 0.2).is_true()
		assert_bool(absf(float(plane.Velocity.y)) > 0.01).override_failure_message(
			item_id + " AI_159 vertical bobbing should change Velocity.Y").is_true()
		plane.AdvanceForTest(120)
		assert_int(int(plane.TerrainLandings)).override_failure_message(
			item_id + " should land on terrain").is_equal(1)
		assert_bool(bool(plane.DroppedItemOnLanding)).is_true()
		assert_bool(bool(plane.Finished)).is_true()
		await get_tree().process_frame
		var drops := _drops_of(world, item_id)
		assert_int(drops.size()).override_failure_message(
			item_id + " should drop matching item on landing").is_equal(1)
		for cell in wall_cells:
			tool.set_voxel(cell, 0)
		for node in drops:
			node.queue_free()
		await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_release_doves_frame_flight_bounce_and_lifetime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_select_item(player, "ReleaseDoves", 3)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("ReleaseDoves"))).is_equal(2)
	var doves_list := get_tree().get_nodes_in_group("release_doves_projectile")
	assert_int(doves_list.size()).is_equal(1)
	var dove = doves_list[0]
	assert_str(str(dove.SpriteName)).is_equal("Projectile_851")
	dove.set_physics_process(false)
	# Open sky drift: frame animation advances and AI_166 adds upward velocity.
	dove.global_position = player.global_position + Vector3(0.0, 4.0, 0.0)
	dove.Velocity = Vector3(0.5, 0.0, 0.0)
	var start_frame := int(dove.Frame)
	dove.AdvanceForTest(5)
	assert_bool(int(dove.FramesAdvanced) > 0).override_failure_message(
		"Release Doves should advance the 4-frame sheet").is_true()
	assert_int(int(dove.Frame)).is_not_equal(start_frame)
	dove.AdvanceForTest(55)
	assert_bool(float(dove.Velocity.y) > 0.5).override_failure_message(
		"Release Doves AI_166 should drift upward").is_true()
	assert_int(int(dove.TerrainBounces)).is_equal(0)
	# Force a downward approach to terrain to exercise the type-851 bounce.
	dove.global_position = player.global_position + Vector3(0.0, 1.0, 0.0)
	dove.Velocity = Vector3(0.0, -5.0, 0.0)
	dove.AdvanceForTest(30)
	assert_bool(int(dove.TerrainBounces) >= 1).override_failure_message(
		"Release Doves should bounce off terrain").is_true()
	assert_bool(bool(dove.FadingOut)).is_false()
	dove.AdvanceForTest(400)
	assert_bool(bool(dove.Finished)).override_failure_message(
		"Release Doves should expire after 300 ticks").is_true()
	await Helper.dispose_world(self, world)

func test_football_bounces_rolls_stops_and_drops_item() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_select_item(player, "Football", 1)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Football"))).is_equal(0)
	var balls := get_tree().get_nodes_in_group("football_projectile")
	assert_int(balls.size()).is_equal(1)
	var ball = balls[0]
	assert_str(str(ball.SpriteName)).is_equal("Projectile_861")
	ball.set_physics_process(false)
	# Move the player far away so contact does not end the simulation early.
	var original_feet: Vector3 = player.global_position
	player.global_position = original_feet + Vector3(0.0, 40.0, 0.0)
	ball.global_position = original_feet + Vector3(0.0, 0.8, 0.0)
	ball.Configure(Vector3(0.2, 2.2, 0.0))
	ball.AdvanceForTest(3)
	assert_bool(int(ball.Frame) >= 1 and int(ball.Frame) <= 3).override_failure_message(
		"Football should animate frames 1..3 before first terrain bounce, got %d" % int(ball.Frame)).is_true()
	ball.AdvanceForTest(500)
	assert_bool(int(ball.Bounces) >= 2).override_failure_message(
		"Football should bounce and lose energy on terrain").is_true()
	assert_bool(bool(ball.Finished)).override_failure_message(
		"Football should stop and finish after rolling").is_true()
	assert_bool(bool(ball.DroppedItemOnFinish)).is_true()
	await get_tree().process_frame
	var drops := _drops_of(world, "Football")
	assert_int(drops.size()).override_failure_message(
		"Stopped Football should drop Item 4743").is_equal(1)
	await Helper.dispose_world(self, world)
