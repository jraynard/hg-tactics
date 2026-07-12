# hg-tactics vs. Heavy Gear Blitz 3.1 — rules comparison

## Introduction

These are two different games wearing the same name. `hg-tactics`'s `GameLogic` layer is a **hex-grid, tile-cost, arc-of-fire tactics engine**: units move hex-to-hex at a movement-point budget, fire in a facing-limited cone, and resolve damage by rolling a "highest die + 1 per extra 6" skill check and multiplying the margin against a wearing-down armor scalar. That design lineage sits closest to classic **Heavy Gear 2nd Edition / Silhouette**, with hit-location critical tables (Fire Control / Structure / Crew / Movement / Auxiliary) bolted on.

**Heavy Gear Blitz 3rd Edition (v3.1)**, the rulebook supplied for this comparison, is a different animal: inch-measured tabletop miniatures with **silhouette-based line of sight and facing arcs**, contested 2D6 dice-pool rolls resolved by Margin of Success (MOS), a flat **Hull/Structure** damage pool instead of armor wear-down or hit-location tables, a large **weapon/model trait vocabulary** (AP:X, Burst:X, AOE:X, AI, Frag, Guided, …), a full action/reaction economy (Attack, Forward Observation, Hide, EW actions, Orders funded by Command Points), and **Threat-Value-based force construction** with roles, upgrades, and combat groups.

Because the two engines diverge at the geometry layer (hexes + tile costs vs. inches + silhouettes), a literal 1:1 port is not a realistic single project — it would mean rewriting movement, LOS, and rendering from the ground up. The more useful frame, used throughout this report, is: **which of Blitz 3.1's combat-resolution *concepts* could be adopted onto the existing hex engine**, and which are inseparable from the inch/silhouette geometry and should be left alone.

Every "current implementation" claim below is backed by a direct read of the file, not by inference — file:line references are given so they can be re-verified quickly if the code has moved since this was written.

---

## 1. Turn structure / initiative

**Current implementation:** Fixed player-order, I-go-you-go. `HeavyGearManager.EndTurn()` cycles `activePlayer` by `(playerIndex + 1) % NumberOfPlayers`; within a player's turn, units activate individually via UI selection until `Unit.HasMoved && Unit.HasUsedActions` for all of them (`Unit.cs:436-470`, `Player.UpdateLocal` `Player.cs:162-195`). There is no roll-off to determine who goes first each round.

**Blitz 3.1 rule:** Each round opens with an **Initiative Phase** — an opposed roll between force leaders; the winner chooses who becomes the active player. Activation then proceeds by **combat group** (not individual unit pick-and-choose across the whole force) — one player fully activates a combat group, then the other player activates one of theirs, alternating until both sides are out of combat groups (pp. 20-21).

