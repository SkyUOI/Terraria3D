extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func enemy_for(world, id: String):
	var enemy = load("res://src/entities/enemies/green_slime.tscn").instantiate()
	enemy.TypeId = id
	enemy.Player = world.Player
	enemy.position = world.Player.global_position+Vector3.UP*5
	world.add_child(enemy)
	enemy.set_physics_process(false)
	enemy.Ai.set_physics_process(false)
	return enemy

func test_thresholds_and_shared_credits():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var total := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		var item := file.get_basename()
		if player.BannerThreshold(item)==0:
			continue
		assert_int(player.BannerThreshold(item)).is_equal({
			"MothBanner":25, "NypmhBanner":25, "ClownBanner":25, "BlueCultistArcherBanner":25,
			"BlueCultistCasterBanner":25, "DevourerBanner":25, "DoctorBonesBanner":10, "HellhoundBanner":100,
			"IceGolemBanner":25, "PaladinBanner":25, "PinkyBanner":25, "PoltergeistBanner":100,
			"RuneWizardBanner":10, "ScarecrowBanner":150, "SplinterlingBanner":150,
			"TheGroomBanner":10, "TimBanner":10, "ZombieElfBanner":100,
			"GoblinSummonerBanner":25, "MothronBanner":25, "NailheadBanner":25,
			"PirateCaptainBanner":25, "SandElementalBanner":25, "DD2GoblinBomberBanner":500,
			"DD2GoblinBanner":1000, "DD2SkeletonBanner":150, "DD2DrakinBanner":100,
			"DD2KoboldFlyerBanner":100, "DD2KoboldBanner":200, "DD2WyvernBanner":200,
			"DD2JavelinThrowerBanner":200, "TheBrideBanner":10, "ZombieMermanBanner":25,
			"EyeballFlyingFishBanner":25, "BloodEelBanner":25, "GoblinSharkBanner":25,
			"BloodNautilusBanner":10, "GnomeBanner":25, "BigMimicCorruptionBanner":25,
			"BigMimicCrimsonBanner":25, "BigMimicHallowBanner":25
		}.get(item,50))
		var mesh = load("res://src/furniture/placed/"+file)
		assert_bool(mesh.get_meta("hanging_banner")).is_true()
		assert_str(mesh.resource_name).is_equal(item)
		total+=1
	assert_int(total).is_equal(292)
	var start := get_tree().get_nodes_in_group("dropped_item").size()
	for i in range(100):
		var enemy = enemy_for(world,"Zombie" if i%2==0 else "BaldZombie")
		enemy.TakeDamage(9999,Vector3.ZERO,0.0,i%4)
		enemy.TakeDamage(9999,Vector3.ZERO,0.0,0)
		assert_int(player.BannerKills("ZombieBanner")).is_equal(i+1)
		assert_int(get_tree().get_nodes_in_group("dropped_item").size()).is_equal(start)
		assert_int(player.BannerClaims("ZombieBanner")).is_equal(floori((i+1)/50.0))
	for i in range(25):
		enemy_for(world,"Clown").TakeDamage(9999,Vector3.ZERO,0.0,0)
	for id in ["ChatteringTeethBomb","GreenSlime","ZombieRaincoat"]:
		enemy_for(world,id).TakeDamage(9999,Vector3.ZERO,0.0,0)
	enemy_for(world,"Zombie").TakeDamage(9999,Vector3.ZERO,0.0,5)
	assert_int(player.BannerKills("ZombieBanner")).is_equal(100)
	assert_int(player.BannerKills("RaincoatZombieBanner")).is_equal(1)
	assert_int(player.BannerKills("SlimeBanner")).is_zero()
	assert_int(player.BannerKills("ClownBanner")).is_equal(25)
	var drops := get_tree().get_nodes_in_group("dropped_item")
	assert_int(drops.size()).is_equal(start)
	assert_int(player.BannerClaims("ClownBanner")).is_equal(1)
	assert_int(player.BannerKills("GreenSlimeBanner")).is_equal(1)
	for i in 10:
		enemy_for(world,"DoctorBones").TakeDamage(9999,Vector3.ZERO,0.0,0)
	assert_int(player.BannerClaims("DoctorBonesBanner")).is_equal(1)
	assert_int(player.BannerClaims("BlueCultistFighterBanner")).is_zero()
	await Helper.dispose_world(self,world)

