extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func place(world, id, cell):
	var player = world.Player
	# Statue/vase floor models are 2x3 (2-wide support row); build the supporting
	# shelf beneath the target cell so placement is validated like real gameplay.
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	for dx in range(0, 2):
		tool.set_voxel(cell + Vector3i(dx, -1, 0), stone)
		for dy in range(0, 3):
			tool.set_voxel(cell + Vector3i(dx, dy, 0), 0)
	player.ClearMainInventory()
	player.GiveItem(id,1)
	assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(id).is_true()
	return get_tree().get_nodes_in_group("placed_furniture").back()

func test_statue_pulse_and_cooldown():
	var world = Helper.spawn_world(self)
	var p = world.Player
	await Helper.wait_for_player_floor(self,p)
	var cell := Vector3i((p.global_position / 0.5).floor()) + Vector3i(0, 16, -4)
	var w = world.Wiring
	var statue = place(world,"HeartStatue",cell)
	var origin = cell + Vector3i.LEFT
	w.AddDevice(origin,"Switch")
	assert_int(w.TriggerAt(origin)).is_equal(0)
	for y in 3:
		w.PlaceWire(cell+Vector3i.UP*y)
	assert_int(w.TriggerAt(origin)).is_equal(1)
	var heart = get_tree().get_nodes_in_group("dropped_item").back()
	assert_str(heart.ItemId).is_equal("Heart")
	assert_int(w.TriggerAt(origin)).is_equal(0)
	w._physics_process(599.0/60)
	assert_int(w.TriggerAt(origin)).is_equal(0)
	w._physics_process(1.0/60)
	assert_int(w.TriggerAt(origin)).is_equal(1)
	var previous = p.Health
	p.Health = 20
	heart.global_position = p.global_position
	heart._process(1.0)
	assert_int(p.Health).is_equal(40)
	assert_int(p.CountInventoryItem("Heart")).is_equal(0)
	p.Health = previous
	statue.free()
	for id in ["StarStatue","BombStatue","AngelStatue","ObsidianVase"]:
		w._physics_process(10.0)
		statue = place(world,id,cell)
		var active = id in ["StarStatue","BombStatue"]
		assert_int(w.TriggerAt(origin)).override_failure_message(id).is_equal(1 if active else 0)
		if active:
			var drop = get_tree().get_nodes_in_group("dropped_item").back()
			assert_str(drop.ItemId).is_equal(id.trim_suffix("Statue"))
			if id == "StarStatue":
				p.Mana = 0
				drop.global_position = p.global_position
				drop._process(1.0)
				assert_int(p.Mana).is_equal(p.EffectiveMaxMana)
		statue.free()
	p.Health = 20
	world.Network.ClientReceivePickup("Heart",1,0)
	assert_int(p.Health).is_equal(40)
	await Helper.dispose_world(self,world)

func test_statue_creatures_and_limits():
	var world = Helper.spawn_world(self)
	await Helper.wait_for_player_floor(self,world.Player)
	var c := Vector3i((world.Player.global_position / 0.5).floor()) + Vector3i(0,18,-4)
	var w = world.Wiring
	w.PlaceWire(c)
	var statue = place(world,"SlimeStatue",c)
	for i in 3:
		assert_int(w.TriggerAt(c)).is_equal(1)
		assert_int(w.TriggerAt(c)).is_equal(0)
		w._physics_process(0.5)
	assert_int(w.TriggerAt(c)).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("statue_spawn").size()).is_equal(3)
	statue.free()
	for id in ["Goblin","Bat","Fish","Bunny","Skeleton","Imp","Hornet","Crab","Jellyfish","Chest","Bird","Corrupt","Eyeball","Piranha","Shark"]:
		statue = place(world,id+"Statue",c)
		w._physics_process(0.5)
		assert_int(w.TriggerAt(c)).override_failure_message(id).is_equal(1)
		var mob = get_tree().get_nodes_in_group("statue_spawn").back()
		assert_bool(mob.SpawnedFromStatue).is_true()
		assert_bool(mob.Health.CurrentHealth>0).is_true()
		assert_bool(mob.Loot==null).is_true()
		statue.free()
	assert_int(get_tree().get_nodes_in_group("statue_spawn").size()).is_equal(18)
	await Helper.dispose_world(self,world)

func test_king_and_queen_move_existing_residents():
	var world = Helper.spawn_world(self)
	await Helper.wait_for_player_floor(self,world.Player)
	var c := Vector3i((world.Player.global_position / 0.5).floor()) + Vector3i(0,18,-4)
	var w = world.Wiring
	w.PlaceWire(c)
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.free()
	var guide = world.SpawnManager.SpawnNpcAtPosition("Guide",world.Player.global_position)
	var nurse = world.SpawnManager.SpawnNpcAtPosition("Nurse",world.Player.global_position)
	for id in ["KingStatue","QueenStatue"]:
		var statue = place(world,id,c)
		w._physics_process(5.0)
		assert_int(w.TriggerAt(c)).is_equal(1)
		var npc = guide if id == "KingStatue" else nurse
		assert_float(npc.global_position.distance_to(statue.global_position)).is_less(2.0)
		assert_int(w.TriggerAt(c)).is_equal(0)
		statue.free()
	assert_int(get_tree().get_nodes_in_group("npc").size()).is_equal(2)
	await Helper.dispose_world(self,world)

