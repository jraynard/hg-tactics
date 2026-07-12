# hg-tactics vs. Heavy Gear 2nd Edition (Silhouette Core) rules comparison

## Introduction

The prior comparison in this repo (`heavy-gear-blitz-3.1-rules-comparison.md`) measured `hg-tactics` against Blitz 3.1 and concluded the codebase's design — hex-grid movement, "highest die + 1 per extra 6" dice mechanic, Perks & Flaws, Threat Value, and hit-location/systems-damage critical tables — looked like it belonged to an earlier edition. This report checks that directly against the source: **Heavy Gear 2nd Edition's "Silhouette Basics" (Chapter 4), "Tactical Rules" (Chapter 7), and "Field Guide" (Chapter 9, Perks/Flaws/Weapons) chapters**, read from `Resources/heavy-gear-dp9-101-rulebook-2ed-pdf-free.pdf`.

**The hypothesis is confirmed, strongly.** This is not a loose resemblance — large parts of `GameLogic` are close-to-verbatim ports of specific 2nd Edition tables: the dice mechanic, the Damage-vs-Armor thresholds, the Systems Damage subtables (Fire Control / Structure branches), the defense-arc modifiers, the target-speed-defense-modifier table, the range-band modifiers, the infantry armor/encumbrance-by-experience table, the infantry ROF-bonus table, and about a third of the named Perks and Flaws all match the book's numbers almost exactly — often down to identical named fields (`LargeSensorProfile`'s doc-comment is a near-quote of the "Large Sensor Profile" Flaw's rules text). Where the prior Blitz report described mechanics as "ad hoc" or "home-brewed," this reading shows most of them are neither — they're accurate (if sometimes incomplete) ports of specific 2nd Edition rules.

What the codebase is missing relative to 2nd Edition is not "the rules were misunderstood," but rather: (1) whole optional subsystems were never ported (Initiative Phase, Command Points, ECM/ECCM, physical/melee attacks, Evasive Maneuvers, Walking/Saturation Fire, Ejection), and (2) a long tail of weapon "Special Characteristics" (Frag, Guided, Haywire, Incendiary, Minimum Range, Minus-Damage-per-Range-Band) were scaffolded as data fields on `Weapon` but never wired into resolution code — these are the same fields the Blitz report flagged as "dead," now confirmed to be intentional, named, sourced mechanics that were left half-finished rather than invented.

