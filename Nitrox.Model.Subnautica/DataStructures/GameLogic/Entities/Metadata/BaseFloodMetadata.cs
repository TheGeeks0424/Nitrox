using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// Transient flood state for a Base. The per-cell breach pieces and per-cell
/// LiveMixin damage already sync via the existing BaseLeakEntity + LeakRepaired
/// path; this carries the accumulated water level (per cell) and the base's
/// total hull strength so a non-owner client matches the sim-owner's view and
/// a rejoining player rehydrates ongoing floods instead of starting dry.
[Serializable]
[DataContract]
public class BaseFloodMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float[] CellWaterLevels { get; }

    [DataMember(Order = 2)]
    public float HullStrength { get; }

    [IgnoreConstructor]
    protected BaseFloodMetadata()
    {
    }

    public BaseFloodMetadata(float[] cellWaterLevels, float hullStrength)
    {
        CellWaterLevels = cellWaterLevels;
        HullStrength = hullStrength;
    }

    public override string ToString()
    {
        int cells = CellWaterLevels?.Length ?? 0;
        return $"[BaseFloodMetadata Cells: {cells} HullStrength: {HullStrength}]";
    }
}
