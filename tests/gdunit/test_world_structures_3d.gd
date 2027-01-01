class_name TestWorldStructures3D
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression suite for WORLD-STRUCTURES-3D (Vanilla Terraria 1.4.6.2 fidelity):
# Verifies every vanilla 3D structure, its voxel palette, chest placement (air cell over
# solid floor + authentic single-primary vanilla loot), fluid basins, and chunk determinism:
# 1. Floating Sky Islands (x3, clear of spawn, vanilla altitude 180..235) & Sky Lakes (x2)
# 2. Living Tree (-42, 18) + root shaft + underground LivingTree chest
# 3. Expanded 3-wing Dungeon (118, -26: Blue/Pink/Green catacombs + 3 Gold Chests)
# 4. Subterranean Jungle Temple (-90, -70: buried deep underground, NO surface ziggurat, Golem Altar Hall)
# 5. Desert Pyramid (-74, 82) + Underground Desert Antlion Cavern (HardenedSand/Amber)
# 6. Enchanted Sword Shrine (64, 34: 1-block discovery shaft + flower grotto + breakable SwordShrinePedestal)
# 7. Underground Glowing Mushroom Biome (32, 72: MushroomGrass + GlowingMushroomBlock + MushroomCave chest)
# 8. Underground Beehive (-74, -40: HiveBlock + HoneyBlock + JungleHiveHoney; vanilla HiveBiome has no chest)
# 9. Marble Cave, Granite Cave, Spider Cave (CobwebBlock webs), Underwater Ocean Chests
# 10. Underworld Ruined Obsidian Fortress + Hellforge + Lava Sea + natural LifeCrystalBlock hearts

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
	player.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	return [world, player]


func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf


func _count_ids(progress: Node, buf: VoxelBuffer) -> Dictionary:
	var counts := {}
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m: int = buf.get_voxel(x, y, z, 0)
				var id: String = "Air" if m == 0 else str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts


func _assert_deterministic_overlap(world: Node, origin: Vector3i, size: Vector3i, label: String) -> VoxelBuffer:
	var full := _gen(world, origin, size)
	var sub_off := Vector3i(3, 3, 3)
	var sub_sz := Vector3i(mini(10, size.x - 4), mini(10, size.y - 4), mini(10, size.z - 4))
	var sub := _gen(world, origin + sub_off, sub_sz)
	for z in sub_sz.z:
		for x in sub_sz.x:
			for y in sub_sz.y:
				if sub.get_voxel(x, y, z, 0) != full.get_voxel(x + sub_off.x, y + sub_off.y, z + sub_off.z, 0):
					assert_bool(false).override_failure_message(
						"%s chunk overlap mismatch at local (%d,%d,%d)" % [label, x, y, z]).is_true()
					return full
	return full


func _find_chests() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			map[str(node.ChestKey)] = node
	return map


func _assert_chest_grounded_with_any(world: Node, chests: Dictionary, key: String, expected_any: Array) -> void:
	assert_bool(chests.has(key)).override_failure_message("Missing structure chest: %s" % key).is_true()
	if not chests.has(key):
		return
	var chest = chests[key]
	var vp: Vector3i = chest.VoxelPos
	var probe := _gen(world, vp - Vector3i(1, 1, 1), Vector3i(3, 3, 3))
	assert_int(int(probe.get_voxel(1, 1, 1, 0))).override_failure_message(
		"%s chest cell %s must be air" % [key, str(vp)]).is_equal(0)
	assert_int(int(probe.get_voxel(1, 0, 1, 0))).override_failure_message(
		"%s chest cell %s must sit on a solid floor" % [key, str(vp)]).is_greater(0)
	var found := false
	for item_id in expected_any:
		if int(chest.CountItem(str(item_id))) > 0:
			found = true
			break
	assert_bool(found).override_failure_message(
		"%s chest missing any expected vanilla loot from %s" % [key, str(expected_any)]).is_true()


