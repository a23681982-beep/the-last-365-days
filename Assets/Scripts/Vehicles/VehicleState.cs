using UnityEngine;

namespace TLD
{
    /// The systems on top of a car: condition, fuel, parts, storage and the noise it makes.
    /// None of this knows what the car looks like - it hangs off the seven things the art
    /// side exposes (see docs/CAR_INTERFACE.md).
    ///
    /// Numbers are the ones in docs/VEHICLE_SYSTEM.md, and they live here as constants with
    /// the document as their source, not as magic values in the middle of a method.
    public class VehicleState : MonoBehaviour
    {
        public enum Part { Engine = 0, Battery = 1, Radiator = 2, Brakes = 3, Tank = 4, Tyres = 5 }
        public const int PartCount = 6;

        // ---- numbers from the design document
        public const float TankLitres = 40f;
        public const float LitresPer100Km = 12f;
        public const float JerrycanLitres = 15f;
        public const int BootSlots = 6;
        public const float WarnAt = 40f;
        public const float FailAt = 15f;

        static readonly float[] WearPerKm = { 0.08f, 0.02f, 0.05f, 0.20f, 0.02f, 0.35f };
        static readonly string[] PartNames = { "engine", "battery", "radiator", "brakes", "tank", "tyres" };

        // ---- state
        public float[] Condition = new float[PartCount];
        public float[] TyreSubCondition = new float[4];   // front-left, front-right, rear-left, rear-right
        public float Fuel = 0f;
        public bool Running = false;
        public float DistanceKm = 0f;

        // ---- noise in metres, fed to the same value the Hollow hunt by
        public const float NoiseIdle = 25f;
        public const float NoiseCruise = 55f;
        public const float NoiseHorn = 80f;
        public const float NoiseSiphon = 12f;
        public const float NoiseStripTyre = 20f;
        public const float NoiseBoot = 8f;

        Vector3 lastPos;
        Rigidbody body;

        public static VehicleState Spawn(GameObject car, int stateRoll)
        {
            VehicleState v = car.AddComponent<VehicleState>();
            v.RollState(stateRoll);
            VehicleEnter.Attach(car);
            VehicleInteraction.Attach(car);
            return v;
        }

        /// Wrecks are the common case and are parts donors. Intact cars are rare and are the
        /// only ones that arrive with everything in order.
        void RollState(int roll)
        {
            for (int i = 0; i < PartCount; i++) Condition[i] = 100f;
            for (int i = 0; i < 4; i++) TyreSubCondition[i] = 100f;

            if (roll < 75)          // wreck
            {
                for (int i = 0; i < PartCount; i++) Condition[i] = Random.Range(0f, FailAt);
                Fuel = 0f;
            }
            else if (roll < 97)     // damaged
            {
                for (int i = 0; i < PartCount; i++) Condition[i] = Random.Range(FailAt, 70f);
                Fuel = Random.Range(0f, TankLitres * 0.25f);
            }
            else                    // intact
            {
                Fuel = Random.Range(TankLitres * 0.4f, TankLitres);
            }
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            lastPos = transform.position;
        }

        void Update()
        {
            // wear is by distance, not by time, so sitting still never costs anything
            float moved = Vector3.Distance(transform.position, lastPos);
            lastPos = transform.position;
            if (moved > 0.01f && Running)
            {
                float km = moved / 1000f;
                DistanceKm += km;
                for (int i = 0; i < PartCount; i++)
                    Condition[i] = Mathf.Max(0f, Condition[i] - WearPerKm[i] * km);
                for (int i = 0; i < 4; i++)
                    TyreSubCondition[i] = Mathf.Max(0f, TyreSubCondition[i] - WearPerKm[(int)Part.Tyres] * km);

                Fuel = Mathf.Max(0f, Fuel - km * LitresPer100Km / 100f);
                if (Fuel <= 0f) Running = false;
            }
        }

        // ------------------------------------------------------------------ queries
        public bool CanStart()
        {
            return Condition[(int)Part.Engine] > FailAt
                && Condition[(int)Part.Battery] > FailAt
                && Fuel > 0.5f;
        }

        public bool TyreFailed()
        {
            for (int i = 0; i < 4; i++) if (TyreSubCondition[i] <= FailAt) return true;
            return Condition[(int)Part.Tyres] <= FailAt;
        }

        /// What the car is heard at, in metres. This is the number that matters: a car is the
        /// loudest thing the player can operate.
        public float AudibilityMetres(float speed01)
        {
            if (!Running) return 0f;
            float cruise = Mathf.Lerp(NoiseIdle, NoiseCruise, Mathf.Clamp01(speed01));
            if (TyreFailed()) cruise += 10f;
            return cruise;
        }

        /// Push the car's noise into the same channel the stealth system reads, so the Hollow
        /// hear a car with the same code that hears footsteps.
        public void FeedNoise(float speed01)
        {
            float metres = AudibilityMetres(speed01);
            if (metres <= 0f) return;
            // 55 m cruising is the design's loudest normal case; map it to full noise
            float n = Mathf.Clamp01(metres / NoiseCruise);
            if (n > Hiding.Noise) Hiding.Noise = n;
        }

        // ------------------------------------------------------------------ actions
        public bool Siphon(float litres)
        {
            if (Fuel + litres > TankLitres) litres = TankLitres - Fuel;
            Fuel += Mathf.Max(0f, litres);
            return litres > 0f;
        }

        public void Repair(Part part, float amount, bool temporary)
        {
            int i = (int)part;
            Condition[i] = Mathf.Min(temporary ? 50f : 100f, Condition[i] + amount);
            if (part == Part.Tyres && !temporary)
                for (int k = 0; k < 4; k++) TyreSubCondition[k] = Mathf.Max(TyreSubCondition[k], Condition[i]);
        }

        public string Report()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < PartCount; i++)
            {
                sb.Append(PartNames[i]);
                sb.Append(' ');
                sb.Append(Mathf.RoundToInt(Condition[i]));
                sb.Append("%");
                if (i == (int)Part.Tyres)
                {
                    sb.Append(" (worst ");
                    float worst = 100f;
                    for (int k = 0; k < 4; k++) worst = Mathf.Min(worst, TyreSubCondition[k]);
                    sb.Append(Mathf.RoundToInt(worst));
                    sb.Append("%)");
                }
                sb.Append("  ");
            }
            sb.Append("fuel ");
            sb.Append(Mathf.RoundToInt(Fuel));
            sb.Append(" L");
            return sb.ToString();
        }
    }
}
