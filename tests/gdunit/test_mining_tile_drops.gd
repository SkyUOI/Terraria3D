extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-TILE-DROPS-AND-SPECIAL-TILES runtime coverage:
# - grass/moss-family pickaxe kill transforms (Grass->Dirt, Jungle/MushroomGrass->Mud,
#   AshGrass->AshBlock) on partial and would-break hits; no drop until the base block breaks
# - support destruction cascade removes cutout plants/vines and collapses cactus columns
# - cracked dungeon brick cascade (481..483) with deterministic roll override
# - wiring mechanism HitTile accumulation, crack state and drop only at 100 damage
# - LihzahrdAltar pickaxe 210-power gate and altar drop
# - ClayBlock and BoneBlock vanilla drop mappings through real mining

func _spawn_world(clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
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
	player.PlantSeedRollOverrideForTest = 1
	player.LuckyCloverRollOverrideForTest = 1
	player.VineCordageRollOverrideForTest = 1
	player.CrackedBrickCascadeRollOverrideForTest = -1
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _base(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _place(tool, world: Node, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func test_grass_pick_transforms_clay_bone_drops_and_support_cascade() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 4)
	_clear_box(tool, origin, 12, -3, 5, 4)

	# 1. Strong Picksaw hit on Grass transforms to Dirt (no damage/drop), second hit breaks
	#    Dirt and drops DirtBlock (vanilla DoesPickTargetTransformOnKill).
	var grass := origin
	_place(tool, world, grass, "Grass")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(grass, "Picksaw")).override_failure_message(
		"first Picksaw hit on Grass must transform, not break").is_false()
	assert_str(_id_at(world, tool, grass)).override_failure_message(
		"Grass should turn into Dirt on a would-break pick hit").is_equal("Dirt")
	assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(0)
	assert_bool(player.HitVoxelWithTool(grass, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, grass)).is_equal("Air")
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(1)

	# 2. Weak CopperPickaxe: partial hit transforms Grass->Dirt with damage 35 preserved;
	#    Dirt soft bonus makes the second hit break it (2 hits total, crack overlay kept).
	var weak_grass := origin + Vector3i(2, 0, 0)
	_place(tool, world, weak_grass, "Grass")
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	assert_bool(player.SelectItemById("CopperPickaxe")).is_true()
	assert_bool(player.HitVoxelWithTool(weak_grass, "CopperPickaxe")).is_false()
	assert_str(_id_at(world, tool, weak_grass)).is_equal("Dirt")
	assert_int(int(world.MiningSystem.GetBlockDamage(weak_grass))).is_equal(35)
	assert_bool(bool(world.MiningSystem.HasCrackOverlay(weak_grass))).is_true()
	assert_bool(player.HitVoxelWithTool(weak_grass, "CopperPickaxe")).override_failure_message(
		"second CopperPickaxe hit on transformed Dirt should break").is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(1)

	# 3. All grass biome transforms: Corrupt/Hallowed/Crimson -> Dirt, Jungle/Mushroom -> Mud,
	#    AshGrass -> AshBlock.
	var transforms := [
		["CorruptGrass", "Dirt"], ["HallowedGrass", "Dirt"], ["CrimsonGrass", "Dirt"],
		["JungleGrass", "Mud"], ["MushroomGrass", "Mud"], ["AshGrass", "AshBlock"],
	]
	for i in range(transforms.size()):
		var cell := origin + Vector3i(4 + i * 2, 0, 0)
		var old_id: String = transforms[i][0]
		var new_id: String = transforms[i][1]
		_place(tool, world, cell, old_id)
		player.ClearMainInventory()
		player.GiveItem("Picksaw", 1)
		assert_bool(player.SelectItemById("Picksaw")).is_true()
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).is_false()
		assert_str(_id_at(world, tool, cell)).override_failure_message(
			"%s should transform to %s" % [old_id, new_id]).is_equal(new_id)
		assert_int(int(player.CountInventoryItem(new_id + "Block")) if new_id != "Mud" and new_id != "Dirt" else 0).is_equal(0)

	# 4. ClayBlock drops ClayBlock (not DirtBlock); BoneBlock drops Bone (not BoneBlock).
	var clay := origin + Vector3i(0, 2, 0)
	_place(tool, world, clay, "ClayBlock")
	var bone := origin + Vector3i(2, 2, 0)
	_place(tool, world, bone, "BoneBlock")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(clay, "Picksaw")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("ClayBlock"))).override_failure_message(
		"ClayBlock tile 40 must drop ClayBlock item 133").is_equal(1)
	assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(0)
	assert_bool(player.HitVoxelWithTool(bone, "Picksaw")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Bone"))).override_failure_message(
		"BoneBlock tile 194 must drop Bone item 154").is_equal(1)
	assert_int(int(player.CountInventoryItem("BoneBlock"))).is_equal(0)

	# 5. Support destruction: removing a block kills supported cutout plants/vines above
	#    and collapses a CactusBlock column (with existing plant drop rules intact).
	var support_cell := origin + Vector3i(0, 4, 2)
	_place(tool, world, support_cell, "Dirt")
	_place(tool, world, support_cell + Vector3i.UP, "TallGrass")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(support_cell, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, support_cell + Vector3i.UP)).override_failure_message(
		"TallGrass above removed dirt support must cascade-break").is_equal("Air")

	var vine_support := origin + Vector3i(3, 4, 2)
	_place(tool, world, vine_support, "Grass")
	_place(tool, world, vine_support + Vector3i.UP, "Vines")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	# Grass transforms to Dirt on the first Picksaw hit; Vines do not accept Dirt support.
	assert_bool(player.HitVoxelWithTool(vine_support, "Picksaw")).is_false()
	assert_str(_id_at(world, tool, vine_support)).is_equal("Dirt")
	assert_str(_id_at(world, tool, vine_support + Vector3i.UP)).override_failure_message(
		"Vines above transformed grass support must cascade-break").is_equal("Air")

	# Transforming grass support to dirt invalidates biome-specific plant above it.
	var plant_support := origin + Vector3i(6, 4, 2)
	_place(tool, world, plant_support, "HallowedGrass")
	_place(tool, world, plant_support + Vector3i.UP, "HallowedPlants")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(plant_support, "Picksaw")).is_false()
	assert_str(_id_at(world, tool, plant_support)).is_equal("Dirt")
	assert_str(_id_at(world, tool, plant_support + Vector3i.UP)).override_failure_message(
		"HallowedPlants must cascade-break when HallowedGrass transforms to Dirt").is_equal("Air")

	var cactus_sand := origin + Vector3i(9, 4, 2)
	_place(tool, world, cactus_sand, "Sand")
	_place(tool, world, cactus_sand + Vector3i.UP, "CactusBlock")
	_place(tool, world, cactus_sand + Vector3i.UP * 2, "CactusBlock")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	# Vanilla WorldGen.CanKillTile case 80 blocks pickaxe mining directly below the
	# straight cactus frame; support removal (explosions/other systems) still collapses it.
	assert_bool(player.HitVoxelWithTool(cactus_sand, "Picksaw")).override_failure_message(
		"CanKillTile must protect sand directly under cactus").is_false()
	assert_bool(player.MineVoxelAt(cactus_sand, false)).is_true()
	assert_str(_id_at(world, tool, cactus_sand + Vector3i.UP)).override_failure_message(
		"bottom cactus should collapse when sand support is removed").is_equal("Air")
	assert_str(_id_at(world, tool, cactus_sand + Vector3i.UP * 2)).override_failure_message(
		"upper cactus should collapse with the column").is_equal("Air")
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Cactus"))).is_equal(2)

	tool = null
	await Helper.dispose_world(self, world)

