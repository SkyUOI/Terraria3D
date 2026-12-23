extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-GRAVESTONE-BADGERSHAT-CONFETTICANNON-SOURCES:
# 01: Player death with coinsOwned <= 100000 and roll6=0 places Tombstone 321.
# 02: EoC then WoF same-day kill drops Badger's Hat 5004.
# 03: Party Girl shop shows Confetti Cannon 3369 while Pirate NPC 229 exists.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func _find_floor_model(item_id: String, cell: Vector3i) -> Node3D:
	for node in get_nodes_in_group("floor_models"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.FurnitureId) != item_id:
			continue
		if Vector3(node.VoxelPos).distance_to(Vector3(cell)) <= 8.0:
			return node
	return null

func _count_dropped(item_id: String) -> int:
	var count := 0
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += int(node.Amount)
	return count

func _find_dropped(item_id: String) -> Node3D:
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			return node
	return null

func _clear_group(group: String) -> void:
	for node in get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await process_frame
	await physics_frame

func _kill_boss(type_id: String) -> bool:
	var boss = world.SpawnManager.SpawnBossAt(type_id, player.global_position + Vector3(0.0, 4.0, -9.0))
	if boss == null:
		return false
	await physics_frame
	await physics_frame
	boss.set_physics_process(false)
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await process_frame
	await process_frame
	await physics_frame
	await _clear_group("boss")
	return true

func _close_ui() -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _open_party_girl_shop() -> bool:
	await _close_ui()
	var npc := _find_npc("PartyGirl")
	if npc == null:
		return false
	for other in get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button := ui.find_child("Shop", true, false) as BaseButton
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return bool(ui.ShopOpen)

func _has_shop_item(item_id: String) -> bool:
	for i in range(40):
		if str(ui.ShopItemAt(i)) == item_id:
			return true
	return false

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.HardmodeOverrideForTest = 0
	world.WorldEvents.GolferScoreOverrideForTest = 0
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(0.8).timeout

	# Flatten a clear patch at the spawn column so death gravestone placement is visible.
	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var tool = world.Terrain.get_voxel_tool()
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			tool.set_voxel(cell + Vector3i(dx, -1, dz), world.GetBlockModel("Stone"))
			for dy in range(0, 4):
				tool.set_voxel(cell + Vector3i(dx, dy, dz), 0)
	tool = null
	await physics_frame

	# 01: death with coinsOwned <= 100000 and roll6=0 -> Tombstone 321.
	player.SetCoinPurseCopper(0)
	player.DeathTombstoneRoll6ForTest = 0
	player.DeathTombstoneRichRollForTest = 0
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.Health = 1
	player.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
	await process_frame
	await process_frame
	player.set_physics_process(false)
	var tombstone := _find_floor_model("Tombstone", cell)
	if tombstone != null:
		player.SetThirdPersonView(false)
		player.global_position = tombstone.global_position + Vector3(0.0, 0.15, 2.7)
		var cam := root.get_camera_3d()
		cam.look_at(tombstone.global_position + Vector3.UP * 0.35)
	await _clear_group("dropped_item")
	await create_timer(0.5).timeout
	var tombstone_ok: bool = tombstone != null and player.Health > 1
	await shot("01_tombstone_death_drop")

	# 02: EoC + WoF same day -> Badger's Hat 5004 dropped.
	world.WorldEvents.ResetBadgerHatTime()
	await _kill_boss("EyeOfCthulhu")
	var after_eoc := _count_dropped("BadgersHat")
	await _kill_boss("WallOfFlesh")
	await create_timer(0.6).timeout
	var badger_ok := after_eoc == 0 and _count_dropped("BadgersHat") == 1
	var drop := _find_dropped("BadgersHat")
	if drop != null:
		# Hold the verified drop in front of the active camera for the showcase shot.
		drop.set_process(false)
		drop.freeze = true
		var cam2 := root.get_camera_3d()
		var forward := -cam2.global_transform.basis.z
		drop.global_position = cam2.global_position + forward * 1.8 + Vector3.DOWN * 0.1
		cam2.look_at(drop.global_position)
	await create_timer(0.3).timeout
	await shot("02_badgers_hat_drop")

	# 03: Party Girl shop includes Confetti Cannon 3369 with Pirate NPC present.
	await _clear_group("dropped_item")
	await _clear_group("boss")
	world.DayCycleNode.SetMinutes(600.0)
	player.Enable = true
	player.ClearMainInventory()
	player.GiveItem("PartyGirlGrenade", 1)
	world.MarkBossDefeated("Golem")
	var shop_opened := await _open_party_girl_shop()
	var confetti_ok := shop_opened and _has_shop_item("ConfettiCannon") \
		and _has_shop_item("PartyGirlGrenade") and _has_shop_item("FireworksLauncher")
	await shot("03_partygirl_confetti_cannon_shop")

	print("Tombstone/Badger/Confetti showcase complete: tombstone=%s badgers_hat=%s confetti=%s" % [
		str(tombstone_ok), str(badger_ok), str(confetti_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if tombstone_ok and badger_ok and confetti_ok else 1)
