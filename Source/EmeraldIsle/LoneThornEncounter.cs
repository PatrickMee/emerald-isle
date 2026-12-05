using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        private int refillDueTick;
        private int refillCount;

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
            Scribe_Values.Look(ref refillDueTick, "refillDueTick");
            Scribe_Values.Look(ref refillCount, "refillCount");
        }

        public override void LoadedGame()
        {
            // Earlier prototypes could save a smaller roll for a pending delivery.
            if (phase == Phase.Recovered && refillDueTick > 0 && refillCount < 2)
                refillCount = 2;

            if (phase != Phase.Discovered && phase != Phase.Recovered)
                return;

            Map map = OriginalMap();
            Plant tree = map == null ? null : siteCell.GetPlant(map);
            if (IsOriginalTree(tree))
                ThornLabel.Attach(tree, this);
        }

        public override void GameComponentTick()
        {
            int now = game.tickManager.TicksGame;
            if (phase == Phase.Waiting && now >= DiscoveryTick)
                Discover();

            if (phase == Phase.Discovered && now % GenDate.TicksPerHour == 0)
            {
                Map map = OriginalMap();
                if (map == null || !IsActiveTarget(siteCell.GetPlant(map)))
                {
                    phase = Phase.Lost;
                    Messages.Message("EI_LoneThorn_Lost".Translate(), MessageTypeDefOf.NeutralEvent, false);
                }
            }

            if (phase == Phase.Recovered && refillDueTick > 0 && now >= refillDueTick)
                DeliverRefill(now);
        }

        internal bool IsActiveTarget(Thing target)
        {
            return phase == Phase.Discovered && IsOriginalTree(target);
        }

        private bool IsOriginalTree(Thing target)
        {
            return target is Plant && target.Spawned &&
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
            if (!IsActiveTarget(tree) || pawn.Map != tree.Map || workDone < WorkRequired ||
                !pawn.CanReachImmediate(tree, PathEndMode.Touch))
                return false;

            if (!TryPlaceMedicine(tree.Map, pawn.Position, MedicineCount, out Thing placed))
            {
                Messages.Message("EI_LoneThorn_NoRoom".Translate(), tree, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            phase = Phase.Recovered;
            refillCount = RefillCountForRoll(Rand.Range(0, 100));
            refillDueTick = game.tickManager.TicksGame + GenDate.TicksPerQuadrum;
            Find.LetterStack.ReceiveLetter("EI_LoneThorn_ClueTitle".Translate(),
                "EI_LoneThorn_Clue".Translate(), LetterDefOf.PositiveEvent, placed);
            return true;
        }

        private static int RefillCountForRoll(int roll)
        {
            if (roll < 60) return 2;
            if (roll < 90) return 3;
            return 4;
        }

        private void DeliverRefill(int now)
        {
            Map map = OriginalMap();
            if (map == null || !IsOriginalTree(siteCell.GetPlant(map)))
            {
                refillDueTick = 0;
                return;
            }

            if (!TryPlaceMedicine(map, siteCell, refillCount, out Thing placed))
            {
                refillDueTick = now + GenDate.TicksPerHour;
                return;
            }

            refillDueTick = 0;
            Find.LetterStack.ReceiveLetter("EI_LoneThorn_RefillTitle".Translate(),
                "EI_LoneThorn_Refill".Translate(refillCount), LetterDefOf.PositiveEvent, placed);
        }

        private static bool TryPlaceMedicine(Map map, IntVec3 center, int count, out Thing placed)
        {
            // Place a single whole stack on an empty cell, so placement never
            // credits partial merges or replaces an existing item.
            TraverseParms traversal = TraverseParms.For(TraverseMode.NoPassClosedDoors);
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, 2f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map) ||
                    cell.GetFirstItem(map) != null || cell.GetMaxItemsAllowedInCell(map) < 1 ||
                    !GenSight.LineOfSight(center, cell, map, true) ||
                    !map.reachability.CanReach(center, cell, PathEndMode.OnCell, traversal))
                    continue;

                Thing medicine = ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial);
                medicine.stackCount = count;
                if (GenPlace.TryPlaceThing(medicine, cell, map, ThingPlaceMode.Direct, out placed))
                    return true;

                medicine.Destroy();
            }

            placed = null;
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
                ThornLabel.Attach(tree, this);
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

        private sealed class ThornLabel : ThingComp
        {
            private static readonly FieldInfo CompsField = typeof(ThingWithComps)
                .GetField("comps", BindingFlags.Instance | BindingFlags.NonPublic);
            private static readonly CompProperties Properties = new CompProperties(typeof(ThornLabel));
            private readonly LoneThornEncounter encounter;

            private ThornLabel(LoneThornEncounter encounter)
            {
                this.encounter = encounter;
            }

            internal static void Attach(Plant tree, LoneThornEncounter encounter)
            {
                if (CompsField?.FieldType != typeof(List<ThingComp>))
                    return;

                // AllComps returns a shared empty list for ordinary Core trees.
                // Give only the discovered tree its own list before adding the label.
                var comps = (List<ThingComp>)CompsField.GetValue(tree);
                if (comps == null)
                {
                    comps = new List<ThingComp>();
                    CompsField.SetValue(tree, comps);
                }
                if (comps.Any(comp => comp is ThornLabel))
                    return;

                var label = new ThornLabel(encounter) { parent = tree };
                label.Initialize(Properties);
                comps.Add(label);
            }

            public override string TransformLabel(string label)
            {
                return (encounter.phase == Phase.Discovered || encounter.phase == Phase.Recovered) &&
                    encounter.IsOriginalTree(parent)
                    ? "EI_LoneThorn_TreeLabel".Translate(label).ToString()
                    : label;
            }
        }
    }
}
