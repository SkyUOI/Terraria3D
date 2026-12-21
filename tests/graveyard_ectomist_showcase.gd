extends SceneTree

# Rendered Vulkan showcase for EVENT-GRAVEYARD-POLISH:
# 01 Graveyard mini-biome: 9 tombstones -> 36 tiles, FilterGraveyard target/progress/
#    intensity 1.2 mist, Music_53 active, hostile enemies plus friendly Maggot/Rat.
# 02 Ecto Mist recipe panel for the new Salamander Banner swap recipe (Loom/WorkBench).
# 03 Town NPC graveyard special dialogue (Town.PainterSpecialText.Graveyard1).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const TOMBSTONES := [
	"Tombstone", "CrossGraveMarker", "Obelisk", "RichGravestone1", "Headstone",
	"Gravestone", "GraveMarker", "RichGravestone3", "RichGravestone5",
]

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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _find_npc(type_id: String) -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _close_ui() -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func _talk_to(type_id: String) -> bool:
	var npc := _find_npc(type_id)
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
	var player_camera := player.get_node_or_null("FollowPlayer") as Camera3D
	if player_camera != null:
		player_camera.make_current()
		player_camera.look_at(npc.global_position + Vector3.UP * 0.35)
	else:
		var camera := root.get_camera_3d()
		camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	return ui.TryTalkAt(center)

func _shop_has(item_id: String) -> bool:
	for i in range(40):
		if str(ui.ShopItemAt(i)) == item_id:
			return true
	return false

