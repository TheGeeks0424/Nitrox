using System;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class BaseFloodMetadataExtractor : EntityMetadataExtractor<Base, BaseFloodMetadata>
{
    public override BaseFloodMetadata Extract(Base entity)
    {
        BaseFloodSim floodSim = entity ? entity.GetComponent<BaseFloodSim>() : null;
        BaseHullStrength hullStrength = entity ? entity.GetComponent<BaseHullStrength>() : null;

        float[] cells = (floodSim && floodSim.cellWaterLevel != null)
            ? (float[])floodSim.cellWaterLevel.Clone()
            : Array.Empty<float>();
        float strength = hullStrength ? hullStrength.totalStrength : 0f;

        return new BaseFloodMetadata(cells, strength);
    }
}
