# Vehicle system — design (one page)

**Status:** design, with the systems half of it built (`VehicleState.cs`, `VehicleEnter.cs`). The car itself is the CI agent's. Owner: gameplay (systems). The CI agent owns the car itself — mesh, paint, reflection, damage visuals, driver pose, horn, crash. This document covers the systems on top.

**Where it sits now.** He changed this: the car is open from the first day, not Day 69. The three states and the rarity stay exactly as designed, but nothing is gated behind sixty-eight days of parts and knowledge. The GDD's own vehicle days become the days the player is *taught* and *equipped*, not the days the system unlocks:

| Day | GDD beat | What it establishes |
|---|---|---|
| 62 | Fuel station: siphoning lesson, jerrycans | fuel is searched for, not refilled |
| 63 | Gus's garage: trades fuel for work | repair is a service and a currency |
| 65 | Car dealership run: tires | tyres are parts you go and get |
| 69 (S20) | Gus finishes the truck | first drivable car |
| 70 | First drive: **engine noise 55 m**, roadblock | driving is loud, and loud is the enemy |
| 71 | Fuel run along Route 9, wrecked tanker | fuel runs are their own day type |

So Day 1 has a car in it. Days 62 to 71 are where the player learns to keep one.

## The first car the player can get

A damaged estate car, parked half on the kerb forty metres from where Adam wakes, at the near end of the street. Grey, one door ajar, boot shut, and the windscreen intact - it looks like someone got out of it in a hurry, which is the story of the street.

It is missing three things, and each one is a lesson:

| Missing | Where the player finds it | Teaches |
|---|---|---|
| battery | the wreck 25 m away, boot open | cars are stripped from cars |
| front-left tyre | the second wreck across the street | parts are specific, not generic |
| fuel (it has about 4 litres) | a jerrycan in the house he can enter, or siphon the wreck | fuel is searched for |

None of the three is behind a door or a skill. A player who understands the street can drive it inside ten minutes, and a player who does not will hear it from the Resident, who mentions the estate and the garage on the corner.

## Three states of a car

| State | Share of spawns | What it gives |
|---|---|---|
| **Wreck** | ~75% | a parts donor: tyres, battery, radiator, boot loot. Never drives again |
| **Damaged** | ~22% | drives after repair; usually missing 1–3 parts and low fuel |
| **Intact** | ~3%, hard-capped at one per region | drives once you can open it. Usually locked in a garage or a shed |

An intact car is behind a door, not on the street. Breaking the door costs 30 s and makes noise at 30 m, so taking the rare car is itself an encounter. That is the "locked in a garage, you break the door and take it" beat, expressed in the game's own currency.

## Condition: six parts, one number each

Every car carries condition 0–100 per part: **engine, battery, radiator, brakes, fuel tank, and tyres**. Tyres are one part with four sub-conditions behind it, so the repair screen is six lines and not nine - the player reads "tyres 32%, front left worst" rather than a wheel-by-wheel grid. Wear per kilometre: tyres 0.35, brakes 0.20, engine 0.08, radiator 0.05, tank 0.02. Warn at 40, fail at 15.

| Failed part | What the player feels |
|---|---|
| tyre | pulls to one side, top speed 20 km/h, noise +10 m |
| brakes | stopping distance ×2.5 |
| radiator | overheats in 90 s, then the engine takes damage |
| engine | will not start |
| battery | will not start, can be jump-started from another car |
| tank | leaks 1 L per 100 m |

Condition is why a car driven for a week is not the car you found: it is the same chassis with different numbers, and the player can see the difference in how it drives and how loud it is.

## Fuel

Tank 40 L. Consumption 12 L/100 km, so a full tank is about 330 km - deliberately tighter than a real car, because fuel is meant to be searched for, not budgeted. Jerrycan 15 L, one slot in the boot.

Fuel comes from three places, all of them work: siphoning a wreck (2–8 L, 6 s hold, noise 12 m), searching repair shops and abandoned houses (1–3 cans), and a pump, which needs power — a battery from a wreck, or a hand pump and five minutes.

## Parts, boot, bonnet

Fitting a tyre takes 25 s with a lug wrench and 45 s bare-handed; stripping one off a wreck takes 40 s. Battery 30 s, radiator 60 s. The bonnet opens to the engine bay and the boot opens to six slots.

Boots on wrecks hold one to three items drawn from the region's loot table, so cars are also containers — that is what makes stopping at a wreck worth the noise.

Repair: a repair kit restores 35 condition to one part, 40 s, and needs the bonnet open. A temporary fix (tape, wire) restores 15, caps that part at 50, and fails after 2 km. Temporary fixes are how a player limps home.

## Noise is the price of everything

This is the pillar: the Hollow are blind and hunt by hearing, so every vehicle action is measured in metres of audibility.

| Action | Heard at |
|---|---|
| idle engine | 25 m |
| cruising | 55 m (the GDD's own number, D70) |
| horn | 80 m |
| breaking a garage door | 30 m |
| siphoning | 12 m |
| stripping a tyre | 20 m |
| boot closing | 8 m |

The same `Hiding.Noise` value the stealth system already uses is what these feed into, so a car is not a separate stealth problem: it is the loudest thing in the game and the player knows it.

## Failure

No game over, ever. A car that dies stays where it died and can be stripped later. A player caught in the open by a car's noise pays HP or position, per the V-vignette rules, and the day continues.

## What is built

`Assets/Scripts/Vehicles/VehicleState.cs` holds the numbers above in one place: six parts with condition, wear per kilometre, 40 L tank at 12 L/100 km, `CanStart`, `TyreFailed`, `AudibilityMetres` (idle 25, cruising 55, horn 80), `Siphon`, `Repair`, `FeedNoise` writing into `Hiding.Noise`, and the 75/22/3 rarity roll. Nothing spawns a car yet.

`Assets/Scripts/Vehicles/VehicleInteraction.cs` is the rest of the body: B opens the boot on its hinge over 0.55 s and shows six slots, N opens the bonnet, 1-6 picks a part and holding R repairs it at the design's own pace (tyres 25 s, battery 30 s, engine/brakes/tank 40 s, radiator 60 s) for 35 condition. A crash costs engine 18, radiator 14, brakes 8, tank 6 and every tyre 10 at full speed, scaled by how hard it was, and is heard up to 70 m - so hitting a wall is also a way to summon a Hollow. `VehicleState.Spawn` attaches both, so a car built through it is drivable and openable without any further wiring.

`Assets/Scripts/Vehicles/VehicleEnter.cs` is the entering and driving half: press E near a car, Adam lerps into the driver seat over 0.35 s while the door swings 0.45 s, driving hands WASD (or I to start the engine, H for the horn), and E again exits onto the car's right side and hands control back to the walker. The horn calls `NightAttack.Hear` at the horn's own radius, so honking is how you deliberately pull a Hollow onto yourself.

## What I need from the CI agent

The car object needs: a named driver seat transform, a boot lid, a bonnet, four wheel transforms, a horn sound, and a way to set paint and damage visuals. Everything above hangs off those seven things.