func _place_item(item_id: String, anchor: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(anchor))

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
			npc.velocity = Vector3.ZERO
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1020.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(0.8).timeout
	await process_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 0, -12)
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	# Clear a broad graveyard courtyard out of the forest canopy and lay a stone floor.
	for x in range(origin.x - 16, origin.x + 30):
		for z in range(origin.z - 14, origin.z + 18):
			for y in range(0, 36):
				tool.set_voxel(Vector3i(x, origin.y + y, z), 0)
			tool.set_voxel(Vector3i(x, origin.y - 1, z), stone)
	await process_frame
	world.Graveyard.RefreshNow()

	var placed := 0
	for i in range(5):
		if _place_item(str(TOMBSTONES[i]), origin + Vector3i(i * 3, 0, -3)):
			placed += 1
	for i in range(4):
		if _place_item(str(TOMBSTONES[5 + i]), origin + Vector3i(1 + i * 3, 0, 2)):
			placed += 1
	player.ClearMainInventory()
	await process_frame
	world.Graveyard.RefreshNow()
	world.Graveyard.AdvanceVisualForTest(1.2)
	await process_frame
	var tile_count := int(world.Graveyard.GraveyardTileCount)
	var zone_active := bool(world.Graveyard.ZoneActive)
	var intensity := float(world.Graveyard.VisualIntensity)
	var filter_progress := float(world.Graveyard.FilterProgress)
	var filter_visible := bool(world.Graveyard.FilterVisible)
	var biome_now := str(player.GetPlayerBiome())

	# Spawn graveyard-exclusive enemies for the visual comparison shot.
	var spawner = world.SpawnManager
	spawner.MaxSpawns = 200
	var enemy_specs := [
		["Ghost", Vector3(origin) + Vector3(1.5, 3.2, -1.5)],
		["MaggotZombie", Vector3(origin) + Vector3(9.5, 1.2, 0.5)],
		["Raven", Vector3(origin) + Vector3(14.0, 4.0, -5.0)],
	]
	for spec in enemy_specs:
		spawner.SpawnMinion(str(spec[0]), world.Terrain.to_global(spec[1]))
	# Friendly graveyard critters (vanilla NPC 606 Maggot / NPC 610 Rat) in the foreground.
	var maggot = spawner.SpawnGraveyardCritter("Maggot", world.Terrain.to_global(Vector3(origin.x + 5.5, origin.y, origin.z + 7.5)))
	var rat = spawner.SpawnGraveyardCritter("Rat", world.Terrain.to_global(Vector3(origin.x + 9.5, origin.y, origin.z + 7.0)))
	await process_frame
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			if enemy.has_node("Ai"):
				enemy.get_node("Ai").set_physics_process(false)
			enemy.set_physics_process(false)
			enemy.set_process(false)
	for critter in get_nodes_in_group("graveyard_critters"):
		if is_instance_valid(critter):
			critter.set_physics_process(false)
	world.DayCycleNode._process(0.5)
	var music_ok := int(world.DayCycleNode.ActiveMusicIndex) == 53
	var critters_ok: bool = maggot != null and rat != null and \
		get_nodes_in_group("graveyard_critters").size() >= 2

	var cam := Camera3D.new()
	cam.name = "GraveyardShowcaseCamera"
	cam.fov = 55.0
	world.add_child(cam)
	cam.global_position = world.Terrain.to_global(Vector3(origin.x + 6.0, origin.y + 2.4, origin.z + 13.5))
	cam.look_at(world.Terrain.to_global(Vector3(origin.x + 6.0, origin.y + 0.9, origin.z - 0.5)))
	cam.make_current()
	await process_frame
	await process_frame
	await shot("01_graveyard_polish_mist_critters")
	print("Graveyard showcase filter: placed=%d tiles=%d zone=%s biome=%s intensity=%.3f progress=%.3f visible=%s music=%d critters=%s" % [
		placed, tile_count, str(zone_active), biome_now, intensity, filter_progress,
		str(filter_visible), int(world.DayCycleNode.ActiveMusicIndex), str(critters_ok)])

	# 02: Ecto Mist recipe panel for the new vanilla Salamander Banner swap recipe.
	# Place a nearby WorkBench (Loom mapped to WorkBench) so the recipe is available.
	var workbench_ok := _place_item("WorkBench", origin + Vector3i(16, 0, 8))
	player.ClearMainInventory()
	player.GiveItem("GiantShellyBanner", 1)
	player.GiveItem("CrawdadBanner", 1)
	player.SelectHotbarSlot(0)
	await process_frame
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	var toggle = ui.find_child("CraftGridToggle", true, false)
	if toggle != null:
		toggle.emit_signal("pressed")
		await process_frame
		await process_frame
	var banner_name := _tr("Items.ItemName.SalamanderBanner")
	var edit = ui.find_child("RecipeSearch", true, false) as LineEdit
	if edit != null:
		edit.text = banner_name
		edit.emit_signal("text_changed", edit.text)
		await process_frame
		await process_frame
	ui.RefreshAllHud()
	await process_frame
	await process_frame
	var ecto_text := _tr("Legacy.LegacyInterface.124")
	var details := str(ui.RecipeDetailsText)
	var recipe_ok: bool = workbench_ok and bool(ui.RecipePanelOpen) and int(ui.RecipeResultCount) > 0 \
		and details.contains(banner_name) and details.contains(ecto_text) \
		and details.contains(_tr("Items.ItemName.GiantShellyBanner")) \
		and details.contains(_tr("Items.ItemName.CrawdadBanner"))
	await shot("02_graveyard_polish_banner_recipe")
	print("Graveyard showcase craft: panel=%s results=%d banner=%s ecto=%s details=%s ok=%s" % [
		str(ui.RecipePanelOpen), int(ui.RecipeResultCount), banner_name, ecto_text,
		details.replace("\n", " / "), str(recipe_ok)])
	ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame
	await process_frame

	# 03: Town NPC graveyard special dialogue through the live NPC chat UI.
	var dialogue_ok := false
	ui.GraveyardSpecialTextRollOverrideForTest = 0
	ui.GraveyardSpecialTextLineOverrideForTest = 1
	if await _talk_to("Painter"):
		var expected_line := _tr("Town.PainterSpecialText.Graveyard1")
		var speech := str(ui.find_child("Speech", true, false).text)
		dialogue_ok = ui.IsTalking and speech == expected_line
		await shot("03_graveyard_polish_npc_dialogue")
		print("Graveyard showcase dialogue: talking=%s speech=%s expected=%s ok=%s" % [
			str(ui.IsTalking), speech, expected_line, str(dialogue_ok)])
	ui.GraveyardSpecialTextRollOverrideForTest = -1
	ui.GraveyardSpecialTextLineOverrideForTest = -1
	await _close_ui()

	var all_ok: bool = placed == 9 and tile_count == 36 and zone_active \
		and biome_now == "Graveyard" and filter_visible and absf(intensity - 1.0) < 0.01 \
		and absf(filter_progress - 0.75) < 0.01 and recipe_ok and dialogue_ok and music_ok and critters_ok
	print("Graveyard showcase complete: filter=%s craft=%s dialogue=%s music=%s critters=%s ok=%s" % [
		str(placed == 9 and tile_count == 36 and zone_active and filter_visible),
		str(recipe_ok), str(dialogue_ok), str(music_ok), str(critters_ok), str(all_ok)])
	world.queue_free()
	await create_timer(1.0).timeout
	quit(0 if all_ok else 1)
