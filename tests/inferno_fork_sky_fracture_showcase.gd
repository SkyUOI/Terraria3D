extends SceneTree

# Rendered Vulkan showcase for MAGIC-INFERNOFORK-FIELD-SKYFRACTURE:
# 01: Inventory with Inferno Fork (1445) and Sky Fracture (3787).
# 02/03: Inferno Fork 295 held + lingering Projectile 296 dust field.
# 04/05: Sky Fracture held + Projectile 660 first-update dust burst.
# Run: bash scripts/capture-game.sh infernofork-skyfracture tests/inferno_fork_sky_fracture_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.2) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(2):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func clear_combat() -> void:
	for group_name in [
		"magic_projectile", "inferno_fork_field", "inferno_fork_field_dust",
		"sky_fracture_spawn", "magic_hazard", "vanilla_dust", "dropped_item"
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	for _i in range(2):
		await process_frame
	await physics_frame

func select_item(player: CharacterBody3D, ui: Control, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()
	player.Mana = 500
	ui.RefreshAllHud()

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
	player.global_position = Vector3(player.global_position.x, 160.0, player.global_position.z - 10.0)
	for _i in range(4):
		await physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.Mana = 500
	player.ManaMax = 500
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await process_frame
	await process_frame
	await create_timer(1.5).timeout

	for item_id in ["InfernoFork", "SkyFracture"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("InfernoFork")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await shot("01_infernofork_skyfracture_inventory", 0.2)
	ui.SetPlayerInventoryOpen(false)
	player.SetThirdPersonView(false)
	ui.RefreshAllHud()

	# 02: Inferno Fork held.
	await clear_combat()
	select_item(player, ui, "InfernoFork")
	await shot("02_inferno_fork_held", 0.15)

	# 03: Fire and trigger 295 death -> 296 lingering dust field.
	player.UseSelectedItem()
	for _i in range(5):
		await physics_frame
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "InfernoFork":
			node.FinishProjectile()
			break
	await shot("03_inferno_fork_field296", 0.24)

	# 04: Sky Fracture held.
	await clear_combat()
	select_item(player, ui, "SkyFracture")
	await shot("04_sky_fracture_held", 0.15)

	# 05: Sky Fracture Projectile 660 with first-update dust burst.
	player.UseSelectedItem()
	await shot("05_sky_fracture_fired", 0.015)

	print("Inferno Fork/Sky Fracture showcase complete")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
