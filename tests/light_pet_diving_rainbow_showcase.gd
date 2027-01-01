extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-LIGHTPETS-DIVING-RAINBOWCURSOR:
# 01: Diving Helmet head armor equipped (third person) + inventory items.
# 02: Suspicious Looking Tentacle Projectile 650 light pet following the player.
# 03: Rainbow Cursor equipped in accessory slot with inventory open + rainbow color log.
# Run: bash scripts/capture-game.sh lightpets-diving-rainbow tests/light_pet_diving_rainbow_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for action in ["jump", "move_left", "move_right", "move_forward", "move_back"]:
		Input.action_release(action)
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(700.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await process_frame
	await process_frame
	await create_timer(1.5).timeout

	# 01: Diving Helmet equipped as head armor + inventory row.
	player.GiveItem("DivingHelmet", 1)
	player.EquipSelectedArmor("DivingHelmet")
	player.SelectItemById("DivingHelmet")
	player.SetThirdPersonView(true)
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await shot("01_diving_helmet_head_armor")
	var helmet_id := str(player.GetEquippedArmorId(0))
	var defense := int(player.EffectiveDefense)

	# 02: Suspicious Looking Tentacle light pet in world.
	ui.SetPlayerInventoryOpen(false)
	player.ClearMainInventory()
	player.GiveItem("SuspiciousLookingTentacle", 1)
	player.SelectItemById("SuspiciousLookingTentacle")
	await create_timer(0.8).timeout
	await shot("02_suspicious_looking_tentacle_light_pet")
	var tentacle_visible := bool(player.IsTentacleLightPetVisible())
	var tentacle_sprite := str(player.SpecialEquip.TentacleLightPetSpriteName)
	var tentacle_pos: Vector3 = player.SpecialEquip.TentacleLightPetPosition

	# 03: Rainbow Cursor in accessory slot with inventory visible.
	player.ClearEquippedGear()
	player.GiveItem("DivingHelmet", 1)
	player.EquipSelectedArmor("DivingHelmet")
	player.ClearMainInventory()
	for item_id in ["DivingHelmet", "SuspiciousLookingTentacle", "RainbowCursor", "DivingGear", "Flipper"]:
		player.GiveItem(item_id, 1)
	player.GiveItem("RainbowCursor", 1)
	player.EquipAccessory("RainbowCursor")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	ui.AdvanceRainbowCursorForTest(0.25)
	await shot("03_rainbow_cursor_inventory")
	var rainbow_color: Color = ui.EffectiveCursorColorForTest
	var rainbow_active := bool(player.HasRainbowCursorEffect)
	print("Light pets/diving/rainbow showcase complete: helmet=%s def=%d tentacle=%s sprite=%s pos=%s rainbow=%s color=%s" % [
		helmet_id, defense, str(tentacle_visible), tentacle_sprite, str(tentacle_pos),
		str(rainbow_active), str(rainbow_color)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