**Gap/assessment:** Two structural differences: (1) no per-round initiative contest — turn order is static rather than contested and swingy; (2) activation grain is per-unit rather than per-combat-group with strict alternation. The per-unit activation the codebase already has is actually a reasonable simplification for a real-time-flavored digital game; the bigger loss is the initiative roll-off, which is a meaningful tactical decision point in the tabletop game (does an opponent's whole force move before or after mine each round) that's simply absent here.

---

## 2. Movement

**Current implementation:** Hex grid, offset ("odd-r"/"even-r") coordinates. Movement points (MP) are spent per hex, with cost depending on `UnitType` (`Walker`, `Ground`, `Hover`, `Infantry`) × `HexType` (`Clear, Rough, Sand, Woodland, Jungle, Swamp, Water`) × elevation delta — this table is duplicated almost verbatim in `Unit.GetTileCost` (`Unit.cs:1120-1193`) and `Map.GetTileCost`. `SpeedType.CombatSpeed`/`TopSpeed` (`Vehicle.ChangeSpeed`, `Vehicle.cs:509-524`) grants more MP at top speed but the attack-roll modifier logic later penalizes it (see §4). A unit cannot cross an elevation delta > 1 ("cliff" check, `Unit.cs:1074`). No real pathfinder exists — `Map.GetMovePath`/`NextHex` (`Map.cs:1629-1990`+) walk a straight-ish line between origin and destination picking between two candidate hexes based on occupancy, rather than doing cost-optimal routing around obstacles.

**Blitz 3.1 rule:** Inches, not hexes. Each model has a Movement Rate (MR) per Move, and may make one Move (Combat Speed), two Moves (Top Speed), or none (Braced). Movement type (Infantry/Walker/Ground/Hover, plus traits like Amphib/Sub/VTOL/Jump Jets) changes how terrain affects a Move; distinct rules exist for walls/climbing, falling, dangerous ground, and mines (pp. 22-24). Speed choice carries symmetric attack/defense dice modifiers (Top Speed: -1D6 attack / +1D6 defense; Braced: +1D6 attack / -1D6 defense) rather than the codebase's asymmetric "-3 if not at full budget" penalty.

**Gap/assessment:** The hex/tile-cost movement model is a reasonable and internally consistent simplification of continuous movement — it is *not* recommended to replace with inch-based measurement, since that would cascade into LOS, rendering, and networking rewrites for comparatively little gameplay benefit. What's more directly portable is the **speed-based attack/defense dice modifier symmetry** (§4) and the **Move-cost duplication bug** between `Unit.GetTileCost` and `Map.GetTileCost`, which is a maintainability issue independent of any edition question.

---

## 3. Line of sight, sensors, and cover

**Current implementation:** LOS is restricted to a 60°-snapped facing cone (`Map.GetLOSArea`/`CheckLOS`, `Map.cs:1277-1571`). `GetObscurement` walks intervening hexes, adding a soft penalty per terrain type (`Jungle: +2`, `Woodland/Swamp: +1`) but treating any occupied or higher-elevation intervening hex as **fully blocking** (`return 1000`). Detection threshold = `ElectronicWarfare skill + Sensors`, floored at 4; sight range is `SensorRange`, or a flat 20 if sensors are destroyed (which perversely *increases* effective sight on some units when their sensors are knocked out). There is no cover-to-hit bonus anywhere — terrain only ever gates LOS itself, never modifies a defense roll once LOS is established.

**Blitz 3.1 rule:** LOS is 360° from any point on a model's silhouette (no facing cone for *sight* — facing only matters for weapon arcs and defense-roll bonuses). Terrain is tiered **Light/Medium/Heavy**, each with independent "blocks direct fire?" and "blocks sensor lock?" behavior (p. 25) — e.g., full Medium cover blocks direct attacks but not sensor locks, enabling indirect-only engagement. Partial or full cover grants **+1D6 to defense rolls** (stacking rule: only once, regardless of source count) rather than blocking the shot outright. Sensor range is a flat 18" baseline modified by traits like Stealth (halves detection range) or Sensors:X.

**Gap/assessment:** This is one of the largest conceptual gaps. The current model conflates "I can't see it" with "it's in cover" — real Blitz separates them so that a defender in a bush is *shootable but harder to hit*, while the current engine just makes them untargetable. Adopting a cover-grants-defense-bonus model (even mapped onto the existing terrain obscurement values, e.g. `Woodland/Swamp` granting a hex-based cover die bonus instead of only adding to the block-or-not obscurement score) would meaningfully improve tactical depth without touching movement or rendering. The facing-limited sight cone is a bigger design choice to leave as-is or change — Blitz's 360° sight is tied to its "arc only matters for firing/defense" model, and reworking sight-cone LOS in a hex engine has non-trivial UI implications (highlighting a 360° visible-hex set is more expensive than a cone).

---

## 4. Attack resolution & dice mechanics

**Current implementation (`Vehicle.AttackVehicle`, `Vehicle.cs:627-836`; `InfantrySquad.AttackVehicle`/`AttackInfantry`, `InfantrySquad.cs:300-644`):** The core die mechanic (`Helpers/DiceRoller.cs`) — roll N dice at a skill's Level, take the highest, +1 per additional die that rolls a 6, +Skill.Modifier, all-1s is a fumble — **is a faithful implementation of Blitz's actual dice mechanic** and does not need to change. Where it diverges is in the modifier stack around that roll:

- Range bands are a flat multiple of a single `weapon.Range` int: Point-blank (0, +1), Short (≤1×, +0), Medium (≤2×, -1), Long (≤4×, -2), Extreme (>4×, -3), with `range <= weapon.Range * 8` as an ad hoc absolute cap. Real weapons don't carry four distinct printed range values — this is a coarse approximation.
- Speed modifiers are asymmetric and MP-dependent: attacker gets +1 if it *didn't* use all its movement budget, -3 if it went Top Speed and used it, 0 otherwise (`Vehicle.cs:692-699`); defender gets a modifier that's a step function of `HexesMoved` (-3 at 0 hexes moved up to +2 at 10+) rather than tied to declared speed choice.
- `weapon.Guided` gives a flat +2 to the attack roll if the target is tagged (`TaggedUnit`), a simplified stand-in for Blitz's Forward-Observer/Guided-weapon bonus stack.
- `Weapon.MinimumRange` and `Weapon.DamageLostPerRangeBand` are declared and settable but **never read** by any attack code — dead fields.

**Blitz 3.1 rule:** Attacker rolls GU skill dice, defender rolls PI skill dice (opposed roll, same "highest die + bonus per additional success" mechanic as the codebase already has); MOS = attacker result − defender result. Modifiers are additive **dice pool** changes (+XD6/-XD6) rather than flat result adjustments in most cases, drawn from fixed tables (pp. 27-28): Top Speed -1D6 attack / +1D6 defense, Braced +1D6/-1D6, suboptimal range -1D6, back-arc targeting +1D6 (+2D6 vs. vehicles), Focus +1D6, Burst:X/Link/Frag as flat weapon-trait bonuses, etc. Each ranged weapon has one printed optimal/max range pair (e.g. `6-18/36`), not four bands.

**Gap/assessment:** The underlying dice primitive is compatible; what's missing is (a) a real per-weapon optimal/max range pair instead of a derived ×1/×2/×4/×8 ladder, and (b) making the speed modifier symmetric and tied to the *declared* speed choice rather than a `HexesMoved`/MP-remaining heuristic, matching Blitz's cleaner Top Speed/Braced dice-pool table. Both are self-contained changes to `Weapon` and the attack methods that wouldn't require touching movement or LOS.

---

## 5. Damage / armor model

**Current implementation:** `totalDamage = (weapon.Damage [+ RoF bonus]) * marginOfSuccess`, compared against a single mutable `Vehicle.Armor` scalar at ×1/×2/×3 thresholds to bucket into `DamageType.None/Light/Heavy/Overkill` (`Vehicle.cs:746-820`). A Light or Heavy hit **permanently degrades** `Armor` by -1/-2 (a wear-down ratchet) and triggers a d6-on-a-5-branch critical table (`Vehicle.ApplySystemsDamage`, `Vehicle.cs:1003-1166`) rolling further sub-tables for Fire Control, Structure, Crew, Movement, and Auxiliary systems damage — home-brewed tables loosely evoking Blitz's called-shot concept but not matching any table in this rulebook. Infantry damage is distributed across a fixed roster of 10 tracked `Soldier` positions (`InfantrySquad.ApplyDamage`, `InfantrySquad.cs:646-779`), a bespoke mechanic with no tabletop equivalent.

**Blitz 3.1 rule:** Every model has a flat **Hull/Structure (H/S)** point pool. Damage = MOS + weapon damage − target's Armor (a *static* value, not degrading); damage applies to Hull first, then Structure. Losing all Hull = **crippled** (a status effect, not a permanent stat loss — see §6); losing Hull *and* Structure = destroyed. A **Marginal Hit** (damage exactly equal to armor) still has a 1D6-on-4+ chance to deal 1 damage. **Overkill** (damage ≥ starting H/S combined) removes the model without leaving a wreck. There are no hit-location/called-shot tables in 3.1 at all — that's a 2nd-edition/Silhouette-era mechanic the current codebase still carries.

**Gap/assessment:** This is the single largest and most consequential divergence, and the rulebook itself confirms the codebase is architecturally pre-3rd-edition here, not just "missing some polish." The wear-down armor model changes unit lethality curves in a fundamentally different way than a fixed H/S pool (a Hunter that's been grazed twice becomes progressively easier to core-hit forever, vs. Blitz's clean two-pool depletion). Recommended direction (not to be implemented in this report): replace `Armor` wear-down + hit-location tables with a static Armor value plus an explicit Hull/Structure pool per unit, and drop the bespoke critical-hit branch tables in favor of the simpler Crippled/Destroyed/Overkill state machine. This is a substantial but well-contained change, isolated to `Vehicle`'s damage-application path.

---

## 6. Status effects

**Current implementation:** No unified status-effect system. The closest analogues are ad hoc booleans/fields scattered across `Vehicle`: `Crew.Stunned` (skips a turn), `sensorsDestroyed`/`communicationsDestroyed`/`fireControlDestroyed` (permanent, from the critical table), and the armor wear-down described above. There's no "Immobilized," "Haywired," or generic crippled state that clears at end of round — degradation in this codebase is permanent unless specifically repaired (no repair action exists in the reviewed files).

**Blitz 3.1 rule:** A small, clean set of round-scoped status tokens — **Crippled** (lost all Hull; -1D6 attack/defense, no Top Speed, until repaired via Patch), **Immobilized** (-1D6 attack/defense, no movement, cleared at cleanup or via Patch), **Haywired** (-1D6 attack/defense/EW, no Top Speed, always cleared at cleanup, cannot be Patched) — each with a clear duration and clearing condition, and explicitly non-stacking with each other (pp. 30).

**Gap/assessment:** The current permanent-degradation model (armor loss, destroyed sensors/comms) has no "cleanup phase" analogue at all — nothing recovers over time except morale (§10) and crew-stun (single turn). Introducing a genuine status-effect layer (even just Crippled/Immobilized as flags with defined clear conditions) would be a moderate-sized but self-contained addition once the Hull/Structure change from §5 is in place, since Crippled is defined in terms of Hull loss.

---

## 7. Facing / defense arcs

**Current implementation:** 6-direction hex facing (60° increments). `Unit.CheckDefenseArc` (`Unit.cs:1207-1252`) buckets an attack's bearing relative to defender facing into Front (±45°, 0 modifier), Flank (±45-135°, -1), Rear (±135-180°, -2), with `Vehicle.ImprovedRearDefense` reducing the rear/flank penalty by 1. Flank is symmetric (no separate left/right).

**Blitz 3.1 rule:** Two standard 180° arcs (front/back) for most models, with back-arc attacks granting a flat **+1D6 attack bonus** (+2D6 specifically against vehicles) rather than a graduated three-tier system; some weapons have Left/Right/Turret-specific firing arcs layered independently on top (pp. 11-12, 27-28).

**Gap/assessment:** The codebase's three-tier front/flank/rear system is actually a *richer* model than Blitz 3.1's binary front/back split (3.1 dropped the flank distinction that existed in earlier editions this codebase seems to still carry). This is a case where the current implementation doesn't need to change to "catch up" — if anything it retains a mechanic 3.1 simplified away. Worth flagging so it isn't mistaken for a bug.

---

## 8. Terrain

**Current implementation:** `HexType` enum (`Clear, Rough, Sand, Woodland, Jungle, Swamp, Water`) affects movement cost (§2) and LOS obscurement (§3) only — no cover-to-defense-roll effect, no buildings, roads, minefields, or smoke as distinct features.

**Blitz 3.1 rule:** Terrain is tiered Light/Medium/Heavy with distinct armor/H/S values (it can be shot and destroyed), differing direct-fire/sensor-blocking behavior per tier, and a defense-roll cover bonus (§3). Separate mechanics exist for buildings (interior LOS/cover rules, falling/vertical movement), area terrain, dangerous ground, and minefields (pp. 14-15, 24-25).

**Gap/assessment:** Consistent with §3 — the biggest actionable gap is cover-as-defense-bonus rather than cover-as-LOS-block. Destructible terrain, buildings, and minefields are larger net-new features rather than "fixes," and are reasonable to treat as separate future scope rather than part of a rules-modernization pass.

---

## 9. Weapon traits

**Current implementation:** `Weapon` (`Weapon.cs`) has a flat set of booleans/ints — `AntiInfantry`, `Frag`, `Guided`, `Haywire`, `Incendiary`, `IndirectFire`, `AreaEffect`, `MinimumRange`, `DamageLostPerRangeBand` — set per-weapon in `Units.cs` but, per the code audit, **only `AntiInfantry` and `Guided` are actually read by any attack-resolution code.** `Frag`, `Haywire`, `Incendiary`, `AreaEffect`, `MinimumRange`, and `DamageLostPerRangeBand` are dead data. `IndirectFire` is set but never actually gates an attack on having a valid spotter (`ObserveUnit`/`TaggedUnit` machinery exists and is wired for the Guided +2 bonus, but not as a legality check for indirect fire itself).

**Blitz 3.1 rule:** An extensive, composable trait vocabulary applied per-weapon (full list read from the rulebook's Traits chapter and Weapon Table appendix): `AP:X` (minimum guaranteed damage), `Burst:X`/`Link` (flat dice bonuses), `AOE:X` (area attacks with secondary-target penalties), `AI` (extra infantry damage + dice bonus), `Frag` (+2D6), `Guided` (bonus with Target Designator), `Spray`/`Blast` (interactions with cover), `Demo:X` (bonus vs. buildings), and dozens more, each with a precise, independently-specified effect.

**Gap/assessment:** This is the area with the most "shipped but not wired" surface area — several fields exist purely as unused data, which reads as a stubbed-out but abandoned trait system. Rather than adding new fields, the recommended direction is to first **wire up what's already declared** (`Frag`, `AreaEffect`/AOE, `IndirectFire`'s spotter requirement) before considering porting additional Blitz traits like `AP:X` or `Burst:X`.

---

## 10. Morale

**Current implementation (`Squad.cs`):** `moraleThreshold` is computed once at squad creation as an average of unit skills — but the code audit found the constructor's loop **and** `GetMoraleThreshold()` both accumulate unit skills into the same field before dividing, which looks like an unintentional double-count (see Bugs section). `MoraleCheck` rolls the squad leader's (or best surviving unit's) skill, minus a persistent `moralePenalty` ratchet and minus units-lost-this-check, against that threshold; failure increments `moralePenalty`, which then taxes *all* subsequent attack/defense/EW rolls for every unit in the squad. `Rally()` lets the leader attempt to shave the penalty by 1, or resets it to 0 outright if the whole squad is currently outside all enemy LOS.

**Blitz 3.1 rule:** Blitz 3.1, as read from this rulebook, has **no squad-level morale/threshold/break-test system at all** — it was present in earlier Heavy Gear editions but 3.1's core rules (Rounds, Phases, Action Points, Attacking, Status Effects, Orders, Airstrikes) contain no morale mechanic. Combat groups simply keep fighting until destroyed or their objectives are scored/lost.

**Gap/assessment:** This is a case where the codebase implements a whole subsystem — with a live bug in it — that has **no counterpart in the rulebook being compared against**. It's not a gap to close; it's a design choice (morale-based suppression) that predates or diverges from 3.1 and would need a deliberate keep/cut decision rather than a "bring up to date" fix. Worth surfacing to the user as its own question rather than bundling it into rules-modernization work.

---

## 11. Crew / pilot skills

**Current implementation:** `Crew` (`Crew.cs:98-127`) has a switch over `Experience` (`Legendary, Elite, Veteran, Qualified, Rookie`) that sets `Piloting`/`Gunnery`/`ElectronicWarfare` `Skill{Level,Modifier}` values — but there is **no `case Experience.Legendary`**, so a Legendary crew silently falls through with all three skills left at their C# default (`Skill(0,0)`), i.e., a broken/zero-skill crew despite Legendary being a valid, used enum value (see Bugs section). `InfantrySquad` uses a flat `int skill` rather than the three-skill `Skill` structure vehicles get — infantry have no separate Piloting/Gunnery/EW differentiation.

**Blitz 3.1 rule:** Every model profile lists three skills — Gunnery (GU), Piloting (PI), Electronic Warfare (EW) — as target numbers (lower is better), used directly as opposed/independent roll thresholds; commanders additionally have a rank-derived Initiative skill (pp. 8-9, 44).

**Gap/assessment:** The three-skill-axis concept already matches Blitz's GU/PI/EW model for vehicles; the two concrete problems are the missing `Legendary` case (a straightforward bug) and infantry's single flattened skill value, which is a modeling simplification rather than a correctness bug, but does diverge from how both this codebase's own vehicles and Blitz profiles represent skills.

---

## 12. Force construction / Threat Value

**Current implementation:** No functional in-game force builder. `Units.cs` hardcodes ~24 vehicle/Gear stat blocks plus 4 infantry templates for two factions (Northern "NLCS", Southern "AST"); `Squads.cs` assembles them into five fixed premade squads per faction (StandardGear, SupportGear, SpecialOpsGear, Strider, Infantry). `ThreatValue` is a base value scaled by a flat per-experience-tier multiplier (÷4 Rookie … ×8 Legendary), not a computed points cost reflecting a unit's actual loadout. `EncounterSetup.cs` explicitly bypasses the (apparently non-functional) army-builder wizard in `LocalScreen.cs` to run a single hardcoded scripted skirmish.

**Blitz 3.1 rule:** A full points-budget system — Threat Value totals negotiated up front, forces built from combat groups with primary/secondary role units (GP/SK/FS/RC/SO/FT), TV-costed upgrades (Command/Standard/Veteran/Duelist tiers), commander ranks with Command Points, and objective selection tied to combat-group roles (pp. 16-45).

**Gap/assessment:** This isn't really a "rules to catch up on" item — it's a whole unbuilt feature (a real force-construction/army-list system), and the current fixed-squad content is more like a set of scripted scenarios than an implementation of Blitz's TV economy. Out of scope for a rules-modernization pass; would be its own project.

---

## 13. AI

**Current implementation (`AIController.cs`):** Minimal — for the active AI unit, find the nearest living enemy; attack if in range and LOS, otherwise move toward it via `Map.GetMoveArea`, minimizing resulting range. No cover-seeking, morale-awareness, focus-fire, multi-unit coordination, retreat behavior, or weapon selection beyond whatever's currently equipped.

**Blitz 3.1 rule:** N/A — the rulebook has no AI; this is purely an `hg-tactics`-side concern, included here only because any of the above changes (cover-as-defense-bonus, Hull/Structure, status effects) will change what "good AI behavior" looks like once implemented, and the AI would need corresponding updates in a follow-up pass, not as part of a pure rules comparison.

---

## Bugs found (independent of the edition gap)

These are correctness issues surfaced during this research that are worth fixing regardless of any decision about rules modernization — they're bugs in the current implementation's *own* internal logic, not deltas against the tabletop rulebook:

1. **`Crew` has no `Legendary` case** (`Crew.cs:98-127`). `Experience.Legendary` is a valid, actively-used enum value (referenced in Threat Value scaling), but the `Crew` constructor's `switch (experience)` only handles `Rookie/Qualified/Veteran/Elite`. A Legendary crew's `piloting`/`gunnery`/`electronicWarfare` fields are left at their C# default `Skill` value, silently producing a crew with zero skill in every stat.
2. **`Squad.GetMoraleThreshold()` likely double-counts skills** (`Squad.cs:98-123`). The constructor already accumulates `moraleThreshold += units[i].Skill` in its own loop (`Squad.cs:98-106`), then immediately calls `GetMoraleThreshold()`, which accumulates the *same* unit skills into the *same* field again (`Squad.cs:109-114`) before dividing by `units.Count + 1`. This looks like it inflates the threshold, though it's worth a second look at intent before assuming it's purely accidental — flagged here as "worth checking," not a certain fix.
3. **Several `Weapon` fields are declared, set on data, and never read**: `Frag`, `Haywire`, `Incendiary`, `AreaEffect`, `MinimumRange`, `DamageLostPerRangeBand` (`Weapon.cs`). They're populated per-weapon in `Units.cs` but no attack-resolution code path consults them — dead state that either needs wiring up or removing.
4. **`Vehicle.LargeSensorProfile`** (`Vehicle.cs:118`, `243-253`) is documented ("subtracted from concealment") and exposed as a settable property but never read anywhere outside its own getter/setter — a dead flaw.
5. **`Weapon.IndirectFire` isn't enforced as a legality check.** The spotter/target-designator machinery (`ObserveUnit`, `TaggedUnit`, `Vehicle.targetDesignator`) is wired for the `Guided` +2 attack bonus, but nothing in `Vehicle.Attack`/`AttackVehicle`/`AttackInfantry` actually requires a valid forward-observation relationship before permitting an attack flagged `IndirectFire` — so indirect weapons appear to fire like direct ones today regardless of LOS/spotting.

---

## Prioritized recommendations

None of these are implemented as part of this report — they're offered as a ranked starting point for a future scoped task.

1. **Fix the two concrete bugs first** (Legendary crew, weapon dead-field audit) — low-risk, no design decisions required, and the `Legendary` gap is an active correctness bug in production data paths.
2. **Cover-as-defense-bonus instead of cover-as-LOS-block** (§3, §8) — highest tactical-depth payoff for the smallest, most contained change; doesn't touch movement, geometry, or rendering.
3. **Replace armor wear-down + hit-location critical tables with a static Armor + Hull/Structure pool** (§5) — the single largest fidelity gap versus 3.1, and a well-bounded change (isolated to `Vehicle`'s damage-application path), but non-trivial: it changes unit lethality curves and needs new UI to show Hull vs. Structure.
4. **Introduce a minimal status-effect layer (Crippled/Immobilized) once #3 is done** (§6) — natural follow-on once Hull/Structure exists, since Crippled is defined by Hull loss.
5. **Wire up the weapon traits already declared as dead data before adding new ones** (§9) — `Frag`, `AreaEffect`/AOE, and the `IndirectFire` spotter requirement are "half-built," not "missing."
6. **Real per-weapon optimal/max range pairs, symmetric speed dice modifiers** (§4) — a self-contained cleanup of the attack-modifier stack.
7. **Decide the morale system's fate explicitly** (§10) — it has no 3.1 counterpart at all, so "modernizing" it isn't well-defined; this needs a keep/cut/redesign decision from the user, not a rules-comparison-driven fix. Independent of that decision, bug #2 above should be resolved either way.

**Not recommended to port**, given the hex-engine architecture: inch/silhouette measurement and 360° LOS (§3), the action/reaction economy with Focus/Evade/Retaliate (would require rebuilding the entire per-unit turn interrupt model), the Electronic Warfare mini-game (Jam/ECM/ECCM/Firewall — a large, mostly self-contained subsystem with no current analogue beyond simple sensor-lock), Orders/Command Points, and full TV-based force construction (§12, a large net-new feature rather than a rules fix). Each of these is a legitimate *future project* rather than part of a "catch the rules up" pass.

---

## Out of scope for this report

No code was changed as part of this task. This document is a comparison and recommendation only; adopting any of the above is a separate, explicitly-scoped follow-up.
