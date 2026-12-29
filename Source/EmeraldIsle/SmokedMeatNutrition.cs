using RimWorld;
using Verse;

namespace EmeraldIsle
{
    public sealed class EI_SmokedMeatNutrition : IngredientValueGetter_Nutrition
    {
        public override float ValuePerUnitOf(ThingDef def)
        {
            // Core 1.6 subtracts each stack in floats and rounds the next
            // count up. A remainder of 0.20000002 costs five 0.05 units.
            // One part per million stays below Core's 0.0001 completion
            // tolerance even for 2.40 nutrition. Keep the real nutrition stat,
            // bill description and custom meat values under Core's control.
            return base.ValuePerUnitOf(def) * 1.000001f;
        }
    }
}
