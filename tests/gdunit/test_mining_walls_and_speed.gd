extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-HAMMER-WALLS-SPEED-AND-REACH integration coverage:
# - every hammer power strikes walls through vanilla PickWall int(hammer*1.5) accumulation
# - wall 4-style/4-stage cracks, HitTile TTL decay shared across block/wall layers, dust/sfx
# - CanPlayerSmashWall house-wall / exposed non-house-neighborhood / wall 350 protection
# - pickSpeed from mining armor, Ancient Chisel / Hand Of Creation, Mining potion and Well Fed
# - tool useTime cooldown + useAnimation speed, wall hit half-useTime cooldown, tileBoost reach

const BACK := Vector3i(0, 0, 1)

func _spawn_world() -> Array:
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.SoundManagerNode]

func _base(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _set_solid(world: Node, tool, cell: Vector3i) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel("Stone")))
	# Keep the air side in front of the wall face clear so visuals/LOS are unambiguous.
	tool.set_voxel(cell + BACK, 0)

func _select_tool(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func _latest_dust() -> Node:
	var nodes := get_tree().get_nodes_in_group("mining_dust")
	return nodes[nodes.size() - 1] if nodes.size() > 0 else null

func _wall_overlay(mining: Node, cell: Vector3i, normal: Vector3i = BACK) -> MeshInstance3D:
	return mining.get_node_or_null("WallCrackOverlay_%d_%d_%d_%d_%d_%d" % [
		cell.x, cell.y, cell.z, normal.x, normal.y, normal.z]) as MeshInstance3D

func _strike_until_removed(player: CharacterBody3D, world: Node, cell: Vector3i,
		normal: Vector3i, max_hits: int = 12) -> int:
	for hits in range(1, max_hits + 1):
		if player.RemoveWallWithHammer(cell, normal):
			return hits if not world.Walls.HasWall(cell, normal) else -hits
		if not world.Walls.HasWall(cell, normal):
			return hits
	return 0

func test_wall_hammer_accumulation_cracks_dust_and_all_hammers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var base := _base(world, player)
	var origin := base + Vector3i(-10, 14, 4)
	_clear_box(tool, origin, 8, -2, 3, 2)

	# 1. WoodenHammer (25 -> 37 PickWall damage) on a player-placeable house wall.
	var cell := origin
	_set_solid(world, tool, cell)
	assert_bool(world.Walls.PlaceWall(cell, BACK, "WoodWall")).is_true()
	_select_tool(player, "WoodenHammer")
	var dust_before := get_tree().get_nodes_in_group("mining_dust").size()
	assert_bool(player.RemoveWallWithHammer(cell, BACK)).override_failure_message(
		"first WoodenHammer hit must not break a fresh wall").is_false()
	assert_bool(world.Walls.HasWall(cell, BACK)).is_true()
	assert_int(int(mining.GetWallDamage(cell, BACK))).override_failure_message(
		"WoodenHammer PickWall damage should be int(25*1.5)=37").is_equal(37)
	assert_int(int(mining.GetWallTimeToLive(cell, BACK))).is_equal(59)
	assert_int(int(mining.GetWallCrackStage(cell, BACK))).is_equal(0)
	var style_a := int(mining.GetWallCrackStyle(cell, BACK))
	assert_bool(style_a >= 0 and style_a <= 3).is_true()
	assert_bool(bool(mining.HasWallCrackOverlay(cell, BACK))).is_true()
	var overlay := _wall_overlay(mining, cell)
	assert_object(overlay).override_failure_message("wall crack overlay node missing").is_not_null()
	if overlay != null:
		assert_bool(overlay.visible).is_true()
		var quad := overlay.mesh as QuadMesh
		assert_object(quad).override_failure_message("wall crack overlay should be a face QuadMesh").is_not_null()
		if quad != null:
			assert_bool(quad.size.is_equal_approx(Vector2(0.5, 0.5))).is_true()
		var mat := overlay.material_override as StandardMaterial3D
		assert_object(mat).is_not_null()
		if mat != null and mat.albedo_texture != null:
			assert_bool(mat.albedo_texture.get_image().get_size() == Vector2i(16, 16)).is_true()
	var mat_stage0 := overlay.material_override if overlay != null else null
	var dust := _latest_dust()
	assert_object(dust).override_failure_message("wall hit must spawn vanilla dust burst").is_not_null()
	if dust != null:
		assert_int(int(dust.DustId)).override_failure_message("WoodWall dust id 7").is_equal(7)
		assert_int(int(dust.PuffCount)).override_failure_message("failed wall hit = 3 puffs").is_equal(3)
		assert_bool(bool(dust.UsesVanillaAtlas)).is_true()
	assert_bool(str(sm.LastSpatialSound).begins_with("Dig_")).override_failure_message(
		"wall default sound should be Dig_N, got " + str(sm.LastSpatialSound)).is_true()
	assert_int(get_tree().get_nodes_in_group("mining_dust").size()).is_equal(dust_before + 1)

	# Second hit: 74 damage -> stage 2 material; third hit breaks with 10-puff dust.
	assert_bool(player.RemoveWallWithHammer(cell, BACK)).is_false()
	assert_int(int(mining.GetWallDamage(cell, BACK))).is_equal(74)
	assert_int(int(mining.GetWallCrackStage(cell, BACK))).is_equal(2)
	assert_bool(overlay != null and overlay.material_override != mat_stage0).override_failure_message(
		"wall crack material should advance to stage 2 at 74 damage").is_true()
	assert_bool(player.RemoveWallWithHammer(cell, BACK)).is_true()
	assert_bool(world.Walls.HasWall(cell, BACK)).is_false()
	assert_int(int(mining.GetWallDamage(cell, BACK))).is_equal(0)
	assert_int(int(mining.GetWallCrackStyle(cell, BACK))).is_equal(-1)
	assert_bool(bool(mining.HasWallCrackOverlay(cell, BACK))).is_false()
	assert_object(_wall_overlay(mining, cell)).is_null()
	var break_dust := _latest_dust()
	assert_object(break_dust).is_not_null()
	if break_dust != null:
		assert_int(int(break_dust.DustId)).is_equal(7)
		assert_int(int(break_dust.PuffCount)).override_failure_message("wall break = 10 puffs").is_equal(10)

	# 2. Stage 3 threshold (>=80 damage) with GoldHammer: int(55*1.5)=82 -> stage 3, then breaks.
	var gold_cell := origin + Vector3i(3, 0, 0)
	_set_solid(world, tool, gold_cell)
	assert_bool(world.Walls.PlaceWall(gold_cell, BACK, "StoneWall")).is_true()
	_select_tool(player, "GoldHammer")
	assert_bool(player.RemoveWallWithHammer(gold_cell, BACK)).is_false()
	assert_int(int(mining.GetWallDamage(gold_cell, BACK))).is_equal(82)
	assert_int(int(mining.GetWallCrackStage(gold_cell, BACK))).is_equal(3)
	var style_b := int(mining.GetWallCrackStyle(gold_cell, BACK))
	assert_int(style_b).override_failure_message(
		"consecutive wall HitTile crack styles must not repeat").is_not_equal(style_a)
	assert_bool(player.RemoveWallWithHammer(gold_cell, BACK)).is_true()
	assert_bool(world.Walls.HasWall(gold_cell, BACK)).is_false()

	# 3. Every hammer type works; expected hit counts follow int(hammer*1.5).
	var hammer_data := [
		["CopperHammer", 35],
		["IronHammer", 40],
		["SilverHammer", 45],
		["GoldHammer", 55],
		["WoodenHammer", 25],
		["Pwnhammer", 80],
		["ChlorophyteJackhammer", 90],
		["ChlorophyteWarhammer", 90],
		["Hammush", 85],
		["TheAxe", 100],
		["BloodHamaxe", 80],
	]
	for index in range(hammer_data.size()):
		var hammer_id: String = hammer_data[index][0]
		var hammer_power: int = hammer_data[index][1]
		var test_cell := origin + Vector3i((index % 6) * 2, 2 + (index / 6) * 2, 0)
		_set_solid(world, tool, test_cell)
		assert_bool(world.Walls.PlaceWall(test_cell, BACK, "WoodWall")).is_true()
		_select_tool(player, hammer_id)
		var damage_per_hit := int(hammer_power * 1.5)
		var expected_hits := int(ceil(100.0 / float(damage_per_hit)))
		var hits := _strike_until_removed(player, world, test_cell, BACK)
		assert_int(hits).override_failure_message(
			"%s expected %d hits (dmg %d), got %d" % [hammer_id, expected_hits, damage_per_hit, hits]
			).is_equal(expected_hits)
		assert_bool(world.Walls.HasWall(test_cell, BACK)).is_false()

	# 4. Non-hammer tools cannot hit walls at all.
	var pick_cell := origin + Vector3i(8, 0, 0)
	_set_solid(world, tool, pick_cell)
	assert_bool(world.Walls.PlaceWall(pick_cell, BACK, "WoodWall")).is_true()
	_select_tool(player, "CopperPickaxe")
	assert_bool(player.RemoveWallWithHammer(pick_cell, BACK)).is_false()
	_select_tool(player, "CopperAxe")
	assert_bool(player.RemoveWallWithHammer(pick_cell, BACK)).is_false()
	assert_bool(world.Walls.HasWall(pick_cell, BACK)).is_true()
	assert_int(int(mining.GetWallDamage(pick_cell, BACK))).is_equal(0)

	tool = null
	await Helper.dispose_world(self, world)

func test_wall_smash_rules_and_shared_hit_tile_decay() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var base := _base(world, player)
	var grid_origin := base + Vector3i(-12, 16, 4)
	_clear_box(tool, grid_origin, 7, -3, 5, 2)

	# 1. 3x3 non-house wall plane: interior is protected; exposed edge is smashable;
	#    an adjacent house wall exposes the interior (vanilla CanPlayerSmashWall).
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			var solid := grid_origin + Vector3i(dx, dy, 0)
			_set_solid(world, tool, solid)
			assert_bool(world.Walls.PlaceWall(solid, BACK, "DirtWallUnsafe")).override_failure_message(
				"could not place unsafe wall at %s" % str(solid)).is_true()
	var center := grid_origin
	var edge := grid_origin + Vector3i(1, 0, 0)
	assert_bool(world.Walls.CanPlayerSmashWall(center, BACK)).override_failure_message(
		"interior wall surrounded by non-house walls must be protected").is_false()
	assert_bool(world.Walls.CanPlayerSmashWall(edge, BACK)).override_failure_message(
		"non-house wall exposed on the 3x3 edge must be smashable").is_true()
	# Perpendicular 3D faces do not count as same-plane exposure.
	assert_bool(world.Walls.PlaceWall(center, Vector3i.UP, "WoodWall")).is_true()
	assert_bool(world.Walls.CanPlayerSmashWall(center, BACK)).override_failure_message(
		"perpendicular wall faces are separate planes for CanPlayerSmashWall").is_false()
	world.Walls.RemoveWall(center, Vector3i.UP)

	select_hammer_helper(player)
	assert_bool(player.RemoveWallWithHammer(center, BACK)).override_failure_message(
		"protected interior unsafe wall must not take damage").is_false()
	assert_int(int(mining.GetWallDamage(center, BACK))).is_equal(0)
	assert_bool(bool(mining.HasWallCrackOverlay(center, BACK))).is_false()

	# Changing a same-plane neighbor to WoodWall (wallHouse) exposes the interior wall.
	var house_neighbor := center + Vector3i(1, 0, 0)
	assert_bool(world.Walls.RemoveWall(house_neighbor, BACK)).is_true()
	assert_bool(world.Walls.PlaceWall(house_neighbor, BACK, "WoodWall")).is_true()
	assert_bool(world.Walls.CanPlayerSmashWall(center, BACK)).override_failure_message(
		"house wall neighbor satisfies CanPlayerSmashWall exposure").is_true()
	assert_bool(player.RemoveWallWithHammer(center, BACK)).is_false()
	assert_int(int(mining.GetWallDamage(center, BACK))).is_equal(37)
	assert_bool(bool(mining.HasWallCrackOverlay(center, BACK))).is_true()

	# Exposed edge unsafe wall is directly hammerable too.
	assert_bool(player.RemoveWallWithHammer(edge, BACK)).is_false()
	assert_int(int(mining.GetWallDamage(edge, BACK))).is_equal(37)

	# Static wall 350 / wallHouse decisions are covered by MiningWallSpeedTests.cs.

	# 3. Shared HitTile.Prune: wall strikes decay damaged blocks and vice versa.
	var decay_block_cell := base + Vector3i(12, 14, 4)
	_set_solid(world, tool, decay_block_cell)
	_select_tool(player, "CopperPickaxe")
	assert_bool(player.HitVoxelWithTool(decay_block_cell, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(decay_block_cell))).is_equal(35)
	assert_int(int(mining.GetBlockTimeToLive(decay_block_cell))).is_equal(59)

	var wall_buffer := base + Vector3i(15, 14, 4)
	_set_solid(world, tool, wall_buffer)
	assert_bool(world.Walls.PlaceWall(wall_buffer, BACK, "WoodWall")).is_true()
	_select_tool(player, "WoodenHammer")
	for strike in range(12):
		if not world.Walls.HasWall(wall_buffer, BACK):
			assert_bool(world.Walls.PlaceWall(wall_buffer, BACK, "WoodWall")).is_true()
		player.RemoveWallWithHammer(wall_buffer, BACK)
	assert_int(int(mining.GetBlockTimeToLive(decay_block_cell))).is_equal(47)
	assert_int(int(mining.GetBlockDamage(decay_block_cell))).override_failure_message(
		"wall strikes must run HitTile.Prune over block hit states").is_equal(33)

	# Opposite direction: pickaxe strikes decay wall damage to removal.
	var decay_wall_cell := base + Vector3i(18, 14, 4)
	_set_solid(world, tool, decay_wall_cell)
	assert_bool(world.Walls.PlaceWall(decay_wall_cell, BACK, "WoodWall")).is_true()
	_select_tool(player, "WoodenHammer")
	assert_bool(player.RemoveWallWithHammer(decay_wall_cell, BACK)).is_false()
	assert_int(int(mining.GetWallDamage(decay_wall_cell, BACK))).is_equal(37)
	_select_tool(player, "CopperPickaxe")
	var buffer_block := base + Vector3i(21, 14, 4)
	_set_solid(world, tool, buffer_block)
	var guard := 0
	while bool(mining.HasWallCrackOverlay(decay_wall_cell, BACK)) and guard < 60:
		if int(tool.get_voxel(buffer_block)) == 0:
			tool.set_voxel(buffer_block, int(world.GetBlockModel("Dirt")))
		player.HitVoxelWithTool(buffer_block, "CopperPickaxe")
		guard += 1
	assert_bool(bool(mining.HasWallCrackOverlay(decay_wall_cell, BACK))).override_failure_message(
		"wall crack overlay should disappear once decayed damage falls below 20").is_false()
	assert_bool(world.Walls.HasWall(decay_wall_cell, BACK)).is_true()
	var decayed := int(mining.GetWallDamage(decay_wall_cell, BACK))
	assert_bool(decayed > 0 and decayed < 20).override_failure_message(
		"expected decayed wall damage 1..19, got %d" % decayed).is_true()

	tool = null
	await Helper.dispose_world(self, world)

func select_hammer_helper(player: CharacterBody3D) -> void:
	_select_tool(player, "WoodenHammer")

func test_pick_speed_equipment_cooldowns_animation_and_reach() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	player.ClearMainInventory()
	player.ClearEquippedGear()
	for buff in ["Mining", "WellFed1", "WellFed2", "WellFed3"]:
		player.RemoveBuff(buff)
	await get_tree().process_frame

	# 1. Base pickSpeed = 1.0.
	assert_bool(absf(float(player.PickSpeedMultiplier) - 1.0) < 0.0001).is_true()
	assert_bool(absf(float(player.EquipmentPickSpeedReduction)) < 0.0001).is_true()

	# Mining Shirt + Mining Pants: -0.1 each (vanilla items 410/411).
	player.GiveItem("MiningShirt", 1)
	assert_bool(player.EquipSelectedArmor("MiningShirt")).is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.9) < 0.0001).is_true()
	player.GiveItem("MiningPants", 1)
	assert_bool(player.EquipSelectedArmor("MiningPants")).is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.8) < 0.0001).override_failure_message(
		"Mining Shirt + Pants should give pickSpeed 0.8, got %f" % float(player.PickSpeedMultiplier)).is_true()

	# Upgraded Mining Body + Legs: -0.1 each; the full Prospector set (head 5588,
	# body 5589, legs 5590) adds the vanilla ArmorSetBonuses.Mining -0.1 set bonus.
	player.ClearEquippedGear()
	player.GiveItem("UpgradedMiningBody", 1)
	assert_bool(player.EquipSelectedArmor("UpgradedMiningBody")).is_true()
	player.GiveItem("UpgradedMiningLegs", 1)
	assert_bool(player.EquipSelectedArmor("UpgradedMiningLegs")).is_true()
	player.GiveItem("UpgradedMiningHead", 1)
	assert_bool(player.EquipSelectedArmor("UpgradedMiningHead")).is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.7) < 0.0001).override_failure_message(
		"Upgraded Mining Body + Legs + Head full set should give pickSpeed 0.7, got %f" % float(player.PickSpeedMultiplier)).is_true()

	# Ancient Chisel / Hand Of Creation each grant chiselSpeed -0.25 once (non-stacking).
	player.ClearEquippedGear()
	player.GiveItem("AncientChisel", 1)
	assert_bool(player.EquipAccessory("AncientChisel")).is_true()
	assert_bool(player.HasChiselSpeedEquipment).is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.75) < 0.0001).is_true()
	player.GiveItem("HandOfCreation", 1)
	assert_bool(player.EquipAccessory("HandOfCreation")).is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.75) < 0.0001).override_failure_message(
		"Ancient Chisel + Hand Of Creation must not stack chiselSpeed (single -0.25)").is_true()
	player.ClearEquippedGear()
	player.GiveItem("HandOfCreation", 1)
	assert_bool(player.EquipAccessory("HandOfCreation")).is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.75) < 0.0001).is_true()

	# Range equipment: Hand Of Creation gives +3 X/+2 Y and +3 placement; Toolbox stacks +1/+1.
	assert_bool(player.TileRangeXBonusBlocks == 3 and player.TileRangeYBonusBlocks == 2).override_failure_message(
		"Hand Of Creation tile range expected +3/+2, got %d/%d" % [
			int(player.TileRangeXBonusBlocks), int(player.TileRangeYBonusBlocks)]).is_true()
	assert_bool(absf(float(player.PlacementRangeBonusBlocks) - 3.0) < 0.001).is_true()
	player.GiveItem("Toolbox", 1)
	assert_bool(player.EquipAccessory("Toolbox")).is_true()
	assert_bool(player.TileRangeXBonusBlocks == 4 and player.TileRangeYBonusBlocks == 3).is_true()
	# Equipping ExtendoGrip too must not stack the +3/+2 tile-range-acc flag again.
	player.GiveItem("ExtendoGrip", 1)
	assert_bool(player.EquipAccessory("ExtendoGrip")).is_true()
	assert_bool(player.TileRangeXBonusBlocks == 4 and player.TileRangeYBonusBlocks == 3).override_failure_message(
		"Extendo Grip + Hand Of Creation should not stack equippedAnyTileRangeAcc").is_true()

	# Toolbelt adds +1 placement only; Toolbox adds +1 both placement and tool reach.
	player.ClearEquippedGear()
	player.GiveItem("Toolbelt", 1)
	assert_bool(player.EquipAccessory("Toolbelt")).is_true()
	assert_bool(absf(float(player.PlacementRangeBonusBlocks) - 1.0) < 0.001).is_true()
	assert_bool(absf(float(player.ToolRangeBonusBlocks)) < 0.001).is_true()
	player.GiveItem("Toolbox", 1)
	assert_bool(player.EquipAccessory("Toolbox")).is_true()
	assert_bool(absf(float(player.PlacementRangeBonusBlocks) - 2.0) < 0.001).is_true()
	assert_bool(absf(float(player.ToolRangeBonusBlocks) - 1.0) < 0.001).is_true()

	# 2. Combined pickSpeed clamps to vanilla floor 0.3.
	player.ClearEquippedGear()
	player.GiveItem("MiningShirt", 1); assert_bool(player.EquipSelectedArmor("MiningShirt")).is_true()
	player.GiveItem("MiningPants", 1); assert_bool(player.EquipSelectedArmor("MiningPants")).is_true()
	player.GiveItem("AncientChisel", 1); assert_bool(player.EquipAccessory("AncientChisel")).is_true()
	player.ApplyBuff("Mining", 60.0)
	player.ApplyBuff("WellFed3", 60.0)
	await get_tree().process_frame
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.3) < 0.0001).override_failure_message(
		"pickSpeed must clamp at 0.3, got %f" % float(player.PickSpeedMultiplier)).is_true()

	# 3. Tool useTime cooldown + animation speed (CopperPickaxe useTime 15/useAnimation 23).
	player.ClearEquippedGear()
	for buff in ["Mining", "WellFed1", "WellFed2", "WellFed3"]:
		player.RemoveBuff(buff)
	await get_tree().process_frame
	_select_tool(player, "CopperPickaxe")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(float(player.UseCooldownRemaining) - 15.0 / 60.0) < 0.002).is_true()
	assert_bool(absf(float(player.LastSwingDuration) - 23.0 / 60.0) < 0.002).override_failure_message(
		"CopperPickaxe base animation expected 23 ticks, got %.4f" % float(player.LastSwingDuration)).is_true()

	player.ApplyBuff("Mining", 60.0)
	await get_tree().process_frame
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.75) < 0.0001).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(float(player.UseCooldownRemaining) - 11.0 / 60.0) < 0.002).override_failure_message(
		"Mining potion CopperPickaxe cooldown expected 11 ticks, got %f" % float(player.UseCooldownRemaining)).is_true()
	assert_bool(absf(float(player.LastSwingDuration) - 17.0 / 60.0) < 0.002).override_failure_message(
		"Mining potion CopperPickaxe animation expected int(23*0.75)=17 ticks, got %.4f" % float(player.LastSwingDuration)).is_true()

	# Axe/hammer useTime + useAnimation ignore pickSpeed (vanilla only picks use pickSpeed).
	_select_tool(player, "CopperAxe")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(float(player.UseCooldownRemaining) - 21.0 / 60.0) < 0.002).is_true()
	assert_bool(absf(float(player.LastSwingDuration) - 30.0 / 60.0) < 0.002).is_true()
	_select_tool(player, "WoodenHammer")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(float(player.UseCooldownRemaining) - 25.0 / 60.0) < 0.002).is_true()
	assert_bool(absf(float(player.LastSwingDuration) - 37.0 / 60.0) < 0.002).is_true()
	player.RemoveBuff("Mining")

	# 4. Wall hit cooldown uses vanilla sItem.useTime / 2 (not pickSpeed).
	var wall_cell := base + Vector3i(-8, 14, 4)
	_clear_box(tool, wall_cell, 2, -2, 2, 2)
	_set_solid(world, tool, wall_cell)
	assert_bool(world.Walls.PlaceWall(wall_cell, BACK, "WoodWall")).is_true()
	_select_tool(player, "WoodenHammer")
	player.ResetUseCooldownForTest()
	assert_bool(player.RemoveWallWithHammer(wall_cell, BACK)).is_false()
	assert_bool(absf(float(player.UseCooldownRemaining) - 12.0 / 60.0) < 0.002).override_failure_message(
		"WoodenHammer wall hit cooldown expected useTime/2=12 ticks, got %f" % float(player.UseCooldownRemaining)).is_true()

	# 5. Vanilla TileReachCheckSettings.Simple mapping: tileRangeX/Y 5/3 + accessory bonus
	#    capped at 20 before held Item.tileBoost (no invented 6/5 base or 36-block ray).
	assert_bool(absf(float(player.MiningRayReachBlocks("CopperPickaxe")) - 4.0) < 0.001).is_true()
	assert_bool(absf(float(player.MiningRayReachBlocks("LaserDrill")) - 16.0) < 0.001).is_true()
	assert_bool(absf(float(player.MiningRayReachBlocks("TheAxe")) - 6.0) < 0.001).is_true()
	assert_bool(absf(float(player.MiningRayReachBlocks("CopperHammer")) - 4.0) < 0.001).is_true()
	assert_int(int(player.SmartCursorReachX("CopperPickaxe"))).is_equal(4)
	assert_int(int(player.SmartCursorReachY("CopperPickaxe"))).is_equal(2)
	assert_int(int(player.SmartCursorReachX("LaserDrill"))).is_equal(16)
	assert_int(int(player.SmartCursorReachY("LaserDrill"))).is_equal(14)
	player.GiveItem("Toolbox", 1)
	assert_bool(player.EquipAccessory("Toolbox")).is_true()
	assert_bool(absf(float(player.MiningRayReachBlocks("LaserDrill")) - 17.0) < 0.001).is_true()
	assert_int(int(player.SmartCursorReachX("LaserDrill"))).is_equal(17)
	assert_int(int(player.SmartCursorReachY("LaserDrill"))).is_equal(15)
	player.GiveItem("HandOfCreation", 1)
	assert_bool(player.EquipAccessory("HandOfCreation")).is_true()
	assert_bool(absf(float(player.MiningRayReachBlocks("LaserDrill")) - 20.0) < 0.001).is_true()
	assert_int(int(player.SmartCursorReachX("LaserDrill"))).is_equal(20) # 5 + 1 + 3 + 11 = 20
	assert_int(int(player.SmartCursorReachY("LaserDrill"))).is_equal(17) # 3 + 1 + 2 + 11 = 17
	# Placement range uses Item.tileBoost + blockRange (Builder/Toolbelt) on the same box.
	assert_int(int(player.TileInteractionBoost("Wood", false))).is_equal(0)
	assert_int(int(player.TileInteractionBoost("Wood", true))).is_equal(0)
	assert_bool(player.IsInTileInteractionRange(base + Vector3i(8, 0, 0), 0)).is_true()
	assert_bool(player.IsInTileInteractionRange(base + Vector3i(12, 0, 0), 0)).is_false()
	player.ClearEquippedGear()
	player.ApplyBuff("Builder", 60.0)
	await get_tree().process_frame
	assert_int(int(player.BlockRangeBlocks)).is_equal(1)
	assert_int(int(player.TileInteractionBoost("Wood", true))).is_equal(1)
	player.GiveItem("Toolbelt", 1)
	assert_bool(player.EquipAccessory("Toolbelt")).is_true()
	assert_int(int(player.BlockRangeBlocks)).is_equal(2)
	assert_int(int(player.TileInteractionBoost("Wood", true))).is_equal(2)
	assert_int(int(player.TileInteractionBoost("Wrench", false))).is_equal(20) # vanilla wiring tool Item.tileBoost
	assert_int(int(player.TileInteractionBoost("Wrench", true))).is_equal(22)
	assert_int(int(player.TileInteractionBoost("MinecartTrack", false))).is_equal(5)
	player.RemoveBuff("Builder")
	player.ClearEquippedGear()

	# Real Smart Cursor reach: 9-block distant wall unreachable by CopperPickaxe (reach 5)
	# but reachable by Laser Drill (+11 tileBoost).
	player.ClearEquippedGear()
	# Sweep rows through the player's full body/feet corridor (base.y-1 is feet level),
	# otherwise untouched natural terrain below the requested clear box becomes the target.
	_clear_box(tool, base, 14, -2, 5, 3)
	var wall_x := base.x + 9
	for dy in range(0, 3):
		tool.set_voxel(Vector3i(wall_x, base.y + dy, base.z), int(world.GetBlockModel("Stone")))
	var aim_origin: Vector3 = world.Terrain.to_global(Vector3(base) + Vector3(0.5, 1.5, 0.5))
	_select_tool(player, "CopperPickaxe")
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	var copper_found: bool = player.RefreshSmartCursorForTest(false)
	assert_bool(copper_found and player.SmartCursorTargetVoxel == Vector3i(wall_x, base.y + 1, base.z)).override_failure_message(
		"CopperPickaxe reach 5 must not target 9-block distant wall, got showing=%s cell=%s" % [
			str(copper_found), str(player.SmartCursorTargetVoxel)]).is_false()
	_select_tool(player, "LaserDrill")
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"LaserDrill tileBoost 11 should reach 9-block distant wall").is_true()
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_Pickaxe_MineSolids")
	assert_int(player.SmartCursorTargetVoxel.x).override_failure_message(
		"LaserDrill Smart Cursor target should be the far wall, got %s" % str(player.SmartCursorTargetVoxel)).is_equal(wall_x)
	player.ClearSmartCursorAimForTest()
	player.SetSmartCursorWanted(false, false)

	# 6. Real direct-use placement obeys the vanilla tile interaction box: an adjacent
	#    air cell in reach succeeds, while a target beyond 5 blocks is rejected.
	var cam: Camera3D = get_tree().root.get_camera_3d()
	assert_object(cam).is_not_null()
	var stone_model := int(world.GetBlockModel("Stone"))
	var in_target := base + Vector3i(4, 1, 0)
	var in_support := in_target + Vector3i.RIGHT
	_clear_box(tool, base + Vector3i(7, 1, 0), 10, -6, 4, 3)
	tool.set_voxel(in_support, stone_model)
	_select_tool(player, "Wood")
	cam.global_position = world.Terrain.to_global(Vector3(in_target) + Vector3(-1.0, 0.5, 0.5))
	cam.look_at(world.Terrain.to_global(Vector3(in_support) + Vector3(0.5, 0.5, 0.5)), Vector3.UP)
	player.UseSelectedItem()
	assert_str(str(world.GetVoxelBlockId(in_target))).override_failure_message(
		"Wood placement inside vanilla 5-block reach should succeed").is_equal("Wood")

	var out_target := base + Vector3i(8, 1, 0)
	var out_support := out_target + Vector3i.RIGHT
	tool.set_voxel(out_target, 0)
	tool.set_voxel(out_support, stone_model)
	_select_tool(player, "Wood")
	cam.global_position = world.Terrain.to_global(Vector3(out_target) + Vector3(-1.0, 0.5, 0.5))
	cam.look_at(world.Terrain.to_global(Vector3(out_support) + Vector3(0.5, 0.5, 0.5)), Vector3.UP)
	player.UseSelectedItem()
	assert_str(str(world.GetVoxelBlockId(out_target))).override_failure_message(
		"Wood placement beyond vanilla 5-block reach must be rejected").is_equal("Air")
	assert_int(int(player.CountInventoryItem("Wood"))).is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)
