extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-CRACK-OVERLAY-DECAY-AND-DUST runtime coverage:
# - TileCracks.png 6 columns x 4 stages (normal 0..3 + tree 4..5, 20/40/60/80) on all-face box overlays
# - multiple simultaneous damaged voxels + strike-based decay clearing overlays
# - shaped/moss-brick/hammer-shaped blocks do not receive crack overlays; hammering clears cracks
# - tree trunks use columns 4..5, cactus never draws a crack (TileID 80 tileSolid false)
# - vanilla tile sound mapping (Tink/Dig/Grass/Item_48-49/50/127/52) and dust bursts
#   (Stone 3/10 puffs, Snow dust 51, Ice 80, cracked brick 275 count3, Echo 226 count1,
#    platform style row dust 7/10, liquid-fall extra Shatter, axe trunk/cactus dust)

func _spawn_world() -> Array:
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
			npc.velocity = Vector3.ZERO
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
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.SoundManagerNode]


func _cell(world: Node, player: CharacterBody3D, tool, index: int, block_id: String) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	var cell := base + Vector3i((index % 8) * 2 - 8, 14 + (index / 8) * 2, 3)
	while int(tool.get_voxel(cell)) != 0:
		cell.y += 2
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))
	return cell


func _latest_dust() -> Node:
	var nodes := get_tree().get_nodes_in_group("mining_dust")
	return nodes[nodes.size() - 1] if nodes.size() > 0 else null


func _assert_dust(expected_dust_id: int, expected_count: int, label: String) -> void:
	var dust := _latest_dust()
	assert_object(dust).override_failure_message(label + ": no mining dust burst spawned").is_not_null()
	if dust == null:
		return
	assert_int(int(dust.DustId)).override_failure_message(label + ": dust id").is_equal(expected_dust_id)
	assert_int(int(dust.PuffCount)).override_failure_message(label + ": puff count").is_equal(expected_count)
	assert_bool(bool(dust.UsesVanillaAtlas)).override_failure_message(label + ": Dust.png atlas frames").is_true()


func _overlay_for(mining: Node, cell: Vector3i) -> MeshInstance3D:
	return mining.get_node_or_null("MiningCrackOverlay_%d_%d_%d" % [cell.x, cell.y, cell.z]) as MeshInstance3D


