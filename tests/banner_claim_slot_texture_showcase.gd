extends SceneTree

# Rendered Vulkan showcase for UI-BANNER-CLAIM-SLOT-CONTEXT-35-TEXTURES:
# 01: Banner grid with focus context 35 Inventory_Back14 white and new banner
#     Inventory_Back15 at inventoryBack byte 180.
# 02: After hover clears BannerSystem.IsNewBanner, unselected cell uses
#     Inventory_Back2 with inventoryBack byte 180.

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

func _gray(byte_value: int) -> Color:
	var v := byte_value / 255.0
	return Color(v, v, v, v)

func _slot_bg(name: String) -> TextureRect:
	var slot := ui.find_child(name, true, false) as Control
	if slot == null:
		return null
	return slot.find_child("Bg", true, false) as TextureRect

func _kill_banner_enemies(world_ref: Node, player_ref: CharacterBody3D, type_id: String, count: int) -> void:
	for _i in range(count):
		var enemy = load("res://src/entities/enemies/green_slime.tscn").instantiate()
		enemy.TypeId = type_id
		enemy.Player = player_ref
		enemy.position = player_ref.global_position + Vector3.UP * 5
		world_ref.add_child(enemy)
		enemy.set_physics_process(false)
		enemy.Ai.set_physics_process(false)
		enemy.TakeDamage(999999, Vector3.ZERO, 0.0, 0)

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
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(0.8).timeout

	player.ClearMainInventory()
	_kill_banner_enemies(world, player, "Zombie", 50)
	_kill_banner_enemies(world, player, "DoctorBones", 10)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	var toggle := ui.find_child("BannerToggle", true, false) as BaseButton
	var opened := toggle != null and toggle.visible
	if toggle != null:
		toggle.emit_signal("pressed")
		await process_frame
		await process_frame
		toggle.emit_signal("pressed")
		await process_frame
		await process_frame
	ui.set_process(false)
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	var selected_bg := _slot_bg("BannerClaim_0")
	var new_bg := _slot_bg("BannerClaim_1")
	var new_ok: bool = opened and ui.BannerGridOpen and new_bg != null \
		and str(new_bg.texture.resource_path).ends_with("Inventory_Back15.png") \
		and new_bg.modulate.is_equal_approx(_gray(180)) \
		and selected_bg != null and str(selected_bg.texture.resource_path).ends_with("Inventory_Back14.png") \
		and selected_bg.modulate.is_equal_approx(Color.WHITE)
	await shot("01_banner_claim_new_back15_pulse180")

	var first_cell := ui.find_child("BannerClaim_1", true, false) as Control
	if first_cell != null:
		first_cell.mouse_entered.emit()
		await process_frame
	var normal_ok: bool = new_bg != null \
		and str(new_bg.texture.resource_path).ends_with("Inventory_Back2.png") \
		and new_bg.modulate.is_equal_approx(_gray(180))
	await shot("02_banner_claim_normal_back2_pulse180")

	print("Banner claim texture showcase complete: new=%s normal=%s" % [str(new_ok), str(normal_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if new_ok and normal_ok else 1)