func test_wiring_device_hittile_accumulation_and_drop_semantics() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = world.SoundManagerNode
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-10, 16, 4)
	_clear_box(tool, origin, 6, -2, 4, 3)
	var mining = world.MiningSystem

	# Dart Trap tile 137 style 0: CopperPickaxe 35 damage accumulates 35 -> 70 -> breaks.
	var dart_cell := origin
	assert_bool(world.Wiring.AddDeviceColored(dart_cell, "DartTrap", 0)).is_true()
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(dart_cell, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetDeviceDamage(dart_cell))).is_equal(35)
	assert_int(int(mining.GetDeviceTimeToLive(dart_cell))).is_equal(59)
	assert_bool(bool(mining.HasDeviceCrackOverlay(dart_cell))).is_true()
	assert_int(int(mining.GetDeviceCrackStage(dart_cell))).is_equal(0)
	assert_str(str(world.Wiring.GetDeviceTypeAt(dart_cell))).is_equal("DartTrap")
	assert_int(player.CountInventoryItem("DartTrap")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(dart_cell, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetDeviceDamage(dart_cell))).is_equal(70)
	assert_bool(bool(mining.HasDeviceCrackOverlay(dart_cell))).is_true()
	assert_int(int(mining.GetDeviceCrackStage(dart_cell))).is_equal(2)
	assert_str(str(world.Wiring.GetDeviceTypeAt(dart_cell))).is_equal("DartTrap")
	assert_bool(player.HitVoxelWithTool(dart_cell, "CopperPickaxe")).is_true()
	assert_str(str(world.Wiring.GetDeviceTypeAt(dart_cell))).is_equal("")
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("DartTrap")).is_equal(1)
	assert_int(int(mining.GetDeviceDamage(dart_cell))).is_equal(0)

	# Super Dart Trap style 1: 210 pick gate blocks CopperPickaxe (0 damage, no crack);
	# Picksaw 210 deals one-shot 210 damage and drops the device.
	var super_cell := origin + Vector3i(2, 0, 0)
	assert_bool(world.Wiring.AddDeviceColored(super_cell, "SuperDartTrap", 0)).is_true()
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(super_cell, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetDeviceDamage(super_cell))).is_equal(0)
	assert_bool(bool(mining.HasDeviceCrackOverlay(super_cell))).is_false()
	assert_str(str(world.Wiring.GetDeviceTypeAt(super_cell))).is_equal("SuperDartTrap")
	assert_bool(player.HitVoxelWithTool(super_cell, "Picksaw")).is_true()
	assert_str(str(world.Wiring.GetDeviceTypeAt(super_cell))).is_equal("")
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("SuperDartTrap")).is_equal(1)

	# Detonator tile 411 default pickPower damage: two Copper hits leave it intact, third drops.
	var detonator_cell := origin + Vector3i(4, 0, 0)
	assert_bool(world.Wiring.AddDeviceColored(detonator_cell, "Detonator", 0)).is_true()
	player.ClearMainInventory()
	for _i in range(2):
		assert_bool(player.HitVoxelWithTool(detonator_cell, "CopperPickaxe")).is_false()
		assert_str(str(world.Wiring.GetDeviceTypeAt(detonator_cell))).is_equal("Detonator")
		assert_int(player.CountInventoryItem("Detonator")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(detonator_cell, "CopperPickaxe")).is_true()
	assert_str(str(world.Wiring.GetDeviceTypeAt(detonator_cell))).is_equal("")
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Detonator")).is_equal(1)

	# Device HitTile state decays on unrelated damaging strikes like vanilla HitTile.Prune.
	var timer_cell := origin + Vector3i(0, 2, 0)
	assert_bool(world.Wiring.AddDeviceColored(timer_cell, "Timer1Second", 0)).is_true()
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(timer_cell, "CopperPickaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(timer_cell, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetDeviceDamage(timer_cell))).is_equal(70)
	assert_int(int(mining.GetDeviceTimeToLive(timer_cell))).is_equal(59)
	var buffer := origin + Vector3i(4, 2, 0)
	for _i in range(12):
		_place(tool, world, buffer, "Stone")
		player.HitVoxelWithTool(buffer, "CopperPickaxe")
	assert_int(int(mining.GetDeviceTimeToLive(timer_cell))).is_equal(47)
	assert_int(int(mining.GetDeviceDamage(timer_cell))).is_equal(68)
	assert_bool(player.HitVoxelWithTool(timer_cell, "CopperPickaxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Timer1Second")).is_equal(1)

	# WirePipe item placement normalizes the stored device to JunctionBox; vanilla
	# tile 424 drop item 3616 is WirePipe and mining must use TileID 424 sound/dust
	# semantics instead of a missing JunctionBox item.
	var pipe_cell := origin + Vector3i(0, 4, 0)
	assert_bool(world.Wiring.PlaceDeviceItem(pipe_cell, "WirePipe")).is_true()
	assert_str(str(world.Wiring.GetDeviceTypeAt(pipe_cell))).is_equal("JunctionBox")
	player.ClearMainInventory()
	var pipe_spatial_before := int(sm.SpatialPlayedCount)
	assert_bool(player.HitVoxelWithTool(pipe_cell, "CopperPickaxe")).is_false()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(pipe_spatial_before + 1)
	assert_str(str(world.Wiring.GetDeviceTypeAt(pipe_cell))).is_equal("JunctionBox")
	assert_bool(player.HitVoxelWithTool(pipe_cell, "CopperPickaxe")).is_false()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(pipe_spatial_before + 2)
	assert_bool(player.HitVoxelWithTool(pipe_cell, "CopperPickaxe")).is_true()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(pipe_spatial_before + 4)
	assert_str(str(world.Wiring.GetDeviceTypeAt(pipe_cell))).is_equal("")
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("WirePipe")).override_failure_message(
		"JunctionBox alias must drop registered WirePipe item 3616").is_equal(1)

	# Hammer on an Actuator-shared solid voxel pounds the underlying block shape
	# instead of being swallowed by the mechanism cell; actuator stays attached.
	var actuated_cell := origin + Vector3i(-4, 0, 0)
	_place(tool, world, actuated_cell, "Stone")
	assert_bool(world.Wiring.AddDeviceColored(actuated_cell, "Actuator", 0)).is_true()
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(actuated_cell, "WoodenHammer")).override_failure_message(
		"hammer must pound the solid block under an Actuator").is_true()
	assert_int(int(world.GetVoxelShape(actuated_cell))).is_equal(1)
	assert_str(str(world.Wiring.GetDeviceTypeAt(actuated_cell))).is_equal("Actuator")
	# Non-actuator mechanisms in air are not hammer targets.
	var air_switch := origin + Vector3i(-6, 4, 0)
	assert_bool(world.Wiring.AddDeviceColored(air_switch, "Switch", 0)).is_true()
	assert_bool(player.HitVoxelWithTool(air_switch, "WoodenHammer")).is_false()
	assert_str(str(world.Wiring.GetDeviceTypeAt(air_switch))).is_equal("Switch")

	tool = null
	await Helper.dispose_world(self, world)

