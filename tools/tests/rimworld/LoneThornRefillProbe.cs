using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;
using Verse.AI;

public sealed class LoneThornProbe : GameComponent
{
    private static int stage, due, initialRoll, medicineBefore;
    private readonly Game game;
    public LoneThornProbe(Game game) { this.game = game; }
    private GameComponent Encounter => game.components.Single(c => c.GetType().FullName == "EmeraldIsle.LoneThornEncounter");
    private FieldInfo Field(string name) => Encounter.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
    private int Due => (int)Field("refillDueTick").GetValue(Encounter);
    private int Roll => (int)Field("refillCount").GetValue(Encounter);
    private int Work => (int)Field("workDone").GetValue(Encounter);
    private int Now => game.tickManager.TicksGame;
    private Map Map => game.CurrentMap;
    private IntVec3 Cell => (IntVec3)Field("siteCell").GetValue(Encounter);
    private int Medicine => Map.listerThings.ThingsOfDef(ThingDefOf.MedicineIndustrial).Sum(t => t.stackCount);
    private ChoiceLetter Letter(string title) => Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>().FirstOrDefault(l => l.Label.ToString() == title);
    private void Check(bool value, string detail)
    {
        if (!value) throw new Exception(detail);
        Log.Message("THORN REFILL PASS " + detail);
    }
    private void Jump(int tick)
    {
        game.tickManager.DebugSetTicksGame(tick - 1);
        game.tickManager.DoSingleTick();
    }
    private void Load(string name, int next)
    {
        stage = next;
        GameDataSaveLoader.LoadGame(name);
    }
    private void OrderExcavation(Pawn pawn, Plant tree)
    {
        var option = FloatMenuMakerMap.GetOptions(new List<Pawn> { pawn }, tree.DrawPos, out _)
            .First(item => item.Label.IndexOf("excavate at the Lone Thorn", StringComparison.OrdinalIgnoreCase) >= 0);
        option.action();
    }

