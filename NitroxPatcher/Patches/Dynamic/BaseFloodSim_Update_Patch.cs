using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// Broadcasts the base's transient flood state (water level + hull strength)
/// from the simulating client so non-owners and rejoining players match the
/// authoritative view. Hull breach pieces and per-cell LiveMixin damage already
/// sync via BaseLeakEntity / LeakRepaired; this fills the remaining gap in
/// accumulated water level on long-running floods.
public sealed partial class BaseFloodSim_Update_Patch : NitroxPatch, IDynamicPatch
{
    private const float SEND_INTERVAL_SECONDS = 1.0f;

    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BaseFloodSim t) => t.Update());

    /// Per-sim send gate for the owner branch. Extraction clones the whole per-cell water
    /// array, so it must run once per interval — not per frame, where the discarded clones
    /// build steady GC pressure (visible as rhythmic hitching, especially in VR). The
    /// last-sent snapshot also lets a dry, stable base send nothing at all instead of a
    /// packet every interval forever. Keyed weakly so entries evict with the base.
    private sealed class OwnerSendState
    {
        public float NextSendTime;
        public float[] LastSentLevels;
        public float LastSentStrength;
    }

    private static readonly ConditionalWeakTable<BaseFloodSim, OwnerSendState> ownerSendStates = new();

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
            OwnerSendState sendState = ownerSendStates.GetOrCreateValue(__instance);
            if (Time.unscaledTime < sendState.NextSendTime)
            {
                return;
            }
            sendState.NextSendTime = Time.unscaledTime + SEND_INTERVAL_SECONDS;

            Optional<EntityMetadata> metadata = Resolve<EntityMetadataManager>().Extract(baseComp);
            if (metadata.HasValue && metadata.Value is BaseFloodMetadata floodMetadata && HasChanged(sendState, floodMetadata))
            {
                // The extractor cloned the levels, so the snapshot can keep the reference;
                // self-throttled above, so send directly (the throttled sender would defer
                // each 1 Hz refresh by another interval, stretching the cadence to ~2 s).
                sendState.LastSentLevels = floodMetadata.CellWaterLevels;
                sendState.LastSentStrength = floodMetadata.HullStrength;
                Resolve<Entities>().BroadcastMetadataUpdate(baseId, floodMetadata);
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

    /// Exact float compare is intentional: an idle base reproduces bit-identical levels each
    /// frame, so steady state compares equal and goes silent, while any active flood or
    /// drain differs and keeps the 1 Hz updates flowing. The first extraction always sends
    /// (null snapshot) so the server holds a baseline for rejoining players.
    private static bool HasChanged(OwnerSendState sendState, BaseFloodMetadata metadata)
    {
        if (sendState.LastSentLevels == null
            || sendState.LastSentStrength != metadata.HullStrength
            || sendState.LastSentLevels.Length != metadata.CellWaterLevels.Length)
        {
            return true;
        }

        for (int i = 0; i < metadata.CellWaterLevels.Length; i++)
        {
            if (sendState.LastSentLevels[i] != metadata.CellWaterLevels[i])
            {
                return true;
            }
        }
        return false;
    }
}