func test_cracked_brick_cascade_and_lihzahrd_altar_gate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-10, 16, 4)
	_clear_box(tool, origin, 12, -3, 5, 4)

	# 1. Cracked dungeon brick cascade: deterministic roll 0 breaks all chained face neighbors
	#    (tile 481..483), while roll 1 preserves them.
	var cluster := origin
	var bricks := [
		cluster, cluster + Vector3i.RIGHT, cluster + Vector3i.LEFT,
		cluster + Vector3i.UP, cluster + Vector3i.BACK,
		cluster + Vector3i.RIGHT + Vector3i.UP,
	]
	for i in range(bricks.size()):
		_place(tool, world, bricks[i], "CrackedBlueBrick" if i % 2 == 0 else "CrackedGreenBrick")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	player.CrackedBrickCascadeRollOverrideForTest = 0
	# NoFail tile 481: pick 210 deals 310 -> breaks immediately.
	assert_bool(player.HitVoxelWithTool(cluster, "Picksaw")).is_true()
	var remaining := 0
	for cell in bricks:
		if _id_at(world, tool, cell) != "Air":
			remaining += 1
	assert_int(remaining).override_failure_message(
		"roll 0 cracked-brick cascade must collapse the connected cluster").is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("CrackedBlueBrick"))).override_failure_message(
		"only the directly mined cracked brick drops its item (cascade neighbors noItem)").is_equal(1)
	assert_int(int(player.CountInventoryItem("CrackedGreenBrick"))).is_equal(0)

	var pair_a := origin + Vector3i(0, 2, 0)
	var pair_b := pair_a + Vector3i.RIGHT
	_place(tool, world, pair_a, "CrackedPinkBrick")
	_place(tool, world, pair_b, "CrackedPinkBrick")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	player.CrackedBrickCascadeRollOverrideForTest = 1
	assert_bool(player.HitVoxelWithTool(pair_a, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, pair_b)).override_failure_message(
		"roll 1 must save adjacent cracked brick").is_equal("CrackedPinkBrick")
	player.CrackedBrickCascadeRollOverrideForTest = -1

	# 2. ClayBlock/BoneBlock through Blocks static OS? already covered in runtime first test.

	# 3. LihzahrdAltar placed furniture: pick power 35 fails gate; Picksaw 210 removes and
	#    drops LihzahrdAltar item.
	var altar_floor := origin + Vector3i(2, 4, 2)
	for dx in range(-1, 2):
		_place(tool, world, altar_floor + Vector3i(dx, -1, 0), "Stone")
	for dx in range(-1, 2):
		for dy in range(0, 2):
			_place(tool, world, altar_floor + Vector3i(dx, dy, 0), "Air")
	var altar_cell := altar_floor
	player.ClearMainInventory()
	player.GiveItem("LihzahrdAltar", 1)
	assert_bool(player.SelectItemById("LihzahrdAltar")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(altar_cell)).override_failure_message(
		"LihzahrdAltar should be placeable as 3x2 furniture").is_true()
	var altar_node: Node = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "LihzahrdAltar" and node.VoxelPos == altar_cell:
			altar_node = node
			break
	assert_object(altar_node).override_failure_message("placed LihzahrdAltar furniture missing").is_not_null()
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	assert_bool(player.SelectItemById("CopperPickaxe")).is_true()
	assert_bool(player.HitVoxelWithTool(altar_cell, "CopperPickaxe")).override_failure_message(
		"CopperPickaxe 35 must not satisfy LihzahrdAltar tile 237 210 pick gate").is_false()
	assert_bool(is_instance_valid(altar_node) and not altar_node.is_queued_for_deletion()).is_true()
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	var drops_before := get_tree().get_nodes_in_group("dropped_item").size()
	assert_bool(player.HitVoxelWithTool(altar_cell, "Picksaw")).override_failure_message(
		"Picksaw 210 should mine LihzahrdAltar").is_true()
	assert_bool(is_instance_valid(altar_node) and altar_node.is_queued_for_deletion()).is_true()
	var drops := get_tree().get_nodes_in_group("dropped_item").slice(drops_before)
	var found_altar := false
	for drop in drops:
		if is_instance_valid(drop) and str(drop.ItemId) == "LihzahrdAltar":
			found_altar = true
	assert_bool(found_altar).override_failure_message(
		"mining placed LihzahrdAltar should spawn LihzahrdAltar drop").is_true()
	player.CollectAllWorldDropsForTest()

	# 4. LihzahrdAltar PlacedStation (Jungle Temple station) also enforces the 210 pick
	#    gate and returns the altar item on local/host removal.
	var station_cell := origin + Vector3i(6, 4, 2)
	var station: Node = player.AddLihzahrdAltarStationForTest(station_cell)
	await get_tree().process_frame
	assert_object(station).is_not_null()
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	assert_bool(player.SelectItemById("CopperPickaxe")).is_true()
	assert_bool(player.HitVoxelWithTool(station_cell, "CopperPickaxe")).override_failure_message(
		"CopperPickaxe 35 must not satisfy LihzahrdAltar station 210 pick gate").is_false()
	assert_bool(is_instance_valid(station) and not station.is_queued_for_deletion()).is_true()
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(station_cell, "Picksaw")).override_failure_message(
		"Picksaw 210 should mine LihzahrdAltar station").is_true()
	assert_bool(is_instance_valid(station) and station.is_queued_for_deletion()).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("LihzahrdAltar"))).override_failure_message(
		"mining LihzahrdAltar station should grant LihzahrdAltar item").is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)


