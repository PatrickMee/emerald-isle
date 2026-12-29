# Lone Thorn in-game refill regression

Run in disposable RimWorld 1.6.4871 and 1.7.5041 profiles with Core and the exact extracted
Emerald Isle package. Compile `LoneThornRefillProbe.cs` as a separate temporary
test mod assembly against the licensed game, Unity Core, and netstandard
references used by `tools/build-assembly.sh`. Enable the probe only in the
disposable profile. It advances simulation ticks, changes test state and exits
the game after logging the result.

Compile the test DLL once against 1.6 and use it unchanged on both engines.
On 1.7 capture console output as well as the game log.

Start from a copied save with the tree already discovered. The probe issues
the right-click excavation job, displaces the worker to verify interruption,
and resumes work from the stored progress. The probe writes and reloads test
saves in this profile. Require `THORN REFILL COMPLETE` in the log.

The probe checks the unique nickname and all 100 integer roll inputs before
running excavation to payout. It reloads the saved roll and date, blocks
placement and checks the hourly retry and single payout. Test fixtures
exercise upgrade of legacy pending counts and resolved saves, and confirm
that a replacement tree cannot receive the refill. Keep game references,
saves and the test mod outside distributable packages.

## Hearth regression

Compile `HearthRegressionProbe.cs` separately using the same references. Use an
isolated Core quicktest with Emerald Isle and this probe only. The probe issues
jobs, changes work priorities and stock, advances simulation and exits. Never
run it on a normal save. Require `HEARTH COMPLETE` and no `HEARTH FAILED`.

Check the same run with Harmony and Common Sense when changing seat selection.
The test exercises Hauling and Cooking assignments through Core's work picker,
a blocked seat and a valid alternative, actual seated joy gain, and completed
mixed-meat bills using exactly 12 and 48 standard units. Both recipes retain
Core's nutrition field and displayed costs. The recipe-specific value getter
compensates for single-precision subtraction before Core rounds the last stack
up. It does not change the food stat or any other recipe.
