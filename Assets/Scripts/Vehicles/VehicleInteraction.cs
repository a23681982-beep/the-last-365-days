using UnityEngine;

namespace TLD
{
    /// Boot, bonnet, repair and the crash. Everything here moves rather than switches: the lids
    /// swing on their hinge over half a second, the repair bar fills at the pace the design
    /// document gives each part, and a crash bleeds the car's speed off instead of stopping it
    /// dead in one frame.
    ///
    /// The car itself belongs to the CI agent. This looks for the named transforms it promised in
    /// docs/CAR_INTERFACE.md and does nothing at all when they are missing, so a car without them
    /// is a car you can still drive, just not open.
    public class VehicleInteraction : MonoBehaviour
    {
        public static VehicleInteraction Current;

        VehicleState state;
        VehicleEnter drive;
        Transform bootLid;
        Transform bonnet;

        Quaternion bootClosed;
        Quaternion bonnetClosed;

        float bootBlend;          // 0 shut .. 1 open
        float bonnetBlend;
        bool bootOpen;
        bool bonnetOpen;

        float repairSeconds;      // banked time on the part being worked on
        VehicleState.Part repairPart = VehicleState.Part.Engine;

        float crashCooldown;
        float shake;              // camera shake left, seconds

        public readonly string[] Boot = new string[VehicleState.BootSlots];

        const float LidSeconds = 0.55f;
        const float BootAngle = -68f;
        const float BonnetAngle = -52f;
        const float Reach = 2.4f;
        const float RepairAmount = 35f;

        // engine, battery, radiator, brakes, tank, tyres - straight out of the design document
        static readonly float[] RepairSeconds = { 40f, 30f, 60f, 40f, 40f, 25f };

        public static void Attach(GameObject car)
        {
            if (car.GetComponent<VehicleInteraction>() != null) return;
            VehicleInteraction v = car.AddComponent<VehicleInteraction>();
            v.state = car.GetComponent<VehicleState>();
            v.drive = car.GetComponent<VehicleEnter>();
            v.bootLid = FindDeep(car.transform, "bootlid");
            v.bonnet = FindDeep(car.transform, "bonnet");
            if (v.bootLid != null) v.bootClosed = v.bootLid.localRotation;
            if (v.bonnet != null) v.bonnetClosed = v.bonnet.localRotation;
        }

