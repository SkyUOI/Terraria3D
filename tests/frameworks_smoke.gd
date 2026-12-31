extends SceneTree

# Comprehensive integration test verifying all Phase 1-5 architectural frameworks:
# 1. MiningSystem (progressive cracks + pickaxe power gating) & SoundManager (pooled SFX)
# 2. WorldSaver (region-packed chunk save/load round-trip)
# 3. FluidSystem (Water/Lava/Honey + Obsidian mixing + breath/burn/heal)
# 4. ItemPrefix & Reforging + Warding accessory defense bonus
# 5. SpecialEquipmentController (Grappling Hook, Slime Mount, Shadow Orb Light Pet)
# 6. Summoner Class (SlimeStaff -> SummonMinion AI + LeatherWhip)
# 7. WorldEventManager (Rain, Blood Moon, Slime Rain -> King Slime, Invasion)
# 8. WiringSystem (Switch -> Wire -> DartTrap + Teleporter BFS pulse)
# 9. WormBoss (Eater of Worlds multi-segment articulated boss + segment destruction)
# 10. FishingSystem (cast into Water -> bite -> reel in fish/crate)
# 11. JourneyMenu (Journey Powers: Research/Duplicate, Time Freeze, Godmode)
# 12. MultiplayerManager (ENet HostServer & clean Disconnect)

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 12:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func shot(name: String):
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.28).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func run_checks():
	var px := int(floor(player.global_position.x / 0.5))
	var py := int(floor(player.global_position.y / 0.5))
	var pz := int(floor(player.global_position.z / 0.5))

	# 1. MiningSystem progressive cracking + Pickaxe power gating + SoundManager
	var stone_pos := Vector3i(px + 2, py + 1, pz - 3)
	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	if not player.PlaceSelectedBlockAt(stone_pos):
		return fail("Failed to place StoneBlock for MiningSystem test.")
	if player.HitVoxelWithTool(stone_pos, "CopperPickaxe"):
		return fail("Stone (100 vanilla HP) should not break in 1 hit of CopperPickaxe (35 power).")
	if current_scene.MiningSystem.GetBlockDamage(stone_pos) != 35:
		return fail("Expected Stone block damage == 35 after 1 hit, got %d." % current_scene.MiningSystem.GetBlockDamage(stone_pos))
	if player.HitVoxelWithTool(stone_pos, "CopperPickaxe"):
		return fail("Stone should not break on 2nd hit of CopperPickaxe (70 damage).")
	if current_scene.MiningSystem.GetBlockDamage(stone_pos) != 70:
		return fail("Expected Stone block damage == 70 after 2 hits, got %d." % current_scene.MiningSystem.GetBlockDamage(stone_pos))
	if not player.HitVoxelWithTool(stone_pos, "CopperPickaxe"):
		return fail("Stone should break on 3rd hit of CopperPickaxe (105 >= 100).")
	if current_scene.SoundManagerNode.PlayedCount <= 0:
		return fail("Expected SoundManagerNode.PlayedCount > 0 after mining.")

	# Pickaxe power gating on Obsidian (requires 55 pickaxe power, 55 damage per GoldPickaxe hit)
	var obs_pos := Vector3i(px + 3, py + 1, pz - 3)
	player.GiveItem("Obsidian", 1)
	player.SelectItemById("Obsidian")
	if not player.PlaceSelectedBlockAt(obs_pos):
		return fail("Failed to place Obsidian block.")
	if player.HitVoxelWithTool(obs_pos, "CopperPickaxe"):
		return fail("CopperPickaxe (35) must NOT break Obsidian (requires 55).")
	if current_scene.MiningSystem.GetBlockDamage(obs_pos) != 0:
		return fail("CopperPickaxe should deal 0 damage to Obsidian.")
	if player.HitVoxelWithTool(obs_pos, "GoldPickaxe"):
		return fail("GoldPickaxe (55) should crack Obsidian, not break it in one hit.")
	if current_scene.MiningSystem.GetBlockDamage(obs_pos) != 55:
		return fail("GoldPickaxe (55) should deal exactly 55 damage to Obsidian.")
	if not player.HitVoxelWithTool(obs_pos, "GoldPickaxe"):
		return fail("GoldPickaxe should break Obsidian on 2nd strike (2*55 >= 100).")

	# 2. WorldSaver region-packed chunk persistence round-trip
	if not current_scene.TestChunkRoundTrip(Vector3i(99, 0, 99)):
		return fail("WorldSaver region chunk round-trip failed.")

	# 3. FluidSystem (Water/Lava/Honey + Obsidian mixing + Breath drain)
	var fluids = current_scene.FluidSystem
	if fluids.MixFluids(1, 2) != "Obsidian":
		return fail("Water + Lava should produce Obsidian, got: %s" % fluids.MixFluids(1, 2))
	if fluids.MixFluids(1, 3) != "HoneyBlock":
		return fail("Water + Honey should produce HoneyBlock.")
	if fluids.MixFluids(2, 3) != "CrispyHoneyBlock":
		return fail("Lava + Honey should produce CrispyHoneyBlock.")

	var test_pool_center: Vector3 = player.global_position + Vector3(5.0, 0.2, -3.5)
	fluids.AddFluidBox("TestWaterPool", 1, test_pool_center, Vector3(4.0, 3.0, 4.0))
	if fluids.GetFluidTypeAt(test_pool_center) != 1:
		return fail("Expected FluidType.Water (1) inside TestWaterPool.")
	var saved_pos := player.global_position
	player.global_position = test_pool_center
	for _i in range(12):
		await physics_frame
	if player.Breath >= 200.0:
		return fail("Expected player.Breath to drain while submerged in Water (got %f)." % player.Breath)
	player.global_position = saved_pos
	for _i in range(6):
		await physics_frame

	# 4. ItemPrefix & Reforging + Warding Accessory bonus
	player.GiveItem("SilverCoin", 10)
	player.GiveItem("IronBroadsword", 1)
	player.SelectItemById("IronBroadsword")
	var rolled: int = player.ReforgeSelectedItem(true)
	if rolled <= 0 or player.GetSelectedPrefixId() != rolled:
		return fail("Expected ReforgeSelectedItem to assign PrefixId > 0, got %d." % rolled)
	var def_before: int = player.EffectiveDefense
	player.GiveItem("HermesBoots", 1)
	if not player.EquipAccessoryWithPrefix("HermesBoots", 65): # 65 = Warding (+4 def)
		return fail("Failed to equip Warding HermesBoots.")
	if player.EffectiveDefense != def_before + 4:
		return fail("Expected Warding accessory to grant +4 defense (before=%d after=%d)." % [def_before, player.EffectiveDefense])

	# 5. SpecialEquipmentController (Grappling Hook, Slime Mount, Shadow Orb Light Pet)
	player.GiveItem("GrapplingHook", 1)
	player.GiveItem("SlimySaddle", 1)
	player.GiveItem("ShadowOrb", 1)
	if not player.ToggleMount() or not player.SpecialEquip.IsMounted:
		return fail("Expected Slime Mount to activate.")
	await physics_frame
	await physics_frame
	if not player.IsLightPetVisible():
		return fail("Expected Shadow Orb Light Pet to appear when in inventory.")
	# Aim down at the block directly below the player so the raycast never
	# depends on where the random world surface slopes or drops off in front.
	var cam: Camera3D = root.get_camera_3d()
	var saved_rot := cam.rotation_degrees
	cam.rotation_degrees = Vector3(-85.0, 0.0, 0.0)
	await physics_frame
	var hooked: bool = player.FireGrapplingHook()
	cam.rotation_degrees = saved_rot
	if not hooked or not player.SpecialEquip.IsGrappling:
		return fail("Expected Grappling Hook to latch onto nearby terrain.")
	player.SpecialEquip.ReleaseHook()

	# 6. Summoner Class (SlimeStaff -> SummonMinion + LeatherWhip)
	player.GiveItem("SlimeStaff", 1)
	player.SelectItemById("SlimeStaff")
	player.UseSelectedItem()
	await process_frame
	if get_nodes_in_group("summon_minion").size() < 1:
		return fail("Expected SlimeStaff to spawn a SummonMinion.")

	# 7. WorldEventManager (Rain, Blood Moon, Slime Rain -> King Slime, Invasion)
	var events = current_scene.WorldEvents
	events.SetRain(true)
	if not events.IsRaining or not current_scene.DayCycleNode.RainActive:
		return fail("Expected Rain event to activate.")
	events.StartBloodMoon()
	if not events.IsBloodMoon or not current_scene.DayCycleNode.BloodMoonActive:
		return fail("Expected Blood Moon event to activate.")
	events.EndBloodMoon()
	current_scene.DayCycleNode.SetMinutes(600.0) # bright morning for clean screenshot
	events.SetRain(false)
	events.StartSlimeRain()
	for _k in range(events.SlimeRainKillThreshold):
		events.RecordSlimeRainKill()
	await process_frame
	var king_found := false
	for b in get_nodes_in_group("boss"):
		if b.TypeId == "KingSlime":
			king_found = true
			b.queue_free()
	if not king_found:
		return fail("Expected 150 Slime Rain kills to auto-summon KingSlime.")
	events.StopSlimeRain()
	# Vanilla Main.StartInvasion requires an eligible active player with max life >= 200.
	player.HealthMax = 200
	player.Health = 200
	events.StartInvasion("GoblinArmy")
	events.AdvanceInvasion(60)
	if events.InvasionProgress != 60:
		return fail("Expected InvasionProgress == 60.")
	events.AdvanceInvasion(50)
	if not events.ActiveInvasion.is_empty():
		return fail("Expected Invasion to complete at 100%.")

	# 8. WiringSystem (Switch -> Wire -> DartTrap + paired Teleporters)
	var wiring = current_scene.Wiring
	var sw_pos := Vector3i(px - 4, py + 1, pz - 4)
	var pad_a := sw_pos + Vector3i(4, 0, 0)
	var pad_b := sw_pos + Vector3i(6, 0, 0)
	wiring.AddDevice(sw_pos, "Switch")
	wiring.PlaceWire(sw_pos + Vector3i(1, 0, 0))
	wiring.AddDevice(sw_pos + Vector3i(2, 0, 0), "DartTrap")
	wiring.PlaceWire(sw_pos + Vector3i(3, 0, 0))
	wiring.AddDevice(pad_a, "Teleporter")
	wiring.PlaceWire(sw_pos + Vector3i(5, 0, 0))
	wiring.AddDevice(pad_b, "Teleporter")
	var a_world: Vector3 = current_scene.Terrain.to_global(Vector3(pad_a) + Vector3.ONE * 0.5)
	var b_world: Vector3 = current_scene.Terrain.to_global(Vector3(pad_b) + Vector3.ONE * 0.5)
	player.global_position = a_world + Vector3.UP
	var pre_tp := player.global_position
	var activated: int = wiring.TriggerAt(sw_pos)
	if activated < 2 or wiring.TriggeredCount < 2:
		return fail("Expected Wiring.TriggerAt to activate DartTrap + paired Teleporters (>=2), got %d." % activated)
	if player.global_position.distance_to(pre_tp) < 0.5 or player.global_position.distance_to(b_world + Vector3.UP) > 0.25:
		return fail("Expected paired Teleporter to move player from pad A to pad B.")
	player.global_position = saved_pos

	# 9. Multi-Segment Worm Boss (Eater of Worlds via WormFood)
	# Vanilla WormFood requires the player to be in the Corruption biome.
	player.SetThirdPersonView(true)
	var biome_tool: VoxelTool = current_scene.Terrain.get_voxel_tool()
	var biome_center := Vector3i(current_scene.Terrain.to_local(player.global_position).floor())
	var ebon_model: int = current_scene.GetBlockModel("Ebonstone")
	for dx in range(-5, 6):
		for dz in range(-5, 6):
			for dy in range(5, 7):
				biome_tool.set_voxel(biome_center + Vector3i(dx, dy, dz), ebon_model)
	await physics_frame
	await process_frame
	player.GiveItem("WormFood", 1)
	player.SelectItemById("WormFood")
	player.UseSelectedItem()
	await process_frame
	for dx in range(-5, 6):
		for dz in range(-5, 6):
			for dy in range(5, 7):
				biome_tool.set_voxel(biome_center + Vector3i(dx, dy, dz), 0)
	await physics_frame
	await process_frame
	var worm = null
	for b in get_nodes_in_group("boss"):
		if b.TypeId == "EaterOfWorlds":
			worm = b
			break
	if worm == null:
		return fail("WormFood did not summon EaterOfWorlds.")
	if worm.SegmentCount != 67 or worm.AliveSegments != 67:
		return fail("Expected Classic EaterOfWorlds 67 segments, got count=%d alive=%d." % [worm.SegmentCount, worm.AliveSegments])
	# Damage one middle segment through the real segment hitbox path: it should die and split the worm.
	worm.ForceWormSegmentDamageForTest(32, 9999)
	await physics_frame
	if worm.AliveSegments >= 67 or worm.SplitCount < 1:
		return fail("Expected WormBoss segment death to destroy a segment and split the worm (AliveSegments %d, splits %d)." % [worm.AliveSegments, worm.SplitCount])
	await shot("01_worm_rain_minion_mount")
	worm.queue_free()
	await process_frame

	# 10. FishingSystem (Cast into Water -> Bite -> Reel In)
	var fishing = current_scene.Fishing
	# Deterministic vanilla bite-success check; mining SFX calls consume global RNG.
	fishing.BiteSuccessRollOverrideForTest = 0
	# Vanilla PullBobber has a 1/7 line-snap roll without a fishing-line accessory.
	player.GiveItem("HighTestFishingLine", 1)
	player.EquipAccessory("HighTestFishingLine")
	player.global_position = test_pool_center + Vector3(0.0, 0.5, 3.5)
	player.rotation_degrees = Vector3.ZERO
	player.GiveItem("WoodFishingPole", 1)
	player.SelectItemById("WoodFishingPole")
	player.UseSelectedItem()
	if not fishing.IsLineCast:
		return fail("Expected WoodFishingPole to cast bobber into TestWaterPool.")
	fishing.ForceBite()
	if not fishing.HasBite:
		return fail("Expected ForceBite to trigger HasBite.")
	if not fishing.ReelIn(player) or fishing.TotalCatches < 1:
		return fail("Expected ReelIn to catch fish/crate.")
	var caught_any: int = player.CountInventoryItem("Bass") + player.CountInventoryItem("WoodenCrate") + player.CountInventoryItem("GoldenCrate")
	if caught_any < 1:
		return fail("Expected Bass or Crate in player inventory after ReelIn.")

	# 11. JourneyMenu (Journey Powers: Research, Duplicate, Time Freeze, Godmode)
	var ui = current_scene.MainGameUi
	ui.ToggleJourneyMenu()
	await process_frame
	if not ui.JourneyPowersMenu.visible or not ui.BlocksWorldInput:
		return fail("Expected JourneyPowersMenu visible and blocking world input.")
	await shot("02_journey_powers_ui")
	if not ui.JourneyPowersMenu.ResearchItem("Torch"):
		return fail("Expected Journey ResearchItem('Torch') to succeed.")
	var torch_before: int = player.CountInventoryItem("Torch")
	if not ui.JourneyPowersMenu.DuplicateItem("Torch", 10):
		return fail("Expected Journey DuplicateItem('Torch', 10) to succeed.")
	if player.CountInventoryItem("Torch") != torch_before + 10:
		return fail("Expected +10 Torches after Journey duplication.")
	player.Godmode = true
	var hp_before: int = player.Health
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	if player.Health != hp_before:
		return fail("Expected Godmode to block player damage.")
	current_scene.DayCycleNode.TimeFrozen = true
	var t0: float = current_scene.WorldTime
	for _f in range(10):
		await process_frame
	if abs(current_scene.WorldTime - t0) > 0.001:
		return fail("Expected TimeFrozen to halt DayCycle.")
	ui.ToggleJourneyMenu()

	# 12. MultiplayerManager ENet Host & Disconnect
	var net = current_scene.Network
	var host_err = net.HostServer(17777, 4)
	if host_err != OK or not net.IsHosting:
		return fail("Expected MultiplayerManager.HostServer(17777) == OK, got %s." % str(host_err))
	net.Disconnect()
	if net.IsHosting or net.IsConnectedToServer:
		return fail("Expected MultiplayerManager.Disconnect() to clean up state.")

	print("All 12 Phase 1-5 architectural frameworks verified cleanly!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("FRAMEWORKS_FAIL: " + reason)
	quit(1)
