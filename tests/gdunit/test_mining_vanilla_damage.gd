extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-VANILLA-TOOL-STATS-AND-DAMAGE integration coverage:
# - real Player.HitVoxelWithTool 0..100 accumulation, pickaxe gates, soft-block bonus
# - vanilla axe formula and stat-driven dispatch for mixed tools (Picksaw/TheAxe/BloodHamaxe)
# - strike-based HitTile.Prune decay and useTime-based tool cooldowns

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
	return [world, player]


func _cell(world: Node, player: CharacterBody3D, tool, index: int, block_id: String) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	var cell := base + Vector3i((index % 10) * 2 - 10, 12 + (index / 10) * 2, 2)
	while int(tool.get_voxel(cell)) != 0:
		cell.y += 2
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))
	return cell


func test_pickaxe_gates_and_vanilla_accumulation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var idx := 0

	# Stone (tile 1, 35 damage per CopperPickaxe hit): 35 -> 70 -> 105 breaks on 3rd hit.
	var stone := _cell(world, player, tool, idx, "Stone"); idx += 1
	var stone_before: int = int(player.CountInventoryItem("StoneBlock"))
	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(stone))).is_equal(35)
	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(stone))).is_equal(70)
	assert_bool(player.HitVoxelWithTool(stone, "CopperPickaxe")).is_true()
	assert_int(int(world.GetVoxelModel(stone))).is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("StoneBlock"))).is_equal(stone_before + 1)

	# Dirt (tile 0 soft block adds pickPower again): 70 per CopperPickaxe hit -> 2 hits.
	var dirt := _cell(world, player, tool, idx, "Dirt"); idx += 1
	assert_bool(player.HitVoxelWithTool(dirt, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(dirt))).is_equal(70)
	assert_bool(player.HitVoxelWithTool(dirt, "CopperPickaxe")).is_true()
	assert_int(int(world.GetVoxelModel(dirt))).is_equal(0)

	# Obsidian (tile 56): requires 55 pick power; GoldPickaxe 55 deals 55 per hit -> 2 hits.
	var obsidian := _cell(world, player, tool, idx, "Obsidian"); idx += 1
	assert_bool(player.HitVoxelWithTool(obsidian, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(obsidian))).is_equal(0)
	assert_bool(player.HitVoxelWithTool(obsidian, "GoldPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(obsidian))).is_equal(55)
	assert_bool(player.HitVoxelWithTool(obsidian, "GoldPickaxe")).is_true()

	# Hellstone (tile 58): requires 65 pick power and takes pickPower / 2.
	var hellstone := _cell(world, player, tool, idx, "HellstoneOre"); idx += 1
	assert_bool(player.HitVoxelWithTool(hellstone, "GoldPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(hellstone))).is_equal(0)
	assert_bool(player.HitVoxelWithTool(hellstone, "MoltenPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(hellstone))).is_equal(50)
	assert_bool(player.HitVoxelWithTool(hellstone, "MoltenPickaxe")).is_true()

	# Meteorite (tile 37): requires 50 pick power.
	var meteor := _cell(world, player, tool, idx, "Meteorite"); idx += 1
	assert_bool(player.HitVoxelWithTool(meteor, "TinPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(meteor))).is_equal(0)
	assert_bool(player.HitVoxelWithTool(meteor, "TungstenPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(meteor))).is_equal(50)
	assert_bool(player.HitVoxelWithTool(meteor, "TungstenPickaxe")).is_true()

	# Ebonstone (tile 25): requires 65 pick power; NightmarePickaxe 65 -> 32 per hit -> 4 hits.
	var ebon := _cell(world, player, tool, idx, "Ebonstone"); idx += 1
	assert_bool(player.HitVoxelWithTool(ebon, "BonePickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(ebon))).is_equal(0)
	for _i in range(3):
		assert_bool(player.HitVoxelWithTool(ebon, "NightmarePickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(ebon))).is_equal(96)
	assert_bool(player.HitVoxelWithTool(ebon, "NightmarePickaxe")).is_true()

	# Mythril Ore (tile 108): requires 110, takes pickPower / 3 (CobaltDrill 110 -> 36 x 3 hits).
	var mythril := _cell(world, player, tool, idx, "MythrilOre"); idx += 1
	assert_bool(player.HitVoxelWithTool(mythril, "GoldPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(mythril))).is_equal(0)
	assert_bool(player.HitVoxelWithTool(mythril, "CobaltDrill")).is_false()
	assert_int(int(mining.GetBlockDamage(mythril))).is_equal(36)
	assert_bool(player.HitVoxelWithTool(mythril, "CobaltDrill")).is_false()
	assert_int(int(mining.GetBlockDamage(mythril))).is_equal(72)
	assert_bool(player.HitVoxelWithTool(mythril, "CobaltDrill")).is_true()

	# Adamantite Ore (tile 111): requires 150, takes pickPower / 4 (OrichalcumDrill 165 -> 41 x 3).
	var adamantite := _cell(world, player, tool, idx, "AdamantiteOre"); idx += 1
	assert_bool(player.HitVoxelWithTool(adamantite, "CobaltDrill")).is_false()
	assert_int(int(mining.GetBlockDamage(adamantite))).is_equal(0)
	for _i in range(2):
		assert_bool(player.HitVoxelWithTool(adamantite, "OrichalcumDrill")).is_false()
	assert_int(int(mining.GetBlockDamage(adamantite))).is_equal(82)
	assert_bool(player.HitVoxelWithTool(adamantite, "OrichalcumDrill")).is_true()

	tool = null
	await Helper.dispose_world(self, world)


func test_axe_dispatch_and_mixed_tools() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var idx := 0

	# Copper Axe (axe 7 -> int(8.4)=8): 13 hits to chop a trunk; drops Wood.
	var trunk := _cell(world, player, tool, idx, "Trunk"); idx += 1
	var wood_before: int = int(player.CountInventoryItem("Wood"))
	for _i in range(12):
		assert_bool(player.HitVoxelWithTool(trunk, "CopperAxe")).is_false()
	assert_bool(player.HitVoxelWithTool(trunk, "CopperAxe")).is_true()
	assert_int(int(world.GetVoxelModel(trunk))).is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_bool(int(player.CountInventoryItem("Wood")) > wood_before).is_true()

	# CactusBlock (tile 80, tileAxe): pickaxe cannot mine it; hammer still shapes it.
	var cactus_pick := _cell(world, player, tool, idx, "CactusBlock"); idx += 1
	assert_bool(player.HitVoxelWithTool(cactus_pick, "CopperPickaxe")).is_false()
	assert_str(str(world.GetVoxelBlockId(cactus_pick))).is_equal("CactusBlock")
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	assert_bool(player.SelectItemById("WoodenHammer")).is_true()
	assert_bool(player.HitVoxelWithTool(cactus_pick, "WoodenHammer")).is_true()
	assert_int(int(world.GetVoxelShape(cactus_pick))).is_equal(1)

	# CactusBlock with Copper Axe: int((7*3)*1.2)=25 per hit -> 4 hits, drops Cactus.
	var cactus_axe := _cell(world, player, tool, idx, "CactusBlock"); idx += 1
	var cactus_before: int = int(player.CountInventoryItem("Cactus"))
	for _i in range(3):
		assert_bool(player.HitVoxelWithTool(cactus_axe, "CopperAxe")).is_false()
	assert_bool(player.HitVoxelWithTool(cactus_axe, "CopperAxe")).is_true()
	assert_int(int(world.GetVoxelModel(cactus_axe))).is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Cactus"))).is_equal(cactus_before + 1)

	# Picksaw (pick 210, axe 25): one-hits Stone, but chops a trunk with axe 25 (30 dmg, 4 hits).
	var picksaw_stone := _cell(world, player, tool, idx, "Stone"); idx += 1
	assert_bool(player.HitVoxelWithTool(picksaw_stone, "Picksaw")).is_true()
	var picksaw_trunk := _cell(world, player, tool, idx, "Trunk"); idx += 1
	for _i in range(3):
		assert_bool(player.HitVoxelWithTool(picksaw_trunk, "Picksaw")).is_false()
	assert_bool(player.HitVoxelWithTool(picksaw_trunk, "Picksaw")).is_true()

	# The Axe (axe 35, hammer 100, pick 0): trims trunk with int(42) x 3 hits; pounds Stone.
	var the_axe_trunk := _cell(world, player, tool, idx, "Trunk"); idx += 1
	assert_bool(player.HitVoxelWithTool(the_axe_trunk, "TheAxe")).is_false()
	assert_bool(player.HitVoxelWithTool(the_axe_trunk, "TheAxe")).is_false()
	assert_bool(player.HitVoxelWithTool(the_axe_trunk, "TheAxe")).is_true()
	var the_axe_stone := _cell(world, player, tool, idx, "Stone"); idx += 1
	assert_bool(player.HitVoxelWithTool(the_axe_stone, "TheAxe")).is_true()
	assert_int(int(world.GetVoxelShape(the_axe_stone))).is_equal(1)

	# Blood Hamaxe (axe 30, hammer 80): int(36) x 3 hits on trunk; pounds Stone.
	var blood_trunk := _cell(world, player, tool, idx, "Trunk"); idx += 1
	assert_bool(player.HitVoxelWithTool(blood_trunk, "BloodHamaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(blood_trunk, "BloodHamaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(blood_trunk, "BloodHamaxe")).is_true()
	var blood_stone := _cell(world, player, tool, idx, "Stone"); idx += 1
	assert_bool(player.HitVoxelWithTool(blood_stone, "BloodHamaxe")).is_true()
	assert_int(int(world.GetVoxelShape(blood_stone))).is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)


func test_hit_tile_strike_prune_and_tool_use_time_cooldowns() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var idx := 0

	# Vanilla HitTile.Prune runs per damaging strike: TTL 60 -> 59 on the hit itself,
	# no decay until TTL < 48, then -2 per strike (47 -> damage 35-2=33).
	var target := _cell(world, player, tool, idx, "Stone"); idx += 1
	assert_bool(player.HitVoxelWithTool(target, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetBlockDamage(target))).is_equal(35)
	assert_int(int(mining.GetBlockTimeToLive(target))).is_equal(59)

	var buffer := _cell(world, player, tool, idx, "Stone"); idx += 1
	for n in range(11):
		if int(tool.get_voxel(buffer)) == 0:
			tool.set_voxel(buffer, int(world.GetBlockModel("Stone")))
		player.HitVoxelWithTool(buffer, "CopperPickaxe")
	assert_int(int(mining.GetBlockDamage(target))).is_equal(35)
	assert_int(int(mining.GetBlockTimeToLive(target))).is_equal(48)
	if int(tool.get_voxel(buffer)) == 0:
		tool.set_voxel(buffer, int(world.GetBlockModel("Stone")))
	player.HitVoxelWithTool(buffer, "CopperPickaxe")
	assert_int(int(mining.GetBlockDamage(target))).is_equal(33)
	assert_int(int(mining.GetBlockTimeToLive(target))).is_equal(47)

	# Continue striking until the stale crack decays below zero and is cleared.
	for _i in range(30):
		if int(tool.get_voxel(buffer)) == 0:
			tool.set_voxel(buffer, int(world.GetBlockModel("Stone")))
		player.HitVoxelWithTool(buffer, "CopperPickaxe")
	assert_int(int(mining.GetBlockDamage(target))).is_equal(0)
	assert_int(int(mining.GetBlockTimeToLive(target))).is_equal(0)
	assert_str(str(world.GetVoxelBlockId(target))).is_equal("Stone")

	# Vanilla Item.useTime cooldowns: pickaxe 15/60, axe 21/60, drill 6/60; Mining potion
	# pickSpeed 0.75 applies to pickaxes only -> (int)(15*0.75)=11 ticks.
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	assert_bool(player.SelectItemById("CopperPickaxe")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(player.UseCooldownRemaining - 15.0 / 60.0) < 0.01).override_failure_message(
		"CopperPickaxe useTime 15 cooldown, got %f" % player.UseCooldownRemaining).is_true()

	player.ApplyBuff("Mining", 60.0)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(player.UseCooldownRemaining - 11.0 / 60.0) < 0.01).override_failure_message(
		"Mining buff should shorten CopperPickaxe to 11 ticks, got %f" % player.UseCooldownRemaining).is_true()

	player.RemoveBuff("Mining")
	player.ClearMainInventory()
	player.GiveItem("LaserDrill", 1)
	assert_bool(player.SelectItemById("LaserDrill")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(player.UseCooldownRemaining - 6.0 / 60.0) < 0.01).override_failure_message(
		"LaserDrill useTime 6 cooldown, got %f" % player.UseCooldownRemaining).is_true()

	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(player.UseCooldownRemaining - 21.0 / 60.0) < 0.01).override_failure_message(
		"CopperAxe useTime 21 cooldown (pickSpeed must not speed axes), got %f" % player.UseCooldownRemaining).is_true()

	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	assert_bool(player.SelectItemById("WoodenHammer")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_bool(absf(player.UseCooldownRemaining - 25.0 / 60.0) < 0.01).override_failure_message(
		"WoodenHammer useTime 25 cooldown, got %f" % player.UseCooldownRemaining).is_true()

	tool = null
	await Helper.dispose_world(self, world)
