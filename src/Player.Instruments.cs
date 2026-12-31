using Godot;
using Terraria3D.audio;

namespace Terraria3D;

/// <summary>
/// Vanilla Player.ItemCheck_PlayInstruments paths that are not magic weapons:
/// - Bell (Item 507) plays SoundID.Item26 and Harp (Item 508) plays Item35 with
///   Main.musicPitch quantized to 1/6 over the normalized cursor range [-1, 1].
/// - Rain Song/CarbonGuitar (4057) and Ivy Guitar (4372) call PlayGuitarChord:
///   six range bands select legacy types 47..52 (Item_133..138) with 1/10 chance
///   of random -0.5..0.5 pitchOffset (RollOnlyBadLuckExtreme(10) == 0).
/// </summary>
public partial class Player
{
    public const float InstrumentUseTimeSeconds = 12f / 60f;
    public const float InstrumentApproxFullRangeWorld = 20f;
    public const int InstrumentMusicNotes = 6;
    /// <summary>Deterministic normalized cursor range [0,1]; negative uses camera aim.</summary>
    public float InstrumentRangeOverrideForTest { get; set; } = -1f;
    /// <summary>Deterministic RollOnlyBadLuckExtreme(10) roll: 0 = extreme bad luck, negative = random.</summary>
    public int InstrumentLuckRollOverrideForTest { get; set; } = -1;

    internal bool TryUseVanillaInstrument(items.ItemStack selected)
    {
        string? itemId = selected?.ItemId;
        if (itemId is "Bell" or "Harp")
        {
            float range = ResolveInstrumentRangeNormalized();
            float pitch = Mathf.Clamp(range * 2f - 1f, -1f, 1f);
            pitch = Mathf.Round(pitch * InstrumentMusicNotes) / InstrumentMusicNotes;
            var sm = SoundManager.Instance;
            if (sm != null && GodotObject.IsInstanceValid(sm))
            {
                sm.MusicPitch = pitch;
                sm.PlayLegacy(2, itemId == "Bell" ? 26 : 35, GlobalPosition);
            }
            _useCooldown = Mathf.Max(_useCooldown, InstrumentUseTimeSeconds);
            return true;
        }
        if (itemId is "CarbonGuitar" or "IvyGuitar")
        {
            PlayGuitarInstrumentChord(ResolveInstrumentRangeNormalized());
            _useCooldown = Mathf.Max(_useCooldown, InstrumentUseTimeSeconds);
            return true;
        }
        return false;
    }

    private float ResolveInstrumentRangeNormalized()
    {
        if (InstrumentRangeOverrideForTest >= 0f)
            return Mathf.Clamp(InstrumentRangeOverrideForTest, 0f, 1f);
        if (_camera3D == null) return 0f;
        Vector3 playerCenter = GlobalPosition + Vector3.Up * 1.2f;
        Vector3 aim = _main?.Terrain != null
            ? ResolveMagicAimPoint(40f, 14f)
            : _camera3D.GlobalPosition - _camera3D.GlobalBasis.Z.Normalized() * 14f;
        float distance = aim.DistanceTo(playerCenter);
        return Mathf.Clamp(distance / InstrumentApproxFullRangeWorld, 0f, 1f);
    }

    private void PlayGuitarInstrumentChord(float range)
    {
        bool extremeBadLuck = InstrumentLuckRollOverrideForTest >= 0
            ? InstrumentLuckRollOverrideForTest == 0
            : GD.RandRange(0, 9) == 0;
        float pitchOffset = extremeBadLuck ? GD.RandRange(-50, 50) * 0.01f : 0f;
        int legacyType = range > 5f / 6f ? 49 :
            range > 4f / 6f ? 48 :
            range > 3f / 6f ? 47 :
            range > 2f / 6f ? 51 :
            range > 1f / 6f ? 52 : 50;
        var sm = SoundManager.Instance;
        if (sm != null && GodotObject.IsInstanceValid(sm))
            sm.PlayLegacy(legacyType, 1, GlobalPosition, 1f, pitchOffset, -4f);
    }
}