        static Transform FindDeep(Transform t, string name)
        {
            string n = t.name.ToLowerInvariant().Replace(" ", "").Replace("_", "");
            if (n.Contains(name)) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform hit = FindDeep(t.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        /// True while the player is inside the car, so the lids cannot be worked from the seat.
        bool Driving { get { return drive != null && drive.Driving; } }

        void Update()
        {
            if (state == null) return;

            AnimateLids();

            if (crashCooldown > 0f) crashCooldown -= Time.deltaTime;
            if (shake > 0f) shake -= Time.deltaTime;

            if (Driving)
            {
                // shut everything the player left open before he drives off
                if (bootOpen) bootOpen = false;
                if (bonnetOpen) bonnetOpen = false;
                return;
            }

            GameObject adam = GameObject.Find("Adam");
            if (adam == null) return;
            Vector3 here = adam.transform.position;
            bool nearCar = Vector3.Distance(here, transform.position) < 4.5f;

            if (nearCar && bootLid != null && Vector3.Distance(here, bootLid.position) < Reach && Input.GetKeyDown(KeyCode.B))
                bootOpen = !bootOpen;

            if (nearCar && bonnet != null && Vector3.Distance(here, bonnet.position) < Reach && Input.GetKeyDown(KeyCode.N))
                bonnetOpen = !bonnetOpen;

            if (bonnetOpen && nearCar)
            {
                for (int i = 0; i < VehicleState.PartCount; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) repairPart = (VehicleState.Part)i;

                bool working = Input.GetKey(KeyCode.R);
                if (working)
                {
                    repairSeconds += Time.deltaTime;
                    state.FeedNoise(0f);
                    if (repairSeconds >= RepairSeconds[(int)repairPart])
                    {
                        state.Repair(repairPart, RepairAmount, false);
                        repairSeconds = 0f;
                    }
                }
                else if (repairSeconds > 0f)
                {
                    // letting go does not lose the work, it just stops it
                    repairSeconds = Mathf.Max(0f, repairSeconds - Time.deltaTime * 0.5f);
                }
            }
            else
            {
                repairSeconds = 0f;
            }
        }

        void AnimateLids()
        {
            float step = Time.deltaTime / LidSeconds;
            bootBlend = Mathf.MoveTowards(bootBlend, bootOpen ? 1f : 0f, step);
            bonnetBlend = Mathf.MoveTowards(bonnetBlend, bonnetOpen ? 1f : 0f, step);

            float kb = Mathf.SmoothStep(0f, 1f, bootBlend);
            float kn = Mathf.SmoothStep(0f, 1f, bonnetBlend);

            if (bootLid != null)
                bootLid.localRotation = bootClosed * Quaternion.Euler(BootAngle * kb, 0f, 0f);
            if (bonnet != null)
                bonnet.localRotation = bonnetClosed * Quaternion.Euler(BonnetAngle * kn, 0f, 0f);
        }

        /// Called by VehicleEnter the moment the car's nose meets something solid.
        public void Crash(float speed01)
        {
            if (crashCooldown > 0f) return;
            crashCooldown = 1.4f;
            shake = 0.35f;

            float hit = Mathf.Clamp01(speed01);
            state.Condition[(int)VehicleState.Part.Engine] -= 18f * hit;
            state.Condition[(int)VehicleState.Part.Radiator] -= 14f * hit;
            state.Condition[(int)VehicleState.Part.Brakes] -= 8f * hit;
            state.Condition[(int)VehicleState.Part.Tank] -= 6f * hit;
            for (int i = 0; i < state.TyreSubCondition.Length; i++)
                state.TyreSubCondition[i] -= 10f * hit;
            for (int i = 0; i < VehicleState.PartCount; i++)
                state.Condition[i] = Mathf.Clamp(state.Condition[i], 0f, 100f);

            if (state.Running && state.Condition[(int)VehicleState.Part.Engine] < VehicleState.FailAt)
                state.Running = false;

            // a crash is the loudest thing after the horn
            RafiqAudio.Bark();
            float heard = Mathf.Lerp(30f, 70f, hit);
            Collider[] near = Physics.OverlapSphere(transform.position, heard);
            for (int i = 0; i < near.Length; i++)
            {
                NightAttack a = near[i].GetComponentInParent<NightAttack>();
                if (a != null) a.Hear(heard);
            }
        }

        /// Loot goes in through here so the boot is a container and not a menu.
        public bool PutInBoot(string item)
        {
            if (string.IsNullOrEmpty(item)) return false;
            for (int i = 0; i < Boot.Length; i++)
            {
                if (string.IsNullOrEmpty(Boot[i]))
                {
                    Boot[i] = item;
                    state.FeedNoise(VehicleState.NoiseBoot / VehicleState.NoiseCruise);
                    return true;
                }
            }
            return false;
        }

        void OnGUI()
        {
            if (state == null) return;

            if (bootOpen && bootBlend > 0.6f)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 130f, Screen.height * 0.5f - 90f, 260f, 180f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f - 78f, 240f, 24f), "BOOT", GUI.skin.label);
                for (int i = 0; i < Boot.Length; i++)
                {
                    string line = string.IsNullOrEmpty(Boot[i]) ? "  -" : "  " + Boot[i];
                    GUI.Label(new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f - 52f + i * 22f, 240f, 22f), line, GUI.skin.label);
                }
            }

            if (bonnetOpen && bonnetBlend > 0.6f)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 130f, Screen.height * 0.5f - 70f, 260f, 150f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f - 58f, 240f, 24f), "ENGINE BAY", GUI.skin.label);
                GUI.Label(new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f - 32f, 240f, 22f),
                    PartName(repairPart) + " " + Mathf.RoundToInt(state.Condition[(int)repairPart]) + "%", GUI.skin.label);
                GUI.Label(new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f - 10f, 240f, 22f), "1-6 pick, hold R to repair", GUI.skin.label);

                float p = Mathf.Clamp01(repairSeconds / RepairSeconds[(int)repairPart]);
                GUI.color = new Color(1f, 1f, 1f, 0.25f);
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f + 16f, 220f, 8f), Texture2D.whiteTexture);
                GUI.color = new Color(0.9f, 0.85f, 0.6f, 0.95f);
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f + 16f, 220f * p, 8f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            if (!Driving && bootLid != null && bonnet != null)
            {
                GameObject adam = GameObject.Find("Adam");
                if (adam != null && Vector3.Distance(adam.transform.position, transform.position) < 3.2f)
                    GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height * 0.68f, 260f, 22f), "B boot    N bonnet", GUI.skin.label);
            }
        }

        static string PartName(VehicleState.Part p)
        {
            switch (p)
            {
                case VehicleState.Part.Engine: return "engine";
                case VehicleState.Part.Battery: return "battery";
                case VehicleState.Part.Radiator: return "radiator";
                case VehicleState.Part.Brakes: return "brakes";
                case VehicleState.Part.Tank: return "tank";
                default: return "tyres";
            }
        }
    }
}
