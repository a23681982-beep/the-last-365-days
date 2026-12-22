# P02 Living room - Unity set

**Verdict: built. Geometry and shell textures are ours, furniture is Poly Haven CC0, the concrete and decal work is his own upload. Nothing here needs buying.**

This is the first interior of the game (P12 wake-up). It is a complete, self-contained import: one FBX, its textures, and the collider numbers. Nothing else is required to walk in it.

## What is in this folder

| file | what it is |
|---|---|
| `living_room_unity.fbx` | the whole room, furniture included. 49 meshes, 111,150 triangles, 1 unit = 1 metre, Y up |
| `living_room_unity.fbm/` | every texture the FBX references, already next to it: 43 files, 5.1 MB, 1k, JPEG q92 (q95 for normals) |
| `LivingRoomColliders.cs` | optional: builds the box colliders below on Awake |
| `../LIVING_ROOM_SPEC.md` | the material list (colour / roughness / metallic / emissive per mesh) and the fog and grade note |

## Import

1. Drop `living_room_unity.fbx` into the project. Scale Factor 1, Convert Units on, Import Materials on. The model arrives Y-up and in metres.
2. **Check the orientation once:** the window must be on **+Z** and the door on **-Z**. If they are the other way round the axis conversion was overridden on import, and rotating the root 180 on Y fixes it.
3. **Emissive values do not survive FBX.** The five painted or glowing surfaces have to be set by hand from the spec: `wall_plate` 0.90, `ceiling_plate` 0.65, `street_outside` 2.4, `tv_screen_emissive` 3.0, `picture_canvas` unlit.
4. **The painted surfaces must not be lit.** `wall_plate`, `ceiling_plate`, `street_outside`, `picture_canvas` and `tv_screen_plane` are the paint, not surfaces to be lit. Put them on an Unlit shader, or an Emissive material with the multiplier above. If a scene light hits them they will look like lit cardboard.
5. Everything else (floor, skirting, frames, furniture) is a normal lit PBR surface.

## Room dimensions

Unity axes: X left-right, Y up, Z into the room from the door wall.

| element | size / position |
|---|---|
| interior floor | 5.20 (X) x 4.20 (Z), surface at **Y = 0** |
| ceiling | **Y = 2.70**, flat |
| window opening | 2.60 wide x 1.35 high, sill **Y 0.85**, head **Y 2.20**, on the +Z wall at Z = 2.10, centred on X = 0 |
| window casing | outer 2.72 x 1.43; sill board 2.76 wide, 0.16 deep, top at Y 0.85; one vertical mullion at X = 0, one transom at Y 1.43-1.48 |
| door opening | 0.92 wide x 2.05 high, on the -Z wall at Z = -2.10, centred on X = 0 |
| door reveal | 0.14 deep (Z -2.17 to -2.03) |
| door leaf | 0.90 x 2.03 x 0.045, separate object `door_leaf` |
| skirting | 0.12 high, 0.03 thick, all four walls |
| curtains | two 0.62 m pleated panels, Y 0.02 to 2.32, hanging at Z 1.63-1.90 (in front of the casing) |
| curtain rail | 3.10 long at Y 2.32-2.36, Z 1.735-1.785 |
| framed picture | 0.54 x 0.42, X -2.43 to -1.89, Y 1.83 to 2.25, on the +Z wall |

## The doorway, for connecting the street

Everything the gameplay agent needs to mate a street door to this room:

- **Opening: 0.92 wide x 2.05 high**, in the wall at **Z = -2.10**, centred on **X = 0**.
- **Threshold: Y = 0.** There is no step; the floor is continuous through the opening.
- **Reveal: 0.14 deep**, Z -2.17 (outside face) to -2.03 (inside face). The outside face of the wall is therefore at **Z = -2.17**.
- **Leaf:** 0.90 x 2.03 x 0.045, its own object, pivot **on the hinge** at the left jamb as seen from inside the room (X = -0.45, Y = 0.01, Z = -2.08). One rotation about its vertical axis opens it; it swings **inward, into the room**. In Blender that is +Z; in Unity the same visual direction is **-Y**, so check the sign on import.
- **Landing outside:** allow 1.0 x 2.1 of clear floor at Y = 0 immediately beyond Z = -2.17.

To mate the street, the street's opening must be 0.92 x 2.05 at Y 0-2.05, its wall's inner face at Z = -2.17, and its floor at Y = 0.

