extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for FISHING-CHUM-BUCKET-THROW-AND-BONUS:
# - Vanilla Item 4608 (Chum Bucket) is consumable, throws Projectile 820, useTime 19.
# - Projectile 820 falls with gravity/drag, floats on Water, emits splash once, and
#   contributes +11/+6/+3 fishing level for 1/2/3+ chums in the bobber pond.
# - Each catch consumes one of 10 fishing uses; at 0 uses the projectile expires.

const STATE_PATH := "user://Worlds/Test/world_state.json"


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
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
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	if bool(world.WorldEvents.IsBloodMoon):
		world.WorldEvents.EndBloodMoon()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _chums() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("chum_bucket"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out


func _spawn_in_water(player: CharacterBody3D, pos: Vector3):
	var chum = player.ThrowChumBucketForTest(pos, Vector3.ZERO)
	assert_object(chum).is_not_null()
	for _i in range(180):
		await get_tree().physics_frame
		if bool(chum.InWater) and bool(chum.ActiveForFishing):
			break
	assert_bool(bool(chum.InWater)).override_failure_message(
		"Chum bucket should become wet inside the water volume").is_true()
	assert_bool(bool(chum.ActiveForFishing)).is_true()
	return chum


func _reel_with_chum(world: Node, player: CharacterBody3D, fishing, bobber: Vector3, rolls: Array) -> void:
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	var queue := rolls.duplicate()
	queue.append_array([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.SetRollQueueForTest(queue)
	fishing.ArmCastForTest(bobber)
	assert_bool(bool(fishing.ReelIn(player))).is_true()


func test_chum_bucket_throw_float_and_fishing_bonus() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = world.Fishing
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.BiomeOverrideForTest = "Forest"
	player.LuckOverrideForTest = 0.0

	# Item use: consumable throw (useTime 19 ticks), consumes one Chum Bucket.
	player.ClearMainInventory()
	player.GiveItem("ChumBucket", 2)
	assert_bool(player.SelectItemById("ChumBucket")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	# Player._Process ticks the cooldown by the real frame delta; capture right after
	# use so a slow loaded frame does not flake the 19-tick (0.3167s) assertion.
	var cooldown_after_use: float = player.UseCooldownRemaining
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("ChumBucket"))).override_failure_message(
		"Chum Bucket should be consumed on throw").is_equal(1)
	assert_float(cooldown_after_use).override_failure_message(
		"Chum Bucket useTime 19 should arm use cooldown").is_greater(0.25)
	var used_projectiles := _chums()
	assert_int(used_projectiles.size()).override_failure_message(
		"Using ChumBucket should spawn a ChumBucketProjectile").is_equal(1)
	if used_projectiles.size() > 0:
		assert_int(int(used_projectiles[0].UsesRemaining)).is_equal(10)
		used_projectiles[0].queue_free()
	await get_tree().process_frame
	player.ResetUseCooldownForTest()

	# A test pond large enough for the bobber and floating chums.
	var pond_center: Vector3 = player.global_position + Vector3(4.0, 0.2, -4.0)
	world.FluidSystem.AddFluidBox("ChumTestPond", 1, pond_center, Vector3(8.0, 3.0, 8.0))
	var top_y: float = pond_center.y + 1.5

	# Controlled throw falls into the pond and floats at the surface.
	var chum = player.ThrowChumBucketForTest(
		pond_center + Vector3(0.0, 2.6, 0.0), Vector3(0.0, -1.0, 0.0))
	for _i in range(240):
		await get_tree().physics_frame
		if bool(chum.InWater) and bool(chum.ActiveForFishing):
			break
	assert_bool(bool(chum.InWater)).override_failure_message(
		"Gravity should drop the chum bucket into the pond").is_true()
	assert_int(int(chum.WaterSplashCount)).is_equal(1)
	assert_bool(bool(chum.IsWet)).is_true()
	assert_float(float(chum.global_position.y)).override_failure_message(
		"Chum bucket should float at the waterline, got %.2f top %.2f" % [
			float(chum.global_position.y), top_y]).is_between(top_y - 0.45, top_y + 0.15)
	for _i in range(30):
		await get_tree().physics_frame
	assert_float(float(chum.global_position.y)).is_between(top_y - 0.45, top_y + 0.15)

	# One floating chum: base level 80 (neutral moon, midday) +11 = 91.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	var bobber: Vector3 = pond_center + Vector3(0.0, -0.5, 0.0)
	await _reel_with_chum(world, player, fishing, bobber, [1, 1, 1, 1, 0, 50, 9, 9, 9, 9])
	assert_int(int(fishing.LastFishingLevel)).is_equal(80)
	assert_int(int(fishing.LastChumsInWater)).override_failure_message(
		"Floating chum in the bobber pond must count").is_equal(1)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"One chum adds +11 fishing level").is_equal(91)
	assert_int(int(chum.UsesRemaining)).is_equal(9)
	assert_int(int(chum.FishingUsesConsumed)).is_equal(1)

	# Two chums: +11 +6 = 97; each catch consumes one use from each chum.
	var chum2 = await _spawn_in_water(player, pond_center + Vector3(1.2, 0.8, 0.0))
	await _reel_with_chum(world, player, fishing, bobber, [1, 1, 1, 1, 0, 50, 9, 9, 9, 9])
	assert_int(int(fishing.LastChumsInWater)).is_equal(2)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"Two chums add +17 fishing level").is_equal(97)
	assert_int(int(chum.UsesRemaining)).is_equal(8)
	assert_int(int(chum2.UsesRemaining)).is_equal(9)

	# Three chums: +11 +6 +3 = 100; a fourth chum stays capped at +20.
	var chum3 = await _spawn_in_water(player, pond_center + Vector3(-1.2, 0.8, 0.0))
	await _reel_with_chum(world, player, fishing, bobber, [1, 1, 1, 1, 0, 50, 9, 9, 9, 9])
	assert_int(int(fishing.LastChumsInWater)).is_equal(3)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"Three chums add +20 fishing level").is_equal(100)
	var chum4 = await _spawn_in_water(player, pond_center + Vector3(0.0, 0.8, 1.2))
	await _reel_with_chum(world, player, fishing, bobber, [1, 1, 1, 1, 0, 50, 9, 9, 9, 9])
	assert_int(int(fishing.LastChumsInWater)).is_equal(4)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"Four chums remain capped at +20 fishing level").is_equal(100)

	# Chum in a different water body does not count.
	var far_center: Vector3 = pond_center + Vector3(80.0, 0.0, 0.0)
	world.FluidSystem.AddFluidBox("FarChumPond", 1, far_center, Vector3(6.0, 3.0, 6.0))
	var far_chum = await _spawn_in_water(player, far_center + Vector3(0.0, 0.8, 0.0))
	await _reel_with_chum(world, player, fishing, bobber, [1, 1, 1, 1, 0, 50, 9, 9, 9, 9])
	assert_int(int(fishing.LastChumsInWater)).override_failure_message(
		"Chum in a separate far pond must not count").is_equal(4)
	assert_int(int(far_chum.UsesRemaining)).override_failure_message(
		"Uncounted far chum should not lose fishing uses").is_equal(10)

	# 10th use expires the projectile (vanilla ai[0] >= 10 stops contributing).
	while int(chum.UsesRemaining) > 0:
		assert_bool(bool(chum.ConsumeFishingUse())).is_true()
	await get_tree().process_frame
	assert_bool(is_instance_valid(chum)).override_failure_message(
		"Chum bucket should expire after 10 fishing uses").is_false()

	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	fishing.WaterTilesCountOverrideForTest = -1
	fishing.BiomeOverrideForTest = ""
	player.LuckOverrideForTest = NAN
	await Helper.dispose_world(self, world)
	if FileAccess.file_exists(ProjectSettings.globalize_path(STATE_PATH)):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(STATE_PATH))