func test_worldgen_can_kill_tile_support_guards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 6)
	_clear_box(tool, origin, 14, -3, 6, 4)

	# 1. Tree trunk directly above blocks pickaxe mining of a different block below.
	var ground := origin
	_place(tool, world, ground, "Stone")
	_place(tool, world, ground + Vector3i.UP, "Trunk")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(ground, "Picksaw")).override_failure_message(
		"WorldGen.CanKillTile must block mining under an active tree trunk").is_false()
	assert_str(_id_at(world, tool, ground)).is_equal("Stone")
	assert_int(int(world.MiningSystem.GetBlockDamage(ground))).is_equal(0)
	_place(tool, world, ground + Vector3i.UP, "Air")
	assert_bool(player.HitVoxelWithTool(ground, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, ground)).is_equal("Air")

	# 2. Cactus above blocks a different block; two cacti of the same tile type do not block axes.
	var cactus_ground := origin + Vector3i(2, 0, 0)
	_place(tool, world, cactus_ground, "Stone")
	_place(tool, world, cactus_ground + Vector3i.UP, "CactusBlock")
	assert_bool(player.HitVoxelWithTool(cactus_ground, "Picksaw")).is_false()
	tool.set_voxel(cactus_ground + Vector3i.UP, 0)
	assert_bool(player.HitVoxelWithTool(cactus_ground, "Picksaw")).is_true()

	var cactus_low := origin + Vector3i(4, 0, 0)
	_place(tool, world, cactus_low, "CactusBlock")
	_place(tool, world, cactus_low + Vector3i.UP, "CactusBlock")
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()
	for _i in range(3):
		assert_bool(player.HitVoxelWithTool(cactus_low, "CopperAxe")).is_false()
	assert_bool(player.HitVoxelWithTool(cactus_low, "CopperAxe")).override_failure_message(
		"same-type cactus above must not block axe damage").is_true()
	assert_str(_id_at(world, tool, cactus_low)).is_equal("Air")

	# 3. Inactive tile above still keeps active() semantics for WorldGen.CanKillTile.
	# Tree trunks cannot be actuator-deactivated (non-solid tile 5), so seed the
	# inactive state through the snapshot restore path.
	var inactive_ground := origin + Vector3i(6, 0, 0)
	var inactive_trunk := inactive_ground + Vector3i.UP
	_place(tool, world, inactive_ground, "Stone")
	var trunk_model: int = world.GetBlockModel("Trunk")
	world.Wiring.RestoreInactiveBlock(inactive_trunk, trunk_model)
	assert_bool(world.Wiring.IsCellInactive(inactive_trunk)).is_true()
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(inactive_ground, "Picksaw")).override_failure_message(
		"inactive tree trunk above must still block CanKillTile").is_false()
	assert_str(_id_at(world, tool, inactive_ground)).is_equal("Stone")
	world.Wiring.ClearInactiveBlock(inactive_trunk)
	assert_bool(world.Wiring.IsCellInactive(inactive_trunk)).is_false()
	assert_bool(player.HitVoxelWithTool(inactive_ground, "Picksaw")).is_true()

	# 4. Tile 72 GlowingMushroomBlock above blocks a different block below.
	var mushroom_ground := origin + Vector3i(8, 0, 0)
	_place(tool, world, mushroom_ground, "Stone")
	_place(tool, world, mushroom_ground + Vector3i.UP, "GlowingMushroomBlock")
	assert_bool(player.HitVoxelWithTool(mushroom_ground, "Picksaw")).is_false()
	tool.set_voxel(mushroom_ground + Vector3i.UP, 0)
	assert_bool(player.HitVoxelWithTool(mushroom_ground, "Picksaw")).is_true()

	# 5. HatRack (tile 475) is not a CanKillTile support blocker, unlike DeActive's
	#    PreventsActuationUnder list, so its supporting floor remains minable.
	var hat_anchor := origin + Vector3i(10, 3, 0)
	for dx in range(-1, 2):
		_place(tool, world, hat_anchor + Vector3i(dx, -1, 0), "Stone")
		for dy in range(0, 4):
			tool.set_voxel(hat_anchor + Vector3i(dx, dy, 0), 0)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("HatRack", 1)
	assert_bool(player.SelectItemById("HatRack")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(hat_anchor)).override_failure_message(
		"HatRack should place on its floor").is_true()
	await get_tree().process_frame
	var hat_floor := hat_anchor + Vector3i.RIGHT + Vector3i.DOWN
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(hat_floor, "Picksaw")).override_failure_message(
		"vanilla CanKillTile allows mining floor below HatRack tile 475").is_true()

	# 6. Placed DemonAltar station (tile 26) blocks mining across its 3x2 footprint.
	var altar_anchor := origin + Vector3i(6, 4, 2)
	var altar_blocks: Array = []
	for dx in range(-1, 2):
		var floor_cell := altar_anchor + Vector3i(dx, -1, 0)
		tool.set_voxel(floor_cell, int(world.GetBlockModel("Stone")))
		altar_blocks.append(floor_cell)
		for dy in range(0, 2):
			tool.set_voxel(altar_anchor + Vector3i(dx, dy, 0), 0)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("DemonAltar", 1)
	assert_bool(player.SelectItemById("DemonAltar")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(altar_anchor)).override_failure_message(
		"DemonAltar should place as 3x2 station").is_true()
	await get_tree().process_frame
	var altar_var: Node = null
	for node in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and str(node.StationId) == "DemonAltar" and node.VoxelPos == altar_anchor:
			altar_var = node
			break
	assert_object(altar_var).is_not_null()
	var altar_offset_floor := altar_anchor + Vector3i.RIGHT + Vector3i.DOWN
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(altar_offset_floor, "Picksaw")).override_failure_message(
		"DemonAltar tile 26 footprint above must block mining floor").is_false()
	assert_str(_id_at(world, tool, altar_offset_floor)).is_equal("Stone")
	if altar_var != null:
		altar_var.queue_free()
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(altar_offset_floor, "Picksaw")).override_failure_message(
		"removing DemonAltar should allow mining its floor").is_true()

	tool = null
	await Helper.dispose_world(self, world)


func test_wiring_device_cankill_support_and_teleporter_containers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-10, 16, 8)
	_clear_box(tool, origin, 12, -3, 6, 4)
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()

	# 1. Generic CanKillTile above-support check applies to wiring mechanism cells:
	#    an active tree trunk directly above a teleporter blocks pickaxe damage.
	var pad_a := origin
	assert_bool(world.Wiring.AddDeviceColored(pad_a, "Teleporter", 0)).is_true()
	_place(tool, world, pad_a + Vector3i.UP, "Trunk")
	assert_bool(player.HitVoxelWithTool(pad_a, "Picksaw")).override_failure_message(
		"tree trunk above teleporter must block CanKillTile damage").is_false()
	assert_str(str(world.Wiring.GetDeviceTypeAt(pad_a))).is_equal("Teleporter")
	tool.set_voxel(pad_a + Vector3i.UP, 0)
	assert_bool(player.HitVoxelWithTool(pad_a, "Picksaw")).override_failure_message(
		"teleporter should break after support blocker is removed").is_true()
	assert_str(str(world.Wiring.GetDeviceTypeAt(pad_a))).is_equal("")
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Teleporter"))).is_equal(1)

	# 2. Tile 235 teleporter scans all 3 columns above for containers/removal blockers;
	#    a chest above the offset column (not directly above the device cell) blocks it.
	var pad_b := origin + Vector3i(6, 0, 0)
	assert_bool(world.Wiring.AddDeviceColored(pad_b, "Teleporter", 0)).is_true()
	var chest_origin := pad_b + Vector3i(1, 1, 0)
	for dx in range(1, 3):
		for dz in range(0, 2):
			tool.set_voxel(pad_b + Vector3i(dx, 0, dz), int(world.GetBlockModel("Stone")))
			tool.set_voxel(pad_b + Vector3i(dx, 1, dz), 0)
			tool.set_voxel(pad_b + Vector3i(dx, 2, dz), 0)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("Chest", 1)
	assert_bool(player.SelectItemById("Chest")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(chest_origin)).override_failure_message(
		"test chest should place above teleporter offset column").is_true()
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(pad_b, "Picksaw")).override_failure_message(
		"tile 235 3-wide container-above scan must block teleporter mining").is_false()
	assert_str(str(world.Wiring.GetDeviceTypeAt(pad_b))).is_equal("Teleporter")
	var chest_node: Node = null
	for node in get_tree().get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and node.VoxelPos == chest_origin:
			chest_node = node
			break
	assert_object(chest_node).is_not_null()
	if chest_node != null:
		chest_node.queue_free()
	await get_tree().process_frame
	assert_bool(player.HitVoxelWithTool(pad_b, "Picksaw")).override_failure_message(
		"removing offset container should allow teleporter mining").is_true()
	assert_str(str(world.Wiring.GetDeviceTypeAt(pad_b))).is_equal("")

	tool = null
	await Helper.dispose_world(self, world)


