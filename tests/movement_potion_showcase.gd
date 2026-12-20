extends SceneTree

# Rendered Vulkan showcase for COM-POTION-MOVEMENT-BATCH:
# 01: Water Walking Potion tooltip in inventory.
# 02: Gravitation Potion tooltip in inventory.
# 03: Water Walking active -> player standing on water surface + Buff_15 icon 10分.
# 04: Water Walking buff hover tooltip (水上漂 / 按向下键进入水中).
# 05: Gravitation active + flipped gravity (third-person sky view) + Buff_18 icon 3分.
# 06: Gravitation buff hover tooltip (重力 / 按向上键可逆转重力).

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

func _find_icon_path() -> String:
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	if icon == null:
		return ""
	var tex := icon.find_child("Icon", true, false) as TextureRect
	return str(tex.texture.resource_path) if tex != null and tex.texture != null else ""

func _hover_buff_and_capture(file_name: String) -> Array:
	await process_frame
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	if icon == null:
		return [false, ""]
	_push_motion(icon.get_global_rect().get_center())
	await process_frame
	await process_frame
	await shot(file_name)
	var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
	var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
	return [buff_tip != null and buff_tip.is_visible_in_tree(), buff_tip_text]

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
	player.GiveItem("WaterWalkingPotion", 3)
	player.GiveItem("GravitationPotion", 3)
	player.SelectHotbarSlot(0)
	await process_frame

	# 01 & 02: Inventory tooltips.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var slot0 := ui.find_child("InvSlot_0", true, false) as Control
	var slot1 := ui.find_child("InvSlot_1", true, false) as Control
	var ok1 := slot0 != null
	var water_text := ""
	if slot0 != null:
		_push_motion(slot0.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("01_water_walking_potion_tooltip")
		var tip := ui.find_child("Tooltip", true, false) as Control
		water_text = str((ui.find_child("TooltipText", true, false) as Label).text)
		ok1 = tip != null and tip.is_visible_in_tree() \
			and water_text.contains(_tr("Items.ItemName.WaterWalkingPotion")) \
			and water_text.contains(_tr("Legacy.LegacyTooltip.35")) \
			and water_text.contains(_tr("Items.ItemTooltip.WaterWalkingPotion"))
	print("WaterWalking catalog tooltip=%s" % [water_text.replace("\n", " | ")])

	var ok2 := slot1 != null
	var grav_text := ""
	if slot1 != null:
		_push_motion(slot1.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("02_gravitation_potion_tooltip")
		var tip := ui.find_child("Tooltip", true, false) as Control
		grav_text = str((ui.find_child("TooltipText", true, false) as Label).text)
		ok2 = tip != null and tip.is_visible_in_tree() \
			and grav_text.contains(_tr("Items.ItemName.GravitationPotion")) \
			and grav_text.contains(_tr("Legacy.LegacyTooltip.35")) \
			and grav_text.contains(_tr("Items.ItemTooltip.GravitationPotion"))
	print("Gravitation catalog tooltip=%s" % [grav_text.replace("\n", " | ")])
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 03: Use Water Walking Potion and stand on a sky water pool surface.
	var pool_center := Vector3(260.0, 120.0, 260.0)
	world.FluidSystem.AddFluidBox("ShowcaseWater", 1, pool_center, Vector3(24.0, 1.0, 24.0))
	var surface_y := pool_center.y + 0.5
	player.SelectHotbarSlot(0)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await process_frame
	player.global_position = Vector3(pool_center.x, surface_y + 1.8, pool_center.z)
	player.velocity = Vector3.ZERO
	for _i in range(240):
		await physics_frame
		if bool(player.OnLiquidSurface):
			break
	await physics_frame
	await physics_frame
	var water_icon := _find_icon_path()
	await shot("03_water_walking_surface_hud")
	var ok3: bool = bool(player.HasBuff("WaterWalking")) and bool(player.OnLiquidSurface) \
		and bool(player.WaterWalkingActive) and int(ui.VisibleBuffSlotCount) == 1 \
		and water_icon.ends_with("Buff_15.png") \
		and absf((float(player.global_position.y) - 1.0) - surface_y) < 0.15 \
		and int(player.CountInventoryItem("WaterWalkingPotion")) == 2 \
		and not bool(player.ThirdPersonView) and not bool(player.PlayerModelVisible)
	print("WaterWalking active=%d icon=%s surface=%s feet_y=%.2f expected=%.2f count=%d remaining=%.1f first_person=%s model_visible=%s" % [
		int(ui.VisibleBuffSlotCount), water_icon, str(bool(player.OnLiquidSurface)),
		float(player.global_position.y) - 1.0, surface_y, int(player.CountInventoryItem("WaterWalkingPotion")),
		float(player.GetBuffRemainingTime("WaterWalking")), str(bool(player.ThirdPersonView)), str(bool(player.PlayerModelVisible))])

	var water_tip: Array = await _hover_buff_and_capture("04_water_walking_buff_tooltip")
	var water_tip_ok: bool = bool(water_tip[0]) \
		and str(water_tip[1]).contains(_tr("Game.BuffName.WaterWalking")) \
		and str(water_tip[1]).contains(_tr("Game.BuffDescription.WaterWalking"))
	print("WaterWalking buff tooltip visible=%s text=%s" % [str(water_tip[0]), str(water_tip[1]).replace("\n", " | ")])

	player.RemoveBuff("WaterWalking")
	await process_frame
	await process_frame

	# 05: Use Gravitation Potion, switch to third person and flip gravity (sky view).
	player.global_position = Vector3(320.0, 140.0, 320.0)
	player.velocity = Vector3.ZERO
	player.SelectHotbarSlot(1)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await process_frame
	player.SetThirdPersonView(true)
	await process_frame
	var flipped := bool(player.ToggleGravityFlipForTest())
	for _i in range(14):
		await physics_frame
	await process_frame
	var grav_icon := _find_icon_path()
	await shot("05_gravitation_flipped_hud")
	var model_rot: Vector3 = player.PlayerModelRotationDegrees
	var ok5: bool = bool(player.HasBuff("Gravitation")) and bool(player.GravitationActive) \
		and bool(player.GravityFlipped) and int(player.GravityDirection) == -1 \
		and int(ui.VisibleBuffSlotCount) == 1 and grav_icon.ends_with("Buff_18.png") \
		and flipped and int(player.CountInventoryItem("GravitationPotion")) == 2 \
		and bool(player.ThirdPersonView) and bool(player.PlayerModelVisible) \
		and bool(player.ThirdPersonModelUpright) and absf(model_rot.z) < 0.01 \
		and absf(model_rot.x) < 0.01 and absf(model_rot.y) < 0.01
	print("Gravitation active=%d icon=%s flipped=%s dir=%d up=%s third_person=%s model_visible=%s model_upright=%s model_rot=%s count=%d remaining=%.1f" % [
		int(ui.VisibleBuffSlotCount), grav_icon, str(bool(player.GravityFlipped)),
		int(player.GravityDirection), str(player.up_direction), str(bool(player.ThirdPersonView)),
		str(bool(player.PlayerModelVisible)), str(bool(player.ThirdPersonModelUpright)), str(model_rot),
		int(player.CountInventoryItem("GravitationPotion")), float(player.GetBuffRemainingTime("Gravitation"))])

	var grav_tip: Array = await _hover_buff_and_capture("06_gravitation_buff_tooltip")
	var grav_tip_ok: bool = bool(grav_tip[0]) \
		and str(grav_tip[1]).contains(_tr("Game.BuffName.Gravitation")) \
		and str(grav_tip[1]).contains(_tr("Game.BuffDescription.Gravitation")) \
		and bool(player.PlayerModelVisible) and bool(player.ThirdPersonModelUpright)
	print("Gravitation buff tooltip visible=%s text=%s model_visible=%s model_upright=%s" % [
		str(grav_tip[0]), str(grav_tip[1]).replace("\n", " | "),
		str(bool(player.PlayerModelVisible)), str(bool(player.ThirdPersonModelUpright))])

	player.RemoveBuff("Gravitation")
	await process_frame
	print("Movement potion showcase complete: catalog=%s/%s water_active=%s water_tip=%s grav_active=%s grav_tip=%s" % [
		str(ok1), str(ok2), str(ok3), str(water_tip_ok), str(ok5), str(grav_tip_ok)])
	world.queue_free()
	await create_timer(0.8).timeout
	quit(0 if ok1 and ok2 and ok3 and water_tip_ok and ok5 and grav_tip_ok else 1)
