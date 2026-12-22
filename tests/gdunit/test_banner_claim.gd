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

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> bool:
	var npc := _find_npc(type_id)
	if npc == null:
		return false
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0,0.0,0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7,0.0,-2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP*0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	return ui.TryTalkAt(center)

func enemy_for(world, id: String):
	var enemy = load("res://src/entities/enemies/green_slime.tscn").instantiate()
	enemy.TypeId = id
	enemy.Player = world.Player
	enemy.position = world.Player.global_position+Vector3.UP*5
	world.add_child(enemy)
	enemy.set_physics_process(false)
	enemy.Ai.set_physics_process(false)
	return enemy

func _push_joy(button: int) -> void:
	var ev := InputEventJoypadButton.new()
	ev.device = 0
	ev.button_index = button
	ev.pressed = true
	get_tree().root.push_input(ev,true)
	await get_tree().process_frame
	await get_tree().process_frame
	var release := InputEventJoypadButton.new()
	release.device = 0
	release.button_index = button
	release.pressed = false
	get_tree().root.push_input(release,true)
	await get_tree().process_frame

func test_guide_mode_and_gamepad_banner_navigation():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var ui = world.MainGameUi
	world.get_node("SpawnManager/SpawnTimer").stop()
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
	player.ClearMainInventory()
	for _i in 50:
		var enemy = enemy_for(world,"Zombie")
		enemy.TakeDamage(9999,Vector3.ZERO,0.0,0)
	for _i in 10:
		var enemy = enemy_for(world,"DoctorBones")
		enemy.TakeDamage(9999,Vector3.ZERO,0.0,0)
	assert_int(player.BannerClaims("ZombieBanner")).is_equal(1)
	assert_int(player.BannerClaims("DoctorBonesBanner")).is_equal(1)

	# Enter Guide crafting lookup: the banner toggle must hide while guide search is active.
	var guide_found := false
	for _i in 120:
		if _find_npc("Guide") != null:
			guide_found = true
			break
		await get_tree().physics_frame
	assert_bool(guide_found).is_true()
	assert_bool(await _talk_to(ui,player,"Guide")).is_true()
	var craft_button := ui.find_child("Craft",true,false) as Button
	assert_object(craft_button).is_not_null()
	if craft_button != null:
		craft_button.emit_signal("pressed")
		await get_tree().process_frame
		await get_tree().process_frame
	assert_bool(ui.RecipePanelOpen).is_true()
	assert_bool(ui.BannerToggleVisible).is_false()
	assert_bool(ui.BannerPageOpen).is_false()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await get_tree().process_frame

	# Open inventory and banner page, then navigate grid with gamepad D-pad and claim with A.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(ui.BannerToggleVisible).is_true()
	var toggle = ui.find_child("BannerToggle",true,false)
	assert_object(toggle).is_not_null()
	if toggle != null:
		toggle.pressed.emit()
		await get_tree().process_frame
		await get_tree().process_frame
	assert_bool(ui.BannerPageOpen).is_true()
	assert_int(ui.BannerClaimableCount).is_equal(2)
	var first_item := str(ui.BannerFocusedItem)
	assert_bool(first_item == "ZombieBanner" or first_item == "DoctorBonesBanner").is_true()
	await _push_joy(JOY_BUTTON_Y)
	assert_bool(ui.BannerGridOpen).is_true()
	assert_int(ui.BannerGridFocusIndex).is_equal(0)
	await _push_joy(JOY_BUTTON_DPAD_RIGHT)
	assert_int(ui.BannerGridFocusIndex).is_equal(1)
	var second_item := str(ui.BannerFocusedItem)
	assert_bool(second_item != first_item).is_true()
	await _push_joy(JOY_BUTTON_DPAD_LEFT)
	assert_int(ui.BannerGridFocusIndex).is_equal(0)
	await _push_joy(JOY_BUTTON_A)
	assert_bool(ui.BannerGridOpen).is_false()
	assert_str(str(ui.BannerFocusedItem)).is_equal(first_item)
	await _push_joy(JOY_BUTTON_A)
	assert_int(player.BannerClaims(first_item)).is_equal(0)
	assert_int(player.BannerClaims(second_item)).is_equal(1)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(player.CountInventoryItem(first_item)).is_equal(1)
	await Helper.dispose_world(self,world)
