extends SceneTree

# Rendered Vulkan showcase for MAGIC-CHAIN-NETTLE-CRYSTALVILE:
# 01: Inventory with Nettle Burst (788) and Crystal Vile Shard (3051).
# 02/03: Nettle Burst held + full 150-152 vine chain (third-person).
# 04/05: Crystal Vile Shard held + 494->493 crystal chain (third-person).
# Run: bash scripts/capture-game.sh magic-chain-nettle-crystalvile tests/magic_chain_weapons_showcase.gd 1280x720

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
		"magic_projectile", "magic_chain_projectile", "magic_chain_dust",
		"magic_hazard", "dropped_item", "vanilla_dust"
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
	player.ChainNettleInitialUpgradeRollOverrideForTest = 0
	player.ChainCrystalFinalThresholdRollOverrideForTest = 0
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await process_frame
	await process_frame
	await create_timer(1.5).timeout

	# 01: Both chain weapons in inventory.
	for item_id in ["NettleBurst", "CrystalVileShard"]:
		player.GiveItem(item_id, 1)
	player.SelectItemById("NettleBurst")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await shot("01_nettle_crystal_inventory", 0.2)
	ui.SetPlayerInventoryOpen(false)
	ui.RefreshAllHud()

	# 02: Nettle Burst held first-person.
	await clear_combat()
	player.SetThirdPersonView(false)
	select_item(player, ui, "NettleBurst")
	await shot("02_nettle_burst_held", 0.2)

	# 03: Nettle Burst 150-152 chain; fire forward then shift the first-person
	# observer to the side so the 11-12 segment vine is visible lengthwise.
	await clear_combat()
	player.SetThirdPersonView(false)
	for _i in range(4):
		await physics_frame
	select_item(player, ui, "NettleBurst")
	player.UseSelectedItem()
	var cam := root.get_camera_3d()
	if cam != null:
		player.global_position = player.global_position + (
			cam.global_basis.x.normalized() * 3.0 +
			cam.global_basis.z.normalized() * 1.5 + Vector3.UP * 0.35)
	await shot("03_nettle_burst_chain", 0.58)

	# 04: Crystal Vile Shard held first-person.
	await clear_combat()
	player.SetThirdPersonView(false)
	select_item(player, ui, "CrystalVileShard")
	await shot("04_crystal_vile_shard_held", 0.2)

	# 05: Crystal Vile Shard 494->493 chain viewed from a shifted side observer.
	await clear_combat()
	player.SetThirdPersonView(false)
	for _i in range(4):
		await physics_frame
	select_item(player, ui, "CrystalVileShard")
	player.UseSelectedItem()
	var cam2 := root.get_camera_3d()
	if cam2 != null:
		player.global_position = player.global_position + (
			cam2.global_basis.x.normalized() * 2.6 +
			cam2.global_basis.z.normalized() * 1.2 + Vector3.UP * 0.35)
	await shot("05_crystal_vile_shard_chain", 0.36)

	print("Nettle/Crystal chain showcase complete: nettle=%d crystal=%d" % [
		int(player.NettleBurstCastsForTest), int(player.CrystalVileShardCastsForTest)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