    public override void GameComponentUpdate()
    {
        if (stage < 0 || Map == null || LongEventHandler.AnyEventNowOrWaiting || Current.Game != game)
            return;
        try
        {
            game.tickManager.Pause();
            switch (stage)
            {
                case 0:
                    var method = Encounter.GetType().GetMethod("RefillCountForRoll", BindingFlags.NonPublic | BindingFlags.Static);
                    int[] buckets = new int[5];
                    for (int i = 0; i < 100; i++) buckets[(int)method.Invoke(null, new object[] {i})]++;
                    Check(buckets.SequenceEqual(new[] {0, 0, 60, 30, 10}), "all 100 rolls match the configured weights");
                    Plant tree = Cell.GetPlant(Map);
                    Check(tree.Label.StartsWith("Lone Thorn ("), "reloaded encounter tree displays its nickname and species");
                    Check(Map.listerThings.ThingsOfDef(tree.def).Where(item => item != tree)
                        .All(item => !item.Label.StartsWith("Lone Thorn (")), "other trees keep their species label");
                    Pawn worker = Map.mapPawns.FreeColonistsSpawned.First(pawn =>
                        pawn.CanReserveAndReach(tree, PathEndMode.Touch, Danger.Some));
                    medicineBefore = Medicine;
                    OrderExcavation(worker, tree);
                    for (int i = 0; i < 3000 && Work == 0; i++) game.tickManager.DoSingleTick();
                    Check(Work > 0, "pawn reached the tree and started excavating");
                    int completedWork = Work;
                    IntVec3 near = worker.Position;
                    IntVec3 away = GenRadial.RadialCellsAround(tree.Position, 18f, false).First(cell =>
                        cell.InBounds(Map) && !cell.Fogged(Map) && cell.Standable(Map) &&
                        cell.DistanceToSquared(tree.Position) >= 100);
                    worker.Position = away;
                    for (int i = 0; i < 10; i++) game.tickManager.DoSingleTick();
                    Check(Work == completedWork && Medicine == medicineBefore && Due == 0 &&
                        worker.CurJobDef?.defName != "EI_ExcavateLoneThorn",
                        "moving out of touch stops the job without work or payout");
                    worker.Position = near;
                    OrderExcavation(worker, tree);
                    for (int i = 0; i < 3000 && Work == completedWork; i++) game.tickManager.DoSingleTick();
                    Check(Work == completedWork + 1, "a new job resumes the existing progress");
                    for (int i = 0; i < 16000 && Due == 0; i++) game.tickManager.DoSingleTick();
                    due = Due;
                    initialRoll = Roll;
                    Check(due - Now == GenDate.TicksPerQuadrum && Medicine == medicineBefore + 4, "native excavation leaves four medicine and schedules exactly one quadrum");
                    Check(Letter("The second survey peg").Text.ToString().Contains("Check again next quadrum"), "native clue letter hints at returning to the tree");
                    GameDataSaveLoader.SaveGame("pending-refill");
                    Load("pending-refill", 1);
                    break;
                case 1:
                    Check(Due == due && Roll == initialRoll, "due tick and rolled outcome survive reload");
                    Check(Cell.GetPlant(Map).Label.StartsWith("Lone Thorn (") &&
                        !Cell.GetPlant(Map).Label.Contains("Lone Thorn (Lone Thorn"), "recovered tree nickname is restored exactly once");
                    Field("refillCount").SetValue(Encounter, 3);
                    medicineBefore = Medicine;
                    Jump(due - 1);
                    Check(Due == due && Medicine == medicineBefore, "the refill cannot arrive before its due tick");
                    var blockers = new List<Thing>();
                    foreach (IntVec3 cell in GenRadial.RadialCellsAround(Cell, 2f, true))
                    {
                        if (cell.InBounds(Map) && cell.Standable(Map) && cell.GetFirstItem(Map) == null && cell.GetMaxItemsAllowedInCell(Map) > 0)
                            blockers.Add(GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Steel), cell, Map));
                    }
                    Check(blockers.Count > 0, "filled available drop cells for the blocked placement case");
                    Jump(due);
                    Check(Due == due + GenDate.TicksPerHour && Roll == 3 && Medicine == medicineBefore, "blocked delivery retains its count and retries in one hour");
                    blockers[0].Destroy();
                    Jump(Due);
                    Check(Due == 0 && Medicine == medicineBefore + 3 && Letter("A tin at the Lone Thorn").Text.ToString().Contains("3 medicine"), "retry places exactly three medicine and reports the count once");
                    GameDataSaveLoader.SaveGame("refill-delivered");
                    Load("refill-delivered", 2);
                    break;
                case 2:
                    Jump(Now + GenDate.TicksPerDay);
                    Check(Due == 0 && Medicine == medicineBefore + 3, "delivered save never pays out again");
                    Load("pending-refill", 3);
                    break;
                case 3:
                    Field("refillCount").SetValue(Encounter, 0);
                    GameDataSaveLoader.SaveGame("old-pending-zero");
                    Field("refillCount").SetValue(Encounter, 1);
                    GameDataSaveLoader.SaveGame("old-pending-one");
                    // The old zero-result branch resolved without issuing a letter.
                    Field("refillCount").SetValue(Encounter, 0);
                    Field("refillDueTick").SetValue(Encounter, 0);
                    GameDataSaveLoader.SaveGame("old-resolved");
                    Load("old-pending-zero", 6);
                    break;
                case 4:
                    Field("refillCount").SetValue(Encounter, 4);
                    medicineBefore = Medicine;
                    var old = Cell.GetPlant(Map);
                    var def = old.def;
                    old.Destroy();
                    var replacement = (Plant)ThingMaker.MakeThing(def);
                    replacement.Growth = 1;
                    GenSpawn.Spawn(replacement, Cell, Map);
                    Jump(Due);
                    Check(Due == 0 && Medicine == medicineBefore && Letter("A tin at the Lone Thorn") == null, "a replacement tree on the same tile cannot collect the refill");
                    Check(!replacement.Label.StartsWith("Lone Thorn ("), "same-tile replacement keeps its normal label");
                    Load("old-resolved", 5);
                    break;
                case 5:
                    Check(Due == 0 && Roll == 0, "resolved legacy zero does not reopen on load");
                    medicineBefore = Medicine;
                    Jump(Now + GenDate.TicksPerQuadrum);
                    Check(Due == 0 && Medicine == medicineBefore && Letter("A tin at the Lone Thorn") == null, "old recovered saves stay resolved");
                    Log.Message("THORN REFILL COMPLETE");
                    stage = -1;
                    UnityEngine.Application.Quit();
                    break;
                case 6:
                    Check(Due == due && Roll == 2, "legacy zero roll migrates without changing the due tick");
                    medicineBefore = Medicine;
                    Jump(due);
                    Check(Due == 0 && Medicine == medicineBefore + 2, "migrated zero pays once at its original due tick");
                    Load("old-pending-one", 7);
                    break;
                case 7:
                    Check(Due == due && Roll == 2, "legacy one roll migrates without changing the due tick");
                    Load("pending-refill", 4);
                    break;
            }
        }
        catch (Exception error)
        {
            Log.Error("THORN REFILL FAILED stage " + stage + " " + error);
            stage = -1;
            UnityEngine.Application.Quit();
        }
    }
}