func test_boulder_check_boulder_chest_blocks_removal_with_above_support() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 10)
	_clear_box(tool, origin, 12, -3, 6, 4)
	var boulder := origin
	for dx in range(0, 2):
		_place(tool, world, boulder + Vector3i(dx, -1, 0), "Stone")
		_place(tool, world, boulder + Vector3i(dx, 0, 0), "Air")
		_place(tool, world, boulder + Vector3i(dx, 1, 0), "Air")
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("Boulder", 1)
	assert_bool(player.SelectItemById("Boulder")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(boulder)).override_failure_message(
		"Boulder should place on its 2x2 support floor").is_true()
	await get_tree().process_frame
	var boulder_node: Node = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Boulder" and node.VoxelPos == boulder:
			boulder_node = node
			break
	assert_object(boulder_node).is_not_null()
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()

	# Both top columns above the 2x2 boulder are scanned by CheckBoulderChest.
	var above_left := boulder + Vector3i(0, 2, 0)
	var above_right := boulder + Vector3i(1, 2, 0)
	_place(tool, world, above_right, "Trunk")
	assert_bool(player.HitVoxelWithTool(boulder, "Picksaw")).override_failure_message(
		"trunk above right boulder column must block CheckBoulderChest").is_false()
	assert_bool(is_instance_valid(boulder_node) and not boulder_node.is_queued_for_deletion()).is_true()
	tool.set_voxel(above_right, 0)
	_place(tool, world, above_left, "Trunk")
	assert_bool(player.HitVoxelWithTool(boulder, "Picksaw")).override_failure_message(
		"trunk above left boulder column must block CheckBoulderChest").is_false()
	assert_bool(is_instance_valid(boulder_node) and not boulder_node.is_queued_for_deletion()).is_true()
	tool.set_voxel(above_left, 0)
	var drops_before := get_tree().get_nodes_in_group("dropped_item").size()
	assert_bool(player.HitVoxelWithTool(boulder, "Picksaw")).override_failure_message(
		"boulder should break after removal blockers above are cleared").is_true()
	assert_bool(is_instance_valid(boulder_node) and boulder_node.is_queued_for_deletion()).is_true()
	var found_boulder := false
	for drop in get_tree().get_nodes_in_group("dropped_item").slice(drops_before):
		if is_instance_valid(drop) and str(drop.ItemId) == "Boulder":
			found_boulder = true
	assert_bool(found_boulder).override_failure_message(
		"broken boulder must not drop a Boulder item (vanilla drops no item; Projectile 99 spawns)").is_false()

	tool = null
	await Helper.dispose_world(self, world)


func test_locked_door_cankill_wire_use_and_temple_key_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 10)
	_clear_box(tool, origin, 12, -3, 6, 4)
	var door_anchor := origin
	for x in range(0, 2):
		_place(tool, world, door_anchor + Vector3i(x, -1, 0), "Stone")
		_place(tool, world, door_anchor + Vector3i(x, 3, 0), "Stone")
		for y in range(0, 3):
			_place(tool, world, door_anchor + Vector3i(x, y, 0), "Air")
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("LihzahrdDoor", 1)
	assert_bool(player.SelectItemById("LihzahrdDoor")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(door_anchor)).override_failure_message(
		"LihzahrdDoor should place between floor and ceiling").is_true()
	await get_tree().process_frame
	var door: Node = null
	for node in get_tree().get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and node.VoxelPos == door_anchor and str(node.FurnitureId) == "LihzahrdDoor":
			door = node
			break
	assert_object(door).is_not_null()
	var lock_visual = door.get_node_or_null("DoorHinge/DoorLockVisual") as Node3D
	assert_object(lock_visual).override_failure_message(
		"door must build a 3D lock visual under its hinge").is_not_null()
	assert_bool(lock_visual.visible).override_failure_message(
		"unlocked door lock visual must start hidden").is_false()
	assert_object(lock_visual.get_node_or_null("LockPlateFront")).is_not_null()
	assert_object(lock_visual.get_node_or_null("LockKeyholeSlotFront")).is_not_null()
	assert_object(lock_visual.get_node_or_null("LockPlateBack")).is_not_null()
	assert_object(lock_visual.get_node_or_null("LockKeyholeRoundBack")).is_not_null()
	# Open once before locking: locking must force the door closed again.
	assert_bool(door.UseDoor(world)).is_true()
	assert_bool(bool(door.IsOpen)).is_true()
	door.ApplyDoorLocked(true)
	assert_bool(bool(door.IsDoorLocked)).is_true()
	assert_bool(lock_visual.visible).override_failure_message(
		"locked door must show its lock plate and keyhole").is_true()
	assert_bool(bool(door.IsOpen)).is_false()

	# Locked door cannot be opened by use, wire, or mined with any pickaxe.
	player.ClearMainInventory()
	assert_bool(door.UseDoor(world)).override_failure_message(
		"locked door without TempleKey must not open").is_false()
	assert_bool(bool(door.IsDoorLocked)).is_true()
	assert_bool(door.WireTriggerDoor(world)).override_failure_message(
		"wire pulse must not open locked door").is_false()
	assert_bool(bool(door.IsOpen)).is_false()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(door_anchor, "Picksaw")).override_failure_message(
		"locked door tile 10 must fail WorldGen.CanKillTile").is_false()
	assert_bool(is_instance_valid(door) and not door.is_queued_for_deletion()).is_true()
	# Save state and assert IsDoorLocked persists.
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("\"IsDoorLocked\":true")).override_failure_message(
		"saved world_state.json missing IsDoorLocked=true").is_true()
	door = null
	tool = null
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	world = reloaded[0]
	player = reloaded[1]
	await get_tree().process_frame
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and node.VoxelPos == door_anchor and str(node.FurnitureId) == "LihzahrdDoor":
			door = node
			break
	assert_object(door).override_failure_message("reloaded locked door missing").is_not_null()
	assert_bool(bool(door.IsDoorLocked)).override_failure_message(
		"locked state should restore from save").is_true()
	lock_visual = door.get_node_or_null("DoorHinge/DoorLockVisual") as Node3D
	assert_object(lock_visual).is_not_null()
	assert_bool(lock_visual.visible).override_failure_message(
		"reloaded locked door must show its lock visual").is_true()
	# Temple Key unlocks and is consumed.
	player.ClearMainInventory()
	player.GiveItem("TempleKey", 1)
	assert_bool(door.UseDoor(world)).override_failure_message(
		"TempleKey should unlock a locked door").is_true()
	assert_str(str(world.SoundManagerNode.LastSpatialSound)).is_equal("Unlock")
	assert_bool(bool(door.IsDoorLocked)).is_false()
	assert_bool(lock_visual.visible).override_failure_message(
		"unlocking a door must hide its lock visual").is_false()
	assert_int(player.CountInventoryItem("TempleKey")).is_equal(0)
	# Once unlocked, tile 10 CanKillTile allows mining and drops the door.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	var drops_before := get_tree().get_nodes_in_group("dropped_item").size()
	assert_bool(player.HitVoxelWithTool(door_anchor, "Picksaw")).override_failure_message(
		"unlocked door should be mineable").is_true()
	assert_bool(is_instance_valid(door) and door.is_queued_for_deletion()).is_true()
	var found_door := false
	for drop in get_tree().get_nodes_in_group("dropped_item").slice(drops_before):
		if is_instance_valid(drop) and str(drop.ItemId) == "LihzahrdDoor":
			found_door = true
	assert_bool(found_door).is_true()
	await Helper.dispose_world(self, world)


