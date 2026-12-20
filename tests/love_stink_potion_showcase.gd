extends SceneTree

# Rendered Vulkan showcase for COM-POTION-LOVE-STINK-BATCH:
# 01: Love Potion tooltip in inventory.
# 02: Stink Potion tooltip in inventory.
# 03: Love Potion burst -> Buff_119 Lovestruck HUD icon + hearts around target.
# 04: Lovestruck buff hover tooltip (热恋 / 你已坠入爱河！).
# 05: Stink Potion burst -> Buff_120 Stinky HUD icon + green clouds around target.
# 06: Stinky buff hover tooltip (恶臭 / 你的味道真难闻).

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

func _find_icon_path(ui: Control) -> String:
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
	player.GiveItem("LovePotion", 3)
	player.GiveItem("StinkPotion", 3)
	player.SelectHotbarSlot(0)
	await process_frame

	# 01 & 02: Inventory tooltips for Love Potion and Stink Potion.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var slot0 := ui.find_child("InvSlot_0", true, false) as Control
	var slot1 := ui.find_child("InvSlot_1", true, false) as Control
	var ok1 := slot0 != null
	var love_text := ""
	if slot0 != null:
		_push_motion(slot0.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("01_love_potion_tooltip")
		var tip := ui.find_child("Tooltip", true, false) as Control
		love_text = str((ui.find_child("TooltipText", true, false) as Label).text)
		ok1 = tip != null and tip.is_visible_in_tree() \
			and love_text.contains(_tr("Items.ItemName.LovePotion")) \
			and love_text.contains(_tr("Legacy.LegacyTooltip.35")) \
			and love_text.contains(_tr("Items.ItemTooltip.LovePotion"))
	print("Love catalog tooltip=%s" % [love_text.replace("\n", " | ")])

	var ok2 := slot1 != null
	var stink_text := ""
	if slot1 != null:
		_push_motion(slot1.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("02_stink_potion_tooltip")
		var tip := ui.find_child("Tooltip", true, false) as Control
		stink_text = str((ui.find_child("TooltipText", true, false) as Label).text)
		ok2 = tip != null and tip.is_visible_in_tree() \
			and stink_text.contains(_tr("Items.ItemName.StinkPotion")) \
			and stink_text.contains(_tr("Legacy.LegacyTooltip.35")) \
			and stink_text.contains(_tr("Items.ItemTooltip.StinkPotion"))
	print("Stink catalog tooltip=%s" % [stink_text.replace("\n", " | ")])
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# Place a target enemy roughly in front of the camera for visible bursts.
	var cam := player.get_node_or_null("FollowPlayer") as Camera3D
	var forward := Vector3.FORWARD
	if cam != null:
		forward = -cam.global_transform.basis.z
		forward.y = 0.0
		forward = forward.normalized()
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion("GreenSlime", player.global_position + forward * 2.0 + Vector3.UP * 0.2)
	await process_frame
	await process_frame
	var enemy: Node = null
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			enemy = node
			break
	var impact := player.global_position + forward * 1.9 + Vector3.UP * 0.7
	if enemy != null:
		if enemy.has_node("Ai"):
			enemy.get_node("Ai").set_physics_process(false)
		enemy.set_physics_process(false)
		impact = enemy.global_position + Vector3.UP * 0.7

	# 03: Love Potion burst -> Buff_119 icon + Lovestruck tooltip images.
	var love_proj = player.ThrowAffectionPotionForTest("LovePotion", impact, Vector3.ZERO)
	var ok3 := love_proj != null
	if love_proj != null:
		love_proj.ShatterStatusPotion()
	await process_frame
	await process_frame
	await process_frame
	var love_icon := _find_icon_path(ui)
	await shot("03_love_potion_burst_hud")
	var ok3b: bool = bool(player.HasBuff("Lovestruck")) and int(ui.VisibleBuffSlotCount) == 1 \
		and love_icon.ends_with("Buff_119.png")
	print("Love burst active=%d icon=%s lovestruck=%s enemy_debuff=%s remaining=%.1f" % [
		int(ui.VisibleBuffSlotCount), love_icon, str(bool(player.HasBuff("Lovestruck"))),
		str(enemy != null and bool(enemy.HasDebuff("Lovestruck"))),
		float(player.GetBuffRemainingTime("Lovestruck"))])

	var love_tip: Array = await _hover_buff_and_capture("04_love_buff_tooltip")
	var love_tip_ok: bool = bool(love_tip[0]) \
		and str(love_tip[1]).contains(_tr("Game.BuffName.Lovestruck")) \
		and str(love_tip[1]).contains(_tr("Game.BuffDescription.Lovestruck"))
	print("Love buff tooltip visible=%s text=%s" % [str(love_tip[0]), str(love_tip[1]).replace("\n", " | ")])
	player.RemoveBuff("Lovestruck")
	if enemy != null:
		enemy.ClearEntityDebuffsForTest()
	await process_frame
	await process_frame

	# 05: Stink Potion burst -> Buff_120 icon + Stink tooltip images.
	var stink_proj = player.ThrowAffectionPotionForTest("StinkPotion", impact, Vector3.ZERO)
	var ok5 := stink_proj != null
	if stink_proj != null:
		stink_proj.ShatterStatusPotion()
	await process_frame
	await process_frame
	await process_frame
	var stink_icon := _find_icon_path(ui)
	await shot("05_stink_potion_burst_hud")
	var ok5b: bool = bool(player.HasBuff("Stinky")) and int(ui.VisibleBuffSlotCount) == 1 \
		and stink_icon.ends_with("Buff_120.png")
	print("Stink burst active=%d icon=%s stinky=%s enemy_debuff=%s remaining=%.1f" % [
		int(ui.VisibleBuffSlotCount), stink_icon, str(bool(player.HasBuff("Stinky"))),
		str(enemy != null and bool(enemy.HasDebuff("Stinky"))),
		float(player.GetBuffRemainingTime("Stinky"))])

	var stink_tip: Array = await _hover_buff_and_capture("06_stink_buff_tooltip")
	var stink_tip_ok: bool = bool(stink_tip[0]) \
		and str(stink_tip[1]).contains(_tr("Game.BuffName.Stinky")) \
		and str(stink_tip[1]).contains(_tr("Game.BuffDescription.Stinky"))
	print("Stink buff tooltip visible=%s text=%s" % [str(stink_tip[0]), str(stink_tip[1]).replace("\n", " | ")])

	player.RemoveBuff("Stinky")
	await process_frame
	print("Love/Stink potion showcase complete: love=%s stink=%s love_active=%s love_tip=%s stink_active=%s stink_tip=%s" % [
		str(ok1), str(ok2), str(ok3 and ok3b), str(love_tip_ok), str(ok5 and ok5b), str(stink_tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 and ok3b and love_tip_ok and ok5 and ok5b and stink_tip_ok else 1)
