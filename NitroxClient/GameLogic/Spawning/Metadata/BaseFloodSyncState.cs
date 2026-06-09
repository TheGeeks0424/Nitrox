using System.Runtime.CompilerServices;

namespace NitroxClient.GameLogic.Spawning.Metadata;

/// Holds the most recent networked per-cell water levels for each <see cref="BaseFloodSim" />.
/// <para>
/// The sim-owner broadcasts <c>cellWaterLevel</c> at ~1 Hz, but a non-owner's
/// <c>BaseFloodSim.Update()</c> recomputes <c>cellWaterLevel</c> from its own leak/hole state
/// every frame. Applying the networked value only when a packet arrives lets local integration
/// win for the other ~60-90 frames, so the non-owner's flood drifts toward its local state.
/// </para>
/// <para>
/// <see cref="BaseFloodMetadataProcessor" /> stores the networked array here on each update, and
/// the non-owner branch of <c>BaseFloodSim_Update_Patch.Postfix</c> re-asserts it every frame so
/// <c>cellWaterLevel</c> stays authoritative-from-network. Keyed weakly by component, so entries
/// evict automatically when a base is destroyed — no manual cleanup, no stale-id leak.
/// </para>
public static class BaseFloodSyncState
{
    private static readonly ConditionalWeakTable<BaseFloodSim, float[]> networkedWaterLevels = new();

    /// Records the latest networked per-cell water levels for <paramref name="floodSim" />.
    /// A defensive copy is stored so a later mutation of the source array can't bleed in.
    public static void Store(BaseFloodSim floodSim, float[] cellWaterLevels)
    {
        if (!floodSim || cellWaterLevels == null)
        {
            return;
        }

        // net472's ConditionalWeakTable has no AddOrUpdate; remove-then-add overwrites.
        networkedWaterLevels.Remove(floodSim);
        networkedWaterLevels.Add(floodSim, (float[])cellWaterLevels.Clone());
    }

    /// Returns the last networked per-cell water levels for <paramref name="floodSim" />, if any.
    public static bool TryGet(BaseFloodSim floodSim, out float[] cellWaterLevels)
    {
        if (!floodSim)
        {
            cellWaterLevels = null;
            return false;
        }

        return networkedWaterLevels.TryGetValue(floodSim, out cellWaterLevels);
    }
}
