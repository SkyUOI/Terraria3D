extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _is_hanging_decor(id: String) -> bool:
	if id in ["JackOLantern", "SkullLantern"]:
		return false # 2x2 floor models despite Lantern suffix
	return id.ends_with("Chandelier") or id.ends_with("Lantern") or \
		id in ["DiablostLamp", "OilRagSconse", "StarinaBottle", "Jackelier"]

func test_placed_models() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var base := Vector3i((player.global_position / 0.5).floor())
	var count := 0
	var floors := 0
	var existing_definitions := 0
	var tool = world.Terrain.get_voxel_tool()
	var cell := base + Vector3i(4,4,4)
	for x in range(-2,4):
		for y in range(-1,8):
			tool.set_voxel(cell + Vector3i(x,y,0), world.GetBlockModel("Stone") if y < 0 else 0)
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with(".res"):
			continue
		var id := file.get_basename()
		if id in ["Pot", "PotSnow", "PotJungle", "PotCorrupt", "PotCrimson", "PotDesert"]:
			continue # Breakable world tiles, not inventory items; see PotLootTests.
		if id.ends_with("Piano"):
			continue # Covered by test_model_footprints.
		if id.ends_with("Dresser"):
			continue # Covered by test_dressers.
		if id.ends_with("Door"):
			continue # Covered by test_doors.
		if id == "CrimsonAltar":
			continue # Hammer-only tile 26 station; covered by altar hammer mining tests.
		if id.ends_with("MasterTrophy") or player.IsWallDecoration(id) or load("res://src/furniture/placed/"+file).has_meta("hanging_banner"):
			continue # Covered by test_relics, test_wall_trophies and test_banners.
		if load("res://src/furniture/placed/"+file).has_meta("chest_open") or load("res://src/furniture/placed/"+file).has_meta("trapped_chest"):
			continue # Covered by test_storage_chests / trapped chests.
		if load("res://src/furniture/placed/"+file).has_meta("fishing_crate"):
			continue # Covered by test_crates.
		if not player.HasPlacedFurnitureModel(id):
			# Existing voxel-block/wiring definitions keep their own placement route;
			# covered by terrain/platform, golden/deerclops and wiring suites.
			existing_definitions += 1
			continue
		var hanging := _is_hanging_decor(id)
		if hanging:
			tool.set_voxel(cell + Vector3i.UP, world.GetBlockModel("Stone"))
		player.ClearMainInventory()
		player.GiveItem(id,1)
		assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(id).is_true()
		assert_int(player.CountInventoryItem(id)).is_equal(0)
		var node = get_tree().get_nodes_in_group("placed_furniture").back()
		assert_str(node.FurnitureId).is_equal(id)
		var model = node.get_child(0)
		assert_bool(model is MeshInstance3D and model.mesh is ArrayMesh).is_true()
		assert_str(model.mesh.resource_name).is_equal(id)
		assert_bool(model.mesh.get_meta("inventory_icon") is Texture2D).is_true()
		if not id.ends_with("Platform") and not id.ends_with("Shelf"):
			assert_bool(is_zero_approx(model.mesh.get_aabb().position.y)).is_true()
		assert_bool(is_equal_approx(model.scale.x,0.0625)).is_true()
		if id.to_lower().ends_with("workbench"):
			assert_bool(node.IsTableSurfaceFurniture(id)).override_failure_message(id).is_true()
			assert_bool(player.HasNearbyStation("WorkBench")).override_failure_message(id).is_true()
			var origin = player.global_position
			player.global_position = origin + Vector3.UP * 20
			assert_bool(player.HasNearbyStation("WorkBench")).is_false()
			player.global_position = origin
		if id.ends_with("Chair") or id.contains("Toilet"):
			assert_bool(node.IsChairFurniture(id)).override_failure_message(id).is_true()
			assert_bool(is_equal_approx(model.rotation.y,PI/2)).is_true()
		if model.mesh.has_meta("music_cue"):
			var closed = model.mesh
			assert_bool(node.MusicPlaying).is_false()
			assert_bool(node.MusicCue >= 0).is_true()
			if node.MusicCue not in [0, 1, 3]:
				assert_bool(ResourceLoader.exists("res://resources/music/Music_%d.ogg" % node.MusicCue)).is_true()
			node.ToggleFixture()
			assert_object(model.mesh).is_same(closed.get_meta("playing_mesh"))
			assert_bool(is_zero_approx(model.mesh.get_aabb().position.y)).is_true()
			node.ToggleFixture()
			assert_object(model.mesh).is_same(closed)
		if model.mesh.has_meta("off_mesh"):
			var original = model.mesh
			if not original.has_meta("water_fountain"):
				assert_int(original.get_surface_count()).is_equal(2)
				assert_bool(original.surface_get_material(0).emission_enabled or original.surface_get_material(1).emission_enabled).is_true()
			node.ToggleLight()
			assert_bool(node.LightOff).is_true()
			assert_object(model.mesh).is_same(original.get_meta("off_mesh"))
			assert_bool(model.mesh.surface_get_material(0).emission_enabled).is_false()
			if id.begins_with("Glass"):
				assert_int(model.mesh.get_surface_count()).is_equal(2)
				assert_bool(model.mesh.surface_get_material(0).transparency != 0 or model.mesh.surface_get_material(1).transparency != 0).is_true()
			node.ToggleLight()
			assert_object(model.mesh).is_same(original)
		if node.ModelCells != Vector2i.ZERO:
			floors += 1
			assert_bool(node.is_in_group("floor_models")).is_true()
			var extent = node.ModelCells
			var offset = Vector3i(extent.x / 2, extent.y - 1, 0)
			player.GiveItem("StoneBlock", 1)
			player.SelectItemById("StoneBlock")
			assert_bool(player.PlaceSelectedBlockAt(cell+offset)).override_failure_message(id).is_false()
			# Vanilla TileID 237 LihzahrdAltar requires 210 pick power; CopperPickaxe (35)
			# must fail while Picksaw (210) mines floor furniture in one hit.
			if id == "LihzahrdAltar":
				assert_bool(player.HitVoxelWithTool(cell+offset, "CopperPickaxe")).override_failure_message(
					"LihzahrdAltar must reject CopperPickaxe").is_false()
			if id in ["DemonAltarReplica", "CrimsonAltarReplica"]:
				# Tile 695 is Main.tileHammer: pickaxes fail, Pwnhammer 80 takes 2 hits.
				assert_bool(player.HitVoxelWithTool(cell+offset, "CopperPickaxe")).override_failure_message(
					id + " must reject pickaxes").is_false()
				assert_bool(player.HitVoxelWithTool(cell+offset, "Pwnhammer")).override_failure_message(id).is_true()
				assert_bool(node.is_queued_for_deletion()).override_failure_message(id).is_false()
				assert_bool(player.HitVoxelWithTool(cell+offset, "Pwnhammer")).override_failure_message(id).is_true()
			else:
				assert_bool(player.HitVoxelWithTool(cell+offset, "Picksaw")).override_failure_message(id).is_true()
			# TileID.Sets.Boulders (138/484/664/665/711..716) drop no item on break; they
			# turn into their rolling-boulder projectile instead (covered by test_boulder_solidity.gd).
			if id not in ["Boulder", "BouncyBoulder", "Ghoulder", "LavaBoulder",
					"LifeCrystalBoulder", "Poulder", "RainbowBoulder", "RollingCactus",
					"SpiderBoulder"]:
				assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).override_failure_message(id).is_equal(id)
		else:
			# Non-floor placed models (candles, lanterns, TikiTorch, music boxes, legacy
			# wooden furniture, ...) use the small-decor pickaxe accumulation path.
			assert_bool(node.is_in_group("floor_models")).is_false()
			assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(id).is_true()
			if id in ["Pot", "PotSnow", "PotJungle", "PotCorrupt", "PotCrimson", "PotDesert"]:
				# Vanilla CheckPot shatters pots and rolls SpawnThingsFromPot loot;
				# pots never drop themselves (covered by PotLootTests/test_pot_system).
				assert_bool(node.is_queued_for_deletion()).override_failure_message(id).is_true()
			else:
				assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).override_failure_message(id).is_equal(id)
		node.free()
		if hanging:
			tool.set_voxel(cell + Vector3i.UP, 0)
		if id.to_lower().ends_with("workbench"):
			assert_bool(player.HasNearbyStation("WorkBench")).is_false()
		count += 1
	assert_int(existing_definitions).is_equal(83)
	assert_int(count).is_greater_equal(1387)
	assert_int(floors).is_equal(1233)
	await Helper.dispose_world(self,world)
