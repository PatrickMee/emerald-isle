# Changelog

All notable project changes are documented here.

## [Unreleased]

## [1.0.2]

- Support RimWorld 1.6 and 1.7 in the same package.
- Keep oat brewing assigned to cooks while haulers handle hearth burn bills.
- Correct mixed-stack rounding for single and bulk smoked meat.
- Allow hearth recreation at another seat when a stool occupies the cooking spot.
- Check the installation before Workshop staging and preserve a lone legacy backup.
- Validate hearth assignments, mixed recipes and the gameplay assembly. Compare
  the installed Workshop manifest with Steam before confirming downloaded files.

## [1.0.1]

- Make the central hearth's burn bills available to pawns assigned to Hauling.
- Stop Lone Thorn excavation when the pawn leaves touch range. Earned work
  remains available when a pawn returns.
- Skip native hearth recreation searches when no nearby seat can be used.
- Check the approved ZIP digest before Workshop staging, reject linked install
  folders, and restore the previous installation if replacement or verification fails.
- Check that packages contain the Lone Thorn job and its English text.
- Keep Lone Thorn medicine within reach on the same side of obstacles.
- Preserve Common Sense's replacement recreation tick and drink-saving behavior.
- Let both smoked-meat bills combine meat types allowed by the bill.

## [1.0.0]

- Completes the Irish-inspired holding expansion, including the central hearth
  and its seated social recreation, dry-stone walls, oat foods, linen clothing,
  Kerry cattle, farmhouse cheese and the wolfhound.
- Adds The Lone Thorn. An old survey sketch shows a straight route. Someone
  pencilled in a detour.
- Updates the Workshop preview and clarifies upgrade and rollback guidance.

See the [1.0.0 release notes](docs/release/v1.0.0.md).

## [0.6.4] - 2026-08-23

### Oat Flatbread Food Priority

- Set oat flatbread's humanlike food-priority offset to `6`, matching the
  vanilla pemmican reserve-food pattern so fresh meals and oat porridge remain
  preferred when both are suitable and accessible.
- Preserved oat porridge's inherited fresh-food priority and all existing oat
  food stats, recipes, bills, definitions, localization, art, and save-visible
  contracts.

## [0.6.3] - 2026-08-22

### Bulk Oat Milling

- Added a vanilla-style x4 hand-quern bill for milling 40 raw oats into 40
  milled oats with exact linear labor and no efficiency bonus.
- Preserved the existing single-batch milling bill and all existing oat-food
  item stats and recipe behavior.

## [0.6.1] - 2026-08-17

### Farmhouse Cheese Bulk Cooking

- Added a vanilla-style x4 farmhouse cheese bill at the central hearth, Fueled
  Stove, and Electric Stove.
- The bulk bill uses 2.40 Milk, 2400 cooking work, and produces 4 farmhouse
  cheeses with no efficiency bonus.

## [0.6.0] - 2026-08-17

### Oat Bulk Cooking

- Added vanilla-style x4 bills for oat porridge and oat flatbread at the
  Campfire, central hearth, Fueled Stove, and Electric Stove.
- Bulk bills scale ingredients, cooking work, and output exactly linearly with
  no efficiency bonus.

## [0.5.1] - 2026-08-06

### Workshop Presentation and Tooling

- Replaced the Pasture and Larder Workshop preview with the approved Version
  0.5 wolfhound banner.
- Moved the release-staging rollback copy outside RimWorld's scanned `Mods`
  directory so it cannot create a duplicate-package warning or select the wrong
  local package.

## [0.5.0] - 2026-08-06

### The Wolfhound

- Added a fast domestic wolfhound specialized for Guard and Attack training,
  with no Rescue, Haul, pack-animal, autonomous hunting, or livestock-guardian
  role.
- Added uncommon fighter-animal trader availability without wild-biome or
  common starting-pet spawning.
