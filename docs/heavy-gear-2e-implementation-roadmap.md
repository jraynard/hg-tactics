# Roadmap: remaining 2nd Edition / Silhouette gaps

## Context

`docs/heavy-gear-2e-silhouette-rules-comparison.md` is a system-by-system comparison of `hg-tactics`'s `GameLogic` against the Heavy Gear 2nd Edition (Silhouette Core) tabletop rules. A follow-up implementation pass (already shipped) fixed two playtest bugs (weapon-selection discoverability, an AI infinite loop on ammo exhaustion), four "quick correctness bugs" (missing `Legendary` crew tier, a related skill-ordinal inversion bug, a morale-threshold double-count, the missile/rocket ammo formula, Heavy-damage casualty percentages), wired up six previously-dead `Weapon` trait fields (`MinimumRange`, `DamageLostPerRangeBand`, `Frag`, `Haywire`, `Incendiary`, `AreaEffect`), and added two new mechanics (an Ammo Reload action, and player-declared Called Shots with a properly-modeled Systems Damage Table).

This document is the roadmap for what's left: everything else the 2E report identified as missing, organized into sequenced phases. **This is a planning document, not an execution plan for the current session** — it's meant to be picked up in future sessions, one phase at a time. Each phase is scoped to be independently executable; later phases assume earlier ones are done, but the reverse isn't true. When a phase is picked up, expect a short scoping/clarification round for that phase specifically (mirroring how Reload/Called Shots were narrowed down before implementation) — this roadmap fixes *what* and *in what order*, not every UI/UX micro-decision.

