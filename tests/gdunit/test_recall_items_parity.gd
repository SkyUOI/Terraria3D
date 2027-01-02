extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UTILITY-RECALL-MIRROR-CONCH-PARITY.
# Vanilla Player.cs ItemCheck:
# - MagicMirror (50), CellPhone (3124), IceMirror (3199), Shellphone Home (5358) and
#   ShellphoneDummy (5437): useTime/useAnimation 90, teleport at itemTime == 45
#   (45 elapsed ticks) via Spawn(RecallFromItem) (valid bed spawn else world spawn),
#   RemoveAllGrapplingHooks, Dust 15 idle + 70 pre + 70 post.
# - Shellphone Spawn (5359): Dust 267 green/green/yellow/white, world spawn at 45.
# - MagicConch (4263) / Shellphone Ocean (5360): water dust ring, ocean teleport at 45.
# - DemonConch (4819) / Shellphone Hell (5361): Dust 35 ring, Underworld teleport at 45.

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
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _select_item(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _near_world_spawn(player: CharacterBody3D, spawn_pos: Vector3) -> bool:
	return absf(player.global_position.x - spawn_pos.x) < 2.0 and absf(player.global_position.z - spawn_pos.z) < 2.0

func _expected_water_dust(world: Node) -> int:
	var style := int(world.WorldEvents.CurrentWaterStyleForTest)
	match style:
		2: return 98
		3: return 99
		4: return 100
		5: return 101
		6: return 102
		7: return 103
		8: return 104
		9: return 105
		10: return 123
		12: return 288
		_: return 33

func _latch_hook(world: Node, player: CharacterBody3D) -> bool:
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var local: Vector3 = terrain.to_local(player.global_position).floor()
	var base := Vector3i(int(local.x), int(local.y) + 60, int(local.z))
	for x in range(base.x - 6, base.x + 7):
		for y in range(base.y - 3, base.y + 7):
			for z in range(base.z - 6, base.z + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone: int = int(world.GetBlockModel("Stone"))
	tool.set_voxel(Vector3i(base.x + 4, base.y + 2, base.z), stone)
	await get_tree().process_frame
	player.global_position = terrain.to_global(Vector3(base.x + 0.5, base.y + 2.5, base.z + 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().process_frame
	var cam: Camera3D = get_tree().root.get_camera_3d()
	cam.look_at(terrain.to_global(Vector3(base.x + 4, base.y + 2, base.z) + Vector3.ONE * 0.5), Vector3.UP)
	return bool(player.SpecialEquip.TryFireHook(cam, terrain, "GrapplingHook"))

func test_mirror_family_timing_dust_hooks_and_counter_parity() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawn_pos: Vector3 = player.global_position

	# Latch a hook so Magic Mirror's RemoveAllGrapplingHooks at itemTime==45 is covered.
	assert_bool(await _latch_hook(world, player)).override_failure_message(
		"GrapplingHook did not latch for recall test").is_true()
	assert_int(int(player.SpecialEquip.ActiveHookCount)).is_equal(1)
	player.global_position = spawn_pos + Vector3(22.0, 3.0, 16.0)
	player.velocity = Vector3.ZERO

	for item_id in ["MagicMirror", "IceMirror", "CellPhone", "Shellphone", "ShellphoneDummy"]:
		_select_item(player, item_id)
		if item_id != "MagicMirror":
			player.global_position = spawn_pos + Vector3(26.0, 4.0, 18.0)
			player.velocity = Vector3.ZERO
		else:
			# Restore MagicMirror start position after the hook setup moved the player.
			player.global_position = spawn_pos + Vector3(22.0, 3.0, 16.0)
		player.ResetRecallItemDustForTest()
		var before_anim := int(player.RecallItemAnimationsStarted)
		var before_magic := int(player.MagicMirrorUses)
		var before_ice := int(player.IceMirrorUses)
		var before_cell := int(player.CellPhoneUses)
		var before_shell := int(player.ShellphoneUses)
		var far_pos: Vector3 = player.global_position

		player.UseSelectedItem()
		assert_bool(player.PendingRecallItemUse).override_failure_message(
			item_id + " should start 90-tick recall use").is_true()
		assert_str(str(player.PendingRecallItemId)).is_equal(item_id)
		assert_int(int(player.PendingRecallItemElapsedTicks)).is_equal(0)
		assert_bool(float(player.UseCooldownRemaining) > 1.49).override_failure_message(
			item_id + " should set 90-tick use cooldown").is_true()
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(1)
		assert_int(int(player.RecallItemAnimationsStarted)).is_equal(before_anim + 1)
		assert_bool(player.global_position.distance_to(far_pos) < 0.01).is_true()
		if item_id == "MagicMirror":
			assert_int(int(player.SpecialEquip.ActiveHookCount)).is_equal(1)

		# 30 elapsed ticks (0.5 s): still animating, dust 15 idle spawned, no teleport.
		player.AdvanceRecallItemUseForTest(0.5)
		assert_bool(bool(player.PendingRecallItemUse)).is_true()
		assert_int(int(player.PendingRecallItemElapsedTicks)).is_equal(30)
		assert_bool(player.global_position.distance_to(far_pos) < 0.01).is_true()
		assert_int(int(player.LastRecallItemDustId)).is_equal(15)
		assert_int(int(player.RecallItemDustParticlesSpawned)).is_greater_equal(15)
		assert_int(int(player.RecallItemDustBurstsSpawned)).is_equal(0)
		assert_int(int(player.MagicMirrorUses)).is_equal(before_magic)
		assert_int(int(player.IceMirrorUses)).is_equal(before_ice)
		assert_int(int(player.CellPhoneUses)).is_equal(before_cell)
		assert_int(int(player.ShellphoneUses)).is_equal(before_shell)

		# 48 elapsed ticks (0.8 s): teleported at itemTime==45 with 70+70 Dust 15 bursts.
		player.AdvanceRecallItemUseForTest(0.3)
		assert_int(int(player.RecallItemDustBurstsSpawned)).is_equal(2)
		assert_int(int(player.RecallItemBurstParticlesSpawned)).is_equal(140)
		assert_int(int(player.LastRecallItemDustId)).is_equal(15)
		assert_bool(_near_world_spawn(player, spawn_pos)).override_failure_message(
			item_id + " did not return near world spawn, pos=%s" % str(player.global_position)).is_true()
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(1)
		match item_id:
			"MagicMirror":
				assert_int(int(player.MagicMirrorUses)).is_equal(before_magic + 1)
				assert_int(int(player.SpecialEquip.ActiveHookCount)).is_equal(0)
			"IceMirror":
				assert_int(int(player.IceMirrorUses)).is_equal(before_ice + 1)
			"CellPhone":
				assert_int(int(player.CellPhoneUses)).is_equal(before_cell + 1)
			_:
				assert_int(int(player.ShellphoneUses)).is_equal(before_shell + 1)

		# Item animation ends at 90 ticks.
		player.AdvanceRecallItemUseForTest(0.8)
		assert_bool(bool(player.PendingRecallItemUse)).is_false()
		assert_int(int(player.PendingRecallItemElapsedTicks)).is_equal(0)

	await Helper.dispose_world(self, world)

func test_conch_water_fire_dust_rings_and_teleports() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawn_pos: Vector3 = player.global_position
	var expected_water := _expected_water_dust(world)

	# Magic Conch / Shellphone (Ocean): water dust ring at 2/3 ticks, teleport at 45.
	for item_id in ["MagicConch", "ShellphoneOcean"]:
		_select_item(player, item_id)
		player.global_position = spawn_pos + Vector3(28.0, 3.0, 14.0)
		player.velocity = Vector3.ZERO
		player.ResetRecallItemDustForTest()
		var before_shell := int(player.ShellphoneUses)
		var before_magic := int(player.MagicConchUses)
		var start_pos: Vector3 = player.global_position
		player.UseSelectedItem()
		assert_bool(player.PendingRecallItemUse).is_true()
		player.AdvanceRecallItemUseForTest(0.5)
		assert_bool(player.PendingRecallItemUse).is_true()
		assert_int(int(player.PendingRecallItemElapsedTicks)).is_equal(30)
		assert_int(int(player.LastRecallItemDustId)).is_equal(expected_water)
		# 2/3 deterministic cadence over ticks 1..30 = 20 puffs.
		assert_int(int(player.RecallItemDustParticlesSpawned)).is_equal(20)
		assert_bool(player.global_position.distance_to(start_pos) < 0.01).is_true()
		assert_int(int(player.MagicConchUses)).is_equal(before_magic)
		assert_int(int(player.ShellphoneUses)).is_equal(before_shell)
		player.AdvanceRecallItemUseForTest(0.3)
		assert_bool(bool(player.IsInOceanBiome)).override_failure_message(
			item_id + " destination should be in ocean biome").is_true()
		assert_bool(bool(player.IsInUnderworldLayer)).is_false()
		if item_id == "MagicConch":
			assert_int(int(player.MagicConchUses)).is_equal(before_magic + 1)
			assert_int(int(player.ShellphoneUses)).is_equal(before_shell)
		else:
			assert_int(int(player.ShellphoneUses)).is_equal(before_shell + 1)
		player.AdvanceRecallItemUseForTest(0.8)
		assert_bool(bool(player.PendingRecallItemUse)).is_false()

	# Demon Conch / Shellphone (Underworld): Dust 35 ring, Underworld teleport at 45.
	for item_id in ["DemonConch", "ShellphoneHell"]:
		_select_item(player, item_id)
		player.global_position = spawn_pos + Vector3(24.0, 2.0, 12.0)
		player.velocity = Vector3.ZERO
		player.ResetRecallItemDustForTest()
		var before_shell := int(player.ShellphoneUses)
		var before_demon := int(player.DemonConchUses)
		var start_pos: Vector3 = player.global_position
		player.UseSelectedItem()
		assert_bool(player.PendingRecallItemUse).is_true()
		player.AdvanceRecallItemUseForTest(0.5)
		assert_bool(player.PendingRecallItemUse).is_true()
		assert_int(int(player.LastRecallItemDustId)).is_equal(35)
		assert_int(int(player.RecallItemDustParticlesSpawned)).is_equal(20)
		assert_bool(player.global_position.distance_to(start_pos) < 0.01).is_true()
		assert_int(int(player.DemonConchUses)).is_equal(before_demon)
		assert_int(int(player.ShellphoneUses)).is_equal(before_shell)
		player.AdvanceRecallItemUseForTest(0.3)
		assert_bool(bool(player.IsInUnderworldLayer)).override_failure_message(
			item_id + " destination should be in Underworld layer").is_true()
		assert_bool(bool(player.IsInOceanBiome)).is_false()
		if item_id == "DemonConch":
			assert_int(int(player.DemonConchUses)).is_equal(before_demon + 1)
			assert_int(int(player.ShellphoneUses)).is_equal(before_shell)
		else:
			assert_int(int(player.ShellphoneUses)).is_equal(before_shell + 1)
		player.AdvanceRecallItemUseForTest(0.8)
		assert_bool(bool(player.PendingRecallItemUse)).is_false()

	await Helper.dispose_world(self, world)

func test_shellphone_spawn_sparkles_world_spawn_and_ice_mirror_bed_recall() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawn_pos: Vector3 = player.global_position
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var local: Vector3 = terrain.to_local(player.global_position).floor()
	var base := Vector3i(int(local.x), int(local.y) + 50, int(local.z))
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(base.x - 5, base.x + 6):
		for y in range(base.y, base.y + 9):
			for z in range(base.z - 5, base.z + 6):
				tool.set_voxel(Vector3i(x, y, z), 0)
		for z in range(base.z - 5, base.z + 6):
			tool.set_voxel(Vector3i(x, base.y - 1, z), stone)
	await get_tree().process_frame
	player.global_position = terrain.to_global(Vector3(
		base.x + 0.5, float(base.y) + float(player.FeetOffsetY) / 0.5 + 0.05, base.z + 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().process_frame

	# Shellphone (Spawn): Dust 267 sparkle green/green/yellow/white, ignores bed and uses world spawn.
	_select_item(player, "ShellphoneSpawn")
	player.ResetRecallItemDustForTest()
	var before_shell := int(player.ShellphoneUses)
	player.UseSelectedItem()
	assert_bool(player.PendingRecallItemUse).is_true()
	player.AdvanceRecallItemUseForTest(0.5)
	assert_bool(player.PendingRecallItemUse).is_true()
	assert_int(int(player.LastRecallItemDustId)).is_equal(267)
	assert_int(int(player.RecallItemDustParticlesSpawned)).is_equal(15)
	assert_bool(player.global_position.distance_to(terrain.to_global(Vector3(base.x + 0.5, base.y, base.z + 0.5))) < 3.0).is_true()
	player.AdvanceRecallItemUseForTest(0.3)
	assert_int(int(player.ShellphoneUses)).is_equal(before_shell + 1)
	assert_bool(_near_world_spawn(player, spawn_pos)).override_failure_message(
		"ShellphoneSpawn should teleport to world spawn, pos=%s" % str(player.global_position)).is_true()
	assert_int(int(player.RecallItemDustBurstsSpawned)).is_equal(0)
	player.AdvanceRecallItemUseForTest(0.8)
	assert_bool(bool(player.PendingRecallItemUse)).is_false()

	# Place a real Bed, mark it as the bed spawn, then verify IceMirror recalls to the bed.
	player.global_position = terrain.to_global(Vector3(base.x + 0.5, base.y + 2.5, base.z + 0.5))
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("Bed", 1)
	assert_bool(player.SelectItemById("Bed")).is_true()
	var bed_cell := Vector3i(base.x + 2, base.y, base.z + 2)
	assert_bool(player.PlaceSelectedBlockAt(bed_cell)).override_failure_message(
		"Bed should place on the test platform").is_true()
	await get_tree().process_frame
	var bed: Node3D = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Bed":
			bed = node
	assert_object(bed).is_not_null()
	if bed == null:
		await Helper.dispose_world(self, world)
		return
	var bed_spawn_pos := Vector3(bed.global_position.x, bed.global_position.y + float(player.FeetOffsetY), bed.global_position.z)
	player.RestoreBedSpawnState(true, bed_spawn_pos, "Bed")
	assert_bool(bool(player.HasBedSpawnPoint)).is_true()

	_select_item(player, "IceMirror")
	player.global_position = spawn_pos + Vector3(30.0, 4.0, 20.0)
	player.velocity = Vector3.ZERO
	player.ResetRecallItemDustForTest()
	var before_ice := int(player.IceMirrorUses)
	player.UseSelectedItem()
	assert_bool(player.PendingRecallItemUse).is_true()
	player.AdvanceRecallItemUseForTest(0.5)
	assert_bool(player.global_position.distance_to(spawn_pos) > 10.0).is_true()
	assert_int(int(player.LastRecallItemDustId)).is_equal(15)
	player.AdvanceRecallItemUseForTest(0.3)
	assert_int(int(player.IceMirrorUses)).is_equal(before_ice + 1)
	assert_bool(player.global_position.distance_to(bed_spawn_pos) < 1.5).override_failure_message(
		"IceMirror should recall to valid bed spawn, pos=%s bed=%s" % [
			str(player.global_position), str(bed_spawn_pos)]).is_true()
	assert_int(int(player.RecallItemDustBurstsSpawned)).is_equal(2)
	player.AdvanceRecallItemUseForTest(0.8)

	await Helper.dispose_world(self, world)

func test_pending_recall_cancels_on_slot_switch_and_item_loss() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawn_pos: Vector3 = player.global_position

	# Switching items mid-animation cancels the recall (vanilla itemAnimation reset).
	_select_item(player, "MagicMirror")
	player.ClearMainInventory()
	player.GiveItem("MagicMirror", 1)
	player.GiveItem("Torch", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.global_position = spawn_pos + Vector3(25.0, 3.0, 20.0)
	var before_magic := int(player.MagicMirrorUses)
	var far_pos: Vector3 = player.global_position
	player.UseSelectedItem()
	assert_bool(player.PendingRecallItemUse).is_true()
	player.AdvanceRecallItemUseForTest(0.4)
	assert_bool(player.PendingRecallItemUse).is_true()
	player.SelectHotbarSlot(1)
	player.AdvanceRecallItemUseForTest(0.6)
	assert_bool(player.PendingRecallItemUse).is_false()
	assert_int(int(player.MagicMirrorUses)).is_equal(before_magic)
	assert_bool(player.global_position.distance_to(far_pos) < 0.01).is_true()

	# Item removal mid-animation cancels the recall and does not teleport.
	_select_item(player, "CellPhone")
	player.global_position = spawn_pos + Vector3(23.0, 2.0, 17.0)
	var before_cell := int(player.CellPhoneUses)
	var far_pos2: Vector3 = player.global_position
	player.UseSelectedItem()
	assert_bool(player.PendingRecallItemUse).is_true()
	player.AdvanceRecallItemUseForTest(0.4)
	player.ClearMainInventory()
	player.AdvanceRecallItemUseForTest(0.8)
	assert_bool(player.PendingRecallItemUse).is_false()
	assert_int(int(player.CellPhoneUses)).is_equal(before_cell)
	assert_bool(player.global_position.distance_to(far_pos2) < 0.01).is_true()

	await Helper.dispose_world(self, world)
