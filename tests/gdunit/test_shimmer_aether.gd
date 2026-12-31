class_name TestShimmerAether
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-SHIMMER-AETHER (vanilla WorldGen Shimmer pass, ShimmerTransforms.cs,
# ItemID.Sets.ShimmerTransformToItem, Item.cs GetShimmered/CanShimmer, WorldItem shimmer,
# Player buff 353 phase-sink, NPC.GetShimmered town variation + shimmered UI portraits):
# 1. Aether cavern generation: Pearlstone shell/floor, recessed 21x21 Shimmer pool backed
#    by FluidSystem's static "AetherShimmer" volume (FluidType 4), +/-X cave entrances,
#    determinism across overlapping chunk buffers.
# 2. Dropped item Shimmer: direct transform table, crafting recipe decraft, CommonCoin
#    coin luck, Post-MoonLord lock (Rod of Discord / Clentaminator / Bottomless Bucket /
#    Purple & Red Solutions), auto 1.5s soak transform and shimmered pickup delay.
# 3. Player Shimmer phase-sink through a solid floor (buff 353, collision mask disabled
#    then restored) and town NPC Shimmer variation toggle + shimmered assets/portrait.

func _spawn_world(disable_player_physics: bool = true) -> Array:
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
	if disable_player_physics:
		player.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.FluidSystem, world.get_node("WorldProgress"), world.Terrain]

func _generate(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buffer := VoxelBuffer.new()
	buffer.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buffer, origin, 0)
	return buffer

func _count_ids(world: Node, buffer: VoxelBuffer, ids: Array) -> int:
	var total := 0
	var progress: Node = world.get_node("WorldProgress")
	var size: Vector3i = buffer.get_size()
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var id: String = str(progress.GetBlockIdForModel(buffer.get_voxel(x, y, z, 0)))
				if id in ids:
					total += 1
	return total

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _find_drop(item_id: String):
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			return node
	return null

func _set_block(world: Node, tool, cell: Vector3i, id: String) -> void:
	tool.set_voxel(cell, world.GetBlockModel(id))

func test_aether_generation_shimmer_pool_and_entrances() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var fluids = holder[2]
	var progress: Node = holder[3]
	var terrain = holder[4]
	var site: Vector2i = progress.AetherSite
	var cy: int = progress.AetherCenterY
	var floor_y: int = cy - 6

	# The static AetherShimmer volume is registered and reports FluidType.Shimmer (4).
	var pool_world: Vector3 = terrain.to_global(Vector3(site.x + 0.5, cy - 7.0, site.y + 0.5))
	var above_world: Vector3 = terrain.to_global(Vector3(site.x + 0.5, cy + 1.0, site.y + 0.5))
	assert_int(int(fluids.GetFluidTypeAt(pool_world))).override_failure_message(
		"Aether pool center must be Shimmer (FluidType 4)").is_equal(4)
	assert_int(int(fluids.GetFluidTypeAt(above_world))).is_equal(0)
	assert_bool(bool(fluids.HasFluidVolume("AetherShimmer"))).override_failure_message(
		"FluidSystem missing AetherShimmer volume").is_true()
	assert_int(int(fluids.FluidVolumeType("AetherShimmer"))).is_equal(4)

	# Generated Aether structure: Pearlstone shell/floor, recessed pool air cells, open air
	# cavern above, and two 5x5 tunnels along +/-X through the shell.
	var origin := Vector3i(site.x - 40, floor_y - 4, site.y - 12)
	var size := Vector3i(80, 22, 24)
	var buf := _generate(world, origin, size)
	var pearl_count := _count_ids(world, buf, ["Pearlstone"])
	var shimmer_blocks := _count_ids(world, buf, ["ShimmerBlock"])
	assert_int(pearl_count).override_failure_message(
		"Aether must be lined with Pearlstone").is_greater(300)
	assert_int(shimmer_blocks).override_failure_message(
		"Natural Aether pool must be liquid Shimmer, not solid ShimmerBlock terrain").is_equal(0)
	assert_int(int(buf.get_voxel(40, 10, 12, 0))).override_failure_message(
		"Aether cavern center (above pool) must be open air").is_equal(0)
	assert_int(int(buf.get_voxel(40, 4, 12, 0))).override_failure_message(
		"Aether pool surface cell must be recessed liquid basin air").is_equal(0)
	assert_str(str(progress.GetBlockIdForModel(buf.get_voxel(40, 0, 12, 0)))).override_failure_message(
		"Aether pool bottom/basement must be Pearlstone").is_equal("Pearlstone")
	# Tunnel at floorY+2 along both X directions reaching outside the shell.
	for xoff in [14, 20, 26, 32, 38]:
		for dir in [-1, 1]:
			var bi: int = 40 + int(dir) * int(xoff)
			assert_int(int(buf.get_voxel(bi, 6, 12, 0))).override_failure_message(
				"Aether cave opening missing at x offset %d" % (dir * xoff)).is_equal(0)
			assert_str(str(progress.GetBlockIdForModel(buf.get_voxel(bi, 4, 12, 0)))).override_failure_message(
				"Aether entrance floor missing at x offset %d" % (dir * xoff)).is_equal("Pearlstone")

	# Deterministic across overlapping buffers.
	var buf2 := _generate(world, origin, size)
	for z in range(0, size.z, 3):
		for x in range(0, size.x, 3):
			for y in range(0, size.y, 3):
				assert_int(int(buf.get_voxel(x, y, z, 0))).is_equal(int(buf2.get_voxel(x, y, z, 0)))
	var overlap_origin := origin + Vector3i(10, 6, 6)
	var overlap := _generate(world, overlap_origin, Vector3i(20, 10, 10))
	for z in 10:
		for x in 20:
			for y in 10:
				assert_int(int(overlap.get_voxel(x, y, z, 0))).is_equal(
					int(buf.get_voxel(x + 10, y + 6, z + 6, 0)))

	await Helper.dispose_world(self, world)