- Added original rough-coated directional, life-stage, and desiccated artwork.
- Odyssey conditionally adds Attack Target through the vanilla combat-canine
  pattern; Core remains fully supported and no DLC is required.

## [0.4.1] - 2026-08-01

### Pasture and Larder

- Added hardy, feed-efficient Kerry dairy cattle using Core milk.
- Added farmhouse cheese made at the central hearth and vanilla fueled/electric
  stoves, trading cooking work and some nutrition for a 35-day shelf life.
- Includes the Version 0.3.1 balance improvements: flax yields 9 raw flax and
  hand-quern milling grants Crafting experience at half the normal recipe rate.

## [0.3.1] - 2026-08-01

### Balance

- Flax now yields 9 raw flax per harvest instead of 8, giving its shorter
  growing cycle a clearer land-efficiency advantage while retaining the added
  processing labor and ground-only cultivation tradeoffs.
- Hand-quern milling now grants Crafting experience at half the normal recipe
  rate, rewarding the additional processing labor without making it an efficient
  skill-training shortcut.

## [0.3.0] - 2026-07-18

### The Brat Cloak

### Development

- Added FS-008 Brat Cloak: a cheap, quick-to-make shell-layer garment accepting
  vanilla Fabric textiles, with wool as the strongest cold-weather presentation.
- Added original ground and worn art for all five supported body types and
  directions. Maintainer gameplay, visual, crafting, save/load, balance, and
  render-matrix checks passed.

### Governance

- Adopted ADR-0006 Cultural Continuity Through Adaptation: Irish inspiration is a
  living design language across the full colony arc, not a fixed early-medieval
  tech tier. Amended the Design Bible (1.2.0), Version 1.0 vision, roadmap, and
  expanded feature review prompts accordingly.
- Completed the scoped Version 0.3 cultural review for FS-008's low-risk English
  framing and practical garment art; no Irish-language text or specialist
  archaeological reconstruction claim ships in the release.

## [0.2.0] - 2026-07-13

### The Hearth and Household

### Governance

- Adopted Constitution 4.0.0 and ADR-0004. Routine maintenance now uses ordinary
  review, Standard gameplay defaults to one short feature record and affected-path
  verification, and only High-Risk work triggers formal research, architecture,
  planning, migration, or test-matrix artifacts.
- Completed the batched low-risk cultural review for FS-006 and FS-007; no
  Irish-language player text or specialist archaeological claim ships in the
  release.

### Planning

- Corrected the Feature Catalog to reflect the completed Version 0.1 release and
  added the Standard FS-006 Linen Household record for Version 0.5. Patrick Mee
  approved its XML-only implementation on 2026-07-12.
  Targeted research rejected a flax-to-brat chain in favor of historically
  defensible flax, linen, and a linen tunic.

### Development

- Implemented the first FS-006 playable checkpoint: ground-grown flax, raw-flax
  processing at three vanilla work locations, linen as a general Fabric, and a
  linen-only everyday tunic. Maintainer playtesting passed on 2026-07-13 after
  correcting stack-count texture paths and the processing bill's vanilla
  work-giver compatibility.
- Approved the reopened flax art pass after in-game review and integrated it into
  the Version 0.2 release candidate.
- Integrated FS-007 Central Hearth: a stone-stuffable, fueled central hearth that
  supports heat, light, gathering-spot behavior, campfire-grade cooking bills, and
  Emerald Isle oat-food bills through vanilla XML behavior.

## [0.1.0] - 2026-07-12

### The First Holding

### Development

- Completed FS-001 Oats: XML-only plant and harvested-grain definitions, English
  localization, and original runtime textures. Static validation, in-game
  player-path verification, and maintainer playtest passed (Gate 2, 2026-07-07).
  Whole-chain balance is deferred to the hand-quern and milled-oats features;
  release smoke tests run at the version 0.1 release gate.