func test_storage_chest_support_break_from_bomb_drops_contents() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 10)
	_clear_box(tool, origin, 12, -3, 6, 4)
	var anchor := origin
	for x in range(0, 2):
		for z in range(0, 2):
			_place(tool, world, anchor + Vector3i(x, -1, z), "Stone")
			_place(tool, world, anchor + Vector3i(x, 0, z), "Air")
			_place(tool, world, anchor + Vector3i(x, 1, z), "Air")
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("Chest", 1)
	assert_bool(player.SelectItemById("Chest")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(
		"storage chest should place on its 2x2 support floor").is_true()
	await get_tree().process_frame
	var chest = get_tree().get_nodes_in_group("storage_chests").back()
	assert_object(chest).is_not_null()
	assert_bool(chest.VoxelPos == anchor).is_true()
	assert_int(int(chest.AddItem("Torch", 3, 0))).is_equal(0)
	assert_int(int(chest.AddItem("CopperPickaxe", 1, 1))).is_equal(0)
	var support_cell := anchor + Vector3i(0, -1, 0)
	var target_world: Vector3 = world.Terrain.to_global(Vector3(support_cell) + Vector3.ONE * 0.5)
	var camera: Camera3D = player.get_node("FollowPlayer") as Camera3D
	assert_object(camera).is_not_null()
	camera.global_position = target_world + Vector3(0.0, 1.2, 3.0)
	camera.look_at(target_world, Vector3.UP)
	player.ClearMainInventory()
	player.GiveItem("Bomb", 1)
	assert_bool(player.SelectItemById("Bomb")).is_true()
	var drops_before := get_tree().get_nodes_in_group("dropped_item").size()
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, support_cell)).override_failure_message(
		"bomb should remove the support floor under the chest").is_equal("Air")
	assert_bool(is_instance_valid(chest) and chest.is_queued_for_deletion()).override_failure_message(
		"storage chest should break when any supporting floor cell is destroyed").is_true()
	var found_chest_drop := false
	var found_content_drop := false
	var prefixed_drop = null
	for drop in get_tree().get_nodes_in_group("dropped_item").slice(drops_before):
		if not is_instance_valid(drop):
			continue
		if str(drop.ItemId) == "Chest":
			found_chest_drop = true
		if str(drop.ItemId) == "Torch" and int(drop.Amount) == 3:
			found_content_drop = true
		if str(drop.ItemId) == "CopperPickaxe":
			prefixed_drop = drop
			assert_int(int(drop.PrefixId)).override_failure_message(
				"support-broken chest contents must preserve Item Prefix").is_equal(1)
	assert_bool(found_chest_drop).override_failure_message(
		"support-broken storage chest should drop Chest item").is_true()
	assert_bool(found_content_drop).override_failure_message(
		"support-broken storage chest should drop its stored contents").is_true()
	assert_object(prefixed_drop).override_failure_message(
		"support-broken chest prefixed content drop missing").is_not_null()
	if prefixed_drop != null:
		prefixed_drop.PickupForTest()
		assert_int(player.CountInventoryItem("CopperPickaxe")).is_equal(1)
		assert_int(int(player.GetInventoryItemPrefix("CopperPickaxe"))).override_failure_message(
			"picked-up support drop must retain Item Prefix").is_equal(1)
	tool = null
	await Helper.dispose_world(self, world)


func test_tree_branch_and_cactus_arm_frame_aliases_allow_cankill() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 12)
	_clear_box(tool, origin, 12, -3, 6, 4)
	var trunk_model := int(world.GetBlockModel("Trunk"))
	var branch_model := int(world.GetBlockFrameVariantModel("Trunk", 1))
	var cactus_model := int(world.GetBlockModel("CactusBlock"))
	var arm_model := int(world.GetBlockFrameVariantModel("CactusBlock", 2))
	assert_int(branch_model).override_failure_message(
		"TreeBranchOrRoot frame alias model missing").is_greater(0)
	assert_int(branch_model).is_not_equal(trunk_model)
	assert_int(int(world.GetBlockFrameKind(branch_model))).is_equal(1)
	assert_int(int(world.GetBlockFrameKind(trunk_model))).is_equal(0)
	assert_int(arm_model).override_failure_message("CactusArm frame alias model missing").is_greater(0)
	assert_int(arm_model).is_not_equal(cactus_model)
	assert_int(int(world.GetBlockFrameKind(arm_model))).is_equal(2)
	assert_int(int(world.GetBlockFrameKind(cactus_model))).is_equal(0)
	var branch_pos_x := int(world.GetBlockFrameVariantModel("Trunk", 3))
	var root_pos_x := int(world.GetBlockFrameVariantModel("Trunk", 7))
	var arm_pos_x := int(world.GetBlockFrameVariantModel("CactusBlock", 11))
	assert_int(branch_pos_x).override_failure_message(
		"directional TreeBranchPosX alias missing").is_greater(0)
	assert_int(root_pos_x).override_failure_message(
		"directional TreeRootPosX alias missing").is_greater(0)
	assert_int(arm_pos_x).override_failure_message(
		"directional CactusArmPosX alias missing").is_greater(0)
	assert_int(int(world.GetBlockFrameKind(branch_pos_x))).is_equal(3)
	assert_int(int(world.GetBlockFrameKind(root_pos_x))).is_equal(7)
	assert_int(int(world.GetBlockFrameKind(arm_pos_x))).is_equal(11)

	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	# Branch/root tree frame above a different block must NOT block CanKillTile.
	var branch_ground := origin
	_place(tool, world, branch_ground, "Stone")
	tool.set_voxel(branch_ground + Vector3i.UP, branch_model)
	assert_bool(player.HitVoxelWithTool(branch_ground, "Picksaw")).override_failure_message(
		"tree branch/root frame above must allow mining target below").is_true()
	assert_str(_id_at(world, tool, branch_ground)).is_equal("Air")
	assert_str(_id_at(world, tool, branch_ground + Vector3i.UP)).override_failure_message(
		"branch frame alias should still map to Trunk block ID").is_equal("Trunk")
	# Normal vertical trunk frame still blocks.
	var trunk_ground := origin + Vector3i(2, 0, 0)
	_place(tool, world, trunk_ground, "Stone")
	tool.set_voxel(trunk_ground + Vector3i.UP, trunk_model)
	assert_bool(player.HitVoxelWithTool(trunk_ground, "Picksaw")).override_failure_message(
		"normal tree trunk frame must still block CanKillTile").is_false()
	assert_str(_id_at(world, tool, trunk_ground)).is_equal("Stone")

	# DeActive also uses the frame exception: branch above allows actuation.
	var branch_above := origin + Vector3i(0, 0, 2)
	_place(tool, world, branch_above, "Stone")
	tool.set_voxel(branch_above + Vector3i.UP, branch_model)
	assert_bool(world.Wiring.AddDeviceColored(branch_above, "Actuator", 0)).is_true()
	world.Wiring.ActuateNear(branch_above, 0)
	assert_bool(world.Wiring.IsCellInactive(branch_above)).override_failure_message(
		"branch frame above must not prevent DeActive").is_true()

	# Cactus arm frame above a different block allows CanKillTile.
	var arm_ground := origin + Vector3i(4, 0, 0)
	_place(tool, world, arm_ground, "Stone")
	tool.set_voxel(arm_ground + Vector3i.UP, arm_model)
	assert_str(_id_at(world, tool, arm_ground + Vector3i.UP)).override_failure_message(
		"cactus arm alias should map to CactusBlock block ID").is_equal("CactusBlock")
	assert_bool(player.HitVoxelWithTool(arm_ground, "Picksaw")).override_failure_message(
		"cactus arm frame above must allow mining target below").is_true()
	assert_str(_id_at(world, tool, arm_ground)).is_equal("Air")
	# Normal central cactus column still blocks.
	var cactus_ground := origin + Vector3i(6, 0, 0)
	_place(tool, world, cactus_ground, "Stone")
	tool.set_voxel(cactus_ground + Vector3i.UP, cactus_model)
	assert_bool(player.HitVoxelWithTool(cactus_ground, "Picksaw")).override_failure_message(
		"normal cactus stalk frame must still block CanKillTile").is_false()
	assert_str(_id_at(world, tool, cactus_ground)).is_equal("Stone")

	# Directional branch aliases remain non-blocking; directional root aliases stay blocking.
	var dir_branch_ground := origin + Vector3i(8, 0, 0)
	_place(tool, world, dir_branch_ground, "Stone")
	tool.set_voxel(dir_branch_ground + Vector3i.UP, branch_pos_x)
	assert_str(_id_at(world, tool, dir_branch_ground + Vector3i.UP)).is_equal("Trunk")
	assert_bool(player.HitVoxelWithTool(dir_branch_ground, "Picksaw")).override_failure_message(
		"directional tree branch alias must allow CanKillTile below").is_true()
	assert_str(_id_at(world, tool, dir_branch_ground)).is_equal("Air")
	var dir_root_ground := origin + Vector3i(10, 0, 0)
	_place(tool, world, dir_root_ground, "Stone")
	tool.set_voxel(dir_root_ground + Vector3i.UP, root_pos_x)
	assert_str(_id_at(world, tool, dir_root_ground + Vector3i.UP)).is_equal("Trunk")
	assert_bool(player.HitVoxelWithTool(dir_root_ground, "Picksaw")).override_failure_message(
		"directional tree root alias must still block CanKillTile below").is_false()
	assert_str(_id_at(world, tool, dir_root_ground)).is_equal("Stone")
	assert_bool(world.Wiring.AddDeviceColored(dir_root_ground, "Actuator", 0)).is_true()
	world.Wiring.ActuateNear(dir_root_ground, 0)
	assert_bool(world.Wiring.IsCellInactive(dir_root_ground)).override_failure_message(
		"directional tree root alias must block DeActive").is_false()
	var dir_arm_ground := origin + Vector3i(0, 0, 3)
	_place(tool, world, dir_arm_ground, "Stone")
	tool.set_voxel(dir_arm_ground + Vector3i.UP, arm_pos_x)
	assert_str(_id_at(world, tool, dir_arm_ground + Vector3i.UP)).is_equal("CactusBlock")
	assert_bool(player.HitVoxelWithTool(dir_arm_ground, "Picksaw")).override_failure_message(
		"directional cactus arm alias must allow CanKillTile below").is_true()

	tool = null
	await Helper.dispose_world(self, world)