func test_shimmer_dropped_item_transforms_decraft_and_coin_luck() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]
	var terrain = holder[4]
	await _clear_drops()

	var center: Vector3 = player.global_position + Vector3(0.0, 36.0, 0.0)
	fluids.AddFluidBox("TestShimmerItems", 4, center, Vector3(10.0, 10.0, 10.0))

	# Direct ItemID.Sets.ShimmerTransformToItem reads from the generated vanilla table.
	var direct_cases := [
		["IronOre", 3, "TinOre", 3],
		["StoneBlock", 2, "DirtBlock", 2],
		["HoneyBlock", 4, "Hive", 4],
		["Torch", 5, "ShimmerTorch", 5]
	]
	for c in direct_cases:
		var drop = world.SpawnManager.SpawnDroppedItem(str(c[0]), int(c[1]), center)
		assert_bool(drop != null).override_failure_message("Failed to spawn %s" % str(c[0])).is_true()
		assert_bool(bool(drop.CanShimmerNow())).override_failure_message(
			"%s should be shimmerable" % str(c[0])).is_true()
		assert_bool(bool(drop.ApplyShimmerTransform())).override_failure_message(
			"Shimmer transform failed for %s" % str(c[0])).is_true()
		assert_str(str(drop.ItemId)).is_equal(str(c[2]))
		assert_int(int(drop.Amount)).is_equal(int(c[3]))
		assert_bool(bool(drop.Shimmered)).is_true()
		assert_int(int(drop.ShimmerTransformCount)).is_equal(1)
		drop.queue_free()
	await get_tree().process_frame

	# Vanilla ShimmerTransforms.GetTransformToItem special case: Lunar Brick maps by
	# Main.GetMoonPhase() through the MoonPhase enum (0 Full .. 7 ThreeQuartersAtRight).
	var lunar_phase_cases := [
		[0, "HeavenforgeBrick"],
		[1, "LunarRustBrick"],
		[2, "AstraBrick"],
		[3, "DarkCelestialBrick"],
		[4, "MercuryBrick"],
		[5, "StarRoyaleBrick"],
		[6, "CryocoreBrick"],
		[7, "CosmicEmberBrick"],
	]
	for entry in lunar_phase_cases:
		world.DayCycleNode.SetMoonPhaseForTest(int(entry[0]))
		var lunar = world.SpawnManager.SpawnDroppedItem("LunarBrick", 2, center)
		assert_bool(lunar != null).is_true()
		assert_bool(bool(lunar.ApplyShimmerTransform())).override_failure_message(
			"LunarBrick shimmer failed at moon phase %d" % int(entry[0])).is_true()
		assert_str(str(lunar.ItemId)).override_failure_message(
			"LunarBrick moon phase %d target mismatch" % int(entry[0])).is_equal(str(entry[1]))
		assert_int(int(lunar.Amount)).is_equal(2)
		lunar.queue_free()
		await get_tree().process_frame
	world.DayCycleNode.SetMoonPhaseForTest(0)

	# Post-MoonLord locked items refuse to shimmer before Moon Lord is defeated.
	for locked_id in ["RodofDiscord", "Clentaminator", "BottomlessBucket", "PurpleSolution", "RedSolution"]:
		var locked = world.SpawnManager.SpawnDroppedItem(str(locked_id), 1, center)
		assert_bool(locked != null).is_true()
		assert_bool(bool(locked.CanShimmerNow())).override_failure_message(
			"%s must be Shimmer-locked before Moon Lord" % str(locked_id)).is_false()
		assert_bool(bool(locked.ApplyShimmerTransform())).is_false()
		assert_str(str(locked.ItemId)).is_equal(str(locked_id))
		locked.queue_free()
	await get_tree().process_frame

	# CommonCoin -> Player.AddCoinLuck points, stack multipliers from WorldItem.GetShimmered.
	assert_float(float(player.CoinLuckPoints)).is_equal(0.0)
	var coin_cases := [["CopperCoin", 5, 5.0], ["SilverCoin", 2, 200.0], ["GoldCoin", 1, 10000.0], ["PlatinumCoin", 2, 1000000.0]]
	for c in coin_cases:
		var before := float(player.CoinLuckPoints)
		var coin = world.SpawnManager.SpawnDroppedItem(str(c[0]), int(c[1]), center)
		assert_bool(coin != null).is_true()
		assert_bool(bool(coin.ApplyShimmerTransform())).is_true()
		assert_float(float(player.CoinLuckPoints)).override_failure_message(
			"Coin luck mismatch for %s" % str(c[0])).is_equal(min(1000000.0, before + float(c[2])))
	await get_tree().process_frame
	assert_float(float(player.CoinLuck)).is_greater(0.0)
	assert_bool(_find_drop("CopperCoin") == null).is_true()

	# Crafted item without direct transform decrafts through the recipe registry.
	await _clear_drops()
	var bar = world.SpawnManager.SpawnDroppedItem("CopperBar", 4, center)
	assert_bool(bar != null).is_true()
	assert_bool(bool(bar.CanShimmerNow())).is_true()
	assert_bool(bool(bar.ApplyShimmerTransform())).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	var ore = _find_drop("CopperOre")
	assert_bool(ore != null).override_failure_message("CopperBar decraft did not spawn CopperOre").is_true()
	if ore != null:
		assert_int(int(ore.Amount)).is_equal(12)
		assert_bool(bool(ore.Shimmered)).is_true()
	assert_bool(_find_drop("CopperBar") == null).is_true()

	# Auto 1.5s soak timer transforms a dropped item inside Shimmer.
	await _clear_drops()
	var auto_drop = world.SpawnManager.SpawnDroppedItem("IronOre", 1, center)
	assert_bool(auto_drop != null).is_true()
	assert_bool(bool(auto_drop.InShimmer)).is_false()
	await get_tree().create_timer(0.2).timeout
	assert_bool(bool(auto_drop.InShimmer)).override_failure_message(
		"Dropped item should detect Shimmer fluid").is_true()
	await get_tree().create_timer(1.7).timeout
	assert_str(str(auto_drop.ItemId)).override_failure_message(
		"Auto Shimmer soak did not transform IronOre -> TinOre").is_equal("TinOre")
	assert_bool(bool(auto_drop.Shimmered)).is_true()
	assert_int(int(auto_drop.ShimmerTransformCount)).is_greater_equal(1)

	# After Moon Lord, PostMoonLord transforms unlock (vanilla ShimmerTransforms).
	await _clear_drops()
	world.MarkBossDefeated("MoonLord")
	var unlock_cases := [
		["RodofDiscord", "RodOfHarmony"],
		["Clentaminator", "Clentaminator2"],
		["BottomlessBucket", "BottomlessShimmerBucket"],
		["PurpleSolution", "RedSolution"],
	]
	for c in unlock_cases:
		var drop = world.SpawnManager.SpawnDroppedItem(str(c[0]), 1, center)
		assert_bool(drop != null).is_true()
		assert_bool(bool(drop.CanShimmerNow())).override_failure_message(
			"%s should unlock after Moon Lord" % str(c[0])).is_true()
		assert_bool(bool(drop.ApplyShimmerTransform())).is_true()
		assert_str(str(drop.ItemId)).override_failure_message(
			"%s -> %s expected" % [str(c[0]), str(c[1])]).is_equal(str(c[1]))
		drop.queue_free()
	await get_tree().process_frame

	await Helper.dispose_world(self, world)

