extends SceneTree

# Rendered Vulkan showcase for COM-PET-JUNIMO-BEHAVIOR-BATCH:
# 01: Inventory Stardrop (JunimoPetItem) tooltip with Junimo pet visible in world.
# 02: Junimo pet idle near player (Projectile_994 16-frame sheet, frames 0..3).
# 03: Junimo pet following moved player (walk frames 5..12).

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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _look_at_pet(spec) -> void:
	var camera := root.get_camera_3d()
	if camera == null:
		return
	player.SetThirdPersonView(false)
	camera.look_at(spec.JunimoPetPosition + Vector3.UP * 0.15, Vector3.UP)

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
			npc.visible = false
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
	await create_timer(2.0).timeout
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("JunimoPetItem", 1)
	player.SelectHotbarSlot(0)
	for _i in range(10):
		await physics_frame
	var spec = player.SpecialEquip
	_look_at_pet(spec)
	await process_frame
	await process_frame

	# 01: Inventory tooltip for Stardrop/星之果实 with Junimo pet visible in world.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var slot := ui.find_child("InvSlot_0", true, false) as Control
	var tooltip_visible := false
	var tooltip_text := ""
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("01_junimo_stardrop_tooltip")
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		tooltip_visible = tooltip != null and tooltip.is_visible_in_tree()
		tooltip_text = str((ui.find_child("TooltipText", true, false) as Label).text)
	var raw_tip := _tr("Items.ItemTooltip.JunimoPetItem")
	var tip_lines := raw_tip.split("\n")
	var summon_line := str(tip_lines[0])
	print("Junimo catalog tooltip_visible=%s pet_visible=%s buff=%s text=%s" % [
		str(tooltip_visible), str(bool(spec.JunimoPetVisible)), str(bool(player.HasBuff("JunimoPet"))),
		tooltip_text.replace("\n", " | ")])
	var ok1 := slot != null and tooltip_visible and bool(spec.JunimoPetVisible) \
		and bool(player.HasBuff("JunimoPet")) \
		and tooltip_text.contains(_tr("Items.ItemName.JunimoPetItem")) \
		and tooltip_text.contains(summon_line)
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	await process_frame

	# 02: Idle Junimo pet visible near player.
	_look_at_pet(spec)
	await physics_frame
	await physics_frame
	_look_at_pet(spec)
	await process_frame
	await shot("02_junimo_pet_idle")
	var idle_frame := int(spec.JunimoPetFrame)
	var pet_pos: Vector3 = spec.JunimoPetPosition
	var dist := player.global_position.distance_to(pet_pos)
	var buff_icon := ui.find_child("BuffIcon_0", true, false) as Control
	var buff_icon_path := ""
	if buff_icon != null:
		var icon_tex := buff_icon.find_child("Icon", true, false) as TextureRect
		if icon_tex != null and icon_tex.texture != null:
			buff_icon_path = str(icon_tex.texture.resource_path)
	print("Junimo idle visible=%s sprite=%s frames=%d frame=%d dist=%.2f buff=%s icon=%s pos=%s" % [
		str(bool(spec.JunimoPetVisible)), str(spec.JunimoPetSpriteName),
		int(spec.JunimoPetFrameCount), idle_frame, dist, str(bool(player.HasBuff("JunimoPet"))),
		buff_icon_path, str(pet_pos)])
	var ok2 := bool(spec.JunimoPetVisible) and str(spec.JunimoPetSpriteName) == "Projectile_994" \
		and int(spec.JunimoPetFrameCount) == 16 \
		and idle_frame >= 0 and idle_frame <= 3 and dist < 4.0 \
		and bool(player.HasBuff("JunimoPet")) and buff_icon_path.ends_with("Buff_345.png")

	# 03: Move player away; pet chases using walk frames 5..12. Freeze the pet mid-walk
	# so the rendered shot stays sharp while the camera frames it.
	player.global_position += Vector3(3.0, 0.0, 0.0)
	var walk_frame := -1
	var walk_dist := 99.0
	for _i in range(60):
		await physics_frame
		var f := int(spec.JunimoPetFrame)
		var v: Vector3 = spec.JunimoPetVelocity
		if f >= 5 and f <= 12 and Vector2(v.x, v.z).length() > 0.1:
			walk_frame = f
			spec.set_physics_process(false)
			_look_at_pet(spec)
			await process_frame
			await shot("03_junimo_pet_walk")
			walk_dist = player.global_position.distance_to(spec.JunimoPetPosition)
			break
	var ok3 := bool(spec.JunimoPetVisible) and walk_frame >= 5 and walk_frame <= 12 and walk_dist < 9.0
	print("Junimo walk visible=%s frame=%d dist=%.2f velocity=%s" % [
		str(bool(spec.JunimoPetVisible)), walk_frame, walk_dist, str(spec.JunimoPetVelocity)])
	print("Junimo pet showcase complete: tooltip=%s idle=%s walk=%s" % [str(ok1), str(ok2), str(ok3)])
	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
