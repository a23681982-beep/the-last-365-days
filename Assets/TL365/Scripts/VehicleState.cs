using System;

namespace TL365
{
    public enum CarCondition { Wreck, Half, Intact }
    public enum CarPart { Engine, Battery, Radiator, Brakes, Tank, Tyres }

    /// Pure data + rules (no Unity calls), so it saves to JSON and can be unit tested.
    [Serializable]
    public class VehicleState
    {
        public const float TankLitres = 45f;
        public const float LitresPerSecond = 0.08f;   // ~9.4 real minutes of driving = about two days
        public const float Broken = 0.15f;

        public string id = "";
        public CarCondition condition;
        public float[] health = new float[6];         // indexed by CarPart, 0..1
        public float fuel;
        public bool looted, fuelSiphoned;
        public float x, y, z, yaw;

        public float Get(CarPart p) => health[(int)p];
        public void Set(CarPart p, float v) => health[(int)p] = Math.Max(0f, Math.Min(1f, v));
        public bool Works(CarPart p) => Get(p) > Broken;

        public bool CanStart(out string why)
        {
            if (condition == CarCondition.Wreck) { why = "Burnt-out shell. Parts only."; return false; }
            if (!Works(CarPart.Battery)) { why = "Dead battery"; return false; }
            if (!Works(CarPart.Engine)) { why = "Engine is seized"; return false; }
            if (fuel <= 0.01f) { why = "Tank is empty"; return false; }
            why = ""; return true;
        }

        public float TopSpeedKmh()
        {
            float top = 70f * (0.5f + 0.5f * Get(CarPart.Engine));
            return Works(CarPart.Tyres) ? top : Math.Min(top, 20f);
        }

        /// Wear and fuel use. Returns false when the engine must cut out.
        public bool Tick(float dt, float speed01, float throttle)
        {
            float load = 0.25f + 0.75f * Math.Abs(throttle);
            float leak = Works(CarPart.Tank) ? 0f : 0.05f;
            fuel = Math.Max(0f, fuel - (LitresPerSecond * load + leak) * dt);
            float heat = Works(CarPart.Radiator) ? 0.0001f : 0.01f;   // no radiator: about a minute of hard driving
            Set(CarPart.Engine, Get(CarPart.Engine) - heat * load * dt);
            Set(CarPart.Tyres, Get(CarPart.Tyres) - 0.0003f * speed01 * dt);
            Set(CarPart.Brakes, Get(CarPart.Brakes) - 0.0004f * speed01 * dt);
            return fuel > 0f && Works(CarPart.Engine);
        }

        public void Crash(float impactSpeed)
        {
            if (impactSpeed < 4f) return;
            float dmg = (impactSpeed - 4f) * 0.035f;
            Set(CarPart.Radiator, Get(CarPart.Radiator) - dmg);
            Set(CarPart.Engine, Get(CarPart.Engine) - dmg * 0.5f);
            if (impactSpeed > 10f) Set(CarPart.Tyres, Get(CarPart.Tyres) - dmg);
        }

        public static VehicleState Create(string id, CarCondition c, Random rng)
        {
            var s = new VehicleState { id = id, condition = c };
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 6; i++)
                s.health[i] = c == CarCondition.Intact ? R(0.75f, 0.95f)
                            : c == CarCondition.Half ? R(0.35f, 0.8f)
                            : (rng.NextDouble() < 0.3 ? R(0.3f, 0.7f) : 0f);   // wrecks keep a few good parts
            if (c == CarCondition.Half)     // always 1-2 real problems to solve
            {
                int a = rng.Next(6); s.health[a] = R(0f, 0.12f);
                if (rng.NextDouble() < 0.5) s.health[(a + 1 + rng.Next(5)) % 6] = R(0f, 0.12f);
            }
            s.fuel = c == CarCondition.Intact ? R(15f, 25f) : c == CarCondition.Half ? R(0f, 8f) : R(0f, 12f);
            return s;
        }

        /// One intact car per region (locked in a garage), the rest about 77% wreck / 23% half.
        public static CarCondition[] Plan(int count, Random rng)
        {
            var plan = new CarCondition[count];
            if (count == 0) return plan;
            int half = (int)Math.Round(count * 0.22);
            for (int i = 0; i < count; i++) plan[i] = i == 0 ? CarCondition.Intact : i <= half ? CarCondition.Half : CarCondition.Wreck;
            for (int i = count - 1; i > 1; i--) { int j = 1 + rng.Next(i); var t = plan[i]; plan[i] = plan[j]; plan[j] = t; }
            return plan;                    // index 0 stays Intact -> place it in the garage
        }
    }
}
