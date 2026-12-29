// Standalone, disposable Core quicktest only. Never ship in EmeraldIsle.dll.
using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

public sealed class HearthRegressionProbe : GameComponent
{
    private readonly Game game;
    private bool done;
    private Map map;
    private Pawn worker;
    private Building_WorkTable hearth;

    public HearthRegressionProbe(Game game) { this.game = game; }

    public override void GameComponentUpdate()
    {
        if (done || game.CurrentMap == null || LongEventHandler.AnyEventNowOrWaiting || Current.Game != game)
            return;
        done = true;
        try
        {
            game.tickManager.Pause();
            map = game.CurrentMap;
            WorkTypeDef haul = WorkTypeDefOf.Hauling;
            WorkTypeDef cook = DefDatabase<WorkTypeDef>.GetNamed("Cooking");
            worker = map.mapPawns.FreeColonistsSpawned.First(p =>
                !p.WorkTypeIsDisabled(haul) && !p.WorkTypeIsDisabled(cook));
            foreach (Pawn other in map.mapPawns.FreeColonistsSpawned.Where(p => p != worker))
                other.drafter.Drafted = true;
            foreach (WorkTypeDef type in DefDatabase<WorkTypeDef>.AllDefs)
                if (!worker.WorkTypeIsDisabled(type))
                    worker.workSettings.SetPriority(type, type == haul ? 1 : 0);

            IntVec3 site = GenRadial.RadialCellsAround(worker.Position, 20f, false).First(c =>
                GenRadial.RadialCellsAround(c, 3.5f, true).All(x => x.InBounds(map) && x.Standable(map) &&
                    !x.Fogged(map) && x.GetEdifice(map) == null && x.GetFirstItem(map) == null) &&
                worker.CanReach(c, PathEndMode.OnCell, Danger.None));
            hearth = (Building_WorkTable)ThingMaker.MakeThing(ThingDef.Named("EI_CentralHearth"),
                ThingDef.Named("BlocksGranite"));
            hearth.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(hearth, site, map);
            Find.ResearchManager.FinishProject(DefDatabase<ResearchProjectDef>.GetNamed("Brewing"), false, null, false);
            SpawnStock("SmokeleafJoint", 1);
            SpawnStock("EI_RawOats", 20);
            SpawnStock("RawHops", 5);
            Bill_Production burn = OnlyBill("BurnDrugs");
            burn.ingredientFilter.SetAllow(ThingDef.Named("SmokeleafJoint"), true);
            Job burnJob = AutomaticJob();
            Check(burnJob?.bill == burn, "hauler receives burn bill");
            Complete(burnJob);
            Check(Count("SmokeleafJoint") == 0, "hauler burns drugs");
            Bill_Production wort = OnlyBill("EI_MakeOatWort");
            Check(AutomaticJob()?.bill != wort, "hauler cannot brew");
            worker.workSettings.SetPriority(haul, 0);
            worker.workSettings.SetPriority(cook, 1);
            Job brewJob = AutomaticJob();
            Check(brewJob?.bill == wort, "cook receives wort bill");
            Complete(brewJob);
            Check(Count("Wort") == 5, "cook produces five wort");
            hearth.BillStack.Clear();
            TestSeats();
            worker.skills.GetSkill(SkillDefOf.Cooking).Level = 10;
            Smoke(8, 10, 1);
            Smoke(30, 30, 4);
            Log.Message("HEARTH COMPLETE");
        }
        catch (Exception error) { Log.Error("HEARTH FAILED " + error); }
        finally { UnityEngine.Application.Quit(); }
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Log.Message("HEARTH PASS " + message);
    }

    private Job AutomaticJob() => new JobGiver_Work().TryIssueJobPackage(worker, default(JobIssueParams)).Job;

    private void Complete(Job job)
    {
        var bill = (Bill_Production)job.bill;
        worker.jobs.StartJob(job, JobCondition.InterruptForced);
        for (int i = 0; i < 17000 && bill.repeatCount != 0; i++) game.tickManager.DoSingleTick();
        Check(bill.repeatCount == 0, "finished " + bill.recipe.defName);
        for (int i = 0; i < 150; i++) game.tickManager.DoSingleTick();
    }

