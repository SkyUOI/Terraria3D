extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_event_aliases_projectile_and_claim():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	player.ClearMainInventory()
	world.SetWorldDifficulty("Classic")
	player.InvincibilityTime = 0.0
	player.Godmode = false
	var top := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(4,10,0)
	world.Terrain.get_voxel_tool().set_voxel(top+Vector3i.UP,world.GetBlockModel("Stone"))
	player.GiveItem("ElfArcherBanner",1)
	player.SelectItemById("ElfArcherBanner")
	assert_bool(player.PlaceSelectedBlockAt(top)).is_true()
	assert_bool(player.HasBannerFor("MoonEnemy_350")).is_true()
	for source in ["MoonEnemy_350","MoonEnemy_347",""]:
		var shot = load("res://src/items/BossHazardProjectile.cs").new()
		shot.TargetPlayer = player
		shot.Damage = 21
		shot.BannerSource = source
		shot.DisableTerrainCollision = true
		shot.position = player.global_position+Vector3.UP*0.7
		world.add_child(shot)
		var hp: int = player.Health
		shot._physics_process(0.001)
		assert_int(hp-player.Health).is_equal(15 if source=="MoonEnemy_350" else 21)
		player.Health = hp
	for npc in [305,314]:
		var enemy = world.WorldEvents.SpawnMoonEventEnemyForTest(npc,player.global_position+Vector3.UP*5)
		for i in 4:
			if not enemy.is_queued_for_deletion():
				enemy.TakeDamage(9999,Vector3.ZERO,0.0,0)
	assert_int(player.BannerKills("ScarecrowBanner")).is_equal(2)
	var ui = world.MainGameUi
	ui.SetPlayerInventoryOpen(true)
	var toggle = ui.find_child("BannerToggle",true,false)
	assert_bool(toggle.visible).is_false()
	for i in 20:
		var enemy = load("res://src/entities/enemies/green_slime.tscn").instantiate()
		enemy.TypeId = "DoctorBones"
		enemy.Player = player
		enemy.position = player.global_position+Vector3.UP*5
		world.add_child(enemy)
		enemy.TakeDamage(9999,Vector3.ZERO,0.0,0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(toggle.visible).is_true()
	toggle.pressed.emit()
	var cell = ui.find_child("BannerClaim_0",true,false)
	for i in 2:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT if i==0 else MOUSE_BUTTON_RIGHT
		event.pressed = true
		cell.gui_input.emit(event)
		event.pressed = false
		cell.gui_input.emit(event)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(player.BannerClaims("DoctorBonesBanner")).is_equal(1-i)
	assert_bool(toggle.visible).is_false()
	ui.SetPlayerInventoryOpen(false)
	assert_int(player.CountInventoryItem("DoctorBonesBanner")).is_equal(2)
	await Helper.dispose_world(self,world)
