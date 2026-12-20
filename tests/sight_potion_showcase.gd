extends SceneTree

# Rendered Vulkan showcase for COM-POTION-SIGHT-BATCH:
# 01-04: inventory tooltips for Spelunker/Hunter/Dangersense/Biome Sight potions.
# 05: Spelunker active -> Buff_9 icon + golden ore highlight markers.
# 06: Hunter active -> Buff_17 icon + green enemy glow marker/light.
# 07: Dangersense active -> Buff_111 icon + red DartTrap hazard marker.
# 08: Biome Sight active -> Buff_343 icon + purple/red/pink infected block markers.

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

func _place_world_block(world_pos: Vector3, item_id: String) -> bool:
	var cell := Vector3i(world.Terrain.to_local(world_pos).floor())
	for dy in range(0, 8):
		var c := cell + Vector3i(0, dy, 0)
		if world.GetVoxelModel(c) == 0:
			player.GiveItem(item_id, 1)
			player.SelectItemById(item_id)
			return player.PlaceSelectedBlockAt(c)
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

	var entries := [
		{"item": "SpelunkerPotion", "buff": "Spelunker", "icon": "Buff_9.png", "desc_icon": "spelunker"},
		{"item": "HunterPotion", "buff": "Hunter", "icon": "Buff_17.png", "desc_icon": "hunter"},
		{"item": "TrapsightPotion", "buff": "Dangersense", "icon": "Buff_111.png", "desc_icon": "dangersense"},
		{"item": "BiomeSightPotion", "buff": "BiomeSight", "icon": "Buff_343.png", "desc_icon": "biome_sight"},
	]
	player.ClearMainInventory()
	for entry in entries:
		player.GiveItem(entry["item"], 3)
	player.SelectHotbarSlot(0)
	await process_frame

	# 01-04: inventory tooltips for all four sight potions.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var ok_tooltips := true
	for i in range(entries.size()):
		var slot := ui.find_child("InvSlot_%d" % i, true, false) as Control
		if slot == null:
			ok_tooltips = false
			continue
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("%02d_%s_potion_tooltip" % [i + 1, entries[i]["desc_icon"]])
		var tip := ui.find_child("Tooltip", true, false) as Control
		var tip_text := str((ui.find_child("TooltipText", true, false) as Label).text)
		var ok_entry: bool = tip != null and tip.is_visible_in_tree() \
			and tip_text.contains(_tr("Items.ItemName." + entries[i]["item"])) \
			and tip_text.contains(_tr("Legacy.LegacyTooltip.35")) \
			and tip_text.contains(_tr("Items.ItemTooltip." + entries[i]["item"]))
		ok_tooltips = ok_tooltips and ok_entry
		print("Sight catalog %s tooltip=%s" % [entries[i]["item"], tip_text.replace("\n", " | ")])
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# Place visible demo targets around the player's view.
	var cam := player.get_node_or_null("FollowPlayer") as Camera3D
	var forward := Vector3.FORWARD
	var right := Vector3.RIGHT
	if cam != null:
		forward = -cam.global_transform.basis.z
		forward.y = 0.0
		forward = forward.normalized()
		right = Vector3.UP.cross(forward).normalized()
		if right.length_squared() < 0.01:
			right = Vector3.RIGHT
	var center := player.global_position + forward * 2.2
	var placed_ok := true
	placed_ok = placed_ok and _place_world_block(center + Vector3.UP * 0.2 + right * 0.35, "CopperOre")
	placed_ok = placed_ok and _place_world_block(center + Vector3.UP * 0.5 - right * 0.65, "EbonstoneBlock")
	placed_ok = placed_ok and _place_world_block(center + Vector3.UP * 0.0 + right * 0.75, "CrimstoneBlock")
	placed_ok = placed_ok and _place_world_block(center + Vector3.UP * 0.7 - right * 0.1, "PearlstoneBlock")
	var trap_cell := Vector3i(world.Terrain.to_local(center + Vector3.UP * 0.25 - right * 0.25).floor())
	while world.GetVoxelModel(trap_cell) != 0:
		trap_cell += Vector3i(0, 1, 0)
	world.Wiring.AddDevice(trap_cell, "DartTrap")
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion("GreenSlime", player.global_position + forward * 1.7 + Vector3.DOWN * 0.35)
	await process_frame
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) == "GreenSlime":
			if enemy.has_node("Ai"):
				enemy.get_node("Ai").set_physics_process(false)
			enemy.set_physics_process(false)
			break

	var ok_effects := true
	for i in range(entries.size()):
		player.SelectHotbarSlot(i)
		await process_frame
		player.UseSelectedItem()
		await process_frame
		await process_frame
		player.RefreshSightHighlightsForTest()
		await process_frame
		await process_frame
		var icon_path := _find_icon_path()
		var file_name := ""
		var count := 0
		match entries[i]["buff"]:
			"Spelunker":
				file_name = "05_spelunker_highlights_hud"
				count = int(player.SightOreHighlightCount)
			"Hunter":
				file_name = "06_hunter_highlights_hud"
				count = int(player.SightEnemyHighlightCount)
			"Dangersense":
				file_name = "07_dangersense_highlights_hud"
				count = int(player.SightHazardHighlightCount)
			"BiomeSight":
				file_name = "08_biome_sight_highlights_hud"
				count = int(player.SightInfectedHighlightCount)
		await shot(file_name)
		var ok_entry: bool = bool(player.HasBuff(entries[i]["buff"])) \
			and int(ui.VisibleBuffSlotCount) == 1 \
			and icon_path.ends_with(entries[i]["icon"]) \
			and count >= 1 \
			and int(player.CountInventoryItem(entries[i]["item"])) == 2
		ok_effects = ok_effects and ok_entry
		print("Sight effect %s icon=%s count=%d remaining=%.1f" % [
			entries[i]["buff"], icon_path, count, float(player.GetBuffRemainingTime(entries[i]["buff"]))])
		player.RemoveBuff(entries[i]["buff"])
		await process_frame
		await process_frame

	print("Sight potion showcase complete: placed=%s tooltips=%s effects=%s" % [
		str(placed_ok), str(ok_tooltips), str(ok_effects)])
	world.queue_free()
	await create_timer(1.0).timeout
	quit(0 if placed_ok and ok_tooltips and ok_effects else 1)
