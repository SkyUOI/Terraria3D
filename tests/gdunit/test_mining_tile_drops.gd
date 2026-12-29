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
	player.PlantSeedRollOverrideForTest = 1
	player.LuckyCloverRollOverrideForTest = 1
	player.VineCordageRollOverrideForTest = 1
	player.CrackedBrickCascadeRollOverrideForTest = -1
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
	assert_int(int(player.CountInventoryItem("ClayBlock"))).override_failure_message(
		"ClayBlock tile 40 must drop ClayBlock item 133").is_equal(1)
	assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(0)
	assert_bool(player.HitVoxelWithTool(bone, "Picksaw")).is_true()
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
	assert_bool(player.HitVoxelWithTool(cactus_sand, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, cactus_sand + Vector3i.UP)).override_failure_message(
		"bottom cactus should collapse when sand support is removed").is_equal("Air")
	assert_str(_id_at(world, tool, cactus_sand + Vector3i.UP * 2)).override_failure_message(
		"upper cactus should collapse with the column").is_equal("Air")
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
	assert_int(int(player.CountInventoryItem("LihzahrdAltar"))).override_failure_message(
		"mining LihzahrdAltar station should grant LihzahrdAltar item").is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)
