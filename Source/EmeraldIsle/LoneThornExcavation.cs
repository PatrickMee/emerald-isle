using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace EmeraldIsle
{
    [DefOf]
    public static class LoneThornJobDefOf
    {
        public static JobDef EI_ExcavateLoneThorn;

        static LoneThornJobDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(LoneThornJobDefOf));
        }
    }

    public sealed class FloatMenuOptionProvider_LoneThorn : FloatMenuOptionProvider
    {
        protected override bool Drafted => false;
        protected override bool Undrafted => true;
        protected override bool Multiselect => false;
        protected override bool RequiresManipulation => true;

        protected override FloatMenuOption GetSingleOptionFor(Thing clickedThing, FloatMenuContext context)
        {
            LoneThornEncounter encounter = Current.Game.GetComponent<LoneThornEncounter>();
            Pawn pawn = context.FirstSelectedPawn;
            if (!encounter.IsActiveTarget(clickedThing) || !LoneThornEncounter.CanExcavate(pawn))
                return null;

            if (!pawn.CanReach(clickedThing, PathEndMode.Touch, Danger.Some))
                return new FloatMenuOption("EI_LoneThorn_NoPath".Translate(), null);

            if (!pawn.CanReserve(clickedThing))
                return new FloatMenuOption("EI_LoneThorn_Reserved".Translate(), null);

            return FloatMenuUtility.DecoratePrioritizedTask(
                new FloatMenuOption("EI_LoneThorn_Excavate".Translate(), () =>
                {
                    if (encounter.IsActiveTarget(clickedThing) &&
                        pawn.CanReserveAndReach(clickedThing, PathEndMode.Touch, Danger.Some))
                        pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(LoneThornJobDefOf.EI_ExcavateLoneThorn, clickedThing));
                }), pawn, clickedThing);
        }
    }

    public sealed class JobDriver_ExcavateLoneThorn : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return Current.Game.GetComponent<LoneThornEncounter>().IsActiveTarget(job.targetA.Thing) &&
                pawn.CanReserve(job.targetA) &&
                pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            LoneThornEncounter encounter = Current.Game.GetComponent<LoneThornEncounter>();
            this.FailOn(() => !encounter.IsActiveTarget(job.targetA.Thing) || !LoneThornEncounter.CanExcavate(pawn));

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            Toil dig = ToilMaker.MakeToil();
            dig.defaultCompleteMode = ToilCompleteMode.Never;
            dig.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            dig.tickAction = () =>
            {
                pawn.rotationTracker.FaceTarget(job.targetA);
                if (encounter.AddWork(1))
                {
                    bool recovered = encounter.Recover(job.targetA.Thing, pawn);
                    EndJobWith(recovered ? JobCondition.Succeeded : JobCondition.Incompletable);
                }
            };
            yield return dig.WithProgressBar(TargetIndex.A, () => encounter.Progress);
        }
    }
}