func test_generated_tree_branches_use_nonblocking_frame_alias() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var alias_models := []
	for trunk_id in ["Trunk", "BorealTrunk", "MahoganyTrunk", "EbonwoodTrunk", "ShadewoodTrunk"]:
		for frame_kind in [3, 4, 5, 6]:
			var alias_model := int(world.GetBlockFrameVariantModel(trunk_id, frame_kind))
			if alias_model > 0:
				alias_models.append(alias_model)
				assert_int(int(world.GetBlockFrameKind(alias_model))).is_equal(frame_kind)
	var surface_y := int(progress.GetSurfaceHeightAt(64, 64))
	var origin := Vector3i(32, surface_y - 28, 32)
	var gen_size := Vector3i(64, 48, 64)
	var buf := VoxelBuffer.new()
	buf.create(gen_size.x, gen_size.y, gen_size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var alias_count := 0
	for z in gen_size.z:
		for x in gen_size.x:
			for y in gen_size.y:
				if alias_models.has(int(buf.get_voxel(x, y, z, 0))):
					alias_count += 1
	assert_int(alias_count).override_failure_message(
		"generated trees must emit non-blocking branch frame alias models (found %d)" % alias_count).is_greater(0)
	await Helper.dispose_world(self, world)


func test_palm_trunk_base_and_upper_frames_match_vanilla_cankill() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 4)
	_clear_box(tool, origin, 12, -3, 6, 4)
	var palm_model := int(world.GetBlockModel("PalmTrunk"))
	var palm_upper := int(world.GetBlockFrameVariantModel("PalmTrunk", 1))
	assert_int(palm_model).is_greater(0)
	assert_int(palm_upper).override_failure_message(
		"PalmTrunk non-blocking upper frame alias missing").is_greater(0)
	assert_int(palm_upper).is_not_equal(palm_model)
	assert_int(int(world.GetBlockFrameKind(palm_upper))).is_equal(1)
	assert_int(int(world.GetBlockFrameKind(palm_model))).is_equal(0)

	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	# TileID 323 frameX 66 base / frameX 220 curved blocking frame blocks below.
	var base_ground := origin
	_place(tool, world, base_ground, "Stone")
	tool.set_voxel(base_ground + Vector3i.UP, palm_model)
	assert_bool(player.HitVoxelWithTool(base_ground, "Picksaw")).override_failure_message(
		"palm trunk base blocking frame must fail CanKillTile").is_false()
	assert_str(_id_at(world, tool, base_ground)).is_equal("Stone")
	# Non-blocking upper palm frame allows breaking a different block below.
	var upper_ground := origin + Vector3i(2, 0, 0)
	_place(tool, world, upper_ground, "Stone")
	tool.set_voxel(upper_ground + Vector3i.UP, palm_upper)
	assert_bool(player.HitVoxelWithTool(upper_ground, "Picksaw")).override_failure_message(
		"palm upper frame must allow CanKillTile below").is_true()
	assert_str(_id_at(world, tool, upper_ground)).is_equal("Air")

	# DeActive mirrors the same base-vs-upper frame split.
	var base_actuator := origin + Vector3i(0, 0, 2)
	_place(tool, world, base_actuator, "Stone")
	tool.set_voxel(base_actuator + Vector3i.UP, palm_model)
	assert_bool(world.Wiring.AddDeviceColored(base_actuator, "Actuator", 0)).is_true()
	world.Wiring.ActuateNear(base_actuator, 0)
	assert_bool(world.Wiring.IsCellInactive(base_actuator)).override_failure_message(
		"palm base blocking frame must block DeActive").is_false()
	var upper_actuator := origin + Vector3i(2, 0, 2)
	_place(tool, world, upper_actuator, "Stone")
	tool.set_voxel(upper_actuator + Vector3i.UP, palm_upper)
	assert_bool(world.Wiring.AddDeviceColored(upper_actuator, "Actuator", 0)).is_true()
	world.Wiring.ActuateNear(upper_actuator, 0)
	assert_bool(world.Wiring.IsCellInactive(upper_actuator)).override_failure_message(
		"palm upper frame must allow DeActive").is_true()

	# Natural ocean-beach palm generation uses the blocking base and upper alias.
	var progress = world.get_node("WorldProgress")
	var ocean_start := int(progress.OceanStartX)
	var beach_x := ocean_start + 8
	var surface_y := int(progress.GetSurfaceHeightAt(beach_x, 0))
	var gen_origin := Vector3i(ocean_start - 4, surface_y - 8, -32)
	var gen_size := Vector3i(32, 40, 64)
	var buf := VoxelBuffer.new()
	buf.create(gen_size.x, gen_size.y, gen_size.z)
	world.Terrain.generator.generate_block(buf, gen_origin, 0)
	var base_count := 0
	var upper_count := 0
	for z in gen_size.z:
		for x in gen_size.x:
			for y in gen_size.y:
				var model := int(buf.get_voxel(x, y, z, 0))
				if model == palm_model:
					base_count += 1
				elif model == palm_upper:
					upper_count += 1
	assert_int(base_count).override_failure_message(
		"generated beach palms must have blocking base PalmTrunk models (found %d)" % base_count).is_greater(0)
	assert_int(upper_count).override_failure_message(
		"generated beach palms must emit non-blocking upper PalmTrunk frame aliases (found %d)" % upper_count).is_greater(0)

	tool = null
	await Helper.dispose_world(self, world)


