using HarmonyLib;
using RimWorld;
using Verse;

namespace SearchAndRescue
{
    // The events that create an emergency, or a doctor for one, ask the scheduler for a rebuild at once instead of
    // waiting for the periodic one. Each runs inside the simulation on every peer at the same tick, so a Multiplayer
    // game stays deterministic.
    internal static class EmergencyRebuild
    {
        // Only a spawned humanlike on a player home map: AddHediff also runs at world generation, on load and for
        // world and off-map pawns.
        internal static void Notify(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || !pawn.Map.IsPlayerHome ||
                pawn.RaceProps?.Humanlike != true || Find.TickManager == null)
            {
                return;
            }

            pawn.Map.GetComponent<SearchAndRescueCoordinator>()?.NotifyEmergencyChanged();
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff),
        new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    internal static class PawnHealthTracker_AddHediff_EmergencyRebuildPatch
    {
        private static void Postfix(Pawn ___pawn, Hediff hediff)
        {
            if (hediff != null && (hediff.Bleeding || hediff.def == HediffDefOf.BloodLoss))
            {
                EmergencyRebuild.Notify(___pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned")]
    internal static class PawnHealthTracker_MakeDowned_EmergencyRebuildPatch
    {
        private static void Postfix(Pawn ___pawn)
        {
            EmergencyRebuild.Notify(___pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.SetPriority))]
    internal static class PawnWorkSettings_SetPriority_EmergencyRebuildPatch
    {
        private static void Prefix(Pawn ___pawn, WorkTypeDef w, out int __state)
        {
            __state = ___pawn?.workSettings?.EverWork == true && w != null ? ___pawn.workSettings.GetPriority(w) : -1;
        }

        // A doctor whose Doctor or Field Rescue work goes from off to on is a new responder.
        private static void Postfix(Pawn ___pawn, WorkTypeDef w, int priority, int __state)
        {
            if (__state == 0 && priority > 0 &&
                (w == WorkTypeDefOf.Doctor || w == SearchAndRescueDefOf.SAR_FieldRescue))
            {
                EmergencyRebuild.Notify(___pawn);
            }
        }
    }
}
