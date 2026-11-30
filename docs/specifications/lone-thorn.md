# The Lone Thorn

- **Status** Approved scope for v1.0.0. See [implementation PR #53](https://github.com/PatrickMee/emerald-isle/pull/53) for evidence.
- **Risk** High-Risk (C# and persisted state)
- **Authority** Patrick authorized the final refill, inspect label and mystery copy on 2026-11-28 and asked that the prototype be pushed. On 2026-11-27 he closed feature work and requested v1.0 packaging. The candidate scope is the released v0.8.0 holding content plus the final encounter described here.
- **Architecture** [ADR 0008](../adr/0008-lone-thorn-prototype-state.md)

## Player value and scope

A survey sketch marks a straight route through an ordinary tree. Its crews kept
taking the long way around. A sealed tin and a second survey peg tell the
colony what the crews did and leave the reason open. The first letter gives
the work cost and the consequence of cutting, and the player learns what is
in the tin after excavation. Local work and settlement choices
fit Living Culture. The unresolved folklore is a small, independently
useful thematic seed under Design Bible section 15. This review covers one
encounter on the original map in a new run.

Select an undrafted colonist and right-click the marked tree to excavate. The
job takes six uninterrupted pawn-hours at a fixed 2,500 work ticks per hour
(half a 12-hour workday), plus walking and any interruptions. Work carries
across interrupted jobs and reloads. The reward is four Core
`MedicineIndustrial` and a letter about three dates in different hands. The
tree stays available for normal cutting. Cutting first gives the ordinary
wood and forfeits both discoveries, as does the tree's destruction or loss of
the original map. Players can come back any time. The automatically pinned
archive entry can locate the surviving tree and the job remains in its
right-click menu.

After excavation, roll once for a delivery due a quadrum (15 days) later.
The odds for two through four medicine are 60%, 30% and 10%.
The rolled amount turns up by the roots if the original tree remains
standing. Loss of that tree or loss of the map ends the delivery quietly.
The expected return is 2.5 extra medicine. Compare this with the
value of clearing the tile after excavation. The peg hints at checking the
roots once more after 15 days and leaves the second tin’s origin unresolved.

Compare with Core's ordinary cut job and building clearance. A colony that
can spare six pawn-hours can usually dig and then cut. Playtest whether a real
shelter or construction need ever justifies immediate clearing, and whether
the player understands the cost before acting. Evaluate the existing four
medicine and six-hour rates before proposing any balance change.

## Eligibility and runtime boundary

Make one attempt after six elapsed days (start of day seven). Search within
35 cells of the initial arrival spot, nearest first. A target is a visible,
unroofed, harvestable wild Core tree from the ordinary wood-tree allowlist,
with no other tree within five cells and no pending cut designation. One
standing player-controlled colonist with manipulation must be able to reserve
and reach it. Consume the attempt even if the original map is gone or there
is no match. Reference the chosen plant by its map, position and Thing ID.

Core provides the map, plant, wood, medicine, letters, cursor menu, jobs and
reservations. The existing Emerald Isle assembly supplies the one-off trigger
and job. The discovered tree is labeled “Lone Thorn” with its native species
in parentheses. It uses its native assets. Consequences
are labor, supplies and a record in the letter archive. Base-game systems
still apply. Core is sufficient with any DLC disabled. DLC adds no behavior
to the encounter. See the ADR for load and rollback semantics.

## Cultural provenance

- Noreen Prendergast, “The Lone Bush,” Schools' Collection vol. 0099 p. 008,
  Baile Feárnach (Ballyfarnagh), Co. Mayo. The recorded workers refuse to cut a
  lone whitethorn. After a man attempts it and mysteriously loses his hair,
  the bush is left standing. This is a situated story about a particular place.
  [National Folklore Collection](https://www.duchas.ie/en/cbes/4427852/4350705/4453036)
- The National Museum of Ireland's hawthorn information sheet describes fairy
  association and the fear and respect shown to solitary hawthorns in the
  open. [National Museum of Ireland, p. 1](https://www.museum.ie/getmedia/6044d82b-1b27-4475-ae45-aec38747c0eb/Hawthorn-Information-Sheet.pdf)

The first route, continued detour, dates, medical tin and survey pegs are
original RimWorld fiction. The surveyors’ marginal note adapts the belief
that a solitary tree may have unseen company into a local superstition.
The foreman’s detour and the second tin leave room for ordinary explanations.
“The Lone Thorn” is the surveyors’ nickname. The tree retains its Core species
and there is no supernatural consequence. Runtime content uses original writing
and no source assets.

## Review evidence to collect

On the exact staged package, verify the day-seven trigger, no-tree skip,
single attempt, original map loss, ordinary cut and wood yield, and deferral
after dismissing the letter. Time a continuous excavation and test interrupted
work, duplicate orders, fire or destruction, and saves before discovery,
during work and after payout. Load an existing early save and check no
retroactivity. Check logs and released content with Core and supported DLC.
Verify the refill distribution, the saved due time and outcome, delivery,
loss of the tree, and retry when placement is blocked. Verify that pending
rolls below two from the earlier prototype migrate to two medicine.
Record a real construction comparison and Patrick's player-facing review
before any inclusion decision.