    private Bill_Production OnlyBill(string recipe)
    {
        hearth.BillStack.Clear();
        var bill = new Bill_Production(DefDatabase<RecipeDef>.GetNamed(recipe))
            { repeatMode = BillRepeatModeDefOf.RepeatCount, repeatCount = 1 };
        hearth.BillStack.AddBill(bill);
        return bill;
    }

    private void SpawnStock(string name, int count)
    {
        Thing item = ThingMaker.MakeThing(ThingDef.Named(name));
        item.stackCount = count;
        GenPlace.TryPlaceThing(item, hearth.Position + IntVec3.North, map, ThingPlaceMode.Near);
        item.SetForbidden(false, false);
    }

    private Thing Stool(IntVec3 cell)
    {
        Thing stool = ThingMaker.MakeThing(ThingDef.Named("Stool"), ThingDefOf.WoodLog);
        stool.SetFaction(Faction.OfPlayer);
        return GenSpawn.Spawn(stool, cell, map);
    }

    private void TestSeats()
    {
        hearth.GetComp<CompGatherSpot>().Active = true;
        JoyGiver giver = DefDatabase<JoyGiverDef>.GetNamed("EI_HearthSocialRelaxJoy").Worker;
        Thing cooking = Stool(hearth.InteractionCell);
        Check(giver.TryGiveJob(worker) == null, "cooking stool alone is ineligible");
        Thing safe = Stool(hearth.Position + IntVec3.West * 3);
        Thing wall = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog),
            hearth.Position + IntVec3.West * 2, map);
        Check(giver.TryGiveJob(worker) == null, "alternative behind a wall rejected");
        wall.Destroy();
        Check(Enumerable.Range(0, 20).All(i => giver.TryGiveJob(worker)?.targetB.Thing == safe),
            "free alternative selected in 20 of 20 attempts");
        worker.needs.joy.CurLevel = 0.2f;
        Job relax = giver.TryGiveJob(worker);
        worker.jobs.StartJob(relax, JobCondition.InterruptForced);
        for (int i = 0; i < 1500 && worker.Position != safe.Position; i++)
            game.tickManager.DoSingleTick();
        for (int i = 0; i < 60; i++) game.tickManager.DoSingleTick();
        Check(worker.CurJob == relax && worker.Position == safe.Position && worker.needs.joy.CurLevel > 0.2f,
            "pawn reaches the safe stool and gains recreation");
        worker.jobs.EndCurrentJob(JobCondition.InterruptForced, false);
        safe.Destroy();
        cooking.Destroy();
    }

    private int Count(string name) => map.listerThings.ThingsOfDef(ThingDef.Named(name)).Sum(t => t.stackCount);

    private void Smoke(int first, int second, int portions)
    {
        const string a = "Meat_Boomalope", b = "Meat_Alpaca", product = "EI_SmokedMeat";
        foreach (string meat in new[] { a, b })
            foreach (Thing item in map.listerThings.ThingsOfDef(ThingDef.Named(meat)).ToList())
                item.Destroy();
        SpawnStock(a, first);
        SpawnStock(b, second);
        Bill_Production bill = OnlyBill(portions == 1 ? "EI_SmokeMeat" : "EI_SmokeMeatBulk");
        bill.ingredientFilter.SetDisallowAll();
        bill.ingredientFilter.SetAllow(ThingDef.Named(a), true);
        bill.ingredientFilter.SetAllow(ThingDef.Named(b), true);
        int before = Count(product);
        Job job = AutomaticJob();
        Check(job?.bill == bill && job.countQueue.Sum() == 12 * portions, $"selected {12 * portions} mixed meat");
        Complete(job);
        Check(bill.repeatCount == 0 && Count(product) - before == portions &&
            first + second - Count(a) - Count(b) == 12 * portions,
            $"finished {portions} portion(s) using {12 * portions} mixed meat");
        for (int i = 0; i < 150; i++) game.tickManager.DoSingleTick();
    }
}