Source grounding: this roadmap is built from the completed 2E comparison report plus first-hand familiarity with `GameLogic`/`GameScreens` gained while implementing the prior batch (the Perks/Flaws region in `Vehicle.cs`, the Action Menu/menu-chaining pattern in `GameScreen.cs`, `AIController.cs`'s per-frame decision loop, and the deferred single-target vs. synchronous multi-target damage-application split established for `AttackAreaEffect`).

---

## Phase 1: Data & environment corrections

Lowest-risk phase — pure numeric/formula fixes, no new subsystems, no new UI.

- **Threat Value formula.** Every unit factory method in `Units.cs` (~24 Gears/vehicles, repeated per-method) scales `threatValue` by a coarse per-experience multiplier (`÷4` Rookie, `×2` Veteran, `×4` Elite, `×8` Legendary). The source rule is `(skill level / 2)²`: Rookie ×0.25, Qualified ×1, Veteran ×2.25, Elite ×4, Legendary ×6.25 (skill 5). This is a mechanical, repetitive fix applied uniformly across every factory method — same edit shape ~24 times, not a design decision. Note this changes point costs for every unit in the game, so squad-balance in `Squads.cs` may shift after this change; call that out explicitly in whatever session picks this up.
- **Day/Night detection cycle.** `Map.GetLOSArea`/`CheckLOS` floor `detection` at a flat 4 (day value only). The source rule has Base Detection 4 by day, 2 by night, and infantry night-vision equipment restoring it to 4. Add a simple global day/night flag (per-scenario or per-round, whichever fits how `EncounterSetup.cs` currently configures a match) and thread it into the existing detection-floor calculation.

**Files:** `GameLogic/Units.cs` (TV formula, repeated edit), `GameLogic/Squads.cs` (re-check squad point totals if desired), `GameLogic/Map.cs` (`GetLOSArea`, `CheckLOS`), likely `HeavyGearManager.cs` or `GameScreens/EncounterSetup.cs` (day/night flag source).

---

## Phase 2: Movement & targeting refinements

Self-contained additions to the movement/attack-legality layer; no new action types, no turn-structure changes.

- **Per-weapon firing arcs (F/Rt/L/Rr/FF/T).** Today, targeting legality is governed only by the sensor LOS cone (`Map.GetLOSArea`) — there's no separate, tighter *weapon* arc restriction the way the source rules have (a turret can fire anywhere in the sensor cone; a hull-mounted gun should be limited to a facing-relative arc). Add an arc field to `Weapon`, and gate attack-target legality in the `GameScreen.cs` attack/target-selection flow (`Vehicle.cs:602+`/`AttackVehicle`/`AttackInfantry`) on both LOS *and* the selected weapon's arc.
- **Turning skid/crash mechanic.** A vehicle turning >120° at Top Speed should require a Piloting roll (Threshold 3 + terrain MP cost) or skid/crash (1 damage roll, Light or Heavy). `Unit.MoveUnit`/`Move` currently has no turning-cost or turning-risk logic at all (the `timesTurned` field exists but its old cost logic is commented out). This is a `Unit.cs`/`Vehicle.cs` movement-resolution addition.
- **Stacking limits.** Each hex should cap at 30 Size points of units; there's currently no Size stat on `Unit` at all and no stacking check in `Map.GetMoveArea`/`Move`'s occupancy logic (which today just blocks a hex if *any* unit occupies it — a coarser "one unit per hex" model). This one is a genuine design question (does "Size" get added as a new stat on every unit in `Units.cs`, and does the occupancy model change from binary to point-budgeted?) that should get its own scoping question when picked up, since it changes how crowded hexes can get.

**Files:** `GameLogic/Weapon.cs` (arc field), `GameLogic/Vehicle.cs`/`InfantrySquad.cs` (attack legality + turning), `GameLogic/Unit.cs` (`Move`/`MoveUnit`), `GameLogic/Map.cs` (`GetMoveArea` occupancy model for stacking), `GameScreens/GameScreen.cs` (target-selection highlighting needs to respect arcs).

---

## Phase 3: Turn structure — Initiative Phase & Command Points

The biggest structural change in this roadmap. Currently `HeavyGearManager.EndTurn()` cycles active player by fixed index with no roll-off, and there's no Command Point resource at all.

- **Initiative Phase.** Each round, roll each side's force leader's Leadership Skill (or Piloting in a 1v1 duel) as an opposed test; winner receives Command Points equal to their MoS, loser gets none this round (but may still spend previously-banked Tactical CP); side with fewer combat groups chooses who activates first. This needs a "who is the force leader" concept that doesn't exist yet (today there's no commander/leadership designation at all — `Squad.SquadLeader` exists for morale purposes but isn't the same thing).
- **Command Points.** Two pools (Tactical: earned once, never refreshed; Initiative: refreshed every round from the roll above). Three spends per the source rules: +2 to one defense roll, activate a unit out of sequence, or a free 180° turn regardless of remaining MP. Needs new UI (a CP display, a way to declare a CP spend at the relevant decision point) and new per-player state (`Player.cs`).

This phase should get its own dedicated scoping session before implementation — "who is a force leader," how CP spending is exposed in the UI, and whether the existing fixed-order activation is fully replaced or just gated behind the new initiative roll, are all real design decisions, not mechanical ports.

**Files:** `HeavyGearManager.cs` (round/phase structure, `EndTurn`), `GameLogic/Player.cs` (CP pools), `GameLogic/Squad.cs` or a new leadership concept, `GameScreens/GameScreen.cs` (new UI for initiative result + CP spends).

---

## Phase 4: New attack modes

Builds on the existing attack-resolution patterns (`AttackVehicle`/`AttackInfantry`/`AttackAreaEffect` in `Vehicle.cs`/`InfantrySquad.cs`, and the Action Menu chaining pattern established for Called Shots).

- **Physical/melee attacks.** Ramming (damages both vehicles, based on relative impact speed and Size), Punching (arm rating as DM), Kicking/Stomping (Size as DM, doubled if "full weight"), Throwing, and melee weapons (Gunnery + Fire Control). None of this exists today — no melee/contact attack path at all. This is the largest item in this phase; it introduces a genuinely new attack category alongside ranged attacks; note also that `Weapon.WeaponType` would need melee-relevant additions or a parallel `Unit`-level attack path since existing weapons are ranged-only. Ramming likely hooks into the movement system (a ram is declared as part of a move, not a stationary attack), which is its own design question.
- **Evasive Maneuvers action.** Declared at the start of a round (before moving), gives +3 to all defense rolls for the round, forbids attacking or any other action. Fits the existing Action Menu pattern (like Reload/Called Shot) but needs a "must be declared before anything else this activation" constraint the current action menu doesn't enforce for any other action.
- **Walking Fire / Saturation Fire.** Extends the already-correctly-modeled burst-fire/ROF system (`effectiveRateOfFire`, already used for Frag's +2 ROF bonus) to two new modes: spreading a burst across up to ROF+1 targets in one action, and pre-declaring a hex as "saturated" so anything entering it this round auto-defends against a banked attack roll. The banked-roll-vs-future-entrants part of Saturation Fire needs new per-hex/per-round state that doesn't exist yet.
- **Ejection on Overkill.** Smallest item here: on `Vehicle.Destroy()` via Overkill, roll a crew-survival chance (1d6, 1-2 dies, 3+ ejects; better odds with an Ejection System Perk — see Phase 6). Self-contained, no new UI needed beyond a message-log line.

**Files:** `GameLogic/Vehicle.cs`/`InfantrySquad.cs` (new attack-resolution methods, following the `AttackAreaEffect` precedent for synchronous multi-effect resolution), `GameScreens/GameScreen.cs` (new action menu entries + input flows), `GameLogic/Unit.cs` (`Destroy()` for Ejection).

---

## Phase 5: Electronic Warfare (ECM/ECCM)

A full opposed-Threshold subsystem: ECM jams all enemy sensor/comm rolls within range for a round; ECCM can counter it. Currently `Vehicle.AcquireUnit` (Active Sensor lock) is the only EW-adjacent mechanic, and there's no jamming at all.

- Add `ECM`/`ECM+`/`ECCM` as Perks (rating-based, like the already-implemented `TargetDesignator`), each granting a new action: **ECM Attack** (opposed EW roll, sets the target's Threshold for sensor/comm rolls this round), **ECCM Firewall** (opposed roll against an active ECM's Threshold to negate it). These interact with the Initiative Phase from Phase 3 (source rule: ECM/ECCM effects are rolled at the Initiative Phase and apply for the whole round) — **this phase should come after Phase 3**, not before, or the "when does this get rolled" question has no natural home yet.
- **Ejection System** Perk (improves the base Ejection odds from Phase 4) and **Target Designator as a full action** (today it's a flat +2 modifier baked into `Guided`'s handling in `AttackVehicle`; the source rule has it as its own declared attack-like action with its own range/accuracy) are natural companions to bundle into this phase since they touch the same Perk-driven-action pattern.

**Files:** `GameLogic/Vehicle.cs` (new Perk fields alongside the existing Perks region, new action methods), `GameScreens/GameScreen.cs` (new action menu entries), depends on Phase 3's Initiative Phase existing.

---

## Phase 6: Perks & Flaws catalog completion

The long tail — everything left in the source rulebook's Perks/Flaws lists that isn't covered by an earlier phase. Each one follows the exact pattern already established by the 7 Perks/2 Flaws currently implemented in `Vehicle.cs` (a field + a check in the relevant resolution method), so this phase is mechanically repetitive rather than architecturally novel — good candidate for batching several at a time rather than one giant session.

- **Remaining Perks (~13):** Advanced Controls (+1 action/round), Artificial Intelligence (crewless operation, counts as 1 crewman), Fire Resistant (halved incendiary Intensity), Haywire Resistant (ignore/downgrade the second Haywire damage roll), Heat-Resistant Armor (bonus Armor vs. HEAT-based weapons specifically — needs a per-weapon "is this HEAT-based" tag), Reinforced Chassis (ignore first Structure hit), Reinforced Location Armor (bonus Armor for a specific called-shot location — pairs naturally with the Called Shots work already done), Rugged Movement Systems (ignore first Movement hit), Shielded Weapons (ignore first weapon-damaging Fire Control result), Sniper Systems (+1 at Long/Extreme range), Stealth (Concealment bonus vs. sensors — already have a `LargeSensorProfile` dead field showing where this plugs in), Weapon Link (fire multiple linked weapons as one action).
- **Remaining Flaws (~12):** Defective Active Sensors, Defective Fire Control (both: rated 1-5, pre-roll chance of an extra penalty), Exposed Auxiliary/Fire-Control/Crew/Movement Systems (each shifts that branch's Systems Damage result one stage worse — direct extension of the table logic added for Called Shots), Extreme Overheating / Fragile Chassis / Hazardous Ammo-Fuel Storage / Highly Flammable / Random Shutdown / Unstable (various roll-penalty or extra-risk flaws), Poor Off-Road Ability (terrain-cost penalty, mirror image of the already-implemented `ImprovedOffRoad` perk), Sensor Dependent (requires active/passive sensors for detection at all), Vulnerable to Haywire Effects (3 damage rolls instead of 2, extends the Haywire-trait "roll twice" logic already built).

**Files:** `GameLogic/Vehicle.cs` (Perks/Flaws region + consumption sites throughout `AttackVehicle`/`ApplySystemsDamage`/movement), `GameLogic/Units.cs` (assigning specific Perks/Flaws to specific units is a follow-on content decision, same as noted for the currently-unused `Frag`/`Haywire`/`AreaEffect` traits after the last pass).

---

## Sequencing rationale

1 → 2 → 3 → 4 → 5 → 6 is ordered by risk and dependency, not by rulebook order: Phase 1 is pure data/formula work with zero interaction risk; Phase 2 stays contained to movement/targeting; Phase 3 is the one genuinely architectural change (turn structure) and is front-loaded because Phase 5 (EW) explicitly depends on it; Phase 4's new attack modes are independent of 3 but benefit from being implemented after the Called-Shot/AreaEffect precedents are stable; Phase 6 is the long tail that can slot in anywhere but is placed last since none of it is blocking.

## How to use this document

When picking up a phase in a future session: point Claude at this file and the phase number. Expect a short scoping/clarification round for that phase (mirroring how Reload/Called Shots were narrowed down before implementation) before any code changes — this document fixes *what* and *in what order*, not every UI/UX micro-decision. Build after each logical change (`dotnet build HeavyGear.slnx`), and use manual playtesting (this is a graphical MonoGame app without an existing automated-input test harness) to confirm each change is observable in an actual match before considering a phase done.