func test_player_phase_sink_and_town_npc_shimmer_variation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]

	# Suspended physics platform high above spawn (a StaticBody3D avoids depending on
	# async voxel collision remeshing in headless tests; the phase-sink code path is the
	# same collision-mask bypass used for voxel terrain).
	var stage: Vector3 = player.global_position + Vector3(0.0, 42.0, 0.0)
	var platform := StaticBody3D.new()
	platform.name = "ShimmerPhasePlatform"
	platform.position = stage
	var shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(4.0, 0.5, 4.0)
	shape.shape = box
	platform.add_child(shape)
	world.add_child(platform)
	var platform_top: float = stage.y + 0.25
	var fluid_center: Vector3 = stage + Vector3.UP * 2.0
	fluids.AddFluidBox("TestShimmerPhase", 4, fluid_center, Vector3(4.0, 5.0, 4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame

	var original_mask: int = int(player.collision_mask)
	player.set_physics_process(true)
	player.global_position = Vector3(stage.x, platform_top + 1.0, stage.z)
	player.velocity = Vector3.ZERO
	var phase_events_before: int = int(fluids.ShimmerPhaseEvents)
	var was_shimmering := false
	var passed_floor := false
	var restored := false
	for _i in range(480):
		await get_tree().physics_frame
		if bool(fluids.PlayerShimmering):
			was_shimmering = true
		if player.global_position.y < stage.y - 0.55:
			passed_floor = true
		if passed_floor and not bool(fluids.PlayerShimmering) and int(player.collision_mask) == original_mask:
			restored = true
			break
	assert_bool(was_shimmering).override_failure_message(
		"Player inside Shimmer must enter vanilla buff 353 phase-sink").is_true()
	assert_bool(passed_floor).override_failure_message(
		"Shimmering player did not phase through the solid platform").is_true()
	assert_bool(restored).override_failure_message(
		"Shimmer collision mask was not restored after leaving Shimmer").is_true()
	assert_int(int(fluids.ShimmerPhaseEvents)).is_greater(phase_events_before)
	player.set_physics_process(false)
	player.velocity = Vector3.ZERO

	# Town NPC shimmer variation toggle and shimmered UI assets.
	var guide = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Guide":
			guide = npc
			break
	assert_bool(guide != null).override_failure_message("Guide town NPC missing").is_true()
	if guide != null:
		assert_bool(bool(guide.ShimmerVariant)).is_false()
		# Auto-soak: stand the Guide on the platform inside the Shimmer box.
		guide.global_position = Vector3(stage.x, platform_top + 1.05, stage.z)
		guide.velocity = Vector3.ZERO
		guide.set_physics_process(true)
		var toggled := false
		# Vanilla AI_007: 91 ticks shimmerTransparency charge, then ai[0]=25
		# landing scan + 30-tick send countdown + 75-tick transparency/ascend.
		for _i in range(360):
			await get_tree().physics_frame
			if int(guide.ShimmerTransformCount) >= 1:
				toggled = true
				break
		assert_bool(toggled).override_failure_message(
			"Guide did not auto-transform after soaking in Shimmer").is_true()
		assert_bool(bool(guide.ShimmerVariant)).is_true()
		assert_int(int(guide.ShimmerTransformCount)).is_equal(1)
		var glow = guide.find_child("ShimmerGlow", false, false)
		assert_bool(glow != null and glow.visible).override_failure_message(
			"Shimmered NPC glow visual missing").is_true()
		# Toggle back and forth like vanilla townNpcVariationIndex.
		assert_bool(bool(guide.TransformWithShimmer())).is_true()
		assert_bool(bool(guide.ShimmerVariant)).is_false()
		assert_int(int(guide.ShimmerTransformCount)).is_equal(2)
		assert_bool(bool(guide.TransformWithShimmer())).is_true()
		assert_bool(bool(guide.ShimmerVariant)).is_true()
		guide.set_physics_process(false)

	for path in [
		"res://resources/images/TownNPCs/Portraits/Portrait_Guide_shimmer.png",
		"res://resources/images/TownNPCs/Portraits/Portrait_BestiaryGirl_shimmer.png",
		"res://resources/images/TownNPCs/Portraits/Portrait_SantaClaus_shimmer.png",
		"res://resources/images/NPC_17_Alt_1.png",
		"res://resources/images/NPC_633_Alt_1.png",
	]:
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing vanilla Shimmer asset %s" % path).is_true()

	await Helper.dispose_world(self, world)
