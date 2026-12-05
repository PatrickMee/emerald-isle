# Lone Thorn in-game refill regression

Run in a disposable RimWorld 1.6.4871 profile with Core and the exact extracted
Emerald Isle package. Compile `LoneThornRefillProbe.cs` as a separate temporary
test mod assembly against the licensed game, Unity Core, and netstandard
references used by `tools/build-assembly.sh`. Enable the probe only in the
disposable profile. It advances simulation ticks, changes test state and exits
the game after logging the result.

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
