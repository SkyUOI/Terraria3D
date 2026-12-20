extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_all_hanging_banners():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var top := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4,12,0)
	var tool = world.Terrain.get_voxel_tool()
	var support := top + Vector3i.UP
	var stone: int = world.GetBlockModel("Stone")
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with(".res") or not load("res://src/furniture/placed/"+file).has_meta("hanging_banner"):
			continue
		var id := file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id,2)
		player.SelectItemById(id)
		for y in range(-2,2):
			tool.set_voxel(top+Vector3i.UP*y,0)
		assert_bool(player.PlaceSelectedBlockAt(top)).is_false()
		var platform := count%2==1
		tool.set_voxel(support,world.GetBlockModel("WoodPlatform") if platform else stone)
		for i in range(3):
			var occupied := top + Vector3i.DOWN*i
			tool.set_voxel(occupied,stone)
			assert_bool(player.PlaceSelectedBlockAt(top)).is_false()
			tool.set_voxel(occupied,0)
		assert_int(player.CountInventoryItem(id)).is_equal(2)
		assert_bool(player.PlaceSelectedBlockAt(top)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(top)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var node = get_tree().get_nodes_in_group("hanging_banners").back()
		var model = node.get_child(0)
		assert_str(model.mesh.resource_name).is_equal(id)
		assert_bool(model.mesh.get_meta("inventory_icon") is Texture2D).is_true()
		assert_bool(model.material_override is ShaderMaterial).is_true()
		var pin := Vector3(top) + Vector3(0.5,1.75 if platform else 1.0,0.5)
		assert_bool(model.to_global(Vector3(0,model.get_aabb().end.y,0)).is_equal_approx(world.Terrain.to_global(pin))).is_true()
		player.GiveItem("StoneBlock",3)
		player.SelectItemById("StoneBlock")
		for i in range(3):
			assert_bool(player.PlaceSelectedBlockAt(top+Vector3i.DOWN*i)).is_false()
		var before := get_tree().get_nodes_in_group("dropped_item").size()
		assert_bool(player.MineVoxelAt(support,false)).is_true()
		assert_bool(node.is_queued_for_deletion()).is_true()
		var ids := []
		for drop in get_tree().get_nodes_in_group("dropped_item").slice(before):
			ids.append(drop.ItemId)
		assert_int(ids.count(id)).is_equal(1)
		count+=1
	assert_int(count).is_equal(314)
	await Helper.dispose_world(self,world)

func test_wind_and_shelter():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var top := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3,10,0)
	var tool = world.Terrain.get_voxel_tool()
	var backing := top + Vector3i.DOWN + Vector3i.FORWARD
	for cell in [top+Vector3i.UP,backing]:
		tool.set_voxel(cell,world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("RedBanner",1)
	player.SelectItemById("RedBanner")
	assert_bool(player.PlaceSelectedBlockAt(top)).is_true()
	var banner = get_tree().get_nodes_in_group("hanging_banners").back()
	world.WorldEvents.AutoWeatherEnabled = false
	for wind in [0.07,0.8,-0.8]:
		world.WorldEvents.SetWindForTest(wind,wind)
		await get_tree().process_frame
		await get_tree().process_frame
		if wind==0.07:
			assert_float(banner.BannerWind).is_zero()
		else:
			assert_bool(banner.BannerWind*wind>0).is_true()
	world.Walls.PlaceWall(backing,Vector3i.BACK,"WoodWall")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(banner.BannerWind).is_zero()
	world.Walls.RemoveWall(backing,Vector3i.BACK)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(banner.BannerWind<0).is_true()
	world.FluidSystem.AddFluidBox("Water",1,world.Terrain.to_global(Vector3(top+Vector3i.DOWN*2)+Vector3.ONE*0.5),Vector3.ONE*0.5)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(banner.BannerWind).is_zero()
	await Helper.dispose_world(self,world)
