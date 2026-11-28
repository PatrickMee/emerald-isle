using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace EmeraldIsle
{
    public sealed class LoneThornEncounter : GameComponent
    {
        private const int DiscoveryTick = 6 * GenDate.TicksPerDay;
        private const float SearchRadius = 35f;
        private const float SolitudeRadius = 5f;
        private const int WorkRequired = 6 * GenDate.TicksPerHour;
        private const int MedicineCount = 4;

        // Ordinary trees from the supported Core wild plant definitions.
        private static readonly HashSet<string> WildTreeNames = new HashSet<string>
        {
            "Plant_TreeBirch", "Plant_TreeCecropia", "Plant_TreeCypress",
            "Plant_TreeDrago", "Plant_TreeMaple", "Plant_TreeOak",
            "Plant_TreePalm", "Plant_TreePine", "Plant_TreePoplar",
            "Plant_TreeTeak", "Plant_TreeWillow"
        };

        private enum Phase
        {
            Ineligible,
            Waiting,
            Discovered,
            Recovered,
            Lost,
            Skipped
        }

        private readonly Game game;
        private Phase phase;
        private int originalMapId = -1;
        private IntVec3 siteCell = IntVec3.Invalid;
        private int treeId = -1;
        private int workDone;

        public LoneThornEncounter(Game game)
        {
            this.game = game;
        }

        public override void StartedNewGame()
        {
            Map map = game.CurrentMap;
            if (phase != Phase.Ineligible || map == null)
                return;

            originalMapId = map.uniqueID;
            siteCell = MapGenerator.PlayerStartSpot;
            phase = Phase.Waiting;
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref phase, "phase", Phase.Ineligible);
            Scribe_Values.Look(ref originalMapId, "originalMapId", -1);
            Scribe_Values.Look(ref siteCell, "siteCell", IntVec3.Invalid);
            Scribe_Values.Look(ref treeId, "treeId", -1);
            Scribe_Values.Look(ref workDone, "workDone");
        }

        public override void GameComponentTick()
        {
            if (phase == Phase.Waiting && game.tickManager.TicksGame >= DiscoveryTick)
                Discover();

            if (phase == Phase.Discovered && game.tickManager.TicksGame % GenDate.TicksPerHour == 0)
            {
                Map map = OriginalMap();
                if (map == null || !IsActiveTarget(siteCell.GetPlant(map)))
                {
                    phase = Phase.Lost;
                    Messages.Message("EI_LoneThorn_Lost".Translate(), MessageTypeDefOf.NeutralEvent, false);
                }
            }
        }

        internal bool IsActiveTarget(Thing target)
        {
            return phase == Phase.Discovered && target is Plant && target.Spawned &&
                target.thingIDNumber == treeId && target.Map.uniqueID == originalMapId &&
                target.Position == siteCell;
        }

        internal static bool CanExcavate(Pawn pawn)
        {
            return pawn.IsColonistPlayerControlled && !pawn.Downed &&
                pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);
        }

        internal float Progress => (float)workDone / WorkRequired;

        internal bool AddWork(int ticks)
        {
            workDone = System.Math.Min(workDone + ticks, WorkRequired);
            return workDone == WorkRequired;
        }

        internal bool Recover(Thing tree, Pawn pawn)
        {
            if (!IsActiveTarget(tree) || pawn.Map != tree.Map || workDone < WorkRequired)
                return false;

            Map map = tree.Map;
            // Place a single whole stack on an empty cell, so placement never
            // credits partial merges or replaces an existing item.
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(pawn.Position, 2f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map) ||
                    cell.GetFirstItem(map) != null || cell.GetMaxItemsAllowedInCell(map) < 1)
                    continue;

                Thing medicine = ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial);
                medicine.stackCount = MedicineCount;
                if (GenPlace.TryPlaceThing(medicine, cell, map, ThingPlaceMode.Direct, out Thing placed))
                {
                    phase = Phase.Recovered;
                    Find.LetterStack.ReceiveLetter("EI_LoneThorn_ClueTitle".Translate(),
                        "EI_LoneThorn_Clue".Translate(), LetterDefOf.PositiveEvent, placed);
                    return true;
                }

                medicine.Destroy();
            }

            Messages.Message("EI_LoneThorn_NoRoom".Translate(), tree, MessageTypeDefOf.RejectInput, false);
            return false;
        }

        private Map OriginalMap()
        {
            return game.Maps.Find(map => map.uniqueID == originalMapId);
        }

        private void Discover()
        {
            phase = Phase.Skipped;
            Map map = OriginalMap();
            if (map == null || !siteCell.InBounds(map))
                return;

            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.Where(CanExcavate).ToList();
            if (colonists.Count == 0)
                return;

            foreach (IntVec3 cell in GenRadial.RadialCellsAround(siteCell, SearchRadius, true))
            {
                if (!cell.InBounds(map) || cell.Fogged(map) || cell.Roofed(map))
                    continue;

                Plant tree = cell.GetPlant(map);
                if (tree == null || tree.GetType() != typeof(Plant) || !tree.def.modContentPack.IsCoreMod ||
                    !WildTreeNames.Contains(tree.def.defName) || tree.sown || !tree.HarvestableNow ||
                    tree.IsBurning() || map.designationManager.DesignationOn(tree, DesignationDefOf.CutPlant) != null ||
                    !IsSolitary(tree) || !colonists.Any(pawn =>
                        pawn.CanReserveAndReach(tree, PathEndMode.Touch, Danger.Some)))
                    continue;

                treeId = tree.thingIDNumber;
                siteCell = tree.Position;
                phase = Phase.Discovered;
                ChoiceLetter letter = LetterMaker.MakeLetter("EI_LoneThorn_Title".Translate(),
                    "EI_LoneThorn_Discovery".Translate(tree.Label), LetterDefOf.NeutralEvent, tree);
                Find.LetterStack.ReceiveLetter(letter);
                Find.Archive.Pin(letter);
                return;
            }
        }

        private static bool IsSolitary(Plant tree)
        {
            Map map = tree.Map;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(tree.Position, SolitudeRadius, false))
            {
                if (cell.InBounds(map) && cell.GetPlant(map)?.def.plant.IsTree == true)
                    return false;
            }

            return true;
        }
    }
}
