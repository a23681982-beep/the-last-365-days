using UnityEngine;

namespace TL365
{
    public enum PointKind { Door, Hood, Trunk, Wheel, FuelCap }

    /// A trigger box on the car. One script covers the five places Adam can touch.
    public class VehiclePoint : Interactable
    {
        public PointKind kind;
        public Vehicle car;
        public Transform lid;                 // hood or trunk mesh, optional
        public float openAngle = -55f;       // hood -55, trunk +55
        bool open;

        VehicleState S => car.state;

        public override float HoldSeconds =>
            kind == PointKind.Wheel ? 8f : kind == PointKind.Hood && open ? 5f : kind == PointKind.FuelCap ? 6f : 0f;

        public override float NoiseRadius =>
            kind == PointKind.Wheel ? NoiseSystem.TyreSwap : kind == PointKind.Hood && open ? NoiseSystem.Repair
            : kind == PointKind.FuelCap ? NoiseSystem.Siphon : 0f;

        public override string Prompt(Pack pack)
        {
            if (car.Occupied) return null;
            switch (kind)
            {
                case PointKind.Door: return S.condition == CarCondition.Wreck ? null : "Get in  (R start, H horn)";
                case PointKind.Trunk: return S.looted ? null : "Open the trunk";
                case PointKind.Hood:
                    if (!open) return "Open the hood";
                    if (S.condition == CarCondition.Wreck) return HasSalvage(pack, out var p) ? "Take the " + p : null;
                    return NextRepair(pack, out var r) ? "Repair the " + r : null;
                case PointKind.Wheel:
                    if (S.condition == CarCondition.Wreck)
                        return S.Works(CarPart.Tyres) && !pack.parts.ContainsKey(CarPart.Tyres) ? "Take the tyre" : null;
                    return !S.Works(CarPart.Tyres) && pack.parts.ContainsKey(CarPart.Tyres) ? "Fit the tyre" : null;
                case PointKind.FuelCap:
                    if (S.condition == CarCondition.Wreck) return S.fuel > 0.5f && pack.jerrycan < 19.5f ? "Siphon fuel" : null;
                    return pack.jerrycan > 0.5f && S.fuel < VehicleState.TankLitres - 0.5f ? "Pour fuel (" + Mathf.RoundToInt(S.fuel) + " L in tank)" : null;
            }
            return null;
        }

        public override void Use(Pack pack, GameObject who)
        {
            switch (kind)
            {
                case PointKind.Door: car.Enter(who); break;
                case PointKind.Trunk:
                    Swing(); S.looted = true;
                    string[] table = { "tinned food", "water", "cloth", "batteries", "nothing but dust" };
                    string item = table[Random.Range(0, table.Length)];
                    pack.loot.Add(item); Hud.Say("Trunk: " + item);
                    NoiseSystem.Emit(transform.position, NoiseSystem.Trunk, who, "trunk"); break;
                case PointKind.Hood:
                    if (!open) { Swing(); open = true; NoiseSystem.Emit(transform.position, NoiseSystem.Hood, who, "hood"); break; }
                    if (S.condition == CarCondition.Wreck) { if (HasSalvage(pack, out var p)) Take(pack, p); }
                    else if (NextRepair(pack, out var r))
                    {
                        if (pack.parts.TryGetValue(r, out var spare) && spare > S.Get(r)) { S.Set(r, spare); pack.parts.Remove(r); }
                        else { S.Set(r, S.Get(r) + 0.45f); pack.toolkit--; }
                        Hud.Say(r + " repaired");
                    }
                    break;
                case PointKind.Wheel:
                    if (S.condition == CarCondition.Wreck) Take(pack, CarPart.Tyres);
                    else { S.Set(CarPart.Tyres, pack.parts[CarPart.Tyres]); pack.parts.Remove(CarPart.Tyres); }
                    break;
                case PointKind.FuelCap:
                    bool siphon = S.condition == CarCondition.Wreck;
                    float litres = siphon ? Mathf.Min(S.fuel, 20f - pack.jerrycan) : -Mathf.Min(pack.jerrycan, VehicleState.TankLitres - S.fuel);
                    S.fuel -= litres; pack.jerrycan += litres; break;
            }
        }

        void Take(Pack pack, CarPart p)
        {
            pack.parts[p] = S.Get(p); S.Set(p, 0f); Hud.Say("Got: " + p);
        }

        bool HasSalvage(Pack pack, out CarPart part)      // battery, radiator, engine parts from under the hood
        {
            foreach (var p in new[] { CarPart.Battery, CarPart.Radiator, CarPart.Engine, CarPart.Brakes, CarPart.Tank })
                if (S.Works(p) && !pack.parts.ContainsKey(p)) { part = p; return true; }
            part = default; return false;
        }

        bool NextRepair(Pack pack, out CarPart part)
        {
            foreach (CarPart p in System.Enum.GetValues(typeof(CarPart)))
            {
                if (p == CarPart.Tyres || S.Get(p) >= 0.6f) continue;
                bool spare = pack.parts.TryGetValue(p, out var q) && q > S.Get(p);   // never fit a worse part
                bool toolFix = pack.toolkit > 0 && p != CarPart.Battery && S.Works(p);
                if (spare || toolFix) { part = p; return true; }
            }
            part = default; return false;
        }

        void Swing() { if (lid) lid.localRotation *= Quaternion.Euler(openAngle, 0f, 0f); }
    }

    /// The only intact car sits behind this door. 30 s to break, heard from 30 m.
    public class GarageDoor : Interactable
    {
        public override float HoldSeconds => 30f;
        public override float NoiseRadius => NoiseSystem.GarageBreak;
        public override string Prompt(Pack pack) => "Force the garage door (loud)";
        public override void Use(Pack pack, GameObject who) { Hud.Say("The door gives way."); gameObject.SetActive(false); }
    }
}