func test_statue_obstruction_and_item_limits():
	var world = Helper.spawn_world(self)
	await Helper.wait_for_player_floor(self,world.Player)
	var c := Vector3i((world.Player.global_position / 0.5).floor()) + Vector3i(0,14,-3)
	var w = world.Wiring
	w.PlaceWire(c + Vector3i.UP*2)
	var tool = world.Terrain.get_voxel_tool()
	for id in ["SharkStatue","HornetStatue","UnicornStatue","PigronStatue"]:
		var statue = place(world,id,c)
		tool.set_voxel(c+Vector3i.UP,world.GetBlockModel("Stone"))
		assert_int(w.TriggerAt(c+Vector3i.UP*2)).is_equal(0)
		tool.set_voxel(c+Vector3i.UP,0)
		assert_int(w.TriggerAt(c+Vector3i.UP*2)).is_equal(0)
		w._physics_process(0.5)
		assert_int(w.TriggerAt(c+Vector3i.UP*2)).is_equal(1)
		w._physics_process(0.5)
		statue.free()
	var bomb = place(world,"BombStatue",c)
	var drops = []
	for limit in [3,6,10]:
		while drops.size() < limit:
			w._physics_process(10)
			assert_int(w.TriggerAt(c+Vector3i.UP*2)).is_equal(1)
			drops.append(get_tree().get_nodes_in_group("dropped_item").back())
			if limit == 10:
				drops.back().global_position = bomb.global_position + Vector3.BACK*28
		w._physics_process(10)
		assert_int(w.TriggerAt(c+Vector3i.UP*2)).is_equal(0)
		for d in drops:
			d.global_position = bomb.global_position + Vector3.BACK*(12 if limit == 3 else 28)
	await Helper.dispose_world(self,world)


func test_monument_wiring():
	var variants := {
		"SquirrelStatue": ["Squirrel", "SquirrelRed"],
		"ButterflyStatue": ["Butterfly"],
		"WormStatue": ["Worm"],
		"FireflyStatue": ["Firefly", "LightningBug"],
		"ScorpionStatue": ["ScorpionBlack", "Scorpion"],
		"SnailStatue": ["Snail", "GlowingSnail"],
		"GrasshopperStatue": ["Grasshopper"],
		"MouseStatue": ["Mouse"],
		"DuckStatue": ["Duck", "DuckWhite"],
		"PenguinStatue": ["Penguin"],
		"FrogStatue": ["Frog"],
		"BuggyStatue": ["Grubby", "Sluggy", "Buggy"],
		"WallCreeperStatue": ["WallCreeper"],
		"UnicornStatue": ["Unicorn"],
		"DripplerStatue": ["Drippler"],
		"WraithStatue": ["Wraith"],
		"BoneSkeletonStatue": ["BoneThrowingSkeleton"],
		"UndeadVikingStatue": ["UndeadViking"],
		"MedusaStatue": ["Medusa"],
		"HarpyStatue": ["Harpy"],
		"PigronStatue": ["PigronCorruption", "PigronHallow", "PigronCrimson"],
		"HopliteStatue": ["GreekSkeleton"],
		"GraniteGolemStatue": ["GraniteGolem"],
		"ZombieArmStatue": ["ArmedZombie"],
		"BloodZombieStatue": ["BloodZombie"],
		"OwlStatue": ["Owl"],
		"SeagullStatue": ["Seagull"],
		"DragonflyStatue": ["BlackDragonfly", "BlueDragonfly", "GreenDragonfly", "OrangeDragonfly", "RedDragonfly", "YellowDragonfly"],
		"TurtleStatue": ["Turtle", "TurtleJungle"],
		"MacawStatue": ["ScarletMacaw", "BlueMacaw"],
		"ToucanStatue": ["Toucan"],
		"CockatielStatue": ["YellowCockatiel", "GrayCockatiel"],
	}
	var world = Helper.spawn_world(self)
	await Helper.wait_for_player_floor(self,world.Player)
	var c := Vector3i((world.Player.global_position / 0.5).floor()) + Vector3i(0,18,-4)
	var w = world.Wiring
	w.PlaceWire(c)
	for id in variants:
		var statue = place(world,id,c)
		assert_int(w.TriggerAt(c)).override_failure_message(id).is_equal(1)
		var mob = get_tree().get_nodes_in_group("statue_spawn").back()
		assert_bool(mob.TypeId in variants[id]).override_failure_message(id).is_true()
		assert_bool(mob.BodyMesh != null).override_failure_message(id).is_true()
		assert_bool(mob.SpawnedFromStatue).is_true()
		w._physics_process(29.0/60)
		assert_int(w.TriggerAt(c)).is_equal(0)
		w._physics_process(1.0/60)
		statue.free()
	for id in ["AlphabetStatueA","AlphabetStatue0"]:
		var statue = place(world,id,c)
		assert_int(w.TriggerAt(c)).is_equal(0)
		statue.free()
	await Helper.dispose_world(self,world)

func test_shared_dragonfly_limit():
	var world = Helper.spawn_world(self)
	await Helper.wait_for_player_floor(self,world.Player)
	var cell := Vector3i((world.Player.global_position / 0.5).floor()) + Vector3i(0,16,-3)
	var w = world.Wiring
	w.PlaceWire(cell)
	place(world,"DragonflyStatue",cell)
	for i in 3:
		assert_int(w.TriggerAt(cell)).is_equal(1)
		w._physics_process(0.5)
	assert_int(w.TriggerAt(cell)).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("statue_spawn").size()).is_equal(3)
	await Helper.dispose_world(self,world)