func test_actual_damage_and_non_stacking():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var top := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(4,10,0)
	var tool = world.Terrain.get_voxel_tool()
	player.ClearMainInventory()
	player.GiveItem("ZombieBanner",2)
	player.SelectItemById("ZombieBanner")
	for dx in range(2):
		var cell := top+Vector3i.RIGHT*dx
		tool.set_voxel(cell+Vector3i.UP,world.GetBlockModel("Stone"))
		assert_bool(player.PlaceSelectedBlockAt(cell)).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("MonsterBanner")).is_true()
	assert_bool(player.HasBannerFor("BaldZombie")).is_true()
	assert_bool(player.HasBannerFor("ZombieRaincoat")).is_false()
	for difficulty in ["Classic","Expert","Master"]:
		world.SetWorldDifficulty(difficulty)
		for id in ["Zombie","BaldZombie","ZombieRaincoat"]:
			var enemy = enemy_for(world,id)
			enemy.Health.Defense = 4
			enemy.Health.MaxHealth = 100
			enemy.Health.CurrentHealth = 100
			enemy.TakeDamage(11,Vector3.ZERO,0.0,1)
			var expected := 11 if id=="ZombieRaincoat" else (16 if difficulty=="Classic" else 22)
			assert_int(enemy.Health.CurrentHealth).is_equal(102-expected)
			enemy.queue_free()
	player.InvincibilityTime = 0.0
	player.Godmode = false
	for difficulty in ["Classic","Expert","Master"]:
		world.SetWorldDifficulty(difficulty)
		for id in ["BaldZombie","ZombieRaincoat"]:
			var enemy = enemy_for(world,id)
			enemy.ContactDamage = 21
			var hp: int = player.Health
			for child in enemy.get_children():
				if child is Area3D and child.name=="ContactArea":
					child.body_entered.emit(player)
			var expected := 21 if id=="ZombieRaincoat" else (15 if difficulty=="Classic" else 10)
			assert_int(hp-player.Health).is_equal(expected)
			player.Health = hp
			enemy.queue_free()
	var origin = player.global_position
	player.global_position = world.Terrain.to_global(Vector3(top+Vector3i.BACK*84))
	assert_bool(player.HasBannerFor("Zombie")).is_true()
	player.global_position += Vector3.BACK*0.5
	assert_bool(player.HasBannerFor("Zombie")).is_false()
	player.global_position = origin
	player.MineVoxelAt(top,false)
	assert_bool(player.HasBannerFor("Zombie")).is_true()
	player.MineVoxelAt(top+Vector3i.RIGHT,false)
	assert_bool(player.HasBannerFor("Zombie")).is_false()
	await get_tree().create_timer(0.08).timeout
	assert_bool(player.HasBuff("MonsterBanner")).is_false()
	await Helper.dispose_world(self,world)

func test_old_ones_army_reduced_banner_strength():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var top := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4,10,0)
	world.Terrain.get_voxel_tool().set_voxel(top+Vector3i.UP,world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("DD2GoblinBanner",1)
	player.SelectItemById("DD2GoblinBanner")
	assert_bool(player.PlaceSelectedBlockAt(top)).is_true()
	player.InvincibilityTime = 0.0
	player.Godmode = false
	for difficulty in ["Classic","Expert","Master"]:
		world.SetWorldDifficulty(difficulty)
		for id in ["Dd2Enemy_552","DD2GoblinT2","Dd2Enemy_554"]:
			assert_bool(player.HasBannerFor(id)).is_true()
			var enemy = enemy_for(world,id)
			enemy.Health.Defense = 0
			enemy.Health.MaxHealth = 100
			enemy.Health.CurrentHealth = 100
			enemy.TakeDamage(50,Vector3.ZERO,0.0,0)
			assert_int(enemy.Health.CurrentHealth).is_equal(45 if difficulty=="Classic" else 40)
			enemy.ContactDamage = 60
			var hp: int = player.Health
			for child in enemy.get_children():
				if child is Area3D and child.name=="ContactArea":
					child.body_entered.emit(player)
			# ItemID.BannerEffect uses float32. 60 * 0.9166666269 truncates to 54.
			assert_int(hp-player.Health).is_equal(54 if difficulty=="Classic" else 50)
			player.Health = hp
			enemy.Health._process(1.0)
			enemy.TakeDamage(100,Vector3.ZERO,0.0,0)
	assert_int(player.BannerKills("DD2GoblinBanner")).is_equal(9)
	assert_bool(player.HasBannerFor("Dd2Enemy_555")).is_false()
	await Helper.dispose_world(self,world)
