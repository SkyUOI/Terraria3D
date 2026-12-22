extends SceneTree

# Rendered Vulkan showcase for ITEM-MUSICBOX-CORAL:
# 01 Inventory with 66 newly imported vanilla music-box/coral icons (50 visible).
# 02 HUD item name after recording a blank MusicBox at the current day cue.
# 03 Natural ocean-seabed Coral harvest site near the East Ocean.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const ITEMS := [
	"MusicBoxSnow", "MusicBoxSpace", "MusicBoxCrimson", "MusicBoxBoss4",
	"MusicBoxAltOverworldDay", "MusicBoxRain", "MusicBoxOcean", "MusicBoxDungeon",
	"MusicBoxPlantera", "MusicBoxTemple", "MusicBoxEclipse", "MusicBoxMushrooms",
	"MusicBoxPumpkinMoon", "MusicBoxAltUnderground", "MusicBoxFrostMoon",
	"MusicBoxUndergroundCrimson", "MusicBoxLunarBoss", "MusicBoxMartians",
	"MusicBoxPirates", "MusicBoxHell", "MusicBoxTowers", "MusicBoxGoblins",
	"MusicBoxSandstorm", "MusicBoxDD2", "MusicBoxOWRain", "MusicBoxOWDay",
	"MusicBoxOWNight", "MusicBoxOWUnderground", "MusicBoxOWDesert", "MusicBoxOWOcean",
	"MusicBoxOWMushroom", "MusicBoxOWDungeon", "MusicBoxOWSpace", "MusicBoxOWUnderworld",
	"MusicBoxOWSnow", "MusicBoxOWCorruption", "MusicBoxOWUndergroundCorruption",
	"MusicBoxOWCrimson", "MusicBoxOWUndergroundCrimson", "MusicBoxOWUndergroundSnow",
	"MusicBoxOWUndergroundHallow", "MusicBoxOWBloodMoon", "MusicBoxOWBoss2",
	"MusicBoxOWBoss1", "MusicBoxOWInvasion", "MusicBoxOWTowers", "MusicBoxOWMoonLord",
	"MusicBoxRainbowBoulder", "MusicBoxSilence", "Coral",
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
	var cycle = world.DayCycleNode
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var sm = world.SoundManagerNode
	sm.set_process(false)
	ui.visible = true
	await create_timer(0.6).timeout
	await process_frame

	# 01 Inventory grid with the newly imported vanilla icons.
	player.ClearMainInventory()
	for item_id in ITEMS:
		player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	print("MusicBoxCoral 01 items=%d selected=%s" % [ITEMS.size(), str(player.SelectedItemIdForTest)])
	await shot("01_musicbox_coral_inventory")

	# 02 Real recording flow: blank MusicBox at active day route cue becomes Overworld Day.
	ui.SetPlayerInventoryOpen(false)
	player.ClearMainInventory()
	player.GiveItem("MusicBox", 1)
	player.SelectItemById("MusicBox")
	sm.ResetMusicRouteCache()
	sm.TickMusicForTest(0.01)
	var recorded: bool = player.TryRecordMusicBoxForTest(-1, true)
	print("MusicBoxCoral 02 cue=%d recorded=%s selected=%s" % [
		int(sm.ActiveMusicCue), str(recorded), str(player.SelectedItemIdForTest)])
	await process_frame
	await process_frame
	await shot("02_recorded_musicbox_hud")

	# 03 Natural ocean coral: teleport viewer near an East Ocean site and render close-up.
	var coral = null
	for node in get_nodes_in_group("ocean_coral"):
		if is_instance_valid(node) and int(node.VoxelPos.x) > 0:
			coral = node
			break
	if coral != null:
		var site: Vector3 = coral.global_position
		ui.visible = false
		player.global_position = site + Vector3(0.0, 1.2, 3.2)
		player.velocity = Vector3.ZERO
		var camera := Camera3D.new()
		world.add_child(camera)
		camera.global_position = site + Vector3(1.7, 0.85, 1.7)
		camera.look_at(site + Vector3.UP * 0.18, Vector3.UP)
		camera.fov = 55.0
		camera.make_current()
		print("MusicBoxCoral 03 site=%s count=%d" % [str(coral.VoxelPos), int(world.NaturalOceanCoralCount)])
		await create_timer(3.2).timeout
		await shot("03_ocean_coral_site")

	quit(0)