- Added the first working FS-002 Dry-Stone Wall checkpoint: one XML-only,
  stone-only linked wall with original, human-approved Version 0.1 runtime art.
- FS-002 passed Gate 2: proportional implementation verification, maintainer
  Design Review, and merge readiness. Exhaustive isolation, compatibility, and
  release-matrix checks are deferred to Version 0.1 release integration.
- Drafted FS-003 Hand Quern as a proportional Gate 1 specification for maintainer
  review. The draft records that a player-facing quern cannot pass Gate 2 without
  a real milling use from FS-004.
- FS-003 Hand Quern passed Gate 1. Standalone implementation remains blocked; the
  hand quern must be implemented with FS-004 Milled Oats so the first
  player-facing slice has a real milling bill.
- Drafted FS-004 Milled Oats as a proportional Gate 1 specification for maintainer
  review. The draft records that quern plus milled oats is still not a complete
  player-facing chain unless FS-005 supplies at least one food consumer.
- FS-004 Milled Oats passed Gate 1. Implementation remains blocked until FS-005 is
  approved so the first processing implementation is a playable quern, milled-oats,
  and food-consumer vertical slice.
- Drafted FS-005 Oat Foods as a proportional Gate 1 specification for maintainer
  review. The draft defines oat porridge and oat flatbread as the player-facing
  payoff for the Version 0.1 processing chain.
- FS-005 Oat Foods passed Gate 1. The bundled FS-003 Hand Quern, FS-004 Milled
  Oats, and FS-005 Oat Foods vertical slice is implementation-authorized.
- Completed the bundled FS-003 Hand Quern, FS-004 Milled Oats, and FS-005 Oat
  Foods vertical slice with XML-only definitions, English localization, original
  runtime art, and a dedicated vanilla bill work giver. Static validation,
  complete in-game production-path verification, maintainer art review, and
  maintainer playtest passed (Gate 2, 2026-07-10).
- Added a permanent, separately staged developer-testing package with automated
  resource generation and release-safety guards. Developer assets are excluded
  from public packages.

### Governance

- Adopted the three-gate feature lifecycle (Approved, Done, Released) through
  ADR-0003 and Constitution 3.0.0, with cultural and Irish-language review
  batched per release.

### Planning

- Added the RimWorld 1.6 empty-package metadata and clean staging contract.
- Added the Version 0.1 structured Research Sprint.
- Added a provisional ranked plan for the first five implementation candidates.
- Replaced the loose five-candidate list with the cohesive four-feature
  **First Holding** scope recommendation after reviewing installed RimWorld 1.6 data.
- Completed FS-001 research, specification, architecture, readiness, and
  implementation authorization.

## [0.0.0] - 2026-07-04

### The Studio Exists

- Established the project Constitution, Design Bible, architecture, governance,
  discipline guides, workflow gates, and multi-year roadmap.
- Adapted Spec Kit for research-led, gameplay-gated RimWorld development.
- Added open-source contribution, security, support, onboarding, AI-agent, issue,
  risk, debt, research, glossary, testing, playtesting, and release practices.
- Created the official candidate Feature Catalog and reusable feature, research,
  ADR, playtest, release, and postmortem templates.
- Adopted MIT for source code, separate creative-asset licensing, RimWorld 1.6
  Core requirement, and official support for all five listed DLCs.
- Froze the nine foundation authorities under ADR-based change control.

[Unreleased]: docs/roadmap.md
[0.6.0]: docs/release/v0.6.0.md
[0.5.1]: docs/release/v0.5.1.md
[0.5.0]: docs/release/v0.5.0.md
[0.4.1]: docs/release/v0.4.1.md
[0.3.1]: docs/release/v0.3.1.md
[0.3.0]: docs/release/v0.3.0.md
[0.2.0]: docs/release/v0.2.0.md
[0.1.0]: docs/release/v0.1.0.md
[0.0.0]: docs/release/v0.0.0.md