func test_sky_islands_sky_lakes_living_tree_and_dungeon() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var chests := _find_chests()

	# 1. Three Floating Sky Islands (clear of spawn, vanilla altitude 180..235, 1 primary per chest, no boss drops).
	var sky_site: Vector2i = progress.SkyIslandSite
	var sky_top: int = int(world.SkyIslandTopY)
	var sky_surf: int = int(progress.GetSurfaceHeightAt(sky_site.x, sky_site.y))
	assert_int(sky_top - sky_surf).override_failure_message(
		"Sky island altitude above surface must match vanilla sky layer (180..235), got %d" % (sky_top - sky_surf)).is_between(180, 235)
	var sky := _assert_deterministic_overlap(world, Vector3i(sky_site.x - 14, sky_top - 9, sky_site.y - 12), Vector3i(28, 17, 24), "SkyIsland")
	var sky_counts := _count_ids(progress, sky)
	assert_int(int(sky_counts.get("Cloud", 0))).is_greater(80)
	assert_int(int(sky_counts.get("SunplateBlock", 0))).is_greater(40)
	assert_int(int(sky_counts.get("Grass", 0))).is_greater(20)
	_assert_chest_grounded_with_any(world, chests, "Skyware", ["Starfury"])
	_assert_chest_grounded_with_any(world, chests, "Skyware2", ["ShinyRedBalloon"])
	_assert_chest_grounded_with_any(world, chests, "Skyware3", ["LuckyHorseshoe"])
	assert_int(int(chests["Skyware"].CountItem("SlimySaddle"))).override_failure_message(
		"Vanilla Skyware chest must not contain King Slime boss drop SlimySaddle").is_equal(0)

	# 2. Floating Sky Lakes (x2, vanilla sky fishing altitude >= 180 above surface).
	var lake_site: Vector2i = progress.SkyLakeSite
	var lake_top: int = int(world.SkyLakeTopY)
	var lake_surf: int = int(progress.GetSurfaceHeightAt(lake_site.x, lake_site.y))
	assert_int(lake_top - lake_surf).override_failure_message(
		"Sky lake altitude above surface must be in vanilla sky fishing layer (180..235), got %d" % (lake_top - lake_surf)).is_between(180, 235)
	var lake := _assert_deterministic_overlap(world, Vector3i(lake_site.x - 13, lake_top - 9, lake_site.y - 11), Vector3i(26, 11, 22), "SkyLake")
	var lake_counts := _count_ids(progress, lake)
	assert_int(int(lake_counts.get("Cloud", 0))).is_greater(80)
	var lake_water_pos: Vector3 = world.Terrain.to_global(Vector3(float(lake_site.x) + 0.5, lake_top - 1.5, float(lake_site.y) + 0.5))
	assert_int(int(world.FluidSystem.GetFluidTypeAt(lake_water_pos))).is_equal(1)

	# 3. Living Tree: LivingWood (TileID 191) trunk/chamber + Leaves + LivingWoodPlatform root shaft + chest.
	var lt_site: Vector2i = progress.LivingTreeSite
	var lt_top: int = int(world.LivingTreeSurfaceY)
	var lt_canopy := _assert_deterministic_overlap(world, Vector3i(lt_site.x - 8, lt_top + 1, lt_site.y - 8), Vector3i(17, 32, 17), "LivingTreeCanopy")
	var lt_counts := _count_ids(progress, lt_canopy)
	assert_int(int(lt_counts.get("LivingWood", 0))).is_greater(120)
	assert_int(int(lt_counts.get("Leaves", 0))).is_greater(150)
	var lt_room := _gen(world, Vector3i(lt_site.x - 5, lt_top - 26, lt_site.y - 5), Vector3i(11, 8, 11))
	var lt_room_counts := _count_ids(progress, lt_room)
	assert_int(int(lt_room_counts.get("LivingWood", 0))).is_greater(30)
	_assert_chest_grounded_with_any(world, chests, "LivingTree", ["LivingWoodWand"])

	# 4. Expanded 3-Wing Dungeon: Blue/Pink/Green catacombs + 3 Gold Chests.
	var d_site: Vector2i = progress.DungeonSite
	var d_top: int = int(world.DungeonSurfaceY)
	var d_pink := _gen(world, Vector3i(d_site.x - 16, d_top - 40, d_site.y - 2), Vector3i(18, 10, 18))
	var d_green := _gen(world, Vector3i(d_site.x, d_top - 62, d_site.y - 14), Vector3i(18, 10, 18))
	assert_int(int(_count_ids(progress, d_pink).get("PinkDungeonBrick", 0))).is_greater(40)
	assert_int(int(_count_ids(progress, d_green).get("GreenDungeonBrick", 0))).is_greater(40)
	_assert_chest_grounded_with_any(world, chests, "Dungeon", ["Muramasa", "CobaltShield", "AquaScepter"])
	_assert_chest_grounded_with_any(world, chests, "DungeonPink", ["BlueMoon", "Handgun", "Valor"])
	_assert_chest_grounded_with_any(world, chests, "DungeonGreen", ["CobaltShield", "AquaScepter", "Muramasa", "MagicMissile"])

	await Helper.dispose_world(self, world)


