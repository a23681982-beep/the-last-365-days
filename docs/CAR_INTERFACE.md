# What the car has to expose

The CI agent owns the car object. The gameplay systems hang off seven things and nothing else.
If these exist with these names, the vehicle systems attach without touching the car's art.

## Required on the car root

| # | What | Suggested name | Type | Used for |
|---|---|---|---|---|
| 1 | Driver seat anchor | `SeatDriver` | Transform | where the player is parented when driving; also the camera anchor |
| 2 | Boot lid | `BootLid` | Transform | opens to the storage UI; has its own collider so it can be clicked |
| 3 | Bonnet | `Bonnet` | Transform | opens to the engine bay, which is what enables repair |
| 4 | Wheels, four of them | `Wheel_FL`, `Wheel_FR`, `Wheel_RL`, `Wheel_RR` | Transform | tyre condition visuals and the pull-to-one-side behaviour |
| 5 | Horn | `Horn` | AudioSource | one shot, 80 m audibility |
| 6 | Paint setter | `SetPaint(Color)` | method or a `Paint` material slot | rarity and identity, no gameplay effect |
| 7 | Damage visuals | `SetDamage(float 0..1)` | method | dents and glass only; the numbers live in the vehicle state, not in the art |

## What the gameplay side provides

`VehicleState` on the car root, which owns condition, fuel, parts, storage and the noise it
emits. It reads the car's rigidbody for distance travelled to apply wear, and it writes to
`Hiding.Noise`-compatible values so the Hollow hear the car the same way they hear footsteps.

The art never needs to know about condition numbers, and the systems never need to know what
the car looks like. That is the whole contract.
