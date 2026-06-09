using System;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class BaseFloodMetadataProcessor : EntityMetadataProcessor<BaseFloodMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, BaseFloodMetadata metadata)
    {
        if (!gameObject)
        {
            return;
        }

        BaseFloodSim floodSim = gameObject.GetComponent<BaseFloodSim>();
        BaseHullStrength hullStrength = gameObject.GetComponent<BaseHullStrength>();

        if (!floodSim && !hullStrength)
        {
            return;
        }

        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            // Cell water levels — only copy if the array shape matches. A mismatch means the
            // receiver's base was resized mid-flight; let the next tick re-sync rather than
            // mis-applying the wrong cell indices.
            if (floodSim && metadata.CellWaterLevels != null)
            {
                // Cache the networked levels regardless of the current local shape so the
                // non-owner's Update postfix can re-assert them every frame (otherwise local
                // integration overwrites this 1 Hz value for the ~60-90 frames until the next
                // packet). The postfix applies the same length guard used below.
                BaseFloodSyncState.Store(floodSim, metadata.CellWaterLevels);

                if (floodSim.cellWaterLevel != null
                    && metadata.CellWaterLevels.Length == floodSim.cellWaterLevel.Length)
                {
                    Array.Copy(metadata.CellWaterLevels, floodSim.cellWaterLevel, metadata.CellWaterLevels.Length);
                }
            }

            if (hullStrength)
            {
                hullStrength.totalStrength = metadata.HullStrength;
            }
        }
    }
}
