# ADR 0008 The Lone Thorn save contract

- **Status** Accepted by Patrick Mee on 2026-11-29
- **Date** 2026-11-27
- **Decision owner** Patrick Mee
- **Scope** [The Lone Thorn specification](../specifications/lone-thorn.md)

Native incidents and quest parts can present a letter, but XML has no verified
way to enroll only newly started runs, reserve and persist work on an existing
ordinary tree, and pay exactly once after native interruptions. Def changes to
every tree would broaden the save and compatibility surface. Use a single
native GameComponent, one right-click provider and one job driver in the
existing assembly. Keep the JobDef and text declarative.

The installed 1.6.4871 Mac DLL matches ADR 0007's pinned SHA-256. Its
`Game.InitNewGame` makes the original map current and calls
`GameComponentUtility.StartedNewGame` after scenario startup. `Game.LoadGame`
fills missing components and calls `LoadedGame` instead. The component only
enrolls from `StartedNewGame`. A missing component or state in an older save
defaults to ineligible. Native queue and job serialization continue to own
pawn targets and toil state.

The component stores an encounter phase, original map numeric ID, a cell
(arrival spot until discovery, then tree position), selected Thing ID and
earned work. Phase is persisted as a named enum. These primitive fields avoid
keeping cross-references to deleted maps or plants. Terminal phases do not
schedule searches or attempt again. While active, the component checks for
target loss hourly and the job validates immediately. Native reservations
serialize access during travel and work. The game thread validates the target
again and performs a direct single-stack placement on an empty nearby cell
before marking the encounter recovered. If placement is blocked, work stays
earned and the player can retry while the tree survives. No global tree
registration, Harmony or new build dependency is introduced.

Successful excavation also saves one hidden refill count and a due tick one
quadrum ahead. The saved count prevents reloads or blocked placement from
rolling again. At delivery, verify the same map and tree ID and reuse
single-stack placement. A missing tree or completed delivery
clears the due tick. A blocked drop retries hourly while the tree survives.
Saves that already recovered the tin before the refill change have no due
tick and stay resolved. A saved roll below two with a pending due tick
upgrades to two medicine on load. Previously resolved deliveries stay
resolved and amounts of two or more keep their saved count. Saves still
awaiting excavation can earn the refill.

The inspect title uses a runtime-only `ThingComp.TransformLabel` on the
encounter tree. The verified game build reads transforms from the instance
comp list and exposes no public way to add a comp at runtime. A guarded
reflection binding to that list creates or extends it only on the original
tree. The shared empty list and plant definitions stay intact. Native loading
rebuilds comps from definitions. The existing game component attaches the
label again from the saved identity in `LoadedGame`, with no extra save field.
Reverify the binding and inspect title when the supported game build changes.

## v1.0.0 compatibility commitment

Use S2 for forward upgrade from v0.8.0. Older saves without the component
default to ineligible, even before day seven. Preserve existing v0.8.0 Defs
and hearth job types. Same-version saves preserve the native pinned letter,
excavation job, progress and refill outcome.

Freeze `EmeraldIsle.LoneThornEncounter` and the keys `phase`, `originalMapId`,
`siteCell`, `treeId`, `workDone`, `refillDueTick` and `refillCount`. Preserve
`Ineligible`, `Waiting`, `Discovered`, `Recovered`, `Lost` and `Skipped` as
serialized phase names. Keep `EI_ExcavateLoneThorn`,
`EmeraldIsle.JobDriver_ExcavateLoneThorn` and the shipped translation keys
stable. A zero due tick denotes no scheduled delivery, including before the
refill fields existed. Pending prototype rolls below two are raised to two
on load. The runtime-only label adds no save field.

Prototype builds carried S0. Selected prototype saves are regression fixtures
for known transitions and do not certify arbitrary development saves. The
supported rollback pair is a previous released package and a pre-upgrade
save. Removing the mod or reopening a v1.0.0 save under v0.8.0 can leave
unresolved component or job data and is outside the S2 claim.

At most one discovery scans a 35-cell radius, with five-cell solitude checks
and native reserve/reach checks for otherwise eligible candidates. The active
target takes one lookup each in-game hour. A pending refill checks the due tick
and, once due, searches a two-cell placement radius, with hourly retries.
Terminal states perform only constant-time phase checks. These are code
bounds. They do not represent frame-time measurements.

Patrick Mee accepted this save contract and its forward-upgrade boundary in
the 2026-11-29 release review. [Release PR #54](https://github.com/PatrickMee/emerald-isle/pull/54)