func test_subterranean_temple_pyramid_shrine_mushroom_caves_ocean_and_hell() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var chests := _find_chests()

	# 5. Subterranean Jungle Temple: buried deep underground (ZERO surface LihzahrdBrick!), Golem Altar Hall.
	var t_site: Vector2i = progress.TempleSite
	var t_surf: int = int(progress.GetSurfaceHeightAt(t_site.x, t_site.y))
	var t_surface_check := _gen(world, Vector3i(t_site.x - 10, t_surf - 2, t_site.y - 10), Vector3i(20, 12, 20))
	assert_int(int(_count_ids(progress, t_surface_check).get("LihzahrdBrick", 0))).override_failure_message(
		"Vanilla Jungle Temple must be buried underground, not protruding on the surface").is_equal(0)
	var t_top: int = int(world.TempleTopY)
	assert_int(t_surf - t_top).is_greater_equal(60)
	var altar_hall := _assert_deterministic_overlap(world, Vector3i(t_site.x - 9, t_top - 31, t_site.y - 9), Vector3i(19, 13, 19), "TempleAltarHall")
	var altar_counts := _count_ids(progress, altar_hall)
	assert_int(int(altar_counts.get("LihzahrdBrick", 0))).is_greater(120)
	assert_int(int(altar_counts.get("LihzahrdPlatform", 0))).is_greater(5)
	_assert_chest_grounded_with_any(world, chests, "JungleTemple", ["LihzahrdPowerCell"])
	_assert_chest_grounded_with_any(world, chests, "LihzahrdAltar", ["SolarTablet"])

	# 6. Desert Pyramid + Underground Desert Antlion Cavern (HardenedSand/Amber).
	var py_site: Vector2i = progress.PyramidSite
	var py_top: int = int(world.PyramidSurfaceY)
	var pyramid := _assert_deterministic_overlap(world, Vector3i(py_site.x - 12, py_top - 13, py_site.y - 12), Vector3i(24, 22, 24), "DesertPyramid")
	assert_int(int(_count_ids(progress, pyramid).get("SandstoneBrick", 0))).is_greater(150)
	_assert_chest_grounded_with_any(world, chests, "Pyramid", ["SandstorminaBottle", "FlyingCarpet", "PharaohsMask"])
	var ant_nest := _gen(world, Vector3i(py_site.x - 16, py_top - 102, py_site.y - 16), Vector3i(32, 32, 32))
	var ant_counts := _count_ids(progress, ant_nest)
	assert_int(int(ant_counts.get("HardenedSand", 0))).is_greater(50)
	assert_int(int(ant_counts.get("Sandstone", 0))).is_greater(100)
	assert_int(int(ant_counts.get("AmberStoneBlock", 0))).is_greater(5)
	var desert_shallow_pool := ["AncientChisel", "SandBoots", "MysticCoilSnake", "MagicConch"]
	var desert_deep_pool := ["ThunderSpear", "ThunderStaff", "CatBast"]
	_assert_chest_grounded_with_any(world, chests, "UndergroundDesert", desert_shallow_pool)
	_assert_chest_grounded_with_any(world, chests, "UndergroundDesertDeep", desert_deep_pool)
	var desert_seed := int(world.WorldSeed)
	if chests.has("UndergroundDesert"):
		var shallow_expected := str(world.UndergroundDesertChestPrimaryForTest(desert_seed, false))
		assert_int(int(chests["UndergroundDesert"].CountItem(shallow_expected))).override_failure_message(
			"UndergroundDesert shallow primary should match vanilla shallow group helper").is_equal(1)
		for old_item in ["Extractinator", "MagicMirror", "SandstorminaBottle"]:
			assert_int(int(chests["UndergroundDesert"].CountItem(str(old_item)))).override_failure_message(
				"Old stand-in item must be removed from UndergroundDesert: " + str(old_item)).is_equal(0)
	if chests.has("UndergroundDesertDeep"):
		var deep_expected := str(world.UndergroundDesertChestPrimaryForTest(desert_seed, true))
		assert_int(int(chests["UndergroundDesertDeep"].CountItem(deep_expected))).override_failure_message(
			"UndergroundDesertDeep primary should match vanilla deep group helper").is_equal(1)
		for old_item in ["Extractinator", "MagicMirror", "SandstorminaBottle"]:
			assert_int(int(chests["UndergroundDesertDeep"].CountItem(str(old_item)))).override_failure_message(
				"Old stand-in item must be removed from UndergroundDesertDeep: " + str(old_item)).is_equal(0)
	var desert_seen := {}
	for helper_seed in range(0, 64):
		for deep in [false, true]:
			var item_id := str(world.UndergroundDesertChestPrimaryForTest(helper_seed, deep))
			assert_bool(desert_shallow_pool.has(item_id) or desert_deep_pool.has(item_id)).is_true()
			desert_seen[item_id] = true
	for item_id in desert_shallow_pool + desert_deep_pool:
		assert_bool(desert_seen.has(item_id)).override_failure_message(
			"Underground Desert group pool never produced " + str(item_id)).is_true()

	# 7. Enchanted Sword Shrine: vertical discovery shaft + flower grotto + breakable pedestal (no chest).
	var sw_site: Vector2i = progress.SwordShrineSite
	var sw_top: int = int(world.SwordShrineSurfaceY)
	var shrine := _assert_deterministic_overlap(world, Vector3i(sw_site.x - 8, sw_top - 39, sw_site.y - 8), Vector3i(17, 14, 17), "SwordShrine")
	assert_int(int(_count_ids(progress, shrine).get("Grass", 0))).is_greater(10)
	assert_bool(chests.has("SwordShrine")).override_failure_message(
		"SwordShrine must not use a stand-in Gold Chest").is_false()
	var sword_pedestals: Array = []
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "SwordShrinePedestal":
			sword_pedestals.append(node)
	assert_int(sword_pedestals.size()).override_failure_message(
		"Missing breakable SwordShrinePedestal in shrine grotto").is_equal(1)
	if sword_pedestals.size() == 1:
		var pedestal = sword_pedestals[0]
		var pv: Vector3i = pedestal.VoxelPos
		var probe := _gen(world, pv - Vector3i(1, 1, 1), Vector3i(3, 3, 3))
		assert_int(int(probe.get_voxel(1, 1, 1, 0))).override_failure_message(
			"SwordShrinePedestal cell must be air").is_equal(0)
		assert_int(int(probe.get_voxel(1, 0, 1, 0))).override_failure_message(
			"SwordShrinePedestal must sit on the grass mound").is_greater(0)

	# 8. Underground Glowing Mushroom Biome: MushroomGrass + GlowingMushroomBlock + MushroomCave chest.
	var mu_site: Vector2i = progress.MushroomSite
	var mu_cy: int = int(world.MushroomCenterY)
	var mush := _assert_deterministic_overlap(world, Vector3i(mu_site.x - 14, mu_cy - 8, mu_site.y - 13), Vector3i(28, 16, 26), "MushroomBiome")
	var mush_counts := _count_ids(progress, mush)
	assert_int(int(mush_counts.get("MushroomGrass", 0))).is_greater(60)
	assert_int(int(mush_counts.get("GlowingMushroomBlock", 0))).is_greater(20)
	_assert_chest_grounded_with_any(world, chests, "MushroomCave", ["CloudInABottle", "BandOfRegeneration", "ShoeSpikes"])

	# 9. Underground Beehive: authentic HiveBlock shell + HoneyBlock + Honey pool.
	# Vanilla HiveBiome generates no chest; Beehive/MarbleCave/GraniteCave stand-ins are removed.
	for removed_key in ["Beehive", "MarbleCave", "GraniteCave"]:
		assert_bool(chests.has(removed_key)).override_failure_message(
			"Non-vanilla %s stand-in chest must be removed" % removed_key).is_false()
	var h_site: Vector2i = progress.HiveSite
	var hcy: int = int(world.HiveCenterY)
	var hive := _assert_deterministic_overlap(world, Vector3i(h_site.x - 11, hcy - 9, h_site.y - 11), Vector3i(23, 19, 23), "Beehive")
	var hive_counts := _count_ids(progress, hive)
	assert_int(int(hive_counts.get("HiveBlock", 0))).is_greater(150)
	assert_int(int(hive_counts.get("HoneyBlock", 0))).is_greater(20)
	var honey_pos: Vector3 = world.Terrain.to_global(Vector3(float(h_site.x) + 0.5, hcy - 5.2, float(h_site.y) + 0.5))
	assert_int(int(world.FluidSystem.GetFluidTypeAt(honey_pos))).is_equal(3)

	# Vanilla Ivy Chests (tile 21 style 10 / GetNextJungleChestItem) replace the Beehive
	# stand-in primary pool inside Underground Jungle caves.
	var ivy_pool := ["FeralClaws", "AnkletoftheWind", "StaffofRegrowth", "Boomstick",
		"FiberglassFishingPole", "FlowerBoots"]
	var seed := int(world.WorldSeed)
	for i in 5:
		var ivy_key := "JungleIvyChest%d" % (i + 1)
		_assert_chest_grounded_with_any(world, chests, ivy_key, ivy_pool)
		if chests.has(ivy_key):
			var expected_ivy := str(world.JungleIvyChestPrimaryForTest(seed, i))
			assert_int(int(chests[ivy_key].CountItem(expected_ivy))).override_failure_message(
				"%s primary should match GetNextJungleChestItem helper %s" % [ivy_key, expected_ivy]).is_equal(1)
	var ivy_seen := {}
	for helper_seed in range(0, 64):
		for i in 5:
			var picked_ivy := str(world.JungleIvyChestPrimaryForTest(helper_seed, i))
			assert_bool(ivy_pool.has(picked_ivy)).override_failure_message(
				"Ivy chest helper produced unexpected item " + picked_ivy).is_true()
			ivy_seen[picked_ivy] = true
	for item_id in ivy_pool:
		assert_bool(ivy_seen.has(item_id)).override_failure_message(
			"GetNextJungleChestItem pool never produced " + str(item_id)).is_true()

	# 10. Marble Cave, Granite Cave, Spider Cave (CobwebBlock webs).
	# Vanilla Marble/Granite biomes generate no chests; their former stand-in primaries are
	# now covered by the random underground/cavern branch B/C chest pools.
	var cave_seen := {}
	for helper_seed in range(0, 32):
		for i in 8:
			for deep in [false, true]:
				cave_seen[str(world.RandomCaveChestPrimaryForTest(helper_seed, i, deep))] = true
	for item_id in ["MagicMirror", "BandOfRegeneration", "FlareGun",
			"HermesBoots", "CloudInABottle", "ShoeSpikes"]:
		assert_bool(cave_seen.has(item_id)).override_failure_message(
			"Random cave branch B/C pool never produced " + str(item_id)).is_true()
	var m_site: Vector2i = progress.MarbleSite
	var mcy: int = int(world.MarbleCenterY)
	var marble := _assert_deterministic_overlap(world, Vector3i(m_site.x - 14, mcy - 7, m_site.y - 11), Vector3i(29, 15, 23), "MarbleCave")
	var marble_counts := _count_ids(progress, marble)
	assert_int(int(marble_counts.get("Marble", 0))).is_greater(100)
	assert_int(int(marble_counts.get("MarbleBlock", 0))).is_greater(50)

	var g_site: Vector2i = progress.GraniteSite
	var gcy: int = int(world.GraniteCenterY)
	var granite := _assert_deterministic_overlap(world, Vector3i(g_site.x - 13, gcy - 8, g_site.y - 12), Vector3i(27, 17, 25), "GraniteCave")
	var granite_counts := _count_ids(progress, granite)
	assert_int(int(granite_counts.get("Granite", 0))).is_greater(100)
	assert_int(int(granite_counts.get("GraniteBlock", 0))).is_greater(30)

	var s_site: Vector2i = progress.SpiderSite
	var scy: int = int(world.SpiderCenterY)
	var spider := _assert_deterministic_overlap(world, Vector3i(s_site.x - 10, scy - 7, s_site.y - 10), Vector3i(21, 15, 21), "SpiderCave")
	var spider_counts := _count_ids(progress, spider)
	assert_int(int(spider_counts.get("SpiderBlock", 0))).is_greater(80)
	assert_int(int(spider_counts.get("CobwebBlock", 0))).override_failure_message(
		"Spider Cave must contain CobwebBlock webs").is_greater(10)
	_assert_chest_grounded_with_any(world, chests, "SpiderCave", ["WebSlinger"])

	# 11. Underwater Ocean Water Chests resting on West & East seabeds.
	_assert_chest_grounded_with_any(world, chests, "OceanWest", ["WaterWalkingBoots", "Flipper", "BreathingReed", "Trident"])
	_assert_chest_grounded_with_any(world, chests, "OceanEast", ["WaterWalkingBoots", "Flipper", "BreathingReed", "Trident"])

	# 12. Underworld Ruined Obsidian Fortress + Hellforge station + Lava Sea + ShadowHell chest.
	var hf_site: Vector2i = progress.HellFortSite
	var hf_floor: int = int(world.HellFortFloorY)
	var hell := _assert_deterministic_overlap(world, Vector3i(hf_site.x - 7, hf_floor - 2, hf_site.y - 7), Vector3i(15, 18, 15), "HellFort")
	var hell_counts := _count_ids(progress, hell)
	assert_int(int(hell_counts.get("ObsidianBrick", 0))).is_greater(120)
	assert_int(int(hell_counts.get("HellstoneBrick", 0))).is_greater(20)
	assert_int(int(hell_counts.get("ObsidianPlatform", 0))).is_greater(20)
	var lava_pos: Vector3 = world.Terrain.to_global(Vector3(float(hf_site.x) + 16.5, hf_floor - 5.5, float(hf_site.y) + 0.5))
	assert_int(int(world.FluidSystem.GetFluidTypeAt(lava_pos))).is_equal(2)
	_assert_chest_grounded_with_any(world, chests, "ShadowHell", ["Sunfury", "FlowerofFire", "Flamelash", "DarkLance", "HellwingBow"])
	var has_hellforge := false
	var has_altar := false
	for st in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(st):
			if str(st.StationId) == "Hellforge":
				has_hellforge = true
			elif str(st.StationId) == "LihzahrdAltar":
				has_altar = true
	assert_bool(has_hellforge).override_failure_message("Underworld Ruined House missing Hellforge station").is_true()
	assert_bool(has_altar).override_failure_message("Jungle Temple missing LihzahrdAltar station").is_true()

	# 13. Natural LifeCrystalBlock hearts generated on underground cavern floors.
	var life_crystals := 0
	for gx in [-96, 48]:
		for gz in [-96, 48]:
			var lc_buf := _gen(world, Vector3i(gx, -140, gz), Vector3i(64, 96, 64))
			life_crystals += int(_count_ids(progress, lc_buf).get("LifeCrystalBlock", 0))
	assert_int(life_crystals).override_failure_message(
		"Underground caves must naturally generate LifeCrystalBlock hearts").is_greater(0)

	await Helper.dispose_world(self, world)