func test_tree_species_vanilla_tile_ids_gate_axe_cankill() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 4)
	_clear_box(tool, origin, 12, -3, 6, 4)
	var mining = world.MiningSystem
	var palm_base := int(world.GetBlockModel("PalmTrunk"))
	var palm_upper := int(world.GetBlockFrameVariantModel("PalmTrunk", 1))
	var boreal := int(world.GetBlockModel("BorealTrunk"))
	var gem_trunk := int(world.GetBlockModel("TopazGemTreeTrunk"))
	var ash_trunk := int(world.GetBlockModel("AshTrunk"))
	var normal := int(world.GetBlockModel("Trunk"))
	assert_int(palm_upper).is_greater(0)
	assert_int(boreal).is_greater(0)
	assert_int(gem_trunk).is_greater(0)
	assert_int(ash_trunk).is_greater(0)
	assert_int(normal).is_greater(0)

	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()

	# Normal tree (tile 5) under palm base (tile 323) is a different vanilla tile -> blocked.
	var c1 := origin
	_place(tool, world, c1, "Trunk")
	tool.set_voxel(c1 + Vector3i.UP, palm_base)
	assert_bool(player.HitVoxelWithTool(c1, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(c1))).override_failure_message(
		"tile 323 base above tile 5 trunk must block axe damage").is_equal(0)
	# Palm upper frame alias is non-blocking -> same different tile still allowed.
	var c2 := origin + Vector3i(2, 0, 0)
	_place(tool, world, c2, "Trunk")
	tool.set_voxel(c2 + Vector3i.UP, palm_upper)
	assert_bool(player.HitVoxelWithTool(c2, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(c2))).override_failure_message(
		"non-blocking palm upper frame above tile 5 trunk must allow axe damage").is_greater(0)
	# Different normal species share vanilla tile 5 -> same type, allowed.
	var c3 := origin + Vector3i(4, 0, 0)
	_place(tool, world, c3, "Trunk")
	tool.set_voxel(c3 + Vector3i.UP, boreal)
	assert_bool(player.HitVoxelWithTool(c3, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(c3))).override_failure_message(
		"BorealTrunk and Trunk share vanilla tile 5 and must allow axe damage").is_greater(0)
	# Gem tree trunk (tile 583), ash trunk (tile 634) are distinct vanilla types -> blocked.
	var c4 := origin + Vector3i(6, 0, 0)
	_place(tool, world, c4, "Trunk")
	tool.set_voxel(c4 + Vector3i.UP, gem_trunk)
	assert_bool(player.HitVoxelWithTool(c4, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(c4))).override_failure_message(
		"gem tree tile 583 above tile 5 trunk must block axe damage").is_equal(0)
	var c5 := origin + Vector3i(8, 0, 0)
	_place(tool, world, c5, "Trunk")
	tool.set_voxel(c5 + Vector3i.UP, ash_trunk)
	assert_bool(player.HitVoxelWithTool(c5, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(c5))).override_failure_message(
		"ash tree tile 634 above tile 5 trunk must block axe damage").is_equal(0)
	# Palm target (tile 323) under normal tree tile 5 base -> blocked.
	var c6 := origin + Vector3i(0, 0, 2)
	_place(tool, world, c6, "PalmTrunk")
	tool.set_voxel(c6 + Vector3i.UP, normal)
	assert_bool(player.HitVoxelWithTool(c6, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(c6))).override_failure_message(
		"normal tile 5 trunk above tile 323 palm target must block axe damage").is_equal(0)
	# Palm target under same palm base tile 323 is same type -> allowed.
	var c7 := origin + Vector3i(2, 0, 2)
	_place(tool, world, c7, "PalmTrunk")
	tool.set_voxel(c7 + Vector3i.UP, palm_base)
	assert_bool(player.HitVoxelWithTool(c7, "CopperAxe")).is_false()
	assert_int(int(mining.GetBlockDamage(c7))).override_failure_message(
		"same palm tile 323 above palm target must allow axe damage").is_greater(0)

	tool = null
	await Helper.dispose_world(self, world)


func test_natural_temple_locked_door_worldgen_source() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var site := Vector3i(int(world.TempleCenterX) - 12, int(world.TempleTopY) - 9, int(world.TempleCenterZ))
	var progress = world.get_node("WorldProgress")
	var gen_origin := site + Vector3i(-1, -2, -1)
	var gen_size := Vector3i(4, 7, 3)
	var buf := VoxelBuffer.new()
	buf.create(gen_size.x, gen_size.y, gen_size.z)
	world.Terrain.generator.generate_block(buf, gen_origin, 0)
	var rel_site := site - gen_origin
	var floor_m := int(buf.get_voxel(rel_site.x, rel_site.y - 1, rel_site.z, 0))
	var ceiling_m := int(buf.get_voxel(rel_site.x, rel_site.y + 3, rel_site.z, 0))
	var door_m := int(buf.get_voxel(rel_site.x, rel_site.y + 1, rel_site.z, 0))
	assert_str(str(progress.GetBlockIdForModel(floor_m))).override_failure_message(
		"natural temple door must have a solid LihzahrdBrick floor").is_equal("LihzahrdBrick")
	assert_str(str(progress.GetBlockIdForModel(ceiling_m))).override_failure_message(
		"natural temple door must have a solid LihzahrdBrick ceiling").is_equal("LihzahrdBrick")
	assert_int(door_m).override_failure_message(
		"natural temple doorway interior must be air").is_equal(0)
	var door = null
	for node in get_tree().get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == site:
			door = node
			break
	assert_object(door).override_failure_message(
		"Jungle Temple west entrance missing natural locked door").is_not_null()
	if door != null:
		assert_str(str(door.FurnitureId)).is_equal("LihzahrdDoor")
		assert_bool(bool(door.IsDoorLocked)).override_failure_message(
			"natural temple entrance door must start locked").is_true()
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(site, "Picksaw")).override_failure_message(
		"natural locked temple door must fail CanKillTile").is_false()
	assert_bool(is_instance_valid(door) and not door.is_queued_for_deletion()).is_true()
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("\"NaturalTempleDoorSeeded\":true")).override_failure_message(
		"world_state.json missing NaturalTempleDoorSeeded flag").is_true()
	tool = null
	await Helper.dispose_world(self, world)
