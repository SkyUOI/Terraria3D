using System.Collections.Generic;
using Godot;
using GdUnit4;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-MINECART-TRACKCOLLISION-MAGNET-PORT: pure port tests for vanilla
/// Minecart.TrackCollision magnet stepping, state transitions and end markers.
/// </summary>
[TestSuite]
public partial class MinecartTrackCollisionRulesTests
{
    private sealed class GridSource : IMinecartTrackTileSource
    {
        private readonly Dictionary<(int X, int Y), MinecartTrackTile> _tiles = new();

        public GridSource Tile(int x, int y, int front, int back = -1)
        {
            _tiles[(x, y)] = new MinecartTrackTile(front, back);
            return this;
        }

        public bool TryGetTrackTile(int tileX, int tileY, out MinecartTrackTile tile) =>
            _tiles.TryGetValue((tileX, tileY), out tile);
    }

    private static Vector2 MagnetPosition(float magnetX, float magnetY) =>
        new(magnetX - 10f, magnetY - 47f);

    private static MinecartCollisionResult Step(GridSource world, float magnetX, float magnetY,
        Vector2 velocity, bool followDown = false, bool followUp = false,
        Vector2 lastBoost = default, bool trackOnly = false)
    {
        Vector2 position = MagnetPosition(magnetX, magnetY);
        Vector2 vel = velocity;
        return MinecartTrackCollision.Process(world, ref position, ref vel, ref lastBoost,
            MinecartTrackCollision.DefaultWidth, MinecartTrackCollision.DefaultHeight,
            followDown, followUp, fallStart: 0, trackOnly: trackOnly);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FlatStraightTrackStepsByTwoPixelColumnsAndSnapsMagnetToRailHeight()
    {
        // Frame 1: flat TileHeight 6 at every 2px column. Tile (0,10) rail screen y = 160 + 6 = 166.
        var world = new GridSource().Tile(0, 10, 1);
        var result = Step(world, 8f, 166f, new Vector2(4f, 0f));
        AssertBool(result.OnTrack).IsTrue();
        AssertInt((int)result.FinalState).IsEqual((int)MinecartTrackState.OnFront);
        AssertFloat(result.MagnetPosition.Y).IsEqualApprox(166f, 0.001f);
        AssertFloat(result.Position.Y).IsEqualApprox(119f, 0.001f);
        AssertFloat(result.Velocity.X).IsEqualApprox(4f, 0.001f);
        AssertInt(result.FinalTileX).IsEqual(0);
        AssertInt(result.FinalTileY).IsEqual(10);
        // Started at x=8 (column 4), moved 4px -> ended at x=12 (column 6).
        AssertFloat(result.MagnetPosition.X).IsEqualApprox(12f, 0.001f);
        AssertInt(result.FinalColumn).IsEqual(6);
        AssertBool(result.HitRegularBumper).IsFalse();
        AssertBool(result.HitOpenEnd).IsFalse();

        // Zero velocity still resolves the current track without NaN/step movement.
        var still = Step(world, 8f, 166f, Vector2.Zero);
        AssertBool(still.OnTrack).IsTrue();
        AssertFloat(still.MagnetPosition.X).IsEqualApprox(8f, 0.001f);
        AssertFloat(still.Position.Y).IsEqualApprox(119f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FallingMagnetTransitionsAboveFrontToOnFrontAndStopsVerticalVelocity()
    {
        // Start in row 9 above the tile, 3px above the rail, falling screen-down 4 px/tick.
        var world = new GridSource().Tile(0, 10, 1);
        var result = Step(world, 8f, 163f, new Vector2(0f, 4f));
        AssertBool(result.OnTrack).IsTrue();
        AssertInt((int)result.FinalState).IsEqual((int)MinecartTrackState.OnFront);
        AssertFloat(result.MagnetPosition.Y).IsEqualApprox(166f, 0.001f);
        AssertFloat(result.Velocity.Y).IsEqualApprox(0f, 0.001f);
        AssertFloat(result.Velocity.X).IsEqualApprox(0f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PairedFrontBackStateMachineUsesFollowDownAndFollowUpOnColumnChange()
    {
        // Front frame 7 at column 3 is TileHeight 4; Back frame 1 is flat 6. At column 4
        // both are 6 so the initial state is OnTrack; moving left into column 3 with
        // followDown picks the lower Back layer and followUp picks the higher Front layer.
        var world = new GridSource().Tile(0, 10, 7, 1);
        var down = Step(world, 8f, 166f, new Vector2(-4f, 0f), followDown: true);
        AssertBool(down.OnTrack).IsTrue();
        AssertInt((int)down.FinalState).IsEqual((int)MinecartTrackState.OnBack);
        // Back frame 1 at column 3 (x=6..7) is height 6 -> screen y 166.
        AssertFloat(down.MagnetPosition.Y).IsEqualApprox(166f, 0.001f);
        AssertFloat(down.MagnetPosition.X).IsEqualApprox(4f, 0.001f);

        var up = Step(world, 8f, 166f, new Vector2(-4f, 0f), followUp: true);
        AssertBool(up.OnTrack).IsTrue();
        AssertInt((int)up.FinalState).IsEqual((int)MinecartTrackState.OnFront);
        // Front frame 7 at column 2/3 has height 4 -> screen y 164.
        AssertFloat(up.MagnetPosition.Y).IsEqualApprox(164f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EndMarkersRegularBouncyRampAndOpenEndMatchVanillaSemantics()
    {
        // Regular bumper (-1): frame 10 has -1 at columns 2..7. Moving right triggers
        // the clamp once the read column reaches 2; cart stays OnTrack.
        var bumperWorld = new GridSource().Tile(0, 10, 10);
        var bumper = Step(bumperWorld, 0f, 160f + 14f, new Vector2(4f, 0f));
        AssertBool(bumper.OnTrack).IsTrue();
        AssertBool(bumper.HitRegularBumper).IsTrue();
        AssertFloat(bumper.Velocity.X).IsEqualApprox(2f, 0.001f);
        AssertFloat(bumper.MagnetPosition.X).IsEqualApprox(2f, 0.001f);

        // Bouncy bumper (-2): frame 25 has -2 at columns 2..7. Moving right at column 2
        // reflects Velocity.X negative and produces the bouncy flag while staying on track.
        var bouncyWorld = new GridSource().Tile(0, 10, 25);
        var bouncy = Step(bouncyWorld, 1f, 166f, new Vector2(4f, 0f));
        AssertBool(bouncy.OnTrack).IsTrue();
        AssertBool(bouncy.BouncyBumper).IsTrue();
        AssertBool(bouncy.Velocity.X < -0.5f).IsTrue();

        // Ramp (-3): frame 16 has -3 at columns 6/7 and low left connection 2.
        // Approaching right launches with X preserved and Y rotated upward (screen negative).
        var rampWorld = new GridSource().Tile(0, 10, 16);
        var ramp = Step(rampWorld, 9f, 166f, new Vector2(4f, 0f));
        AssertBool(ramp.UsedRamp).IsTrue();
        AssertBool(ramp.OnTrack).IsFalse();
        AssertFloat(ramp.Velocity.X).IsEqualApprox(4f, 0.001f);
        AssertBool(ramp.Velocity.Y < -2f).IsTrue();

        // Open end (-4): frame 15 has -4 at column 7. Entering it reports open end and
        // applies the vanilla gravity fall velocity.
        var openWorld = new GridSource().Tile(0, 10, 15);
        var open = Step(openWorld, 11f, 166f, new Vector2(4f, 0f));
        AssertBool(open.HitOpenEnd).IsTrue();
        AssertFloat(open.Velocity.Y).IsEqualApprox(MinecartTrackCollision.DefaultGravity, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BoosterAndPressureFlagsEmitOnceAndLastBoostPersistsPerTile()
    {
        // Booster frame 32 (track type 2, boostLeft false -> right boost) entered while
        // OnFront. lastBoost records the cell so the flag does not retrigger there.
        var boosterWorld = new GridSource().Tile(0, 10, 30);
        Vector2 lastBoost = Vector2.Zero;
        Vector2 pos = MagnetPosition(8f, 166f);
        Vector2 vel = new Vector2(4f, 0f);
        var first = MinecartTrackCollision.Process(boosterWorld, ref pos, ref vel, ref lastBoost);
        AssertBool(first.OnTrack).IsTrue();
        AssertBool(first.BoostRight).IsTrue();
        AssertBool(first.BoostLeft).IsFalse();
        AssertFloat(first.LastBoost.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(first.LastBoost.Y).IsEqualApprox(10f, 0.001f);
        vel = new Vector2(4f, 0f);
        var second = MinecartTrackCollision.Process(boosterWorld, ref pos, ref vel, ref lastBoost);
        AssertBool(second.BoostRight).IsFalse();
        AssertBool(second.BoostLeft).IsFalse();

        // Left boost frame 31 emits BoostLeft.
        var leftWorld = new GridSource().Tile(0, 10, 31);
        lastBoost = Vector2.Zero;
        pos = MagnetPosition(8f, 166f);
        vel = new Vector2(-4f, 0f);
        var left = MinecartTrackCollision.Process(leftWorld, ref pos, ref vel, ref lastBoost);
        AssertBool(left.BoostLeft).IsTrue();
        AssertBool(left.BoostRight).IsFalse();

        // Pressure frame 21 (type 1): crossing from the neighbor tile into the pressure
        // cell emits HitSwitch on the new-tile branch.
        var pressureWorld = new GridSource()
            .Tile(0, 10, 1)
            .Tile(1, 10, 21);
        var pressure = Step(pressureWorld, 14f, 166f, new Vector2(4f, 0f));
        AssertBool(pressure.HitSwitch).IsTrue();
        AssertBool(pressure.OnTrack).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WheelGeometryRunsTwoTrackOnlyProbesAndMatchesVanillaTrackRotation()
    {
        var flatWorld = new GridSource()
            .Tile(-1, 10, 1)
            .Tile(0, 10, 1)
            .Tile(1, 10, 1);
        Vector2 flatPosition = new(16f, 119f);
        var flat = MinecartTrackCollision.ComputeWheelGeometry(flatWorld, flatPosition);
        AssertFloat(flat.LeftWheel.X).IsEqualApprox(flatPosition.X - 12f, 0.001f);
        AssertFloat(flat.RightWheel.X).IsEqualApprox(flatPosition.X + 12f, 0.001f);
        AssertFloat(flat.LeftWheel.Y).IsEqualApprox(119f, 0.25f);
        AssertFloat(flat.RightWheel.Y).IsEqualApprox(119f, 0.25f);
        AssertFloat(flat.RotationRadians).IsEqualApprox(0f, 0.001f);
        AssertFloat(flat.GfxOffsetPixels).IsEqualApprox(0f, 0.25f);
    }
}
