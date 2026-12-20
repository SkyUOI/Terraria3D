extends SceneTree

# Rendered Vulkan showcase for COM-TOWN-DRYAD-STARDEW-ANIMATION-BATCH:
# 01: Dryad tick ~70: NPC_20 dancing frame + blue Emote 87 "?" bubble + PlayerGivesCola dialog.
# 02: Dryad tick 200 + portal tick 205: yellow Emote 3 "!" + Stardew farmhouse/Extra_249 star portal.
# 03: Portal completed (tick 650 -> JunimoPetItem/Stardrop dropped and picked up) inventory tooltip.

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

func _close_ui() -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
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

func _talk_to(type_id: String) -> Node:
	await _close_ui()
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
	var npc := _find_npc(type_id)
	if npc == null:
		return null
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
		return null
	return npc

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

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
	await create_timer(2.0).timeout
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("JojaCola", 1)
	player.SelectHotbarSlot(0)
	var ok1 := false
	var ok2 := false
	var ok3 := false
	if await _talk_to("Dryad") != null:
		var purify_btn = ui.find_child("Purify", true, false)
		if purify_btn != null:
			purify_btn.emit_signal("pressed")
		var dryad := _find_npc("Dryad")
		var controller = dryad.find_child("DryadStardewAnimation", true, false) if dryad != null else null
		var portal = world.find_child("StardewValleyPortal", true, false)
		if controller != null and portal != null:
			controller.ManualAdvanceMode = true
			portal.ManualAdvanceMode = true
			# 01: Dryad tick 70 with blue "?" Emote 87.
			controller.AdvanceTicksForTest(70)
			await shot("01_dryad_joja_emote87")
			print("Dryad emote87 tick=%d frame=%d emote87=%s bubbles=%d portal_visible=%s" % [
				int(controller.ElapsedTicks), int(controller.CurrentFrame),
				str(controller.Emote87Active), int(controller.ActiveBubbleCount), str(portal.PortalVisible)])
			ok1 = int(controller.ElapsedTicks) == 70 and int(controller.CurrentFrame) == 20 \
				and bool(controller.Emote87Active) and int(controller.ActiveBubbleCount) == 1 \
				and not bool(portal.PortalVisible)

			# 02: Dryad tick 200 + portal tick 205: yellow "!" Emote 3 + farmhouse + star portal.
			controller.AdvanceTicksForTest(130)
			portal.AdvanceTicksForTest(205)
			await shot("02_dryad_joja_emote3_and_portal")
			print("Dryad emote3 tick=%d frame=%d emote3=%s portal_tick=%d visible=%s scale=%.3f star_frame=%d" % [
				int(controller.ElapsedTicks), int(controller.CurrentFrame), str(controller.Emote3Active),
				int(portal.ElapsedTicks), str(portal.PortalVisible), float(portal.CurrentScale), int(portal.StarFrame)])
			ok2 = int(controller.ElapsedTicks) == 200 and bool(controller.Emote3Active) \
				and bool(portal.PortalVisible) and absf(float(portal.CurrentScale) - 1.0) < 0.01

			# 03: finish both timelines -> Stardrop drop -> real pickup -> inventory tooltip.
			controller.AdvanceTicksForTest(480 - int(controller.ElapsedTicks))
			portal.AdvanceTicksForTest(650 - int(portal.ElapsedTicks))
			var spawned_stardrop := bool(portal.SpawnedStardrop)
			var dropped_item: Node = null
			for node in get_nodes_in_group("dropped_item"):
				if is_instance_valid(node) and str(node.ItemId) == "JunimoPetItem":
					dropped_item = node
					break
			var had_dropped := dropped_item != null
			await create_timer(0.85).timeout
			if dropped_item != null and is_instance_valid(dropped_item):
				player.global_position = dropped_item.global_position
				for _i in range(30):
					await process_frame
					if int(player.CountInventoryItem("JunimoPetItem")) > 0:
						break
			await _close_ui()
			player.SelectHotbarSlot(0)
			ui.SetPlayerInventoryOpen(true)
			await process_frame
			ui.RefreshAllHud()
			await process_frame
			var slot := ui.find_child("InvSlot_0", true, false) as Control
			var tip_visible := false
			var tip_text := ""
			if slot != null and int(player.CountInventoryItem("JunimoPetItem")) > 0:
				_push_motion(slot.get_global_rect().get_center())
				await process_frame
				await process_frame
				await shot("03_stardrop_reward_tooltip")
				var tooltip := ui.find_child("Tooltip", true, false) as Control
				tip_visible = tooltip != null and tooltip.is_visible_in_tree()
				tip_text = str((ui.find_child("TooltipText", true, false) as Label).text)
			print("Portal reward stardrop=%s dropped=%s count=%d tooltip=%s text=%s" % [
				str(spawned_stardrop), str(had_dropped),
				int(player.CountInventoryItem("JunimoPetItem")), str(tip_visible), tip_text.replace("\n", " | ")])
			ok3 = spawned_stardrop and had_dropped \
				and int(player.CountInventoryItem("JunimoPetItem")) == 1 \
				and tip_visible and tip_text.contains(_tr("Items.ItemName.JunimoPetItem"))
	ui.SetPlayerInventoryOpen(false)
	await _close_ui()
	print("Town NPC Dryad Stardew animation showcase complete: emote87=%s emote3_portal=%s stardrop=%s" % [
		str(ok1), str(ok2), str(ok3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