func test_crack_styles_stages_multi_cell_and_decay() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var idx := 0

	# Stone 35 -> 70 -> break: crack stage 0 at 35 damage, stage 2 at 70, removed on break.
	var stone := _cell(world, player, tool, idx, "Stone"); idx += 1
	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetCrackStage(stone))).is_equal(0)
	assert_bool(bool(mining.HasCrackOverlay(stone))).is_true()
	var style := int(mining.GetCrackStyle(stone))
	assert_bool(style >= 0 and style <= 3).override_failure_message("crack style range").is_true()
	var overlay := _overlay_for(mining, stone)
	assert_object(overlay).override_failure_message("crack overlay node must exist").is_not_null()
	if overlay != null:
		assert_bool(overlay.visible).is_true()
		var mat := overlay.material_override as StandardMaterial3D
		assert_object(mat).override_failure_message("crack overlay material").is_not_null()
		if mat != null and mat.albedo_texture != null:
			assert_bool(mat.albedo_texture.get_image().get_size() == Vector2i(16, 16)).override_failure_message(
				"crack overlay must sample one 16x16 TileCracks frame").is_true()
		var box := overlay.mesh as BoxMesh
		assert_object(box).override_failure_message("crack overlay BoxMesh").is_not_null()
		if box != null:
			assert_bool(absf(box.size.x - 0.503) < 0.01).is_true()
	var mat_stage0 := overlay.material_override if overlay != null else null

	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetCrackStage(stone))).is_equal(2)
	assert_int(int(mining.GetCrackStyle(stone))).is_equal(style)
	assert_bool(overlay != null and overlay.material_override != mat_stage0).override_failure_message(
		"crack material must advance to stage 2 at 70 damage").is_true()

	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_true()
	assert_bool(bool(mining.HasCrackOverlay(stone))).is_false()
	assert_int(int(mining.GetCrackStage(stone))).is_equal(-1)
	assert_object(_overlay_for(mining, stone)).is_null()

	# Soft Dirt (tile 0): 70 damage on first CopperPickaxe hit -> stage 2 immediately.
	var dirt := _cell(world, player, tool, idx, "Dirt"); idx += 1
	assert_bool(player.HitVoxelWithTool(dirt, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(dirt))).is_equal(70)
	assert_int(int(mining.GetCrackStage(dirt))).is_equal(2)

	# Shaped (half) blocks are not solid full cubes -> never show a vanilla tile crack.
	var shaped := _cell(world, player, tool, idx, "Stone"); idx += 1
	assert_bool(player.HitVoxelWithTool(shaped, "WoodenHammer")).is_true()
	assert_int(int(world.GetVoxelShape(shaped))).is_equal(1)
	assert_bool(player.HitVoxelWithTool(shaped, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(shaped))).is_equal(35)
	assert_bool(bool(mining.HasCrackOverlay(shaped))).override_failure_message(
		"shaped half block must not render a full-cube crack overlay").is_false()
	assert_int(int(mining.GetCrackStage(shaped))).is_equal(-1)

	# Multiple damaged voxels keep simultaneous overlays with non-repeating styles.
	var a := _cell(world, player, tool, idx, "Stone"); idx += 1
	var b := _cell(world, player, tool, idx, "Stone"); idx += 1
	assert_bool(player.HitVoxelWithTool(a, "CopperPickaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(b, "CopperPickaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(b, "CopperPickaxe")).is_false()
	assert_bool(bool(mining.HasCrackOverlay(a))).is_true()
	assert_bool(bool(mining.HasCrackOverlay(b))).is_true()
	assert_int(int(mining.GetCrackStage(a))).is_equal(0)
	assert_int(int(mining.GetCrackStage(b))).is_equal(2)
	assert_int(int(mining.GetCrackStyle(a))).override_failure_message(
		"consecutive HitTile CrackStyle must not repeat vanilla lastCrack").is_not_equal(int(mining.GetCrackStyle(b)))
	assert_int(int(mining.CrackOverlayCount)).override_failure_message(
		"three damaged full cubes (dirt, a, b) must keep three overlays").is_equal(3)

	# Hit a reusable buffer block until strike-based Prune decays A below the 20-damage
	# crack threshold; A's overlay disappears while B's remains.
	var buffer := _cell(world, player, tool, idx, "Dirt"); idx += 1
	var guard := 0
	while bool(mining.HasCrackOverlay(a)) and guard < 40:
		if int(tool.get_voxel(buffer)) == 0:
			tool.set_voxel(buffer, int(world.GetBlockModel("Dirt")))
		player.HitVoxelWithTool(buffer, "CopperPickaxe")
		guard += 1
	assert_bool(bool(mining.HasCrackOverlay(a))).override_failure_message(
		"decayed A crack should be removed once damage < 20").is_false()
	var decayed_damage := int(mining.GetBlockDamage(a))
	assert_bool(decayed_damage > 0 and decayed_damage < 20).override_failure_message(
		"expected A damage between 1 and 19 at crack removal, got %d" % decayed_damage).is_true()
	assert_int(int(mining.GetCrackStage(a))).is_equal(-1)
	assert_bool(bool(mining.HasCrackOverlay(b))).override_failure_message(
		"B should keep its crack while A decays").is_true()
	assert_int(int(mining.GetCrackStage(b))).is_equal(1)

	# Further strikes clear A's expired HitTile state (damage -2 at TTL 47..36 crossing).
	for _i in range(40):
		if int(tool.get_voxel(buffer)) == 0:
			tool.set_voxel(buffer, int(world.GetBlockModel("Dirt")))
		player.HitVoxelWithTool(buffer, "CopperPickaxe")
	assert_int(int(mining.GetBlockDamage(a))).is_equal(0)
	assert_int(int(mining.GetCrackStyle(a))).is_equal(-1)
	assert_bool(bool(mining.HasCrackOverlay(a))).is_false()

	tool = null
	await Helper.dispose_world(self, world)


func test_tree_cactus_hammer_and_moss_brick_crack_visibility() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var idx := 0

	# Runtime atlas includes all 6 vanilla TileCracks columns (4 normal + 2 tree).
	var atlas_tex: Texture2D = load("res://resources/images/TileCracks.png")
	assert_object(atlas_tex).override_failure_message("TileCracks.png runtime asset missing").is_not_null()
	if atlas_tex == null:
		await Helper.dispose_world(self, world)
		return
	var atlas_img := atlas_tex.get_image()
	if atlas_img.is_compressed():
		atlas_img.decompress()
	atlas_img.convert(Image.FORMAT_RGBA8)
	assert_bool(atlas_img.get_size() == Vector2i(96, 64)).override_failure_message(
		"runtime TileCracks atlas must be 6x4 16px cells (96x64), got %s" % str(atlas_img.get_size())).is_true()

	# Tree trunks use DrawTileCracks flag4 columns 4..5: column = 4 + crackStyle / 2.
	var trunk := _cell(world, player, tool, idx, "Trunk"); idx += 1
	for _i in range(3):
		assert_bool(player.HitVoxelWithTool(trunk, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(trunk))).is_equal(24)
	assert_int(int(mining.GetCrackStage(trunk))).is_equal(0)
	assert_bool(bool(mining.HasCrackOverlay(trunk))).is_true()
	var tree_raw := int(mining.GetCrackStyle(trunk))
	var tree_visual := int(mining.GetCrackVisualStyle(trunk))
	assert_bool(tree_raw >= 0 and tree_raw <= 3).is_true()
	assert_int(tree_visual).override_failure_message(
		"tree trunk crack must use vanilla column 4 + crackStyle/2").is_equal(4 + int(tree_raw / 2))
	assert_bool(tree_visual == 4 or tree_visual == 5).is_true()
	var tree_overlay := _overlay_for(mining, trunk)
	assert_object(tree_overlay).is_not_null()
	if tree_overlay != null:
		var tree_mat := tree_overlay.material_override as StandardMaterial3D
		assert_object(tree_mat).is_not_null()
		if tree_mat != null and tree_mat.albedo_texture != null:
			var tree_frame := tree_mat.albedo_texture.get_image()
			var expected_tree := atlas_img.get_region(Rect2i(tree_visual * 16, 0, 16, 16))
			assert_bool(tree_frame.get_data() == expected_tree.get_data()).override_failure_message(
				"tree crack overlay must sample TileCracks column %d stage 0" % tree_visual).is_true()

	# Cactus tile 80 has tileSolid false and is not a tree type: HitTile accumulates
	# damage but DrawTileCracks never renders a crack overlay.
	var cactus := _cell(world, player, tool, idx, "CactusBlock"); idx += 1
	assert_bool(player.HitVoxelWithTool(cactus, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(cactus))).is_equal(25)
	assert_bool(bool(mining.HasCrackOverlay(cactus))).override_failure_message(
		"vanilla cactus tile 80 must not draw a tile crack").is_false()
	assert_int(int(mining.GetCrackStage(cactus))).is_equal(-1)
	assert_int(int(mining.GetCrackVisualStyle(cactus))).is_equal(-1)

	# Hammer pounding clears the cell's HitTile damage/crack state (vanilla
	# ClearMiningCacheAt before PoundTile), so the half block has no stale overlay.
	var hammered := _cell(world, player, tool, idx, "Stone"); idx += 1
	assert_bool(player.HitVoxelWithTool(hammered, "CopperPickaxe")).is_false()
	assert_bool(bool(mining.HasCrackOverlay(hammered))).is_true()
	assert_bool(player.HitVoxelWithTool(hammered, "WoodenHammer")).is_true()
	assert_int(int(world.GetVoxelShape(hammered))).is_equal(1)
	assert_int(int(mining.GetBlockDamage(hammered))).is_equal(0)
	assert_int(int(mining.GetCrackStyle(hammered))).is_equal(-1)
	assert_int(int(mining.GetCrackVisualStyle(hammered))).is_equal(-1)
	assert_bool(bool(mining.HasCrackOverlay(hammered))).is_false()
	assert_object(_overlay_for(mining, hammered)).is_null()

	# Moss and moss-brick full blocks keep their surviving HitTile crack after the
	# KillTile(fail:true) transform; hammer-shaped moss/moss-brick halves transform to
	# Stone/GrayBrick but never show a full-cube crack overlay.
	var moss_full := _cell(world, player, tool, idx, "GreenMoss"); idx += 1
	assert_bool(player.HitVoxelWithTool(moss_full, "CopperPickaxe")).is_false()
	assert_str(str(world.GetVoxelBlockId(moss_full))).is_equal("Stone")
	assert_bool(bool(mining.HasCrackOverlay(moss_full))).is_true()
	assert_int(int(mining.GetBlockDamage(moss_full))).is_equal(35)
	var moss_half := _cell(world, player, tool, idx, "GreenMoss"); idx += 1
	tool.set_voxel(moss_half, int(world.GetBlockModel("GreenMoss", 1)))
	assert_bool(player.HitVoxelWithTool(moss_half, "CopperPickaxe")).is_false()
	assert_str(str(world.GetVoxelBlockId(moss_half))).is_equal("Stone")
	assert_int(int(world.GetVoxelShape(moss_half))).is_equal(1)
	assert_bool(bool(mining.HasCrackOverlay(moss_half))).is_false()
	assert_int(int(mining.GetCrackVisualStyle(moss_half))).is_equal(-1)
	var moss_brick_full := _cell(world, player, tool, idx, "GreenMossBrick"); idx += 1
	assert_bool(player.HitVoxelWithTool(moss_brick_full, "CopperPickaxe")).is_false()
	assert_str(str(world.GetVoxelBlockId(moss_brick_full))).is_equal("GrayBrick")
	assert_bool(bool(mining.HasCrackOverlay(moss_brick_full))).is_true()
	var moss_brick_half := _cell(world, player, tool, idx, "GreenMossBrick"); idx += 1
	tool.set_voxel(moss_brick_half, int(world.GetBlockModel("GreenMossBrick", 1)))
	assert_bool(player.HitVoxelWithTool(moss_brick_half, "CopperPickaxe")).is_false()
	assert_str(str(world.GetVoxelBlockId(moss_brick_half))).is_equal("GrayBrick")
	assert_bool(bool(mining.HasCrackOverlay(moss_brick_half))).is_false()

	tool = null
	await Helper.dispose_world(self, world)


func test_tile_sounds_and_dust_bursts() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var tool = world.Terrain.get_voxel_tool()
	var idx := 0

	# Stone: Tink sound both fail/break, 3 fail puffs then 10 break puffs, dust id 1.
	var stone := _cell(world, player, tool, idx, "Stone"); idx += 1
	var sp := int(sm.SpatialPlayedCount)
	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_false()
	_assert_dust(1, 3, "Stone fail")
	assert_int(int(sm.SpatialPlayedCount)).is_equal(sp + 1)
	assert_bool(str(sm.LastSpatialSound).begins_with("Tink_")).is_true()
	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_false()
	_assert_dust(1, 3, "Stone 70 fail")
	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_true()
	_assert_dust(1, 10, "Stone break")
	assert_int(int(sm.SpatialPlayedCount)).is_equal(sp + 3)
	assert_bool(str(sm.LastSpatialSound).begins_with("Tink_")).is_true()

	# Dirt: Dig sound, DustId 0, 70 damage per hit (soft tile 0) -> 2 hits.
	var dirt := _cell(world, player, tool, idx, "Dirt"); idx += 1
	assert_bool(player.HitVoxelWithTool(dirt, "CopperPickaxe")).is_false()
	_assert_dust(0, 3, "Dirt fail")
	assert_bool(str(sm.LastSpatialSound).begins_with("Dig_")).is_true()
	assert_bool(player.HitVoxelWithTool(dirt, "CopperPickaxe")).is_true()
	_assert_dust(0, 10, "Dirt break")

	# Snow tile 147: random Item_48/Item_49, dust 51 x3 on fail.
	var snow := _cell(world, player, tool, idx, "Snow"); idx += 1
	assert_bool(player.HitVoxelWithTool(snow, "CopperPickaxe")).is_false()
	_assert_dust(51, 3, "Snow fail")
	assert_bool(str(sm.LastSpatialSound) in ["Item_48", "Item_49"]).override_failure_message(
		"Snow sound must be Item_48/Item_49").is_true()

	# Ice tile 161: Item_50, dust 80 x3.
	var ice := _cell(world, player, tool, idx, "Ice"); idx += 1
	assert_bool(player.HitVoxelWithTool(ice, "CopperPickaxe")).is_false()
	_assert_dust(80, 3, "Ice fail")
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_50")

	# CrackedBlueBrick tile 481: tileNoFail instant break, Item_127, dust 275 x3 even on break.
	var cracked := _cell(world, player, tool, idx, "CrackedBlueBrick"); idx += 1
	assert_bool(player.HitVoxelWithTool(cracked, "CopperPickaxe")).is_true()
	_assert_dust(275, 3, "CrackedBlueBrick break")
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_127")

	# EchoBlock tile 541: Item_50, exactly 1 dust puff with DustId 226 (break).
	var echo := _cell(world, player, tool, idx, "EchoBlock"); idx += 1
	assert_bool(player.HitVoxelWithTool(echo, "Picksaw")).is_true()
	_assert_dust(226, 1, "EchoBlock break")
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_50")

	# Leaves tile 192: Grass sound, dust 3 x10 break.
	var leaves := _cell(world, player, tool, idx, "Leaves"); idx += 1
	assert_bool(player.HitVoxelWithTool(leaves, "CopperPickaxe")).is_true()
	_assert_dust(3, 10, "Leaves break")
	assert_str(str(sm.LastSpatialSound)).is_equal("Grass")

	# Platform tile 19 dust uses Tiles_19 style row: Wood=7, Golden=10; sound default Dig.
	var wood_platform := _cell(world, player, tool, idx, "WoodPlatform"); idx += 1
	assert_bool(player.HitVoxelWithTool(wood_platform, "Picksaw")).is_true()
	_assert_dust(7, 10, "WoodPlatform break")
	assert_bool(str(sm.LastSpatialSound).begins_with("Dig_")).is_true()
	var golden_platform := _cell(world, player, tool, idx, "GoldenPlatform"); idx += 1
	assert_bool(player.HitVoxelWithTool(golden_platform, "Picksaw")).is_true()
	_assert_dust(10, 10, "GoldenPlatform break")

	# Waterfall/SandFall liquid-fall tiles play extra Shatter only on break.
	var sandfall := _cell(world, player, tool, idx, "SandFallBlock"); idx += 1
	var sp_break := int(sm.SpatialPlayedCount)
	assert_bool(player.HitVoxelWithTool(sandfall, "Picksaw")).is_true()
	_assert_dust(13, 10, "SandFallBlock break")
	assert_int(int(sm.SpatialPlayedCount)).is_equal(sp_break + 2)
	assert_str(str(sm.LastSpatialSound)).is_equal("Shatter")

	# Axe trunk uses wood block tile 5 semantics: Dig sound, dust id 7 (LivingWood) x3.
	var trunk := _cell(world, player, tool, idx, "Trunk"); idx += 1
	var sp_trunk := int(sm.SpatialPlayedCount)
	assert_bool(player.HitVoxelWithTool(trunk, "CopperAxe")).is_false()
	_assert_dust(7, 3, "Trunk axe fail")
	assert_int(int(sm.SpatialPlayedCount)).is_equal(sp_trunk + 1)
	assert_bool(str(sm.LastSpatialSound).begins_with("Dig_")).is_true()

	# CactusBlock tile 80: dust id 40 x3 on axe fail.
	var cactus := _cell(world, player, tool, idx, "CactusBlock"); idx += 1
	assert_bool(player.HitVoxelWithTool(cactus, "CopperAxe")).is_false()
	_assert_dust(40, 3, "CactusBlock axe fail")

	tool = null
	await Helper.dispose_world(self, world)
