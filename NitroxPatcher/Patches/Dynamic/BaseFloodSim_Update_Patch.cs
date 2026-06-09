using System;
using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// Broadcasts the base's transient flood state (water level + hull strength)
/// from the simulating client so non-owners and rejoining players match the
/// authoritative view. Hull breach pieces and per-cell LiveMixin damage already
/// sync via BaseLeakEntity / LeakRepaired; this fills the remaining gap in
/// accumulated water level on long-running floods.
public sealed partial class BaseFloodSim_Update_Patch : NitroxPatch, IDynamicPatch
{
    private const float THROTTLE_SECONDS = 1.0f;

    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BaseFloodSim t) => t.Update());

    public static void Postfix(BaseFloodSim __instance)
    {
        if (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted)
        {
            return;
        }

        Base baseComp = __instance.baseComp;
        if (!baseComp || !baseComp.TryGetNitroxId(out NitroxId baseId))
        {
            return;
        }

        // The simulation owner integrates the flood locally (this Update() just ran) and
        // broadcasts the result; every other client defers to that networked value.
        if (Resolve<SimulationOwnership>().HasAnyLockType(baseId))
        {
            Optional<EntityMetadata> metadata = Resolve<EntityMetadataManager>().Extract(baseComp);
            if (metadata.HasValue)
            {
                Resolve<Entities>().BroadcastMetadataUpdateThrottled(baseId, metadata.Value, THROTTLE_SECONDS);
            }
            return;
        }

        // Non-owner: Update() just recomputed cellWaterLevel from THIS client's local leak/hole
        // state. Overwrite it with the last networked levels so the base's water is driven by the
        // owner, not by local integration. floodGroupWaterLevel (the source of the water-plane
        // visuals) is aggregated from cellWaterLevel earlier in this same Update(), so the visible
        // level tracks the networked value within a single frame of integration and is re-corrected
        // every frame — no 1 Hz stepping, no divergence. Re-asserting every frame (not just on
        // packet receipt) is what prevents local integration accumulating between ~1 Hz updates.
        // Same length guard as the processor: a shape mismatch means a mid-flight resize; skip and
        // let the next packet re-sync rather than mis-applying cell indices.
        if (BaseFloodSyncState.TryGet(__instance, out float[] networkedWaterLevels)
            && networkedWaterLevels != null && __instance.cellWaterLevel != null
            && networkedWaterLevels.Length == __instance.cellWaterLevel.Length)
        {
            Array.Copy(networkedWaterLevels, __instance.cellWaterLevel, networkedWaterLevels.Length);
        }
    }
}