## Colliders

`LivingRoomColliders.cs` builds these as BoxColliders, all in metres, all relative to a GameObject at the floor centre:

| part | centre (X, Y, Z) | size (X, Y, Z) |
|---|---|---|
| floor | 0, -0.03, 0 | 5.20, 0.06, 4.20 |
| ceiling | 0, 2.72, 0 | 5.20, 0.05, 4.20 |
| west wall | -2.65, 1.35, 0 | 0.10, 2.70, 4.20 |
| east wall | 2.65, 1.35, 0 | 0.10, 2.70, 4.20 |
| window wall | 0, 1.35, 2.15 | 5.20, 2.70, 0.10 |
| door wall, left | -1.53, 1.35, -2.15 | 2.14, 2.70, 0.10 |
| door wall, right | 1.53, 1.35, -2.15 | 2.14, 2.70, 0.10 |
| door header | 0, 2.375, -2.15 | 0.92, 0.65, 0.10 |
| sofa | 0, 0.56, -1.15 | 2.73, 1.12, 0.93 |
| coffee table | 0, 0.20, -0.15 | 1.20, 0.39, 0.60 |
| tv stand | 0, 0.14, 1.75 | 0.84, 0.27, 0.42 |
| television | 0, 0.50, 1.60 | 0.60, 0.46, 0.47 |
| arm chair | -1.93, 0.51, -0.30 | 0.99, 1.02, 0.82 |
| lounge chair | 1.92, 0.58, -0.30 | 1.19, 1.17, 1.01 |
| bookshelf | -2.35, 1.03, 0.60 | 0.58, 2.06, 1.37 |
| cabinet | 2.30, 1.29, 0.80 | 0.65, 2.58, 2.02 |

The rug has no collider, it is 6 mm thick.

Player clearance: the door is 2.05 high and the lowest thing hanging is the pendant lamp at Y 1.90 in the centre of the room. A 1.8 m eye height walks under everything except that lamp, which is at X 0, Z 0 - put the spawn point off-centre or move the lamp.

## Furniture

| object | asset | source |
|---|---|---|
| `sofa_03` | Sofa 03 | Poly Haven, CC0 |
| `modern_coffee_table_01`, `modern_coffee_table_01.001` | Modern Coffee Table 01 (second one is the TV stand, scaled 0.7) | Poly Haven, CC0 |
| `modern_arm_chair_01` | Modern Arm Chair 01 | Poly Haven, CC0 |
| `mid_century_lounge_chair` | Mid-century Lounge Chair | Poly Haven, CC0 |
| `wooden_bookshelf_worn` | Wooden Bookshelf (worn) | Poly Haven, CC0 |
| `vintage_cabinet_01_*` | Vintage Cabinet 01 | Poly Haven, CC0 |
| `Television_01` | Television 01 | Poly Haven, CC0 |
| `modern_ceiling_lamp_01` | Modern Ceiling Lamp 01 | Poly Haven, CC0 |

All CC0: usable in a commercial game with no attribution. They are placeholders in the sense that they are generic modern furniture, not that they are unlicensed.

## Known gaps, stated plainly

1. **The walls are single-sided planes with no thickness.** The colliders are boxes, so you cannot walk through them, but the wall itself has no edge. At the door and the window the frame and casing cover that, which is why it reads correctly from inside. If a camera ever leaves the room, give the walls 0.12 of thickness.
2. **There is no glass in the window.** The night plate sits 0.9 m behind the opening at Z = 3.00, emissive. If you want reflections, add a plane with a transparent material; the plate is already there to reflect.
3. **`vintage_cabinet_01_body` floats 0.34 above the floor in the source model** (its doors hang lower than its body). It is on the east wall, out of shot from the door, but check it in engine and drop it 0.34 or swap it.
4. **The normal and roughness maps are wired and present** - every piece has base colour, normal and roughness in the `.fbm`. This is a change from the earlier build: the FBX had been referencing `.exr` variants that were never downloaded, so those slots were empty and Blender shaded the furniture with zero roughness. It read darker and glossier than the real material. It now shades as the fabric and wood actually are, which is lighter and more matte. That is correct, not a regression - but it does mean the room is brighter than the last render you approved, and the lighting in Unity should be set against this version.
5. **The pendant lamp hangs to Y 1.90.** It is correct for the room but it is a head-bump in a walkable scene; either raise it or keep the player off the centre line.