All page references below are to `Resources/heavy-gear-dp9-101-rulebook-2ed-pdf-free.pdf` (OCR'd locally for this comparison — the file is an unauthorized scan despite its filename, as flagged in the prior session; used here only for private analysis, not redistributed).

---

## 1. Dice mechanic & Action Tests (Chapter 4, "Silhouette Basics")

**2nd Edition rule (p.54-57):** Roll N dice (N = Skill level); take the highest single die as the result. Each additional die that rolls a 6 adds +1. If every die rolled is a 1, it's a **Fumble** — result is forced to 0, and no modifier can change that. An **Action Test** compares the (modified) roll to a fixed Threshold; the **Margin of Success/Failure** is the difference. An **Opposed Action Test** has both sides roll and compares totals; the higher wins, and **ties favor the defender/resisting side**. Skill Level table: 0 Untrained, 1 Rookie, 2 Qualified, 3 Veteran, 4 Elite, **5+ Legendary** (Legendary is explicitly open-ended — 5, 6, 7, 8… are all "Legendary," just higher).

**Current implementation:** `Helpers/DiceRoller.cs`'s `Dice.Roll` — highest die + 1 per extra 6, all-1s fumble to 0 — is a faithful port of this exact mechanic. Combat resolution throughout `Vehicle.cs`/`InfantrySquad.cs` requires `marginOfSuccess > 0` to hit (a draw, MoS = 0, is a miss), which correctly encodes "ties favor the defender."

**Assessment: faithful port, with one real bug.** `Crew.cs`'s constructor switches on `Experience` (`Rookie/Qualified/Veteran/Elite`) but has **no `case Experience.Legendary`**, even though `Experience.Legendary` is a defined, actively-used enum value (referenced in Threat Value scaling elsewhere). Per the book, Legendary isn't a separate mechanic — it's just "Skill level 5 or higher" — so the fix is mechanical (extend the existing pattern to level 5+), not a design question. This confirms the bug flagged in the Blitz report is a real omission relative to the codebase's own source material, not just a missing enum case in the abstract.

---

## 2. Initiative, Command Points & the Combat Round (7.3)

**2nd Edition rule (p.138-140):** Each round has four steps: **Declaration** (declare extra actions/evasive maneuvers), **Initiative** (opposed Leadership Skill test between commanders — or Piloting if it's a 1v1 duel; winner gets Initiative Command Points equal to their MoS; side with fewer combat groups decides who plays first), **Activation** (combat groups alternate, one fully activating at a time — an enemy may react to the *moving* unit with an attack mid-move, and the mover's *full* declared movement counts for defense purposes even if the attack lands partway through), **Miscellaneous Events**. **Command Points** (both Tactical, permanent, and Initiative, refreshed each round) can buy a +2 defense-roll bonus, activate a unit out of sequence, or turn a unit up to 180° for free.

**Current implementation:** None of this exists. `HeavyGearManager.EndTurn()` cycles active player by fixed index; there's no Leadership skill roll, no Command Points, no Declaration step, and no "moving unit can be shot mid-move by anyone" reaction rule — the closest analogue is that attacks are just declared/resolved per-unit during a player's full turn.

**Assessment: a real, complete gap**, not a simplification of an existing mechanic — the whole Initiative/Command Point layer is simply absent. This is consistent with the Blitz report's finding that turn order is static rather than contested; the 2nd Edition source shows this was *always* a rolled, swingy decision in the game's own lineage, not something unique to Blitz 3.1.

---

## 3. Number of Actions (7.4)

**2nd Edition rule (p.140):** All vehicles get 1 free action. Additional actions require doubling crew thresholds (2 crew → 2nd action, 4 crew → 3rd, 8 → 4th, 16 → 5th...). A unit *can* perform more actions than its free allotment by taking a **cumulative -1 penalty per extra action** on all of that round's action rolls.

**Current implementation:** `Vehicle.Update()`: `if (ActionsUsed >= crew.Count) HasUsedActions = true;` — a linear crew-count threshold, not the book's doubling progression, and there's no "pay a die penalty for extra actions beyond budget" option — the codebase just hard-caps at the budget.

**Assessment: simplified.** The linear crew→actions mapping is easier to reason about than the book's doubling table but is a real deviation (a 4-crew vehicle gets 4 actions in-code vs. 3 actions by the book's table), and the "extra actions at a growing penalty" option isn't offered at all.

---

## 4. Movement & Terrain (7.5)

**2nd Edition rule (p.140-144):** Combat Speed / Top Speed (2x Combat Speed) exactly as implemented. **Key precision the book has that the codebase collapses**: the attacker's own-movement modifier is a 4-tier table — **Stationary +2, Half Combat Speed or less +1, Combat Speed +0, Top Speed -3** — not a binary "didn't move vs. moved" split. Terrain costs (Clear/Rough/Sand/Woodland/Jungle/Swamp/Water/Snow/Ice, by Walker/Ground/Hover movement type, plus elevation deltas) are given in a precise table. Turning: a single hex-facing (60°) is free; 120°+ costs 1 MP; turning 180°+ at Top Speed requires a Piloting roll (Threshold 3 + terrain cost) or the vehicle skids/crashes. **Stacking**: each hex holds 30 Size points of units.

**Current implementation:** `Unit.GetTileCost`/`Map.GetTileCost` implement a terrain-cost table by `UnitType` that maps closely to the book's Walker/Ground/Hover columns (`Clear:1, Rough/Sand:2, Woodland:1(W)/2(G), Jungle:2(W)/3(G), Swamp:3(W)/4(G)` etc. — precise per-type match, though Snow/Ice/Deep-Water aren't modeled). `Vehicle.AttackVehicle`'s `attackerSpeedModifier` only distinguishes **"didn't use MP" (+1) / "used some Combat Speed MP" (0) / "Top Speed" (-3)** — it collapses the book's Stationary (+2) and Half-Combat-Speed-or-less (+1) tiers into a single "+1 if MP remaining equals full budget" check, which both under-rewards a genuinely stationary unit (book: +2, code: +1) and never grants the +1 for "moved a little" (book grants +1 up to *half* Combat Speed; code only grants it at *zero* movement). No turning-skid/crash mechanic, no stacking limit exists in the codebase at all.

