extends SceneTree

func _initialize():
	run.call_deferred()

func run():
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player = world.Player
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	var size := OS.get_environment("T3_CAPTURE_SIZE").split("x")
	if size.size()==2:
		root.borderless = true
		root.size = Vector2i(int(size[0]),int(size[1]))
		await process_frame
		await process_frame
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(0,40,-6)
	var center: Vector3 = world.Terrain.to_global(Vector3(base)+Vector3(0.5,-1,0.5))
	player.global_position = center+Vector3.BACK*8
	var active = root.get_camera_3d()
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center+Vector3(0,0,3.65 if root.size.x!=1024 else 4.3)
	camera.look_at(center)
	camera.make_current()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(540)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetWindForTest(0,0)
	await create_timer(4.0).timeout
	player.ClearMainInventory()
	for x in range(-7,8):
		var support := "StoneBlock" if x<0 else "WoodPlatform"
		player.GiveItem(support,1)
		if not player.SelectItemById(support) or not player.PlaceSelectedBlockAt(base+Vector3i.RIGHT*x):
			push_error("Support "+support)
			quit(1)
			return
	await create_timer(2.5).timeout
	var ids := ["ZombieBanner","GoblinSummonerBanner","MedusaBanner","DD2GoblinBanner","BloodNautilusBanner","OrcaBanner","WaterBoltMimicBanner"]
	for i in 50:
		kill(world,"Zombie" if i%2==0 else "BaldZombie")
	var output := OS.get_environment("SCREENSHOT_DIR")
	for i in 20:
		kill(world,"DoctorBones")
	var ui = world.MainGameUi
	ui.SetPlayerInventoryOpen(true)
	await create_timer(0.6).timeout
	var toggle = ui.find_child("BannerToggle",true,false)
	if not toggle.is_visible_in_tree() or player.BannerClaims("ZombieBanner")!=1 or player.BannerClaims("DoctorBonesBanner")!=2:
		push_error("Missing banner claims")
		quit(1)
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("notice.png"))
	await click(toggle.get_global_rect().get_center())
	print("Banner page ",ui.find_child("BannerPage",true,false).visible)
	await click(toggle.get_global_rect().get_center())
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("grid.png"))
	var cell = ui.find_child("BannerClaim_0",true,false)
	print("Banner grid ", cell.get_global_rect(), cell.visible, cell.is_visible_in_tree(), toggle.get_global_rect())
	if not cell.is_visible_in_tree() or cell.position.x!=310:
		push_error("Grid failed")
		quit(1)
		return
	await click(cell.get_global_rect().get_center())
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("claim.png"))
	await click(cell.get_global_rect().get_center(),MOUSE_BUTTON_RIGHT)
	await process_frame
	if not ui.find_child("CursorHeldItem",true,false).is_visible_in_tree():
		push_error("Invisible banner on cursor")
		quit(1)
		return
	await click(cell.get_global_rect().get_center())
	if player.BannerClaims("ZombieBanner")!=0 or player.BannerClaims("DoctorBonesBanner")!=2:
		push_error("Cursor claim or incompatible stack failed")
		quit(1)
		return
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	if player.CountInventoryItem("ZombieBanner")!=1:
		push_error("Banner pickup")
		quit(1)
		return
	var pins := {}
	for i in ids.size():
		var support := base+Vector3i.RIGHT*(i*2-6)
		if i!=0:
			player.GiveItem(ids[i],1)
		player.SelectItemById(ids[i])
		active.global_position = world.Terrain.to_global(Vector3(support)+Vector3(0.5,-5,0.5))
		active.look_at(active.global_position+Vector3.UP,Vector3.FORWARD)
		player.UseSelectedItem()
		if get_nodes_in_group("hanging_banners").size()!=i+1:
			push_error("Ray failed "+ids[i])
			quit(1)
			return
		var flag = get_nodes_in_group("hanging_banners").back()
		pins[flag.FurnitureId] = flag.global_position
	await create_timer(3).timeout
	if not player.HasBuff("MonsterBanner") or not player.HasBannerFor("Zombie") or player.HasBannerFor("ZombieRaincoat"):
		push_error("Wrong banner effect")
		quit(1)
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("mounted.png"))
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	var event := InputEventMouseMotion.new()
	var icon = world.MainGameUi.find_child("BuffIcon_0",true,false)
	event.position = icon.get_global_rect().get_center()
	event.global_position = event.position
	root.push_input(event,true)
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("buff.png"))
	var tip = world.MainGameUi.find_child("BuffTooltipText",true,false)
	print("Banner tooltip ",tip.text)
	if not tip.is_visible_in_tree() or not TranslationServer.translate("NPCs.NPCName.Zombie") in tip.text or "NPCs.NPCName." in tip.text:
		push_error("No progress tooltip")
		quit(1)
		return
	for i in 24:
		kill(world,"Clown")
	world.SaveAllState()
	world.queue_free()
	await create_timer(0.4).timeout
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.Player
	for i in 900:
		await physics_frame
		if player.Enable:
			break
	if player.BannerClaims("DoctorBonesBanner")!=2 or player.BannerClaims("ZombieBanner")!=0 or player.BannerKills("ZombieBanner")!=50 or player.BannerKills("ClownBanner")!=24 or get_nodes_in_group("creature_banners").size()!=7:
		push_error("Tally or banner lost")
		quit(1)
		return
	kill(world,"Clown")
	if player.BannerClaims("ClownBanner")!=1 or player.BannerKills("ClownBanner")!=25:
		push_error("25th kill after reload")
		quit(1)
		return
	world.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Banner milestones, shared kill counter, pickup, placement, buff, reward and reload passed")
	quit()

func kill(world, id: String):
	var enemy = load("res://src/entities/enemies/green_slime.tscn").instantiate()
	enemy.TypeId = id
	enemy.Player = world.Player
	enemy.position = world.Player.global_position
	world.add_child(enemy)
	enemy.TakeDamage(9999,Vector3.ZERO,0.0,0)

func click(point: Vector2, button := MOUSE_BUTTON_LEFT, shift := false) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	await process_frame
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = button
		event.pressed = down
		event.shift_pressed = shift
		root.push_input(event, true)
		await process_frame
	await process_frame
