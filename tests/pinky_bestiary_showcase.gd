extends SceneTree

# Rendered Vulkan showcase for UI-BESTIARY-PINKY-SLIME-ICON-PARITY:
# Bestiary searched to Pinky, unlocked, showing the authentic NPC_1 slime sheet
# with Pinky's (250,30,90) tint in both the grid icon and the SelectedIcon portrait.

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

func press(ui: Node, node_name: String) -> void:
	var button := ui.find_child(node_name, true, false) as BaseButton
	if button != null:
		button.emit_signal("pressed")
	await process_frame
	await process_frame

func _icon_ok(rect: TextureRect) -> bool:
	if rect == null or rect.texture == null or rect.texture is not AtlasTexture:
		return false
	var atlas: AtlasTexture = rect.texture
	if atlas.atlas == null or not atlas.atlas.resource_path.ends_with("NPC_1.png"):
		return false
	var expected := Color(250.0 / 255.0, 30.0 / 255.0, 90.0 / 255.0)
	var tint := rect.modulate
	return absf(tint.r - expected.r) < 0.01 and absf(tint.g - expected.g) < 0.01 \
		and absf(tint.b - expected.b) < 0.01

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
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	await press(ui, "BestiaryButton")

	for _i in range(50):
		world.WorldEvents.RecordBestiaryKill("Pinky")
	var search := ui.find_child("BestiarySearch", true, false) as LineEdit
	if search != null:
		search.text = "Pinky"
		search.emit_signal("text_changed", "Pinky")
	await process_frame
	await process_frame
	var entry := ui.find_child("Entry_Pinky", true, false) as BaseButton
	if entry != null:
		entry.emit_signal("pressed")
	await process_frame
	await process_frame
	var icon := entry.find_child("Icon", true, false) as TextureRect if entry != null else null
	var face := ui.find_child("SelectedIcon", true, false) as TextureRect
	var details := ui.find_child("SelectedEntry", true, false) as Label
	var ok: bool = entry != null and entry.is_visible_in_tree() and _icon_ok(icon) and _icon_ok(face) \
		and details != null and details.text != "Entry_Pinky"
	await shot("01_bestiary_pinky_icon_and_detail")
	print("Pinky Bestiary showcase complete: ok=%s grid_ok=%s detail_ok=%s name=%s" % [
		str(ok), str(_icon_ok(icon)), str(_icon_ok(face)),
		str(details.text) if details != null else "?"])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
