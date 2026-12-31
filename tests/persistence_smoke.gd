extends SceneTree

# Two-process persistence check (same XDG_DATA_HOME):
#   PERSIST_PHASE=1 -> build/save world state
#   PERSIST_PHASE=2 -> reload world in a fresh process and verify every feature survives.

var phase := 1
var player: CharacterBody3D
var frames_on_floor := 0
var settled := false
var start_ms := 0
var saved := {}

func vec_to_arr(v: Vector3i) -> Array:
	return [v.x, v.y, v.z]

func arr_to_vec(a: Array) -> Vector3i:
	return Vector3i(int(a[0]), int(a[1]), int(a[2]))

func _initialize():
	start_ms = Time.get_ticks_msec()
	phase = int(OS.get_environment("PERSIST_PHASE"))
	if phase <= 1:
		DirAccess.make_dir_recursive_absolute("user://Worlds")
		var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
		f.store_string('{"WorldName":"Test","Seed":2111255746}')
		f.close()
	else:
		var mf := FileAccess.open("user://persist_meta.json", FileAccess.READ)
		if mf == null:
			fail("Missing persist_meta.json from save phase.")
			return
		var parsed = JSON.parse_string(mf.get_as_text())
		if typeof(parsed) != TYPE_DICTIONARY:
			fail("Invalid persist_meta.json.")
			return
		saved = parsed
	call_deferred("load_world")

func load_world():
	frames_on_floor = 0
	settled = false
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if settled or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			settled = true
			call_deferred("run_phase")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player settle in phase %d." % phase)
	return false

func find_air(base: Vector3i, offset: Vector3i, sky: int = 20) -> Vector3i:
	for dy in range(sky):
		var c := base + offset + Vector3i(0, dy, 0)
		if current_scene.GetVoxelModel(c) == 0:
			return c
	return Vector3i(99999, 99999, 99999)

func find_floor_air(base: Vector3i, offset: Vector3i, range_y: int = 24) -> Vector3i:
	for dy in range(range_y, -range_y - 1, -1):
		var c := base + offset + Vector3i(0, dy, 0)
		if current_scene.GetVoxelModel(c) == 0 and current_scene.GetVoxelModel(c + Vector3i.DOWN) != 0:
			return c
	return find_air(base, offset, range_y)

func run_phase():
	if phase == 1:
		save_phase()
	else:
		verify_phase()

