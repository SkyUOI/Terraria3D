extends SceneTree

# Grand Finale live rendered showcase: 45 iconic highlights across Batches D5-D12 + TorchGod (696/696 complete!).

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ".godot/continuation/enemies_finale"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(out_dir))

	var world_scene: PackedScene = load("res://src/main.tscn")
	var world: Node = world_scene.instantiate()
	root.add_child(world)
	current_scene = world

	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(240):
		await physics_frame
		if player.is_on_floor():
			break

	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(640.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.set_physics_process(false)
	player.SetThirdPersonView(false)
	var ui := world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = false

	for g in ["npc", "enemy", "ambient_critters", "graveyard_critters"]:
		for n in get_nodes_in_group(g):
			if is_instance_valid(n):
				n.queue_free()
	await process_frame
	await process_frame

	var cam := Camera3D.new()
	cam.fov = 54.0
	root.add_child(cam)
	cam.current = true

	# Position the grand showcase on a clear sunlit sky-terrace just above the forest canopy
	# (matching bosses_batch3_showcase) so ZERO tree trunks occlude any of the 45 v2 hero models!
	var base: Vector3 = player.global_position + Vector3(0.0, 12.0, -8.5)
	var highlights := [
		# Row 0: D1-D5 Classics, Dungeon, Underworld & Hallow
		"UmbrellaSlime", "RainbowSlime", "DemonEye", "Paladin", "Harpy",
		"HellArmoredBonesSword", "RedDevil", "VoodooDemon", "Unicorn",
		# Row 1: D6-D8 Mimics, Cavern, Jungle, Snow, Desert & Blood Moon
		"BigMimicHallow", "WaterBoltMimic", "Medusa", "RockGolem", "GiantTortoise",
		"IceGolem", "PigronHallow", "BloodNautilus", "Clown",
		# Row 2: D9 Events (Pirate, Solar Eclipse, Pumpkin Moon, Frost Moon)
		"PirateCaptain", "PirateGhost", "Butcher", "Vampire", "Mothron",
		"HeadlessHorseman", "ElfCopter", "Krampus", "Flocko",
		# Row 3: D10 Martian Madness + Old One's Army DD2
		"BrainScrambler", "MartianOfficer", "Scutlix", "MartianProbe", "MartianWalker",
		"DD2GoblinT3", "DD2WyvernT2", "DD2WitherBeastT3", "DD2DrakinT3",
		# Row 4: D11 Celestial Lunar / Cultist + D12 Wyvern / Crossovers / TorchGod
		"StardustSoldier", "SolarDrakomireRider", "SolarSolenian", "NebulaBrain",
		"CultistArcherBlue", "MoonLordFreeEye", "WyvernHead", "PalworldFoxsparksDistressed", "TorchGod",
	]
	var floating := {
		"DemonEye": true, "Harpy": true, "RedDevil": true, "VoodooDemon": true,
		"PigronHallow": true, "BloodNautilus": true, "PirateGhost": true, "Mothron": true,
		"ElfCopter": true, "Flocko": true, "MartianProbe": true, "DD2WyvernT2": true,
		"NebulaBrain": true, "MoonLordFreeEye": true, "WyvernHead": true,
	}
	var spawned: Array = []
	for i in highlights.size():
		var name: String = highlights[i]
		var path := (
			"res://src/entities/bosses/models/%s.scn" % name
			if name == "TorchGod"
			else "res://src/entities/enemies/models/%s.scn" % name
		)
		var ps: PackedScene = load(path)
		var m: Node3D = ps.instantiate()
		world.add_child(m)
		var row := i / 9
		var col := i % 9
		var y_off := 0.75 if floating.has(name) else 0.0
		m.global_position = base + Vector3((col - 4.0) * 2.15, y_off + row * 1.15, -row * 2.45)
		m.rotation_degrees = Vector3(0.0, 26.0, 0.0)
		var wl = m.get_node_or_null("WingL")
		var wr = m.get_node_or_null("WingR")
		if wl != null and wr != null:
			var angle := 0.24 if (i % 2 == 0) else -0.20
			wl.rotation = Vector3(0.0, 0.0, -angle)
			wr.rotation = Vector3(0.0, 0.0, angle)
		spawned.append(m)

	cam.look_at_from_position(base + Vector3(0.0, 6.4, 13.8), base + Vector3(0.0, 3.0, -4.8), Vector3.UP)
	for _i in range(20):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir.path_join("01_npc_3d_grand_finale_live.png"))
	for m in spawned:
		m.queue_free()
	world.queue_free()
	await process_frame
	quit(0)