**Assessment: a precise partial port with one quantifiable bug** (the attacker speed-modifier table is missing a tier) **and two omitted subsystems** (turning risk, stacking).

---

## 5. Line of Sight, Obscurement, Detection, Active Sensors, ECM/ECCM, Stealth (7.6)

**2nd Edition rule (p.144-147):** LOS is blocked if the target is out of sensor range, if intervening terrain is higher than both units, if either unit is in an elevation "dead zone," or if **Concealment** (sum of Obscurement from intervening terrain + the defender's own hex) exceeds the attacker's **Detection rating**. Detection = `max(Base Detection, Sensor rating + EW Skill)`, where Base Detection is **4 by day, 2 by night**. Obscurement table: Swamp 1, Woodlands 1, Jungle 2, Water 2 (4 if Deep, only in the defender's own hex, only for non-Hover/Naval/Amphibious). **Active Sensor sweeps** can punch through blocked LOS: EW Skill roll + Sensor rating vs. a Threshold of (target's Concealment − 1 per hex the target moved − 1 per weapon the target fired + any Stealth rating); doubling sensor range costs an action and gives -1 to the roll but +2 detectability. **ECM/ECCM** are full opposed subsystems (Threshold = EW Skill + rating, rolled at the Initiative phase, affecting all sensor/comm rolls for the round).

**Current implementation:** `Map.GetObscurement`/`GetLOSArea`/`CheckLOS` implement a facing-cone LOS with a hex-walk obscurement accumulator (`Jungle:+2, Woodland/Swamp:+1` — matches the book's table for those three terrain types exactly) and `detection = EW + Sensors`, floored at 4 — matching the book's day-time Base Detection floor precisely, but **with no night value modeled at all** (no day/night cycle exists in the game). `Vehicle.AcquireUnit` implements a real analogue of Active Sensor sweeps: EW roll + Sensors vs. a threshold reduced by `target.HexesMoved` and by 1 per weapon the target fired — this is a faithful, if simplified (no explicit Stealth-rating addition, no range-doubling cost/detectability tradeoff), port of the exact mechanic on p.145-146. **ECM/ECCM are entirely unimplemented** — no jamming, no Threshold rolls, no Initiative-phase-gated effects exist anywhere in `GameLogic`.

**Assessment:** LOS/Obscurement/Active-Sensor-lock are a genuinely close, largely-faithful port (this is one of the more complete subsystems relative to source). ECM/ECCM and day/night are complete gaps, and the facing-cone restriction on LOS (2nd Edition's LOS is 360°, restricted only by terrain/range/detection, *not* by facing — facing only matters for weapon firing arcs) is a **codebase-specific addition, not something 2nd Edition does**, worth flagging since it changes tactical positioning meaningfully.

---

## 6. Attack Resolution: Modifiers (7.6.6-7.7.2)

**2nd Edition rule (p.146-149):** Attacker rolls Gunnery, defender rolls Piloting (or Infantry Skill); attacker's total beats defender's total to hit, draws miss. **Firing arcs**: Forward/Right/Left/Rear (each 180°), Fixed-Forward (120°), Turreted (360°) — a *weapon* property, separate from a *sensor's* 360° detection. **Range bands** (p.147-148): Point Blank (same hex, no modifier given as a number on this page — see below), Short (0 mod), Medium (2× Base Range, -1), Long (4×, -2), Extreme (8×, -3). **Defense Arc Modifiers** (p.149): Front 0, **Rear Flank -1**, Rear -2. **Target Speed (defender) Modifiers**, keyed to hexes moved last: 0 hexes → -3, 1-2 → -2, 3-4 → -1, 5-6 → 0, 7-9 → +1, 10-19 → +2, 20-99 → +3, 100+ → +4.

**Current implementation:** `Vehicle.AttackVehicle`'s range-band logic (`range==0:+1[point-blank], ≤Range:0, ≤2×:-1, ≤4×:-2, >4×:-3`, capped at 8× as absolute max range) matches the book's Short/Medium/Long/Extreme thresholds and modifiers **exactly**, including the 8×-Base-Range absolute cap. `Unit.CheckDefenseArc`'s three-way Front(0)/Flank(-1)/Rear(-2) split matches the book's **Front/Rear-Flank/Rear** table **exactly** — this is not a codebase invention, and not a simplification relative to Blitz 3.1 either (Blitz's own front/back-only split is actually what changed from this older, more granular table). `Vehicle.AttackVehicle`'s `defenderSpeedModifer` step function (`HexesMoved: 0→-3(via the else branch), 1→-2, 3→-1, 5→0, 7→+1, 10→+2`) matches the book's Target Speed Modifier bucket boundaries (0, 1-2, 3-4, 5-6, 7-9, 10-19) with **the exact same breakpoints**, just without the 20-99/100+ tiers (reasonable, since hex maps rarely see 20+ hex moves in one turn). Weapon firing arcs (F/Rt/L/Rr/FF/T) are **not implemented** — the codebase has no per-weapon arc restriction at all, only the sensor-cone LOS restriction noted above.

**Assessment: this is the most faithfully-ported subsystem in the codebase.** Three separate numeric tables (range bands, defense arc, target speed) match the source almost to the value. The only real gaps are the missing per-weapon firing-arc system and the extreme high-speed tiers, both low-impact.

---

## 7. Physical Attacks, Evasive Maneuvers, Called Shots, Indirect Fire, Burst/Walking/Saturation Fire, Area Effect (7.7.3-7.7.8)

**2nd Edition rule (p.150-155):**
- **Ramming/Punching/Kicking/Stomping/Throwing/Melee** — an entire physical-combat subsystem: ramming damages *both* vehicles based on relative impact speed; punches use the arm's rating as Damage Multiplier; kicks use vehicle Size (doubled if the vehicle can "put its full weight" on the target); melee weapons use Gunnery+Fire Control.
- **Evasive Maneuvers**: declared at the start of the round only, +3 to all defense rolls for the round, but forbids attacking or any other action.
- **Called Shots**: -1 to attack, but increases odds of hitting the specific chosen system on the Systems Damage Table (roll 3 or the specific number to hit it, vs. only the specific number normally); tiny targets need MoS ≥ 3.
- **Indirect Fire**: a forward observer with valid LOS spends an action to relay coordinates; the firer uses the *observer's* Obscurement instead of its own; if the attack roll fails, the shot **scatters** by a number of hexes equal to the Margin of Failure.
- **Burst Fire**: ROF bonus adds to Damage Multiplier vs. vehicles/hard targets, but adds to Margin of Success instead vs. infantry/soft targets; 10 rounds of ammo per ROF point used for normal weapons, but the missile/rocket count for launchers **doubles per ROF point** (ROF+1→2 missiles, +2→4, +3→8...).
- **Walking Fire** (spread a burst across up to ROF+1 targets, losing 1 ROF per extra target) and **Saturation Fire** (pre-emptively lock a hex, auto-attacking anything that enters it that round) are both distinct optional attack modes.
- **Area Effect (AE:X)** weapons: one attack roll, every unit in the radius defends separately, and even a fully-defended hit (MoS 0) still deals **half the weapon's Damage Multiplier** as unavoidable concussion damage.

**Current implementation:** None of Ramming/Punching/Kicking/Throwing/Melee-weapon attacks exist in `Vehicle.cs`. There is no Evasive Maneuver action. Called Shots don't exist as a player choice — `Vehicle.ApplySystemsDamage` always rolls a random `1d5` for which system is hit (see §8), with no -1-for-more-control option. Burst fire's **vs.-vehicle** half (`effectiveDamage += weapon.RateOfFire`, i.e. added to damage/DM) is implemented correctly in `Vehicle.AttackVehicle`; the **ammo cost formula for normal weapons** (`weapon.CurrentAmmo -= weapon.RateOfFire * 10`) matches the book's "10 rounds per ROF point" exactly — but the **missile/rocket ammo formula** (`weapon.CurrentAmmo -= weapon.RateOfFire * 2`) is a flat linear reduction, not the book's doubling-per-point (`2^ROF`) progression — a genuine, quantifiable bug once compared to source. Walking Fire and Saturation Fire are entirely absent. Indirect fire's spotter mechanic (`ObserveUnit`/`TaggedUnit`) exists but — as the Blitz report already found — is never actually required by `IndirectFire`-flagged weapons, and there's no scatter-on-miss. `Weapon.AreaEffect` is declared but never read by any resolution code, so none of AE's radius/secondary-target/concussion-minimum-damage rules are implemented.

**Assessment:** This is the largest cluster of complete, sourced gaps: an entire physical-combat subsystem, Evasive Maneuvers, true Called Shots, Walking/Saturation Fire, and Area Effect weapons are all real 2nd Edition mechanics with no code counterpart. The missile-ammo-formula bug is a small but precise, newly-identified correctness issue (previously just described as "the *rocket/missile* ammo math looks different" isn't something the Blitz report flagged — this is new).

---

## 8. Damage: Damage vs. Armor, Systems Damage, Damage to Armor/Arms, Ejection (7.8)

**2nd Edition rule (p.155-158):** `Total Damage = MoS × weapon's Damage Multiplier`, compared to Base Armor: **< Armor: no effect. ≥1× and <2×: Light Damage (-1 permanent Armor, roll Systems Damage Table "Light" column). ≥2× and <3×: Heavy Damage (-2 permanent Armor, roll "Heavy" column). ≥3×: Overkill (vehicle destroyed).** The **Systems Damage Table** (1d6, +1 on the roll if it was a Heavy hit) has 5 named branches — **1 Fire Control, 2 Structure, 3 Crew, 4 Movement, 5 Auxiliary Systems** — plus a "6: roll twice" result. Fire Control's own sub-table: 1(-1 to one weapon), 2(-2 to one weapon), 3(-1 to all weapons), 4(single weapon destroyed), 5(Fire Control destroyed, -5 to attacks), 6(roll twice), 7(Ammo/Fuel Hit sub-roll), 8(tank ruptured — no move/fire), 9(chain-reaction explosion, vehicle destroyed + crew killed). Structure's sub-table: 1(-1 MP), 2(half remaining MP), 3(-1 Maneuver), 4(-2 Maneuver), 5(Power Transfer Failure — no movement), 6(catastrophic crew-compartment failure, **75% casualties, min 1**), 7(complete structural failure — destroyed, crew survives). Crew's top-level result: Light → stunned (-1 action); Heavy → **10% casualties, minimum 1**. On Overkill, crew get an ejection roll (1-2 die, 3+ escapes; better odds with an ejection-system Perk).

**Current implementation:** `Vehicle.AttackVehicle`'s damage bucketing (`≥3×Armor: Overkill, ≥2×: Heavy(-2 Armor), ≥Armor: Light(-1 Armor)`) is an **exact** match to the Damage-vs-Armor table, including the exact permanent Armor degradation amounts. `Vehicle.ApplySystemsDamage`'s `Dice.Roll(1,5)` branch selection matches the book's 5 named branches in the same order (Fire Control/Structure/Crew/Movement/Auxiliary) — but rolls only 1-5, **omitting the book's "6: roll twice" result** rather than a 1d6. `ApplyFireControlDamage` (1d6, +1 if Heavy) matches results 1-5 exactly (-1 weapon / -2 weapon / -1 all weapons / weapon destroyed / FC destroyed) but its cases 6-7 (fuel-tank-rupture, then explosion) **skip the book's result 6 ("roll twice") and result 7 (a distinct "Ammo/Fuel Hit" sub-roll)** — the codebase effectively renumbers the book's results 8 and 9 down to 6 and 7. `ApplyStructureDamage` matches results 1-5 exactly (-1 MP / half MP / -1 Maneuver / -2 Maneuver / Power Transfer Failure) and its case 6 ("crew compartment failure", flat `crew.Count -= 1`) is a simplification of the book's "**75% casualties, minimum 1**" (correct for 1-crew vehicles, but under-punishing for larger crews); case 7 ("complete structural failure", `Destroy()`) matches. The top-level Crew branch's Heavy result (`crew.Count -= 1`) similarly simplifies the book's "10% casualties, min 1" to a flat -1. **Ejection on Overkill doesn't exist** — `Vehicle.Destroy()` has no crew-survival roll at all.

**Assessment:** Damage-vs-Armor and both Systems Damage subtables are faithful, high-fidelity ports — this whole subsystem is clearly a deliberate, careful port of a specific rulebook table, not a home-brew, confirming and sharpening the Blitz report's (incorrect) characterization of it as "loosely evoking... but not matching any table in this rulebook." It matches this rulebook closely. The real, specific gaps are: the "roll twice"/"Ammo-Fuel Hit" sub-results are collapsed rather than modeled, casualty percentages are flattened to -1 regardless of crew size, and Ejection is entirely unimplemented.

---

## 9. Infantry Rules (7.9)

**2nd Edition rule (p.158-162):** Five quality tiers (Rookie/Qualified/Veteran/Elite/Legendary) set Stamina and a single generic Skill. Body armor: **Light Flak = 2 armor, 0 encumbrance; Heavy Flak = 4 armor, +1 encumbrance (0 for Veteran+); Turtleshell = 6 armor, +2 encumbrance (+1 for Veteran, 0 for Elite+)**. Movement: 2 MP/round, Walker terrain costs, capped at 2 MP/hex, always Combat Speed (no Top Speed). Detection 4 day / 2 night. One action per squad; **Infantry ROF bonus by trooper count: 1 trooper → +0, 2+ → +1, 4+ → +2, 8+ → +3**. Non-infantry attackers suffer a flat **-2** to hit infantry unless the weapon has the Anti-Infantry trait. Damage is tracked per-trooper via a **Hit Location roll** that determines a starting trooper and cascades up or down the roster, wrapping at the ends.

**Current implementation:** `InfantrySquad`'s constructor sets `damageResistance` bonuses of **+2/+4/+6** for Light/Heavy/Turtleshell exactly matching the book's armor values, and its encumbrance-by-experience table (`Rookie/Qualified: 0/1/2`, `Veteran: 0/0/1`, `Elite: 0/0/0`) matches the book's encumbrance-reduction-by-experience progression **exactly**, including the Veteran/Elite thresholds. `InfantrySquad.StartTurn()` sets `MP = 2`, and `Unit.GetTileCost` caps infantry tile cost at 2 — both exact matches. `rofBonus` (`≥8:+3, ≥4:+2, ≥2:+1`) matches the book's Infantry ROF Bonus table exactly. `Vehicle.AttackInfantry`'s `if (!weapon.AntiInfantry) attackerResult -= 2;` matches the flat -2 anti-infantry penalty exactly. `InfantrySquad.ApplyDamage`'s d6-roll-picks-a-starting-position-then-cascades-with-wraparound logic is a genuine (if not necessarily numerically identical) implementation of the book's Hit Location mechanic. Detection is floored at 4 with no night value, same gap as vehicles (§5).

**Assessment: one of the most faithful subsystems in the codebase** — nearly every specific number (armor values, encumbrance-by-experience, ROF-bonus-by-count, anti-infantry penalty, movement cap) matches the source precisely. This directly overturns the Blitz report's characterization of the per-soldier damage tracking as "a bespoke mechanic without a clear tabletop equivalent" — it has a clear equivalent; it's just not in Blitz 3.1, it's in 2nd Edition.

---

## 10. Threat Value (7.9.6, 7.10)

**2nd Edition rule (p.162-163):** Standard-crew TV multipliers: **Rookie ×0.25, Qualified ×1, Veteran ×2.25, Elite ×4** (this is `(skill_level / 2)²`). Infantry uses the same formula extended to Legendary tiers: skill 5→×6.25, 6→×9, 7→×12.25, 8→×16.

**Current implementation:** Per the prior session's code audit, `ThreatValue` scaling uses coarser multipliers (reported as roughly ÷4 Rookie, ×2 Veteran, ×4 Elite, ×8 Legendary) rather than the book's exact `(level/2)²` progression — Veteran should be ×2.25 not ×2, and a "Legendary" TV multiplier of ×8 doesn't correspond to any single skill level in the book's table (closest are ×6.25 at skill 5 or ×9 at skill 6). This specific claim about the exact multiplier constants should be re-verified directly against `Units.cs` before treating it as gospel, since it's carried over from a prior audit rather than freshly re-read in this session — but the qualitative point (the codebase's TV scaling is an approximation of this exact formula, not an arbitrary home-brew) holds regardless of the precise constants.

**Assessment: approximated, not faithfully ported** — unlike almost every other numeric table in this report, Threat Value's scaling doesn't reproduce the book's formula precisely.

---

## 11. Perks (Chapter 9, 9.7.1)

The book lists roughly 40 named Perks. `Vehicle.cs`'s "Vehicle Perks" region implements exactly seven, and for six of them the mapping is a precise, one-to-one, often near-identical-effect port:

| Codebase field | 2E Perk (p.199-204) | Match |
|---|---|---|
| `BackupSensors` | Backup Sensors | Exact — ignores first sensor Auxiliary-System hit |
| `BackupComms` | Backup Communications System | Exact — ignores first comms Auxiliary-System hit |
| `ReinforcedCrewCompartment` | Reinforced Crew Compartment | Exact — ignores first Crew hit |
| `ImprovedOffRoad` | Improved Off-Road Ability | Exact — "-1 MP for terrain costing >1 MP" |
| `ImprovedRearDefense` | Improved Rear Defense | Exact — "rear flank has no penalty, rear is -1" (codebase's `if (defenseArcModifier < 0) defenseArcModifier++` reproduces this precisely) |
| `AmmoFuelContainmentSystem` | Ammo/Fuel Containment System | **Diverges** — the book's Perk *completely absorbs* the first Ammo/Fuel Hit result (then is destroyed); the codebase instead gives a flat `-2` to the sub-roll (`if (ammoFuelContainmentSystem && result > 5) result -= 2;`), a materially weaker and differently-shaped effect than "no damage the first time" |
| `ReinforcedFrontArmor` | Reinforced Armor | **Partial** — the book's Perk can be applied to any of four arcs (front, rear, left-rear-flank, right-rear-flank); the codebase only implements the front-arc case |

`LargeSensorProfile` (a *Flaw*, not a Perk — see below) is present as a field with a doc-comment ("subtracted from concealment") that is nearly a direct quote of the book's Flaw text, but per the prior code audit it's never actually read by any LOS/detection code — a scaffolded-but-unwired field, exactly like the dead `Weapon` fields in §12.

**Perks with no codebase counterpart at all**, several of which interact with mechanics already missing (§7, §8): Advanced Controls (+1 action), Artificial Intelligence (crew-less operation), Ejection System, ECM, ECCM, Emergency Medical (ignore first Crew Stun), Fire Resistant, Haywire Resistant, Heat-Resistant Armor, Reinforced Chassis (ignore first Structure hit), Reinforced Location Armor, Rugged Movement Systems (ignore first Movement hit), Shielded Weapons (ignore first Fire-Control weapon-damage result), Sniper Systems (+1 at Long/Extreme range), Stealth, Target Designator (as its own attack action, not just a flat bonus), Weapon Link, plus a long tail of pure-roleplaying Perks (Cargo Bay, Life Support, Passenger Accommodations, etc.) that have no tactical-game relevance and can reasonably stay unported.

---

## 12. Flaws (Chapter 9, 9.7.2) & Weapon Special Characteristics (9.8.2)

**Flaws:** the book lists roughly 15. The codebase implements two:

| Codebase field | 2E Flaw (p.205-207) | Match |
|---|---|---|
| `WeakRearFacing` | Weak Facing | Partial — book's Flaw can be assigned to *any* facing (halves effective Base Armor when hit there); codebase hardcodes it to the rear arc only |
| `LargeSensorProfile` | Large Sensor Profile | Field exists, doc-comment matches the rule almost verbatim, but never consulted by any code (dead) |

Unported Flaws with no counterpart: Defective Active Sensors, Defective Fire Control, Exposed Auxiliary/Fire-Control/Crew/Movement Systems (each shifts a Systems Damage result one stage worse), Extreme Overheating, Fragile Chassis, Hazardous Ammo/Fuel Storage, Highly Flammable, Poor Off-Road Ability, Random Shutdown, Sensor Dependent, Unstable, Vulnerable to Haywire Effects (3 damage rolls instead of 2).

**Weapon Special Characteristics (p.208-209):** every one of the "dead" `Weapon` fields flagged in the Blitz report turns out to be a **named, specifically-defined 2nd Edition weapon trait** that was evidently scaffolded into the data model and then never wired into resolution code:

| `Weapon` field | 2E trait | Rule (unimplemented in code) |
|---|---|---|
| `Frag` | Fragmentation | +1 to attack, **halves** Damage Multiplier, +2 effective ROF — a three-part tradeoff, not a flat bonus |
| `Haywire` | Haywire | On a Light/Heavy hit, roll **twice** on the Systems Damage Table instead of once |
| `Incendiary` | Incendiary | Deals **no normal damage** at all — instead sets a Fire effect with Intensity = DM + MoS; "slow-burn" variants persist for MoS rounds |
| `AreaEffect` | Area Effect (AE:X) | Radius-X blast; every unit inside defends separately; even a fully-defended hit still takes half the weapon's DM as concussion damage |
| `MinimumRange` | Minimum Range | Weapon literally cannot fire at targets closer than this |
| `DamageLostPerRangeBand` | Minus Damage per Range Band | DM drops by this amount for every range band past Short (lasers/particle weapons losing power over distance) |
| `Guided` | Guided | Implemented as a flat `+2` when a `TaggedUnit` match exists — a reasonable partial port, but the book's version also grants **all Indirect Fire benefits automatically** and doesn't require a forward observer at all once a target is TD-painted, which the codebase's version doesn't reproduce |
| `IndirectFire` | Indirect Fire | Flag exists; per the Blitz report, never actually gated behind a valid spotter relationship |
| `AntiInfantry` | Anti-Infantry | **Correctly implemented** — the one trait in this list that's actually wired up |

---

## Updated bugs list (supersedes/extends the prior report's list)

The prior report's five bugs still stand. Reading the 2nd Edition source sharpens two of them and adds two new, precisely-sourced ones:

1. **`Crew` has no `Legendary` case** (`Crew.cs`) — confirmed as a real omission: the book defines Legendary as simply "Skill 5+," so this is a mechanical gap in an otherwise-complete pattern, not an ambiguous design question.
2. **`Squad.GetMoraleThreshold()` likely double-counts skills** — unchanged; note that **2nd Edition has no squad morale/threshold system either** (like Blitz 3.1), so this remains a codebase-original subsystem with a codebase-original bug, not a mis-ported rule.
3. **Dead `Weapon` fields are not arbitrary** — now confirmed each corresponds to a specific, named, precisely-defined 2E "Special Characteristic" (§12 table). Worth treating as "half-finished feature work," not cruft to delete.
4. **`Vehicle.LargeSensorProfile` is a dead field** — confirmed to be a near-verbatim port of the 2E "Large Sensor Profile" Flaw's rule text into a doc-comment, but the mechanical effect (subtract from Concealment vs. sensors) was never wired into `Map.GetObscurement`/`CheckLOS`.
5. **`Weapon.IndirectFire` isn't enforced as a legality check** — unchanged from the prior report.
6. **New: rocket/missile ammo consumption uses the wrong formula.** The book specifies missile/rocket ROF ammo cost **doubles per ROF point** (`2^ROF`: +1→2 missiles, +2→4, +3→8...); the codebase's `weapon.CurrentAmmo -= weapon.RateOfFire * 2` is linear, not exponential, meaning multi-point ROF missile attacks are systematically under-costed in ammo relative to the source rule.
7. **New: Heavy-damage crew/structure casualty results are flattened to a fixed "-1 crew" instead of the book's percentage-of-crew formulas** (10% min 1 for the top-level Crew branch, 75% min 1 for the Structure subtable's catastrophic result) — correct only for single-crew vehicles; increasingly wrong as crew size grows.

---

## What this changes about the Blitz 3.1 report's framing

Several things the Blitz report called "home-brewed," "ad hoc," or lacking a "clear tabletop equivalent" are now shown to be accurate (if incomplete) ports of specific 2nd Edition rules that simply don't exist in Blitz 3.1 because Blitz 3.1 redesigned those subsystems from scratch:

- The armor-wear-down + Light/Heavy/Overkill/Systems-Damage-Table combat model (Blitz report §5) — **not home-brew; a precise port of 2E's Damage-vs-Armor and Systems Damage tables.**
- The per-soldier infantry damage tracking (Blitz report §4) — **not bespoke; a real port of 2E's Infantry Hit Location mechanic**, and the armor/encumbrance/ROF-bonus numbers back it up as deliberate, not improvised.
- The flat range-band ladder and defense-arc three-tier system (Blitz report §4, §7) — **both are exact 2E tables**, not approximations invented for this codebase. Notably, Blitz 3.1 itself *simplified away* the Rear-Flank/Rear split down to a single back arc — so on this specific point, the codebase is closer to "correct 2E" than "behind Blitz."
- The morale system (Blitz report §10) remains the one clear codebase-original subsystem with no rulebook source in *either* edition — that finding is unchanged and the double-counting bug in it should be treated as a pure implementation bug, not a mis-port.

## Out of scope for this report

No code was changed. This is a comparison and bug-identification exercise only; deciding what to fix, port, or intentionally leave as a codebase-original design choice (e.g., the morale system, the facing-cone LOS restriction) is a separate follow-up task.
