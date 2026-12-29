using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace EmeraldIsle
{
    internal static class HearthSocialRelaxation
    {
        private const string HearthDefName = "EI_CentralHearth";
        private const float NativeSocialSeatRadius = 3.9f;

        internal static bool IsReady(Building hearth)
        {
            CompGatherSpot gather = hearth?.GetComp<CompGatherSpot>();
            CompRefuelable fuel = hearth?.GetComp<CompRefuelable>();
            // RimWorld's CompFireOverlay and refuelable glower both use HasFuel
            // for this building. HasFuel also accounts for its vacuum setting.
            return HearthSocialEligibility.IsHearthReady(
                hearth?.def?.defName == HearthDefName,
                hearth != null && hearth.Spawned,
                gather != null && gather.Active,
                fuel != null && fuel.HasFuel && FlickUtility.WantsToBeOn(hearth));
        }

        internal static bool HasValidSeat(Pawn pawn, Job job, Building hearth, bool seated)
        {
            if (pawn == null || job == null || hearth == null || pawn.Map != hearth.Map)
                return false;

            // Native SocialRelax changes target B from the chair to the reserved
            // sitting cell when the job begins. Resolve that cell on every tick so
            // save/reload and a removed chair cannot retain the bonus.
            IntVec3 seatCell = job.targetB.Cell;
            if (!seatCell.IsValid || !seatCell.InBounds(pawn.Map))
                return false;
            Building seat = seatCell.GetEdifice(pawn.Map);
            bool validSeat = seat != null && seat.Spawned && seat.def.building != null &&
                seat.def.building.isSittable &&
                seatCell.InHorDistOf(hearth.Position, NativeSocialSeatRadius);
            return HearthSocialEligibility.CanApplyBonus(
                hearth.def.defName == HearthDefName,
                hearth.Spawned,
                hearth.GetComp<CompGatherSpot>()?.Active == true,
                hearth.GetComp<CompRefuelable>()?.HasFuel == true,
                validSeat,
                seated && pawn.Position == seatCell,
                seatCell == hearth.InteractionCell);
        }

        internal static Building FindOpenSeat(Pawn pawn, Building hearth)
        {
            Map map = hearth.Map;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(hearth.Position, NativeSocialSeatRadius, true))
            {
                if (!cell.InBounds(map))
                    continue;

                Building seat = cell.GetEdifice(map);
                if (seat?.def.building?.isSittable == true &&
                    !BlocksCooking(seat, hearth) &&
                    !seat.Fogged() && !seat.IsForbidden(pawn) &&
                    !VacuumUtility.VacuumConcernTo(seat, pawn) &&
                    Toils_Ingest.TryFindFreeSittingSpotOnThing(seat, pawn, out IntVec3 spot) &&
                    spot.InHorDistOf(hearth.Position, NativeSocialSeatRadius) &&
                    GenSight.LineOfSight(hearth.Position, seat.Position, map, true) &&
                    pawn.CanReach(spot, PathEndMode.OnCell, Danger.None))
                {
                    CompAssignableToPawn_Throne throne = seat.GetComp<CompAssignableToPawn_Throne>();
                    if (throne == null || throne.AssignedPawns.Contains(pawn))
                        return seat;
                }
            }
            return null;
        }

        // A multi-cell bench can assign any occupied cell to the pawn.
        internal static bool BlocksCooking(Building seat, Building hearth)
        {
            return GenAdj.OccupiedRect(seat).Contains(hearth.InteractionCell);
        }
    }

    public sealed class EI_JoyGiver_HearthSocialRelax : JoyGiver_SocialRelax
    {
        public override Job TryGiveJob(Pawn pawn)
        {
            if (pawn?.Map == null)
                return null;

            // Native selection retains reachability, seat assignment, drink policy,
            // and ordinary Social joy rules. Radius zero restricts it to this hearth.
            List<CompGatherSpot> spots = pawn.Map.gatherSpotLister.activeSpots;
            if (spots.Count == 0)
                return null;
            int start = Rand.Range(0, spots.Count);
            for (int offset = 0; offset < spots.Count; offset++)
            {
                int i = (start + offset) % spots.Count;
                Building hearth = spots[i]?.parent as Building;
                // The native picker scans all gather spots even when this hearth has no chair.
                if (!HearthSocialRelaxation.IsReady(hearth))
                    continue;
                Building alternative = HearthSocialRelaxation.FindOpenSeat(pawn, hearth);
                if (alternative == null)
                    continue;

                Job job = base.TryGiveJobInGatheringArea(pawn, hearth.Position, 0f);
                if (job == null || job.targetA.Thing != hearth ||
                    !(job.targetB.Thing is Building seat) || seat.def.building?.isSittable != true)
                    continue;

                // Native SocialRelax stops at its first chair. Redirect only a
                // cooking-position conflict before the driver reserves a cell.
                // The original job retains its drink, count and mod callbacks.
                if (HearthSocialRelaxation.BlocksCooking(seat, hearth))
                    job.targetB = alternative;
                return job;
            }
            return null;
        }

        public override Job TryGiveJobInGatheringArea(Pawn pawn, IntVec3 gatheringSpot,
            float maxRadius = -1f)
        {
            // Party/ceremony callers use this entry point for arbitrary gathering
            // areas. Native SocialRelax still serves them without our custom job.
            return null;
        }
    }

    public sealed class EI_JobDriver_HearthSocialRelax : JobDriver_SocialRelax
    {
        protected override IEnumerable<Toil> MakeNewToils()
        {
            foreach (Toil toil in base.MakeNewToils())
            {
                // The native social-relax toil owns seating, conversation and
                // optional ingestion. Preserve replacement ticks from mods such
                // as Common Sense, which decide whether to finish a drink.
                if (toil.socialMode == RandomSocialMode.SuperActive &&
                    toil.defaultCompleteMode == ToilCompleteMode.Delay &&
                    toil.defaultDuration == job.def.joyDuration &&
                    toil.tickIntervalAction?.Method.DeclaringType == typeof(JobDriver_SocialRelax))
                    toil.tickIntervalAction = HearthJoyTick;
                yield return toil;
            }
        }

        private void HearthJoyTick(int delta)
        {
            Building hearth = job.targetA.Thing as Building;
            if (!HearthSocialRelaxation.IsReady(hearth) ||
                !HearthSocialRelaxation.HasValidSeat(pawn, job, hearth, true))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            pawn.rotationTracker.FaceCell(GenAdj.OccupiedRect(hearth).ClosestCellTo(pawn.Position));
            PawnUtility.GainComfortFromCellIfPossible(pawn, delta, false);
            JoyUtility.JoyTickCheckEnd(pawn, delta, JoyTickFullJoyAction.GoToNextToil,
                HearthSocialEligibility.JoyGainFactor, null);
        }
    }
}
