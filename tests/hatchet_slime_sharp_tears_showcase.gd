extends SceneTree

# Rendered Vulkan showcase for WEAPON-HATCHET-SLIME-SHARPTEARS:
# 01: Inventory with Possessed Hatchet (1122), Slime Gun (2610), Sharp Tears (4270).
# 02/03: Possessed Hatchet held and flying (Projectile 182 + trail/hotbar).
# 04/05: Slime Gun held and blue slime spray (Projectile 406 dust).
# 06/07: Sharp Tears held and red blade field (Projectile 756 frames).
# Run: bash scripts/capture-game.sh hatchet-slime-sharp tests/hatchet_slime_sharp_tears_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.3) -> void:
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
		"boomerang_projectile", "slime_gun_projectile", "sharp_tears_projectile",
		"magic_projectile", "magic_hazard", "dropped_item", "vanilla_dust",
		"sharp_tears_dust", "slimegun_dust", "slimegun_splatter", "slimegun_slimed_vfx"
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	for _i in range(2):
		await process_frame
	await physics_frame

func select_item(player: CharacterBody3D, ui: Control, item_id: String, ammo_id: String = "") -> void:
	player.ClearMainInventory()
	if not ammo_id.is_empty():
		player.GiveItem(ammo_id, 50)
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()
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
	# Capture in open sky well above surface hills and tree canopy so all three
	# projectiles stay visible regardless of the generated world seed.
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

	# 01: All three batch items in inventory/hotbar.
	for item_id in ["PossessedHatchet", "SlimeGun", "SharpTears"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("PossessedHatchet")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await shot("01_hatchet_slime_sharp_inventory", 0.2)
	ui.SetPlayerInventoryOpen(false)
	player.SetThirdPersonView(false)
	ui.RefreshAllHud()

	# 02/03: Possessed Hatchet held + homing boomerang in flight.
	await clear_combat()
	select_item(player, ui, "PossessedHatchet")
	await shot("02_possessed_hatchet_held", 0.15)
	player.UseSelectedItem()
	await shot("03_possessed_hatchet_flying", 0.08)

	# 04/05: Slime Gun held + Projectile 406 blue dust spray.
	await clear_combat()
	player.SlimeGunAi1OverrideForTest = 1.5
	select_item(player, ui, "SlimeGun")
	await shot("04_slime_gun_held", 0.15)
	player.UseSelectedItem()
	await shot("05_slime_gun_spray", 0.015)

	# 06/07: Sharp Tears held + Projectile 756 blade field.
	await clear_combat()
	player.SharpTearsScaleOverrideForTest = 1.0
	select_item(player, ui, "SharpTears")
	await shot("06_sharp_tears_held", 0.15)
	player.Mana = 500
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await shot("07_sharp_tears_blade", 0.12)
	print("Hatchet/Slime/Sharp Tears showcase complete: casts=%d slime_shots=%d" % [
		int(player.SharpTearsCastsForTest), int(player.SlimeGunShotsFiredForTest)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
