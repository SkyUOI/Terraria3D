extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_all_wall_decorations():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3,8,0)
	var tool = world.Terrain.get_voxel_tool()
	var normals := [Vector3i.BACK,Vector3i.LEFT,Vector3i.FORWARD,Vector3i.RIGHT]
	var styles := {}
	var paintings := 0
	var decor := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not player.IsWallDecoration(file.get_basename()):
			continue
		var id := file.get_basename()
		var normal: Vector3i = normals[styles.size()%4]
		var across := Vector3i(normal.z,0,-normal.x)
		var edge := center + across + Vector3i.DOWN
		player.ClearMainInventory()
		player.GiveItem(id,2)
		assert_bool(player.SelectItemById(id)).is_true()
		for x in range(-2,5):
			for y in range(-1,3):
				var cell := center + across*x + Vector3i.UP*y
				tool.set_voxel(cell,world.GetBlockModel("Stone"))
				tool.set_voxel(cell+normal,0)
				if cell != edge:
					world.Walls.PlaceWall(cell,normal,"StoneWall")
		assert_bool(player.PlaceSelectedDecorationOnWall(center,Vector3i.UP)).is_false()
		assert_bool(player.PlaceSelectedDecorationOnWall(center,normal)).is_false()
		world.Walls.PlaceWall(edge,normal,"WoodWall")
		tool.set_voxel(edge+normal,world.GetBlockModel("Stone"))
		assert_bool(player.PlaceSelectedDecorationOnWall(center,normal)).is_false()
		tool.set_voxel(edge+normal,0)
		assert_int(player.CountInventoryItem(id)).is_equal(2)
		assert_bool(player.PlaceSelectedDecorationOnWall(center,normal)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedDecorationOnWall(center+across,normal)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var trophy = get_tree().get_nodes_in_group("placed_moon_boss_trophy").back()
		assert_str(trophy.ItemId).is_equal(id)
		if trophy.Kind == "Painting":
			paintings += 1
			assert_str(trophy.BossType).is_empty()
			assert_bool(trophy.IsRelic).is_false()
		if trophy.Kind == "WallDecor":
			decor += 1
			assert_str(trophy.BossType).is_empty()
			assert_bool(trophy.IsRelic).is_false()
			assert_bool(trophy.StyleIndex in [16,17,41,42,43,44,45,46,47,48,49,92]).is_true()
		styles[[trophy.TextureName,trophy.StyleIndex]] = true
		var large: bool = trophy.TextureName == "Tiles_242"
		if large:
			assert_int(trophy.TrophyFrameColumn*27+trophy.TrophyFrameRow).is_equal(trophy.StyleIndex)
			for x in range(-3,5):
				for y in range(-2,4):
					var covered: bool = trophy.CoversCell(center+normal+across*x+Vector3i.UP*y)
					assert_bool(covered).is_equal(x>=-2 and x<=3 and y>=-1 and y<=2)
		var portrait: bool = trophy.TextureName == "Tiles_245"
		assert_bool(trophy.CoversCell(center+normal-across)).is_equal(not portrait)
		assert_bool(trophy.CoversCell(center+normal+Vector3i.UP)).is_equal(trophy.TextureName != "Tiles_246")
		assert_bool(trophy.global_basis.z.is_equal_approx(Vector3(normal))).is_true()
		var model = trophy.get_child(0)
		assert_bool(model.mesh is ArrayMesh).is_true()
		assert_bool(model.mesh.get_meta("inventory_icon") is Texture2D).is_true()
		assert_bool(model.position.is_equal_approx(Vector3(0.25 if portrait or large or trophy.TextureName == "Tiles_241" else 0.0,-0.75,0))).is_true()
		if id=="Catacomb":
			assert_int(trophy.StyleIndex).is_zero()
			assert_bool(trophy.CoversCell(center+normal+across*2+Vector3i.UP)).is_true()
			assert_bool(trophy.CoversCell(center+normal+across*3)).is_false()
			for style in range(1,9):
				var variant_mesh = model.mesh.get_meta("style_%d"%style)
				assert_str(variant_mesh.resource_name).is_equal("Catacomb_%d"%style)
				assert_bool(is_zero_approx(variant_mesh.get_aabb().position.z)).is_true()
		if id=="StrangeGrowth" and trophy.StyleIndex!=15:
			assert_str(model.mesh.resource_name).is_equal("StrangeGrowth_%d"%trophy.StyleIndex)
		else:
			assert_str(model.mesh.resource_name).is_equal(id)
		if id in ["BloodyGoblet","StickmanVsTerrTerr","BloodMoonCountess","HoplitePizza"]:
			assert_int(model.mesh.surface_get_material(0).transparency).is_equal(BaseMaterial3D.TRANSPARENCY_ALPHA_DEPTH_PRE_PASS)
		assert_bool(is_equal_approx(model.scale.x,0.0625)).is_true()
		assert_bool(is_zero_approx(model.mesh.get_aabb().position.z)).is_true()
		var count := get_tree().get_nodes_in_group("dropped_item").size()
		world.Walls.RemoveWall(edge,normal)
		world.Walls.RemoveWall(center,normal)
		assert_bool(trophy.is_queued_for_deletion()).is_true()
		assert_int(get_tree().get_nodes_in_group("dropped_item").size()).is_equal(count+1)
		assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).is_equal(id)
		world.Walls.ClearWalls()
	assert_int(styles.size()).is_equal(250)
	assert_int(decor).is_equal(12)
	assert_int(paintings).is_equal(198)
	await Helper.dispose_world(self,world)

func test_exact_six_cells_and_strange_growth():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4,8,0)
	var tool = world.Terrain.get_voxel_tool()
	var variants := {}
	for id in ["DemonsEye","StrangeGrowth"]:
		var portrait: bool = id == "StrangeGrowth"
		for x in range(0 if portrait else -1,2):
			for y in range(-1,2 if portrait else 1):
				var cell := center + Vector3i(x,y,0)
				tool.set_voxel(cell,world.GetBlockModel("Stone"))
				tool.set_voxel(cell+Vector3i.BACK,0)
				world.Walls.PlaceWall(cell,Vector3i.BACK,"WoodWall")
		for i in (128 if portrait else 1):
			player.ClearMainInventory()
			player.GiveItem(id,1)
			player.SelectItemById(id)
			assert_bool(player.PlaceSelectedBlockAt(center+Vector3i.BACK)).is_true()
			var mounted = get_tree().get_nodes_in_group("placed_moon_boss_trophy").back()
			if portrait:
				assert_bool(mounted.StyleIndex in [15,16,17,18]).is_true()
				variants[mounted.StyleIndex] = mounted.get_child(0).mesh.resource_name
			mounted.free()
			if variants.size()==4:
				break
		world.Walls.ClearWalls()
	assert_int(variants.size()).is_equal(4)
	await Helper.dispose_world(self,world)
