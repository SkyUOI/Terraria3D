extends SceneTree

# Rendered Vulkan showcase for WEAPON-UNDERTAKER-VENUS-MAGNUM:
# 01: Inventory with The Undertaker (800), Venus Magnum (1255) and Musket Balls.
# 02: The Undertaker held viewmodel + hotbar.
# 03: Venus Magnum held viewmodel + hotbar.
# Run: bash scripts/capture-game.sh undertaker-venus-magnum tests/undertaker_venus_magnum_showcase.gd 1280x720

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
	player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(700.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await process_frame
	await process_frame
	await create_timer(1.5).timeout

	# 01: Both guns + ammo in inventory/hotbar.
	for item_id in ["TheUndertaker", "VenusMagnum", "MusketBall", "HighVelocityBullet"]:
		player.GiveItem(item_id, 999 if item_id.ends_with("Bullet") else 1)
	player.SelectItemById("TheUndertaker")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await shot("01_undertaker_venus_inventory")
	ui.SetPlayerInventoryOpen(false)
	player.SetThirdPersonView(false)
	ui.RefreshAllHud()

	# 02: The Undertaker held viewmodel.
	player.ClearMainInventory()
	player.GiveItem("MusketBall", 50)
	player.GiveItem("TheUndertaker", 1)
	player.SelectItemById("TheUndertaker")
	ui.RefreshAllHud()
	await shot("02_the_undertaker_held")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await shot("03_the_undertaker_firing")
	var undertaker_cd := float(player.UseCooldownRemaining)

	# 03: Venus Magnum held viewmodel + firing.
	player.ClearMainInventory()
	player.GiveItem("MusketBall", 50)
	player.GiveItem("VenusMagnum", 1)
	player.SelectItemById("VenusMagnum")
	ui.RefreshAllHud()
	await shot("04_venus_magnum_held")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await shot("05_venus_magnum_firing")
	var venus_cd := float(player.UseCooldownRemaining)
	print("Undertaker/Venus Magnum showcase complete: undertaker_cd=%.4f venus_cd=%.4f" % [
		undertaker_cd, venus_cd])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
