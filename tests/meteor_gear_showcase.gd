extends SceneTree

# Rendered Vulkan showcase for vanilla Meteorite gear and Meteorite Brick:
# 01: Hotbar/inventory icons for Meteor Helmet/Suit/Leggings, Meteor Hamaxe and Meteorite Brick.
# 02: Equipped Meteor armor set in the inventory/equipment screen.
# 03: Built Meteorite Brick wall with the authentic Tiles_370 texture and gear hotbar.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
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
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await process_frame
	await process_frame
	await create_timer(2.5).timeout

	var ui = world.get_node("MainGameUI")
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	player.GiveItem("MeteorHelmet", 1)
	player.GiveItem("MeteorSuit", 1)
	player.GiveItem("MeteorLeggings", 1)
	player.GiveItem("MeteorHamaxe", 1)
	player.GiveItem("MeteoriteBrick", 64)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_meteor_gear_inventory_icons")

	for piece in ["MeteorHelmet", "MeteorSuit", "MeteorLeggings"]:
		player.EquipSelectedArmor(piece)
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_meteor_armor_equipped")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.SelectItemById("CopperShortsword")
	var terrain = world.Terrain
	var local: Vector3 = terrain.to_local(player.global_position)
	var fwd: Vector3 = (-player.get_node("FollowPlayer").global_basis.z)
	fwd.y = 0.0
	fwd = fwd.normalized()
	var right := Vector3(fwd.z, 0.0, -fwd.x)
	var base := Vector3i(local.floor())
	var fx := roundi(fwd.x * 6.0)
	var fz := roundi(fwd.z * 6.0)
	var rx := roundi(right.x)
	var rz := roundi(right.z)
	var brick_model: int = int(world.GetBlockModel("MeteoriteBrick"))
	var tool = terrain.get_voxel_tool()
	for row in range(4):
		for col in range(-2, 3):
			var cell := Vector3i(
				base.x + fx + rx * col,
				base.y - 1 + row,
				base.z + fz + rz * col)
			tool.set_voxel(cell, brick_model)
	await create_timer(1.5).timeout
	await shot("03_meteorite_brick_wall")

	print("Meteor gear showcase complete: defense=%d magic=%.2f" % [
		int(player.EffectiveDefense), float(player.MagicDamageMultiplier)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