func save_phase():
	var base := Vector3i((player.global_position / 0.5).floor())
	saved["base"] = vec_to_arr(base)

	# 0. Biome torch style persistence (Torch God's Favor Ice Torch style 9).
	# Place on natural solid ground and set position before AddChild so _Ready resolves
	# Floor support at the final cell (vanilla WorldGen.CheckTorch support rules).
	var torch_probe_y: int = base.y
	while torch_probe_y > base.y - 16 and current_scene.GetVoxelModel(
			Vector3i(base.x + 2, torch_probe_y, base.z + 2)) == 0:
		torch_probe_y -= 1
	var torch_cell := Vector3i(base.x + 2, torch_probe_y + 1, base.z + 2)
	var style_torch = load("res://src/PlacedTorch.cs").new()
	style_torch.TorchStyle = 9
	style_torch.position = current_scene.to_local(current_scene.Terrain.to_global(
		Vector3(torch_cell.x + 0.5, torch_cell.y, torch_cell.z + 0.5)))
	current_scene.add_child(style_torch)
	style_torch.add_to_group("placed_torch")
	saved["style_torch_pos"] = [style_torch.global_position.x, style_torch.global_position.y, style_torch.global_position.z]

	# 1. Player-placed housing furniture (on natural solid ground, matching placement support rules).
	var furniture_ids := ["WoodenTable", "WoodenChair", "WoodenDoor"]
	for i in range(furniture_ids.size()):
		var id: String = furniture_ids[i]
		player.GiveItem(id, 1)
		player.SelectItemById(id)
		var c := find_floor_air(base, Vector3i(4 + i * 2, 0, 4), 24)
		if not player.PlaceSelectedBlockAt(c):
			return fail("Could not place furniture %s for persistence test." % id)

	# 1b. Hammered Wood Platform (voxel block, shaped into slope1) persists as a voxel edit.
	var platform_cell := find_air(base, Vector3i(10, 0, 4), 24)
	player.GiveItem("WoodPlatform", 1)
	player.SelectItemById("WoodPlatform")
	if not player.PlaceSelectedBlockAt(platform_cell):
		return fail("Could not place WoodPlatform voxel for persistence test.")
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	if not player.HammerVoxelAt(platform_cell) or current_scene.GetVoxelShape(platform_cell) != 2:
		return fail("Could not hammer WoodPlatform into slope1 before saving.")
	saved["platform_cell"] = vec_to_arr(platform_cell)

	# 2. Wiring & device state
	var sw_pos := find_air(base, Vector3i(-5, 0, 4), 24)
	var wire_pos := sw_pos + Vector3i(1, 0, 0)
	var trap_pos := sw_pos + Vector3i(2, 0, 0)
	current_scene.Wiring.AddDevice(sw_pos, "Switch")
	current_scene.Wiring.PlaceWire(wire_pos)
	current_scene.Wiring.AddDevice(trap_pos, "DartTrap")
	current_scene.Wiring.TriggerAt(sw_pos)
	saved["sw_pos"] = vec_to_arr(sw_pos)
	saved["trap_pos"] = vec_to_arr(trap_pos)

	# 3. Simulated liquid cell resting on a solid support (stable across ticks)
	var fluid_cell := find_air(base, Vector3i(-4, 6, -4), 30)
	var support := fluid_cell + Vector3i.DOWN
	if current_scene.GetVoxelModel(support) == 0:
		player.GiveItem("StoneBlock", 1)
		player.SelectItemById("StoneBlock")
		if not player.PlaceSelectedBlockAt(support):
			return fail("Could not place fluid support block.")
	var fluid_world: Vector3 = current_scene.Terrain.to_global(Vector3(fluid_cell.x + 0.5, fluid_cell.y + 0.5, fluid_cell.z + 0.5))
	if not current_scene.FluidSystem.AddSimulationSource(fluid_world, 1, 1):
		return fail("Could not add simulation source for persistence test.")
	saved["fluid_cell"] = vec_to_arr(fluid_cell)

	# 3b. Background wall on the ground face
	var ground_cell := Vector3i(base.x, base.y - 1, base.z)
	for dy in range(1, 12):
		var c := Vector3i(base.x, base.y - dy, base.z)
		if current_scene.GetVoxelModel(c) != 0:
			ground_cell = c
			break
	if not current_scene.Walls.PlaceWall(ground_cell, Vector3i.UP, "WoodWall"):
		return fail("Could not place background wall for persistence test.")
	saved["wall_cell"] = vec_to_arr(ground_cell)

	# 4. Voxel edit
	var voxel_cell := find_air(base, Vector3i(6, 2, 6), 30)
	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	if not player.PlaceSelectedBlockAt(voxel_cell):
		return fail("Could not place voxel edit for persistence test.")
	saved["voxel_cell"] = vec_to_arr(voxel_cell)

	# 4b. Hammered shape variant (half block) persisted as a stable appended voxel model ID.
	var shape_cell := find_air(base, Vector3i(8, 2, 6), 30)
	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	if not player.PlaceSelectedBlockAt(shape_cell):
		return fail("Could not place block for hammered shape persistence.")
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	if not player.HammerVoxelAt(shape_cell) or current_scene.GetVoxelShape(shape_cell) != 1:
		return fail("Could not hammer block into a half shape before saving.")
	saved["shape_cell"] = vec_to_arr(shape_cell)

	# 4c. Portal Gun portals on hammered half block and slope (persisted world state).
	var half_portal_cell: Vector3i = shape_cell
	current_scene.Network.RequestPortalPlacement(half_portal_cell, Vector3.UP, 0, Vector3(0.5, 0.5, 0.5))
	var slope_portal_cell := find_air(base, Vector3i(12, 2, 6), 30)
	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	if not player.PlaceSelectedBlockAt(slope_portal_cell):
		return fail("Could not place slope block for portal persistence test.")
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	if not player.HammerVoxelAt(slope_portal_cell) or current_scene.GetVoxelShape(slope_portal_cell) != 1:
		return fail("Could not hammer half shape for slope portal persistence test.")
	if not player.HammerVoxelAt(slope_portal_cell) or current_scene.GetVoxelShape(slope_portal_cell) != 2:
		return fail("Could not hammer slope1 shape for slope portal persistence test.")
	var slope_portal_normal := Vector3(1.0, 1.0, 0.0).normalized()
	current_scene.Network.RequestPortalPlacement(
		slope_portal_cell, slope_portal_normal, 1, Vector3(0.25, 0.75, 0.5))
	await process_frame
	saved["half_portal_cell"] = vec_to_arr(half_portal_cell)
	saved["slope_portal_cell"] = vec_to_arr(slope_portal_cell)

	# 5. Prefixed item inside a generated structure chest (vanilla has no starter Adventure chest)
	var chest = null
	for node in get_nodes_in_group("placed_chest"):
		if node.ChestKey == "Surface1":
			chest = node
			break
	if chest == null:
		return fail("Surface1 structure chest missing.")
	chest.AddItem("IronBroadsword", 1, 5)
	if not chest.HasItemWithPrefix("IronBroadsword", 5):
		return fail("Could not add prefixed item to chest.")

	# 6. NPC housing status
	var guide = null
	for npc in get_nodes_in_group("npc"):
		if npc.TypeId == "Guide":
			guide = npc
			break
	if guide == null:
		return fail("Guide NPC missing.")
	guide.HasMovedIn = true

	# 7. Placed Pylon (3D model + family) persists across reloads.
	var pylon_cell := find_floor_air(base, Vector3i(-12, 2, 4), 24)
	player.GiveItem("TeleportationPylonPurity", 1)
	player.SelectItemById("TeleportationPylonPurity")
	if not player.PlaceSelectedBlockAt(pylon_cell):
		return fail("Could not place Pylon for persistence test.")
	saved["pylon_cell"] = vec_to_arr(pylon_cell)

	# 7b. Eternia Crystal Stand placement, Tavernkeep unlock and Old One's Army T3 flag persist.
	var stand_cell := find_air(base, Vector3i(-16, 4, 4), 30)
	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	if current_scene.GetVoxelModel(stand_cell + Vector3i(0, -1, 0)) == 0:
		player.PlaceSelectedBlockAt(stand_cell + Vector3i(0, -1, 0))
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(stand_cell):
		return fail("Could not place Eternia Crystal Stand for persistence test.")
	saved["eternia_stand_cell"] = vec_to_arr(stand_cell)
	# Build a 3x3 arena floor around the stand so Old One's Army can start, then begin a
	# Tier 1 encounter, advance into the between-wave wait, and damage the crystal.
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			var floor_cell := stand_cell + Vector3i(dx, -1, dz)
			if current_scene.GetVoxelModel(floor_cell) == 0:
				player.GiveItem("StoneBlock", 1)
				player.SelectItemById("StoneBlock")
				if not player.PlaceSelectedBlockAt(floor_cell):
					return fail("Could not build Eternia arena floor for persistence test.")
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			for dy in range(0, 3):
				var air_cell := stand_cell + Vector3i(dx, dy, dz)
				if current_scene.GetVoxelModel(air_cell) != 0:
					return fail("Eternia arena headroom cell %s is blocked." % str(air_cell))
	if not bool(current_scene.WorldEvents.IsOldOnesArmyArenaValid(stand_cell)):
		return fail("Eternia Crystal Stand arena is not valid for persistence test.")
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.SetThirdPersonView(false)
	player.global_position = current_scene.Terrain.to_global(Vector3(stand_cell.x + 0.5, stand_cell.y + 1.0, stand_cell.z + 0.5))
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await physics_frame
	var world_events = current_scene.WorldEvents
	if str(world_events.ActiveInvasion) != "OldOnesArmy":
		return fail("Could not start Old One's Army for persistence test (active=%s)." % str(world_events.ActiveInvasion))
	world_events.AddOldOnesArmyKillsForTest(int(world_events.OldOnesArmyRequiredKills))
	if not bool(world_events.OldOnesArmyBetweenWaves):
		return fail("Old One's Army did not enter between-wave wait after completing wave kills.")
	for crystal in get_nodes_in_group("eternia_crystal"):
		if is_instance_valid(crystal):
			crystal.TakeDamage(1000, Vector3.ZERO)
	await process_frame
	saved["dd2_tier"] = int(world_events.OldOnesArmyTier)
	saved["dd2_wave"] = int(world_events.OldOnesArmyWave)
	saved["dd2_required"] = int(world_events.OldOnesArmyRequiredKills)
	saved["dd2_delay"] = float(world_events.OldOnesArmyWaveDelayLeft)
	current_scene.MarkBossDefeated("BrainOfCthulhu")
	current_scene.TrySpawnTavernkeep()
	current_scene.MarkDD2InvasionDefeated(3)
	current_scene.MarkMartianMadnessDefeated()
	current_scene.MarkPirateInvasionDefeated()
	await process_frame

	# 8. Hardmode Demon Altar smash: broken altar, ore tier and generated ore edits persist.
	var progress = current_scene.get_node("WorldProgress")
	progress.ApplyHardmodeNow()
	progress.ProcessPendingVStrip(1000000)
	var altar = null
	for node in get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and node.StationId in ["DemonAltar", "CrimsonAltar"]:
			altar = node
			break
	if altar == null:
		return fail("Demon/Crimson Altar missing for persistence test.")
	var altar_voxel: Vector3i = altar.VoxelPos
	var first_hit: bool = current_scene.HammerDemonAltar(altar, player, "Pwnhammer")
	if not first_hit:
		return fail("First Pwnhammer hit on Demon Altar did not accumulate for persistence test.")
	if current_scene.AltarSmashCount != 0 or not is_instance_valid(altar):
		return fail("Demon Altar smashed before reaching 100 hammer damage.")
	var smashed: bool = current_scene.HammerDemonAltar(altar, player, "Pwnhammer")
	if not smashed:
		return fail("Could not smash Demon Altar for persistence test.")
	var ore_count: int = current_scene.GetLastAltarOreCellCount()
	if ore_count <= 0 or current_scene.LastAltarOreBlocks < 20:
		return fail("Altar smash generated no persistent ore edits.")
	saved["altar_voxel"] = vec_to_arr(altar_voxel)
	saved["altar_tier"] = str(current_scene.LastAltarOreTier)
	saved["altar_ore_block"] = str(current_scene.LastAltarOreBlockId)
	saved["altar_ore_cell"] = vec_to_arr(current_scene.GetLastAltarOreCell(0))
	await process_frame

	# 9. Mid-event Frost Moon (COM-19) persists active type, wave progress and night time.
	var moon_events = current_scene.WorldEvents
	current_scene.DayCycleNode.TimeFrozen = true
	current_scene.DayCycleNode.SetMinutes(1200.0)
	moon_events.set_process(false)
	moon_events.StartFrostMoon()
	moon_events.SetMoonEventWaveForTest(14)
	moon_events.AddMoonEventPointsForTest(500)
	saved["moon_active"] = str(moon_events.ActiveMoonEvent)
	saved["moon_wave"] = int(moon_events.MoonEventWave)
	saved["moon_kills"] = int(moon_events.MoonEventWaveKills)
	saved["moon_total"] = int(moon_events.MoonEventTotalPoints)
	saved["moon_required"] = int(moon_events.MoonEventWaveRequired)

	current_scene.SaveAllState()
	var meta := FileAccess.open("user://persist_meta.json", FileAccess.WRITE)
	meta.store_string(JSON.stringify(saved))
	meta.close()
	print("PERSIST_SAVE_OK")
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func verify_phase():
	current_scene.WorldEvents.set_process(false)
	# 0. Biome torch style restored
	var st: Array = saved["style_torch_pos"]
	var expected_style_torch := Vector3(float(st[0]), float(st[1]), float(st[2]))
	var style_torch_ok := false
	for node in get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and int(node.TorchStyle) == 9 and bool(node.IsLit) and \
				node.global_position.distance_to(expected_style_torch) < 0.05:
			style_torch_ok = true
			break
	if not style_torch_ok:
		return fail("Ice Torch style 9 was not restored after reload.")
	# 1. Furniture restored
	var found_furniture := {}
	for node in get_nodes_in_group("placed_furniture"):
		found_furniture[node.FurnitureId] = true
	for id in ["WoodenTable", "WoodenChair", "WoodenDoor"]:
		if not found_furniture.has(id):
			return fail("Furniture %s was not restored after reload." % id)

	# 1b. Hammered platform voxel (slope1) restored with base block identity.
	var pc: Vector3i = arr_to_vec(saved["platform_cell"])
	var platform_ok := false
	for _i in range(40):
		if current_scene.GetVoxelShape(pc) == 2 and current_scene.GetVoxelBlockId(pc) == "WoodPlatform":
			platform_ok = true
			break
		await process_frame
	if not platform_ok:
		return fail("Hammered platform slope was not restored after reload (shape=%d id=%s)." % [
			current_scene.GetVoxelShape(pc), current_scene.GetVoxelBlockId(pc)])

	# 2. Wiring & toggled device state restored
	if not current_scene.Wiring.HasDeviceAt(arr_to_vec(saved["sw_pos"]), "Switch"):
		return fail("Switch device was not restored.")
	if not current_scene.Wiring.HasDeviceAt(arr_to_vec(saved["trap_pos"]), "DartTrap"):
		return fail("DartTrap device was not restored.")
	if not current_scene.Wiring.GetDeviceStateAt(arr_to_vec(saved["trap_pos"])):
		return fail("DartTrap toggled state was not preserved.")

	# 3. Fluid cell restored (pending fluid restoration waits for the local chunk
	# to become editable, so allow streaming/edits to pump before asserting).
	var fc: Vector3i = arr_to_vec(saved["fluid_cell"])
	var fw: Vector3 = current_scene.Terrain.to_global(Vector3(fc.x + 0.5, fc.y + 0.5, fc.z + 0.5))
	var fluid_ok := false
	for _i in range(180):
		if current_scene.FluidSystem.GetSimulationFluidTypeAt(fw) == 1 and current_scene.FluidSystem.GetSimulationLevelAt(fw) == 1:
			fluid_ok = true
			break
		await process_frame
	if not fluid_ok:
		return fail("Simulated fluid cell was not restored (type=%d level=%d)." % [current_scene.FluidSystem.GetSimulationFluidTypeAt(fw), current_scene.FluidSystem.GetSimulationLevelAt(fw)])

	# 3b. Background wall restored
	if not current_scene.Walls.HasWall(arr_to_vec(saved["wall_cell"]), Vector3i.UP) or \
			current_scene.Walls.GetWallId(arr_to_vec(saved["wall_cell"]), Vector3i.UP) != "WoodWall":
		return fail("Background wall was not restored after reload.")

	# 4. Voxel edit restored (pending pump may need frames)
	var vc: Vector3i = arr_to_vec(saved["voxel_cell"])
	var model := 0
	for _i in range(40):
		model = current_scene.GetVoxelModel(vc)
		if model != 0:
			break
		await process_frame
	if model == 0:
		return fail("Voxel edit at %s was not restored." % str(vc))

	# 4b. Hammered half-block model variant restored with base block identity.
	var sc: Vector3i = arr_to_vec(saved["shape_cell"])
	var shape_ok := false
	for _i in range(40):
		if current_scene.GetVoxelShape(sc) == 1 and current_scene.GetVoxelBlockId(sc) == "Stone":
			shape_ok = true
			break
		await process_frame
	if not shape_ok:
		return fail("Hammered half-block shape was not restored after reload (shape=%d id=%s)." % [
			current_scene.GetVoxelShape(sc), current_scene.GetVoxelBlockId(sc)])

	# 4c. Portal Gun portals restored on hammered half and slope surfaces.
	var half_pc: Vector3i = arr_to_vec(saved["half_portal_cell"])
	var slope_pc: Vector3i = arr_to_vec(saved["slope_portal_cell"])
	var half_portal_ok := false
	var slope_portal_ok := false
	for _i in range(60):
		for node in get_nodes_in_group("portal_gate"):
			if not is_instance_valid(node) or int(node.OwnerPeerId) != 1:
				continue
			if int(node.Form) == 0 and node.SupportCell == half_pc:
				if int(node.SupportShape) == 1 and node.SurfaceNormal.is_equal_approx(Vector3.UP) and \
						node.LocalSurfacePoint.distance_to(Vector3(0.5, 0.5, 0.5)) < 0.05:
					half_portal_ok = true
			if int(node.Form) == 1 and node.SupportCell == slope_pc:
				var expected_slope_normal := Vector3(1.0, 1.0, 0.0).normalized()
				if int(node.SupportShape) == 2 and node.SurfaceNormal.dot(expected_slope_normal) > 0.995 and \
						node.LocalSurfacePoint.distance_to(Vector3(0.25, 0.75, 0.5)) < 0.06:
					slope_portal_ok = true
		if half_portal_ok and slope_portal_ok:
			break
		await process_frame
	if not half_portal_ok or not slope_portal_ok:
		return fail("Portal Gun shaped portals were not restored after reload (half=%s slope=%s count=%d)." % [
			str(half_portal_ok), str(slope_portal_ok), get_nodes_in_group("portal_gate").size()])
	await create_timer(0.5).timeout
	var still_half_portal := false
	var still_slope_portal := false
	for node in get_nodes_in_group("portal_gate"):
		if not is_instance_valid(node) or int(node.OwnerPeerId) != 1:
			continue
		if int(node.Form) == 0 and node.SupportCell == half_pc and node.IsSupportValid():
			still_half_portal = true
		if int(node.Form) == 1 and node.SupportCell == slope_pc and node.IsSupportValid():
			still_slope_portal = true
	if not still_half_portal or not still_slope_portal:
		return fail("Restored shaped portals were invalidated after reload (half=%s slope=%s)." % [
			str(still_half_portal), str(still_slope_portal)])

	# 5. Chest prefixed item restored
	var chest = null
	for node in get_nodes_in_group("placed_chest"):
		if node.ChestKey == "Surface1":
			chest = node
			break
	if chest == null or not chest.HasItemWithPrefix("IronBroadsword", 5):
		return fail("Prefixed chest item was not restored.")

	# 6. NPC housing status restored
	var guide = null
	for npc in get_nodes_in_group("npc"):
		if npc.TypeId == "Guide":
			guide = npc
			break
	if guide == null or not guide.HasMovedIn:
		return fail("Guide HasMovedIn state was not restored.")

	# 7. Placed Pylon restored with its 3D model.
	var expected_pylon: Vector3i = arr_to_vec(saved["pylon_cell"])
	var pylon_ok := false
	for node in get_nodes_in_group("placed_pylon"):
		if node.PylonType == "Purity" and node.VoxelPos == expected_pylon and node.get_node_or_null("PylonModel") != null:
			pylon_ok = true
	if not pylon_ok:
		return fail("Placed Pylon was not restored after reload.")
	# Vanilla normal-world starter roster is Guide (+ Dungeon Old Man) plus
	# progression-arrived Tavernkeep; verify those persisted rather than an old
	# pre-vanilla lineup of nine starter NPCs.
	var restored_roster := {}
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			restored_roster[str(npc.TypeId)] = true
	for expected_npc in ["Guide", "OldMan", "Tavernkeep"]:
		if not restored_roster.has(expected_npc):
			return fail("Town NPC %s was not restored after reload." % expected_npc)
	var expected_stand: Vector3i = arr_to_vec(saved["eternia_stand_cell"])
	var stand_ok := false
	for node in get_nodes_in_group("placed_eternia_stand"):
		if is_instance_valid(node) and node.VoxelPos == expected_stand and node.get_node_or_null("StandQuad") != null:
			stand_ok = true
	if not stand_ok:
		return fail("Eternia Crystal Stand was not restored after reload.")
	if not current_scene.IsDD2InvasionDefeated(1) or not current_scene.IsDD2InvasionDefeated(2) or not current_scene.IsDD2InvasionDefeated(3):
		return fail("Old One's Army Tier 1/2/3 victory flags were not restored after reload.")
	if not current_scene.IsMartianMadnessDefeated():
		return fail("Martian Madness victory flag (DownedMartians) was not restored after reload.")
	if not current_scene.IsPirateInvasionDefeated():
		return fail("Pirate Invasion victory flag (DownedPirates) was not restored after reload.")

	# 7c. Mid-event Old One's Army encounter resumed across process restart.
	var resumed_events = current_scene.WorldEvents
	if str(resumed_events.ActiveInvasion) != "OldOnesArmy":
		return fail("Mid-event Old One's Army invasion was not restored (active='%s')." % str(resumed_events.ActiveInvasion))
	if int(resumed_events.OldOnesArmyTier) != int(saved["dd2_tier"]) or \
		int(resumed_events.OldOnesArmyWave) != int(saved["dd2_wave"]) or \
		int(resumed_events.OldOnesArmyRequiredKills) != int(saved["dd2_required"]):
		return fail("Old One's Army wave state mismatch after reload (tier=%d wave=%d req=%d)." % [
			int(resumed_events.OldOnesArmyTier), int(resumed_events.OldOnesArmyWave), int(resumed_events.OldOnesArmyRequiredKills)])
	if not bool(resumed_events.OldOnesArmyBetweenWaves) or float(resumed_events.OldOnesArmyWaveDelayLeft) <= 0.0 or \
		float(resumed_events.OldOnesArmyWaveDelayLeft) > 31.0:
		return fail("Old One's Army between-wave wait was not restored (between=%s delay=%.2f)." % [
			str(resumed_events.OldOnesArmyBetweenWaves), float(resumed_events.OldOnesArmyWaveDelayLeft)])
	if int(resumed_events.OldOnesArmyWaveKills) != int(resumed_events.OldOnesArmyRequiredKills):
		return fail("Old One's Army wave kills were not restored (%d/%d)." % [
			int(resumed_events.OldOnesArmyWaveKills), int(resumed_events.OldOnesArmyRequiredKills)])
	var resumed_crystals := get_nodes_in_group("eternia_crystal")
	if resumed_crystals.size() != 1:
		return fail("Mid-event Eternia Crystal was not restored exactly once (count=%d)." % resumed_crystals.size())
	var resumed_crystal = resumed_crystals[0]
	if int(resumed_crystal.Health.CurrentHealth) < 4000 or int(resumed_crystal.Health.CurrentHealth) > 4020:
		return fail("Saved Eternia Crystal health was not restored (hp=%d)." % int(resumed_crystal.Health.CurrentHealth))
	if get_nodes_in_group("dd2_lane_portal").size() != 2:
		return fail("Mid-event Old One's Army lane portals were not restored (count=%d)." % get_nodes_in_group("dd2_lane_portal").size())

	# 7d. Mid-event Frost Moon encounter resumed across process restart.
	var resumed_moon = current_scene.WorldEvents
	if not bool(resumed_moon.FrostMoonActive) or str(resumed_moon.ActiveMoonEvent) != str(saved["moon_active"]):
		return fail("Mid-event Frost Moon was not restored (active=%s frost=%s)." % [
			str(resumed_moon.ActiveMoonEvent), str(resumed_moon.FrostMoonActive)])
	if (int(resumed_moon.MoonEventWave) != int(saved["moon_wave"]) or
			int(resumed_moon.MoonEventWaveKills) != int(saved["moon_kills"]) or
			int(resumed_moon.MoonEventTotalPoints) != int(saved["moon_total"]) or
			int(resumed_moon.MoonEventWaveRequired) != int(saved["moon_required"])):
		return fail("Frost Moon wave state mismatch after reload (wave=%d kills=%d total=%d req=%d)." % [
			int(resumed_moon.MoonEventWave), int(resumed_moon.MoonEventWaveKills),
			int(resumed_moon.MoonEventTotalPoints), int(resumed_moon.MoonEventWaveRequired)])
	if not current_scene.DayCycleNode.IsNight:
		return fail("Saved moon event night time was not restored (minutes=%.1f)." % current_scene.DayCycleNode.Minutes)
	for _i in range(18):
		await process_frame
	var moon_ui = current_scene.get_node("MainGameUI")
	var frost_title := str(TranslationServer.translate("Game.Bestiary_Invasions.FrostMoon"))
	if not bool(moon_ui.InvasionProgressHudVisible) or str(moon_ui.InvasionProgressTitleText) != frost_title:
		return fail("Restored Frost Moon HUD title missing (visible=%s title='%s')." % [
			str(moon_ui.InvasionProgressHudVisible), str(moon_ui.InvasionProgressTitleText)])
	if not str(moon_ui.InvasionProgressWaveText).contains("14"):
		return fail("Restored Frost Moon HUD wave text missing wave 14 ('%s')." % str(moon_ui.InvasionProgressWaveText))

	# 8. Hardmode altar smash persistence: broken altar, ore tier and ore voxel edits.
	if not current_scene.IsHardmode:
		return fail("Hardmode progression was not restored after reload.")
	if current_scene.AltarSmashCount < 1:
		return fail("AltarSmashCount was not restored after reload.")
	if str(current_scene.HardmodeCobaltOreTier) != str(saved["altar_tier"]):
		return fail("Hardmode Cobalt/Palladium tier changed after reload (%s vs %s)." % [
			str(current_scene.HardmodeCobaltOreTier), str(saved["altar_tier"])])
	var restored_altar: Vector3i = arr_to_vec(saved["altar_voxel"])
	if not current_scene.IsDemonAltarBroken(restored_altar):
		return fail("Broken Demon Altar position was not restored after reload.")
	for node in get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and node.StationId in ["DemonAltar", "CrimsonAltar"] and node.VoxelPos == restored_altar:
			return fail("Smashed Demon/Crimson Altar respawned after reload.")
	var restored_ore_cell: Vector3i = arr_to_vec(saved["altar_ore_cell"])
	var expected_ore: String = str(saved["altar_ore_block"])
	var ore_restored := false
	for _i in range(80):
		if current_scene.GetVoxelBlockId(restored_ore_cell) == expected_ore:
			ore_restored = true
			break
		await process_frame
	if not ore_restored:
		return fail("Generated hardmode ore block was not restored after reload (cell=%s expected=%s got=%s)." % [
			str(restored_ore_cell), expected_ore, current_scene.GetVoxelBlockId(restored_ore_cell)])

	print("PERSIST_VERIFY_OK")
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("PERSIST_FAIL: " + reason)
	quit(1)
