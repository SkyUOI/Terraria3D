extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-REMIX-INVERTED-LAYERS-UNDERWORLD-SPAWN-AND-MUSHROOM-BAND:
# Vanilla Don't Dig Up / Remix (TerrainPass.cs remixSurfaceLayerLow/High,
# remixMushroomLayerLow/High; WorldGen.cs DirtInRocks swap, remix mushroom Dirt->Mud,
# GenerateUnderworldStartingMound, SpawnPoint remix branch, SpawnStarterNPCs Tax Collector;
# FinishRemixWorld/SpreadingGrass evil surface + outer 1/7 strip Convert).
# Compressed 3D layout: upper stone roof depth 0..191, open headroom depth 192..219,
# relocated surface ground depth 220, surface dirt band..329, Mud/MushroomGrass band
# 330..394, unchanged Underworld depth >=395 with center starting mound spawn at -406.
# FinishRemixWorld converts base terrain above worldSurface line Y=6 and the outer strips
# |x| >= 129 to the world evil (Corruption -> Ebonstone/CorruptGrass/EbonsandBlock etc).

func _write_remix_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world(clear_state: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_remix_world_file()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for Remix player settle.").is_true()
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
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf


func _counts(world: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var progress = world.get_node("WorldProgress")
	var buf := _gen(world, origin, size)
	var counts := {}
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				var id := "Air" if m == 0 else str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts


func _block_at(world: Node, cell: Vector3i) -> String:
	var buf := _gen(world, cell, Vector3i(1, 1, 1))
	var m := int(buf.get_voxel(0, 0, 0, 0))
	if m == 0:
		return "Air"
	return str(world.get_node("WorldProgress").GetBlockIdForModel(m))


func _assert_overlap_equal(world: Node, origin: Vector3i, size: Vector3i, label: String) -> void:
	var full := _gen(world, origin, size)
	var off := Vector3i(3, 3, 3)
	var sub_sz := Vector3i(mini(10, size.x - 4), mini(10, size.y - 4), mini(10, size.z - 4))
	var sub := _gen(world, origin + off, sub_sz)
	for z in sub_sz.z:
		for x in sub_sz.x:
			for y in sub_sz.y:
				if sub.get_voxel(x, y, z, 0) != full.get_voxel(x + off.x, y + off.y, z + off.z, 0):
					assert_bool(false).override_failure_message(
						"%s chunk overlap mismatch at local (%d,%d,%d)" % [label, x, y, z]).is_true()
					return


func _find_chests() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			map[str(node.ChestKey)] = node
	return map


func _find_npcs() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node):
			map[str(node.TypeId)] = node
	return map


func _assert_chest_grounded(world: Node, chests: Dictionary, key: String) -> void:
	assert_bool(chests.has(key)).override_failure_message("Missing chest %s" % key).is_true()
	if not chests.has(key):
		return
	var chest = chests[key]
	var vp: Vector3i = chest.VoxelPos
	var probe := _gen(world, vp - Vector3i(1, 1, 1), Vector3i(3, 3, 3))
	assert_int(int(probe.get_voxel(1, 1, 1, 0))).override_failure_message(
		"%s chest cell %s must be air" % [key, str(vp)]).is_equal(0)
	assert_int(int(probe.get_voxel(1, 0, 1, 0))).override_failure_message(
		"%s chest cell %s must sit on solid floor" % [key, str(vp)]).is_greater(0)


func test_remix_layers_underworld_spawn_structures_mushroom_and_ocean() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).override_failure_message(
		"Remix WLD metadata must activate Remix terrain layout").is_true()
	assert_bool(bool(progress.PlanRemixTerrain)).is_true()
	assert_int(int(progress.GetSurfaceHeightAt(0, 0))).is_equal(50)
	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))
	assert_int(playable).override_failure_message(
		"Remix surface ground compresses to normal surface - 220").is_equal(-170)
	var spawn_floor := int(world.RemixSpawnFloorY)
	assert_int(spawn_floor).override_failure_message(
		"Remix Underworld starting mound floor must be at -406").is_equal(-406)
	assert_int(int(world.RemixCeilingDepthForTest)).is_equal(192)
	assert_int(int(world.RemixSurfaceGroundDepthForTest)).is_equal(220)
	assert_int(int(world.RemixMushroomLowDepthForTest)).is_equal(330)
	assert_int(int(world.RemixMushroomHighDepthForTest)).is_equal(395)

	# 1. Player spawns on the Underworld starting mound, not at the relocated surface.
	var local = world.Terrain.to_local(player.global_position)
	assert_int(abs(int(round(local.x)))).is_less_equal(2)
	assert_int(abs(int(round(local.z)))).is_less_equal(2)
	assert_float(local.y).is_between(spawn_floor + 1.5, spawn_floor + 4.5)
	assert_bool(player.HasBuff("OnFire")).override_failure_message(
		"Remix Underworld starting mound spawn must not be treated as lava").is_false()
	var hf_site: Vector2i = progress.HellFortSite
	assert_int(int(world.FluidSystem.GetFluidTypeAt(
		world.Terrain.to_global(Vector3(float(hf_site.x) + 0.5, world.HellFortFloorY - 5.5, float(hf_site.y) + 0.5))))).override_failure_message(
		"FinishRemixWorld central Underworld clearing must drain lava near spawn").is_equal(0)
	assert_int(int(world.FluidSystem.GetFluidTypeAt(
		world.Terrain.to_global(Vector3(50.5, world.HellFortFloorY - 5.5, float(hf_site.y) + 0.5))))).override_failure_message(
		"Remix Underworld lava sea outside the central cleared band must remain Lava").is_equal(2)
	assert_int(int(world.FluidSystem.GetFluidTypeAt(
		world.Terrain.to_global(Vector3(34.5, world.RemixSpawnFloorY - 25.5, 0.5))))).override_failure_message(
		"Deep Remix Underworld lava sea below the cleared band must remain Lava").is_equal(2)
	assert_str(str(progress.GetDepthLayerAtForTest(0, int(local.y), 0))).is_equal("Underworld")
	assert_str(str(progress.GetDepthLayerAtForTest(0, playable, 0))).is_equal("Surface")
	assert_str(str(progress.GetDepthLayerAtForTest(0, playable + 32, 0))).is_equal("Cavern")
	assert_str(str(progress.GetDepthLayerAtForTest(0, -308, 0))).is_equal("Cavern")

	# 2. Vanilla Remix starter NPC branch: Tax Collector at spawn (no Guide), Old Man at
	#    the relocated Dungeon entrance surface.
	var npcs := _find_npcs()
	assert_bool(npcs.has("TaxCollector")).override_failure_message(
		"Remix starter branch must spawn TaxCollector").is_true()
	assert_bool(npcs.has("Guide")).override_failure_message(
		"Remix starter branch must not pre-spawn normal Guide").is_false()
	if npcs.has("TaxCollector"):
		var tloc: Vector3 = world.Terrain.to_local(npcs["TaxCollector"].global_position)
		assert_float(tloc.x).is_between(-20.0, 20.0)
		assert_float(tloc.z).is_between(-20.0, 20.0)
		assert_float(tloc.y).is_between(spawn_floor + 1.0, spawn_floor + 8.0)
	assert_bool(npcs.has("OldMan")).override_failure_message("Remix Dungeon must have OldMan").is_true()
	if npcs.has("OldMan"):
		var oloc: Vector3 = world.Terrain.to_local(npcs["OldMan"].global_position)
		var ds_site: Vector2i = progress.DungeonSite
		var dungeon_surface := int(progress.GetPlayableSurfaceHeightAt(ds_site.x, ds_site.y))
		assert_float(oloc.y).is_between(dungeon_surface - 2.0, dungeon_surface + 8.0)
		assert_float(oloc.x).is_between(float(ds_site.x - 16), float(ds_site.x + 16))

	# 3. Underworld starting mound: solid Ash floor / open core / AshGrass rim / Ash trees.
	var mound := _counts(world, Vector3i(-12, spawn_floor - 8, -12), Vector3i(25, 30, 25))
	assert_int(int(mound.get("AshBlock", 0))).override_failure_message(
		"Remix starting mound must contain AshBlock body").is_greater(1500)
	assert_int(int(mound.get("Air", 0))).is_greater(4000)
	assert_int(int(mound.get("AshGrass", 0))).override_failure_message(
		"Remix starting mound rim must use AshGrass").is_greater(150)
	assert_int(int(mound.get("AshTrunk", 0))).override_failure_message(
		"Remix starting mound must grow AshTrees").is_greater(8)
	assert_str(_block_at(world, Vector3i(0, spawn_floor, 0))).is_equal("AshBlock")
	for dy in range(1, 9):
		assert_str(_block_at(world, Vector3i(0, spawn_floor + dy, 0))).override_failure_message(
			"Starting mound core cell above floor must be clear at +%d" % dy).is_equal("Air")
	var torch_count := 0
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node):
			torch_count += 1
	assert_int(torch_count).override_failure_message(
		"Remix starting mound must place lit torches").is_greater_equal(4)
	_assert_overlap_equal(world, Vector3i(-12, spawn_floor - 16, -12), Vector3i(24, 32, 24), "RemixMound")

	# 4. Inverted upper rock roof above headroom, evil-converted above the worldSurface line.
	var upper := _counts(world, Vector3i(-8, 20, -8), Vector3i(16, 24, 16))
	assert_int(int(upper.get("Ebonstone", 0))).override_failure_message(
		"FinishRemixWorld surface conversion must convert upper roof Stone to Ebonstone").is_greater(2500)
	# Vanilla WorldGen.FinalSeedCleanup runs after FinishRemixWorld and hardens unsupported
	# Silt (TileID 123) into Stone (TileID 1); a few post-cleanup Stone cells are expected.
	assert_int(int(upper.get("Stone", 0))).override_failure_message(
		"Only FinalSeedCleanup Silt->Stone remnants may remain, got %s" % str(upper)).is_less_equal(20)
	assert_int(int(upper.get("Air", 0))).is_greater(100)
	assert_int(int(upper.get("Grass", 0))).is_equal(0)
	assert_int(int(upper.get("CorruptGrass", 0))).is_equal(0)
	assert_str(_block_at(world, Vector3i(0, 50, 0))).override_failure_message(
		"Top of Remix world must be evil stone roof, not grass").is_equal("Ebonstone")
	assert_str(_block_at(world, Vector3i(0, playable, 0))).is_equal("Grass")
	assert_str(_block_at(world, Vector3i(0, playable + 1, 0))).is_equal("Air")
	assert_str(_block_at(world, Vector3i(0, playable + 20, 0))).is_equal("Air")
	assert_str(_block_at(world, Vector3i(0, playable - 1, 0))).is_equal("Dirt")
	assert_str(_block_at(world, Vector3i(0, playable - 4, 0))).is_equal("Dirt")

	# 5. Relocated surface band with grass/dirt/trees and deterministic overlap.
	var surf_chunk := _counts(world, Vector3i(-24, playable - 10, -24), Vector3i(49, 45, 49))
	assert_int(int(surf_chunk.get("Grass", 0))).override_failure_message(
		"Relocated Remix surface must grow Grass").is_greater(500)
	assert_int(int(surf_chunk.get("Dirt", 0))).is_greater(5000)
	assert_int(int(surf_chunk.get("Trunk", 0))).override_failure_message(
		"Relocated Remix surface must plant trees").is_greater(30)
	assert_int(int(surf_chunk.get("Leaves", 0))).is_greater(500)
	assert_int(int(surf_chunk.get("Air", 0))).is_greater(15000)
	_assert_overlap_equal(world, Vector3i(-8, playable - 8, -8), Vector3i(24, 24, 24), "RemixSurface")

	# 6. Remix mushroom band: Mud + exposed MushroomGrass + Glowing Mushroom biome cave.
	var mush_band := _counts(world, Vector3i(-8, -340, -8), Vector3i(16, 50, 16))
	assert_int(int(mush_band.get("Mud", 0))).override_failure_message(
		"Remix mushroom band must convert Dirt to Mud").is_greater(5000)
	assert_int(int(mush_band.get("MushroomGrass", 0))).override_failure_message(
		"Exposed Mushroom band mud surfaces must become MushroomGrass").is_greater(150)
	assert_int(int(mush_band.get("Air", 0))).is_greater(300)
	assert_int(int(mush_band.get("Stone", 0))).is_equal(0)
	var mucy := int(world.MushroomCenterY)
	var mu_site: Vector2i = progress.MushroomSite
	assert_int(mucy).override_failure_message(
		"Remix Glowing Mushroom biome must move into the compressed mushroom band").is_between(-345, -280)
	var mush_cave := _counts(world, Vector3i(mu_site.x - 14, mucy - 8, mu_site.y - 13), Vector3i(28, 16, 26))
	# Seam-accurate band bounds no longer convert the artificial top row of an arbitrary
	# sub-buffer, so the fixed Glowing Mushroom biome region holds 390 MushroomGrass cells.
	assert_int(int(mush_cave.get("MushroomGrass", 0))).is_greater(350)
	assert_int(int(mush_cave.get("GlowingMushroomBlock", 0))).is_greater(50)
	assert_int(int(mush_cave.get("Mud", 0))).is_greater(2000)
	assert_int(int(mush_cave.get("Air", 0))).is_greater(1000)

	# 7. Surface structures relocated into the Remix band, with grounded chests.
	var ds_site2: Vector2i = progress.DungeonSite
	var dungeon_surf := int(progress.GetPlayableSurfaceHeightAt(ds_site2.x, ds_site2.y))
	var dungeon_top := int(world.DungeonTopY)
	assert_int(abs(dungeon_top - dungeon_surf)).is_less_equal(1)
	var dungeon_counts := _counts(world, Vector3i(ds_site2.x - 16, dungeon_top - 72, ds_site2.y - 16), Vector3i(33, 83, 33))
	assert_int(int(dungeon_counts.get("BlueDungeonBrick", 0))).is_greater(500)
	assert_int(int(dungeon_counts.get("PinkDungeonBrick", 0))).is_greater(500)
	assert_int(int(dungeon_counts.get("GreenDungeonBrick", 0))).is_greater(500)
	var tm_site: Vector2i = progress.TempleSite
	var temple_top := int(world.TempleTopY)
	var temple_counts := _counts(world, Vector3i(tm_site.x - 15, temple_top - 34, tm_site.y - 15), Vector3i(31, 40, 31))
	assert_int(int(temple_counts.get("LihzahrdBrick", 0))).is_greater(5000)
	assert_int(int(temple_counts.get("LihzahrdPlatform", 0))).is_greater(20)
	var lt_site: Vector2i = progress.LivingTreeSite
	var tree_top := int(world.LivingTreeSurfaceY)
	var tree_counts := _counts(world, Vector3i(lt_site.x - 9, tree_top - 26, lt_site.y - 9), Vector3i(19, 56, 19))
	assert_int(int(tree_counts.get("LivingWood", 0))).override_failure_message(
		"Living Tree trunk/chamber must use pickaxe-mined LivingWood").is_greater(500)
	assert_int(int(tree_counts.get("Leaves", 0))).is_greater(500)
	assert_int(int(tree_counts.get("Trunk", 0))).is_equal(0)

	var chests := _find_chests()
	assert_bool(chests.has("Adventure")).override_failure_message(
		"Vanilla worldgen must not create dev-cheat Adventure chest").is_false()
	for key in ["Surface1", "Surface2", "Surface3", "Dungeon", "JungleTemple",
			"LihzahrdAltar", "LivingTree", "Pyramid", "MushroomCave",
			"SpiderCave", "OceanWest", "OceanEast", "ShadowHell"]:
		_assert_chest_grounded(world, chests, key)
	for removed_key in ["Beehive", "MarbleCave", "GraniteCave"]:
		assert_bool(chests.has(removed_key)).override_failure_message(
			"Remix world must not keep non-vanilla %s stand-in chest" % removed_key).is_false()
	for i in 5:
		_assert_chest_grounded(world, chests, "JungleIvyChest%d" % (i + 1))
	assert_bool(chests.has("SwordShrine")).override_failure_message(
		"Remix SwordShrine must not keep stand-in Gold Chest").is_false()
	var remix_sword_pedestals := 0
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "SwordShrinePedestal":
			remix_sword_pedestals += 1
	assert_int(remix_sword_pedestals).override_failure_message(
		"Remix SwordShrine must place breakable SwordShrinePedestal").is_equal(1)
	if chests.has("Surface1"):
		assert_int(int(chests["Surface1"].VoxelPos.y)).override_failure_message(
			"Surface chests must relocate to the Remix surface band").is_between(playable - 6, playable + 6)
	if chests.has("OceanWest"):
		var ow_pos: Vector3i = chests["OceanWest"].VoxelPos
		var ocean_floor := int(progress.GetPlayableSurfaceHeightAt(ow_pos.x, ow_pos.z))
		assert_int(int(ow_pos.y)).is_equal(ocean_floor + 1)
		assert_int(int(chests["OceanWest"].CountItem("WaterWalkingBoots"))
			+ int(chests["OceanWest"].CountItem("Flipper"))
			+ int(chests["OceanWest"].CountItem("BreathingReed"))
			+ int(chests["OceanWest"].CountItem("Trident"))).is_greater(0)
	for key in ["Skyware", "Skyware2", "Skyware3"]:
		if chests.has(key):
			assert_int(int(chests[key].VoxelPos.y)).override_failure_message(
				"Skyware chests stay in the top sky").is_greater(200)

	# 8. Relocated ocean basin in the outer 1/7 evil strip: Sand/Sandstone converted to
	#    EbonsandBlock/CorruptSandstone + Water volume at remix depth, no leftover ocean
	#    water at the old surface elevation; forest pond still water.
	var ocean_counts := _counts(world, Vector3i(-200, -208, -8), Vector3i(16, 40, 16))
	assert_int(int(ocean_counts.get("EbonsandBlock", 0))).override_failure_message(
		"Outer strip FinishRemixWorld conversion must convert ocean Sand to EbonsandBlock").is_greater(200)
	assert_int(int(ocean_counts.get("CorruptSandstone", 0))).override_failure_message(
		"Outer strip FinishRemixWorld conversion must convert ocean Sandstone to CorruptSandstone").is_greater(800)
	assert_int(int(ocean_counts.get("Sand", 0))).is_equal(0)
	assert_int(int(ocean_counts.get("Sandstone", 0))).is_equal(0)
	assert_int(int(ocean_counts.get("Air", 0))).is_greater(400)
	var ocean_water_pos: Vector3 = world.Terrain.to_global(Vector3(-190.5, -190.0, 0.5))
	assert_int(int(world.FluidSystem.GetFluidTypeAt(ocean_water_pos))).override_failure_message(
		"Remix ocean must hold Water at relocated surface depth").is_equal(1)
	var old_ocean_pos: Vector3 = world.Terrain.to_global(Vector3(190.5, 32.5, 0.5))
	assert_int(int(world.FluidSystem.GetFluidTypeAt(old_ocean_pos))).override_failure_message(
		"Old sky-level ocean volume must not remain in Remix").is_equal(0)
	var pond_pos: Vector3 = world.StarterPondWorldCenter
	assert_int(int(world.FluidSystem.GetFluidTypeAt(pond_pos))).override_failure_message(
		"Remix forest pond must still be Water").is_equal(1)

	await Helper.dispose_world(self, world)
