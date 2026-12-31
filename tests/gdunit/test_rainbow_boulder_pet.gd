extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-RAINBOW-BOULDER-PET-1090:
# ItemID 5654 Friendly Rainbow Boulder pet (Projectile 1090): carrying the item
# shows the Projectile_1090 sprite companion, follows behind the player, snaps from
# far distance, and hides when the item is removed.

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	var cycle = world.DayCycleNode
	var events = world.WorldEvents
	world.SetWorldDifficulty("Classic")
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	cycle.set_process(false)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_rainbow_boulder_pet_companion_follows_and_hides() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var pet = player.get_node_or_null("RainbowBoulderPet")
	assert_object(pet).override_failure_message("Player missing RainbowBoulderPet companion").is_not_null()
	if pet == null:
		await Helper.dispose_world(self, world)
		return
	pet.set_process(false)
	player.ClearMainInventory()
	pet.AdvanceForTest(0.1)
	assert_bool(bool(pet.CompanionVisible)).is_false()
	assert_bool(bool(pet.HasPetItem)).is_false()

	player.GiveItem("RainbowBoulderPet", 1)
	pet.AdvanceForTest(0.1)
	assert_bool(bool(pet.CompanionVisible)).override_failure_message(
		"Carrying RainbowBoulderPet should show the companion").is_true()
	assert_bool(bool(pet.HasPetItem)).is_true()
	assert_bool(player.HasBuff("RainbowBoulderPet")).override_failure_message(
		"Rainbow Boulder pet should apply permanent Buff 382").is_true()
	var buff_name := str(TranslationServer.translate("Game.BuffName.RainbowBoulderPet"))
	assert_bool(buff_name != "Game.BuffName.RainbowBoulderPet" and not buff_name.is_empty()).override_failure_message(
		"Buff 382 name localization missing, got: " + buff_name).is_true()
	assert_str(str(pet.CompanionSpriteName)).is_equal("Projectile_1090")
	assert_int(int(pet.CompanionFrameCount)).is_equal(1)
	var sprite = pet.get_node_or_null("RainbowBoulderPetSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_bool(bool(sprite.visible)).is_true()
		assert_float(float(sprite.PixelWorldSize)).is_equal_approx(0.03125, 0.0001)
		assert_str(str(sprite.SpriteName)).is_equal("Projectile_1090")

	# Follows a point behind the owner instead of sitting at the player origin.
	pet.global_position = player.global_position + Vector3(8.0, 0.0, 0.0)
	var dist_before: float = pet.global_position.distance_to(player.global_position)
	pet.AdvanceForTest(0.5)
	var dist_after: float = pet.global_position.distance_to(player.global_position)
	assert_bool(dist_after < dist_before).override_failure_message(
		"Companion should smoothly follow the player, before=%f after=%f" % [dist_before, dist_after]).is_true()
	assert_bool(dist_after > 0.2).override_failure_message(
		"Companion should trail behind, not overlap the player").is_true()
	assert_float(absf(float(pet.SpinRadians))).override_failure_message(
		"Rolling pet should accumulate spin while moving").is_greater(0.0)

	# AI_067 terrain physics: a fast downward landing (> 5 px/tick) bounces upward
	# at 5.1 px/tick and leaves the ground.
	var bounce_before: int = int(pet.BounceCount)
	pet.global_position = player.global_position + Vector3(0.0, 1.2, 0.0)
	pet.Velocity = Vector3(0.0, -12.0, 0.0)
	var bounced := false
	for _i in range(60):
		pet.AdvanceForTest(1.0 / 60.0)
		if int(pet.BounceCount) > bounce_before:
			bounced = true
			assert_bool(bool(pet.Grounded)).is_false()
			assert_bool(Vector3(pet.Velocity).y > 0.0).override_failure_message(
				"Fast terrain impact should launch the pet upward").is_true()
			break
	assert_bool(bounced).override_failure_message(
		"Pet should bounce off voxel terrain after a fast fall").is_true()

	# Deterministic AI_067 wall step test geometry on a flat stone platform.
	var tool = world.Terrain.get_voxel_tool()
	var origin: Vector3i = Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 8, 6)
	for dx in range(-5, 13):
		for dy in range(-2, 11):
			for dz in range(-3, 4):
				tool.set_voxel(origin + Vector3i(dx, dy, dz), 0)
	for dx in range(-4, 11):
		for dz in range(-2, 3):
			tool.set_voxel(origin + Vector3i(dx, 0, dz), int(world.GetBlockModel("Stone")))
	var floor_start := Vector3(origin.x + 0.5, origin.y + 2.0, origin.z + 0.5)
	var floor_global: Vector3 = world.Terrain.to_global(floor_start)

	# Signed rolling direction follows velocity projected on player's right axis.
	pet.global_position = floor_global
	pet.Velocity = Vector3.ZERO
	pet.SetTargetOverrideForTest(world.Terrain.to_global(Vector3(origin.x + 12.5, origin.y + 2.0, origin.z + 0.5)))
	for _i in range(12):
		pet.AdvanceForTest(1.0 / 60.0)
	assert_int(int(pet.SpinDirection)).override_failure_message(
		"Moving right should spin positive").is_equal(1)
	var spin_after_right: float = float(pet.SpinRadians)
	pet.global_position = world.Terrain.to_global(Vector3(origin.x + 9.5, origin.y + 2.0, origin.z + 0.5))
	pet.Velocity = Vector3.ZERO
	pet.SetTargetOverrideForTest(world.Terrain.to_global(Vector3(origin.x - 3.0, origin.y + 2.0, origin.z + 0.5)))
	for _i in range(12):
		pet.AdvanceForTest(1.0 / 60.0)
	assert_int(int(pet.SpinDirection)).override_failure_message(
		"Moving left should spin negative").is_equal(-1)
	assert_bool(float(pet.SpinRadians) < spin_after_right).override_failure_message(
		"Leftward motion should reduce rolling angle").is_true()

	# Wall height tiers (vanilla AI_067 obstacle jump): 3-block wall -> 9.1 px/tick,
	# 5-block wall -> 10.1 px/tick, 6-block wall -> 11.1 px/tick.
	for dz in range(-1, 2):
		for dy in range(1, 4):
			tool.set_voxel(origin + Vector3i(4, dy, 0) + Vector3i(0, 0, dz), int(world.GetBlockModel("Stone")))
	pet.global_position = floor_global
	pet.Velocity = Vector3.ZERO
	pet.SetTargetOverrideForTest(world.Terrain.to_global(Vector3(origin.x + 12.5, origin.y + 2.0, origin.z + 0.5)))
	var wall_hits_before: int = int(pet.TerrainWallHits)
	var jumped_low := false
	var low_jump_px := 0.0
	for _i in range(180):
		pet.AdvanceForTest(1.0 / 60.0)
		if int(pet.TerrainWallHits) > wall_hits_before and Vector3(pet.Velocity).y > 0.0:
			jumped_low = true
			low_jump_px = float(pet.LastWallJumpPx)
			assert_bool(bool(pet.Grounded)).is_false()
			break
	assert_bool(jumped_low).override_failure_message(
		"Pet should hit and hop over a 3-block wall").is_true()
	assert_float(low_jump_px).override_failure_message(
		"3-block wall should use the 9.1 px/tick AI_067 jump tier").is_equal_approx(9.1, 0.01)

	for dz in range(-1, 2):
		for dy in range(1, 6):
			tool.set_voxel(origin + Vector3i(4, dy, 0) + Vector3i(0, 0, dz), int(world.GetBlockModel("Stone")))
	pet.global_position = floor_global
	pet.Velocity = Vector3.ZERO
	wall_hits_before = int(pet.TerrainWallHits)
	var jumped_mid := false
	var mid_jump_px := 0.0
	for _i in range(180):
		pet.AdvanceForTest(1.0 / 60.0)
		if int(pet.TerrainWallHits) > wall_hits_before and Vector3(pet.Velocity).y > 0.0:
			jumped_mid = true
			mid_jump_px = float(pet.LastWallJumpPx)
			break
	assert_bool(jumped_mid).override_failure_message(
		"Pet should hit and hop over a 5-block wall").is_true()
	assert_float(mid_jump_px).override_failure_message(
		"5-block wall should use the 10.1 px/tick AI_067 jump tier").is_equal_approx(10.1, 0.01)

	for dz in range(-1, 2):
		for dy in range(1, 7):
			tool.set_voxel(origin + Vector3i(4, dy, 0) + Vector3i(0, 0, dz), int(world.GetBlockModel("Stone")))
	pet.global_position = floor_global
	pet.Velocity = Vector3.ZERO
	wall_hits_before = int(pet.TerrainWallHits)
	var jumped_high := false
	var high_jump_px := 0.0
	for _i in range(180):
		pet.AdvanceForTest(1.0 / 60.0)
		if int(pet.TerrainWallHits) > wall_hits_before and Vector3(pet.Velocity).y > 0.0:
			jumped_high = true
			high_jump_px = float(pet.LastWallJumpPx)
			break
	assert_bool(jumped_high).override_failure_message(
		"Pet should hit and hop over a 6-block wall").is_true()
	assert_float(high_jump_px).override_failure_message(
		"6-block wall should use the 11.1 px/tick AI_067 jump tier").is_equal_approx(11.1, 0.01)

	# Exact three-column AI_067 tile-offset formula: solid F+2/F+3/F+5 with F+4 air
	# selects 10.1 px/tick (centerTile-4 solid), matching vanilla's non-contiguous
	# tile checks instead of a contiguous top-count scan.
	var probe_col := Vector3i(origin.x + 8, origin.y, origin.z)
	for dy in range(1, 9):
		tool.set_voxel(probe_col + Vector3i(0, dy, 0), 0)
	var stone_model := int(world.GetBlockModel("Stone"))
	tool.set_voxel(probe_col + Vector3i(0, 2, 0), stone_model)
	tool.set_voxel(probe_col + Vector3i(0, 3, 0), stone_model)
	tool.set_voxel(probe_col + Vector3i(0, 5, 0), stone_model)
	assert_float(float(pet.ComputeThreeColumnJumpSpeedAtForTest(probe_col + Vector3i(0, 1, 0), origin))).override_failure_message(
		"Three-column formula must inspect exact centerTile offsets (F+4 gap -> 10.1)").is_equal_approx(10.1, 0.01)
	for dy in range(1, 9):
		tool.set_voxel(probe_col + Vector3i(0, dy, 0), 0)

	# Remove the wall, then verify vanilla AI_067 vertical target jump table
	# (vector.Y - Center.Y < -48 px selects 6..16 px/tick by distance).
	for dz in range(-1, 2):
		for dy in range(1, 7):
			tool.set_voxel(origin + Vector3i(4, dy, 0) + Vector3i(0, 0, dz), 0)
	var vertical_cases := [
		[20.0, 5.1], [55.0, 6.0], [100.0, 9.0], [200.0, 13.0], [320.0, 16.0],
	]
	for vertical_case in vertical_cases:
		var above_px: float = vertical_case[0]
		var expected_jump_px: float = vertical_case[1]
		pet.global_position = floor_global
		pet.Velocity = Vector3(6.0 * 1.875, 0.0, 0.0)
		pet.SetTargetOverrideForTest(floor_global + Vector3(3.0, above_px * 0.03125, 0.0))
		pet.AdvanceForTest(1.0 / 60.0)
		assert_float(float(pet.LastLaunchSpeedPx)).override_failure_message(
			"Vertical target jump for %f px above should be %f px/tick, got %f" % [
				above_px, expected_jump_px, float(pet.LastLaunchSpeedPx)]).is_equal_approx(expected_jump_px, 0.01)
		assert_float(Vector3(pet.Velocity).y / 1.875).override_failure_message(
			"Vertical target launch velocity should match %f px/tick" % expected_jump_px).is_equal_approx(expected_jump_px, 0.01)
		assert_bool(bool(pet.Grounded)).is_false()
	# Vanilla floor-inclusive flag19 scan: chasing a target >=64 px away on
	# flat ground launches a 5.1 px/tick hop even with zero initial speed.
	pet.global_position = floor_global
	pet.Velocity = Vector3.ZERO
	pet.SetTargetOverrideForTest(floor_global + Vector3(3.0, 0.0, 0.0))
	var floor_hop_bounces_before: int = int(pet.BounceCount)
	pet.AdvanceForTest(1.0 / 60.0)
	assert_int(int(pet.BounceCount)).override_failure_message(
		"Flat-ground chase beyond 64 px should trigger AI_067 floor-hop").is_equal(floor_hop_bounces_before + 1)
	assert_float(float(pet.LastLaunchSpeedPx)).is_equal_approx(5.1, 0.01)
	assert_bool(bool(pet.Grounded)).is_false()
	# flag21 gate: flat-ground chase below 64 px stays grounded.
	pet.global_position = floor_global
	pet.Velocity = Vector3.ZERO
	pet.SetTargetOverrideForTest(floor_global + Vector3(60.0 * 0.03125, 0.0, 0.0))
	var gated_bounces_before: int = int(pet.BounceCount)
	pet.AdvanceForTest(1.0 / 60.0)
	assert_int(int(pet.BounceCount)).is_equal(gated_bounces_before)
	assert_bool(bool(pet.Grounded)).is_true()
	# flag21 vertical arm (target >=48 px above, horizontal >=8 px, >50 px away)
	# scans ahead and then applies the vertical target jump table (55 px -> 6.0).
	pet.global_position = floor_global
	pet.Velocity = Vector3.ZERO
	pet.SetTargetOverrideForTest(floor_global + Vector3(52.0 * 0.03125, 55.0 * 0.03125, 0.0))
	pet.AdvanceForTest(1.0 / 60.0)
	assert_float(float(pet.LastLaunchSpeedPx)).override_failure_message(
		"flag21 vertical arm should apply the 55 px target jump tier").is_equal_approx(6.0, 0.01)
	assert_bool(bool(pet.Grounded)).is_false()

	# AI_067 flag10/num56 petting gate: while the companion is petted, target
	# chase/ahead floor-hop is suppressed and horizontal velocity drags 0.9/tick.
	player.global_position = floor_global + Vector3.UP * (float(player.FeetOffsetY) - 0.5)
	pet.global_position = floor_global
	pet.Velocity = Vector3.ZERO
	pet.SetTargetOverrideForTest(floor_global + Vector3(3.0, 0.0, 0.0))
	assert_bool(player.TryPetRainbowBoulderCompanion()).override_failure_message(
		"Companion within interaction range should be pettable").is_true()
	assert_bool(player.IsPettingAnimal).is_true()
	assert_bool(player.IsPettingProjectile).is_true()
	assert_bool(player.IsPettingTownPet).is_false()
	assert_str(str(player.PettingTargetTypeId)).is_equal("RainbowBoulderPet")
	assert_bool(player.PettingTargetIsSmall).is_false()
	assert_float(float(player.PettingOffsetDistance)).is_equal_approx(36.0 * 0.03125, 0.001)
	assert_bool(player.IsPettingNode(pet)).is_true()
	var petting_bounces_before: int = int(pet.BounceCount)
	for _i in range(10):
		pet.AdvanceForTest(1.0 / 60.0)
	assert_int(int(pet.BounceCount)).override_failure_message(
		"Petted Rainbow Boulder pet must not floor-hop").is_equal(petting_bounces_before)
	assert_bool(bool(pet.Grounded)).is_true()
	# Same-target petting at the anchor toggles the state back off.
	assert_bool(player.TryPetRainbowBoulderCompanion()).is_true()
	assert_bool(player.IsPettingAnimal).is_false()
	# While petted, horizontal speed is dragged by 0.9/tick and drifting >2 px
	# from the anchor cancels petting (vanilla UpdatePettingAnimal).
	assert_bool(player.TryPetRainbowBoulderCompanion()).is_true()
	pet.Velocity = Vector3(2.0, 0.0, 0.0)
	for _i in range(3):
		pet.AdvanceForTest(1.0 / 60.0)
	assert_bool(Vector3(pet.Velocity).length() < 1.8).override_failure_message(
		"Petted companion horizontal speed should drag instead of accelerate").is_true()
	player.UpdatePettingAnimalForTest()
	assert_bool(player.IsPettingAnimal).override_failure_message(
		"Petting should cancel when the pet drifts beyond 2 px anchor tolerance").is_false()
	pet.ClearTargetOverrideForTest()

	# Far beyond 2000 px (62.5 world units) snaps to the follow target.
	var snaps_before: int = int(pet.SnapCount)
	pet.global_position = player.global_position + Vector3(70.0, 0.0, 0.0)
	pet.AdvanceForTest(0.1)
	assert_int(int(pet.SnapCount)).is_equal(snaps_before + 1)
	assert_bool(pet.global_position.distance_to(player.global_position) < 2.0).override_failure_message(
		"Companion should snap near the player from 70u away").is_true()

	# Removing the item hides the companion again.
	player.ClearMainInventory()
	pet.AdvanceForTest(0.1)
	assert_bool(bool(pet.CompanionVisible)).is_false()
	assert_bool(bool(pet.HasPetItem)).is_false()
	assert_bool(player.HasBuff("RainbowBoulderPet")).is_false()
	assert_bool(ResourceLoader.exists("res://resources/images/Buff_382.png")).is_true()
	assert_object(load("res://resources/images/Buff_382.png")).is_not_null()
	await Helper.dispose_world(self, world)
