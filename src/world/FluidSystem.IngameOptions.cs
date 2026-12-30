using Godot;

namespace Terraria3D.world;

/// <summary>Applies the vanilla Wave Quality option to existing water materials.</summary>
public partial class FluidSystem
{
    public float AppliedWaveQualityScale { get; private set; } = 1f;

    public void RefreshWaveQuality()
    {
        AppliedWaveQualityScale = GameSettings.WaveQualityScale;
        foreach (var entry in _waterMaterials)
        {
            float baseWave = ComputeVolumeWaveAmplitude(entry.Type, entry.IsOcean);
            entry.Material.SetShaderParameter("wave_amplitude", baseWave * AppliedWaveQualityScale);
        }
        if (_underwaterMaterial != null)
        {
            float baseUnderwater = ActiveSubmergedFluid == FluidType.Honey ? 0f : 0.02f;
            _underwaterMaterial.SetShaderParameter("wave_amplitude", baseUnderwater * AppliedWaveQualityScale);
        }
    }
}
