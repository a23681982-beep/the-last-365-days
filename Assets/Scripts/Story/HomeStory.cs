using System.Collections.Generic;
using UnityEngine;
using TheLast365Days.Cutscenes;

namespace TLD
{
    /// The Home Story from M4: the photos on the wall, the drawing on the wall by the door,
    /// the calendar that never got turned, and the scarf on its hook.
    ///
    /// Each of them is a proof object in the sense GDD 10 means: walk up to it and look at
    /// it, and the discovery sting pushes in on it and stamps the journal. The first one the
    /// player looks at plays the authored D002 scene in full; the rest stamp the journal
    /// without another camera move, which keeps to the rule of no more than three stings a day.
    public class HomeStory : MonoBehaviour
    {
        public static bool Built;
        public static bool Revealed;
        public static int BeatsPlayed;

        static HomeStory instance;

        readonly List<PhotoBeat> beats = new List<PhotoBeat>();
        readonly List<Transform> photoSet = new List<Transform>();
        readonly List<Vector3> photoBaseSize = new List<Vector3>();
        float swellTime = -1f;
        Vector3 wallDir = Vector3.zero;
        Renderer[] roomRenderers = new Renderer[0];

        string stampText = "";
        float stampAge = 99f;

        public static void Build()
        {
            if (Built) return;
            Built = true;
            GameObject root = new GameObject("HomeStory");
            instance = root.AddComponent<HomeStory>();
            instance.BuildProps();
        }

        void Start()
        {
            // -tldSting plays the discovery sting on the photo wall over and over, so a still
            // of it can be taken without walking into the room first.
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "-tldSting") continue;
                InvokeRepeating("DemoSting", 10f, 9f);
                break;
            }
        }

        void DemoSting()
        {
            if (beats.Count == 0 || StingDirector.Playing) return;
            StingDirector.PlayDiscovery("D002", beats[0].transform, "14 Willow Row");
        }

        // ------------------------------------------------------------------ the props

        void BuildProps()
        {
            Transform room = HomeInterior.RoomRoot;
            if (room == null)
            {
                Debug.LogWarning("[TLD] Home Story has no room to dress: the living room set did not build.");
                return;
            }

            // The collider table in HomeInterior is the measured set: floor 5.20 x 4.20,
            // walls at x +/-2.65, window wall at z +2.15, door wall at z -2.15.
            roomRenderers = room.GetComponentsInChildren<Renderer>();
            Vector3 o = room.position;
            Vector3 westWall = new Vector3(-2.63f, 0f, 0f);
            Vector3 eastWall = new Vector3(2.63f, 0f, 0f);
            Vector3 doorWall = new Vector3(0f, 0f, -2.13f);

            // Three prints on the west wall, at the height a photo rail sits.
            AddPhoto("PhotoFamily", o + westWall + new Vector3(0f, 1.56f, -0.55f), Vector3.right,
                     "Textures/home_story/photo_family", 0.42f, 0.32f, -2.5f,
                     "The four of us at the river. Dalia is laughing at something out of frame.",
                     "14 Willow Row. The house is exactly as they left it.");
            AddPhoto("PhotoDaliaRafiq", o + westWall + new Vector3(0f, 1.60f, 0.22f), Vector3.right,
                     "Textures/home_story/photo_dalia_rafiq", 0.38f, 0.29f, 1.8f,
                     "Dalia and Rafiq, the summer he passed his search test. She would not let go of his collar.",
                     "");
            AddPhoto("PhotoWedding", o + westWall + new Vector3(0f, 1.52f, 0.95f), Vector3.right,
                     "Textures/home_story/photo_wedding", 0.36f, 0.27f, -1.2f,
                     "Mariam, the day we stopped being careful with money.",
                     "");

            // The drawing and the calendar on the east wall, by the door: the corner Dalia
            // would have passed every morning on her way out.
            AddPhoto("DrawingHallLamp", o + eastWall + new Vector3(0f, 1.24f, -1.05f), Vector3.left,
                     "Textures/home_story/drawing_hall_lamp", 0.30f, 0.38f, 2.5f,
                     "Dalia drew the house with the hall lamp on. She always left it on for me.",
                     "");
            AddPhoto("CalendarMarch", o + eastWall + new Vector3(0f, 1.52f, -0.35f), Vector3.left,
                     "Textures/home_story/calendar_march", 0.28f, 0.36f, -1.6f,
                     "March. The fourteenth circled: her recital. Nothing crossed off after it.",
                     "");

            BuildScarf(o + doorWall + new Vector3(-1.42f, 1.52f, 0.06f));

            Debug.Log("[TLD] Home Story: " + beats.Count + " proof objects in the room (" +
                      photoSet.Count + " in the photo set).");

            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "-tldPhotos") continue;
                AimAtTheWall();
                break;
            }
        }

        /// The set is furnished, and a photo hung inside a bookshelf is not a photo on a wall.
        /// The collider table only covers a few pieces, so this measures the renderers
        /// themselves: the print's own volume, pushed a little into the room, must not touch
        /// anything except the room shell.
        static bool SpotIsFree(Vector3 centre, Vector3 faceDir, float width, float height, Renderer[] all)
        {
            Vector3 middle = centre + faceDir * 0.08f;
            Bounds probe = new Bounds(middle, new Vector3(0.12f, height + 0.02f, width + 0.02f));
            if (Mathf.Abs(faceDir.x) > 0.5f)
            {
                probe = new Bounds(middle, new Vector3(0.12f, height + 0.02f, width + 0.02f));
            }
            else
            {
                probe = new Bounds(middle, new Vector3(width + 0.02f, height + 0.02f, 0.12f));
            }

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                Bounds b = all[i].bounds;
                // walls, floor and ceiling are the shell: they are allowed to touch the probe
                if (b.size.magnitude > 3.6f) continue;
                if (b.Intersects(probe)) return false;
            }
            return true;
        }

        /// Walk the print up the wall, then sideways, until it is on bare wall.
        static Vector3 FreeSpot(Vector3 wanted, Vector3 faceDir, float width, float height, Renderer[] all)
        {
            float[] up = { 0f, 0.24f, 0.48f, 0.72f, -0.25f };
            float[] along = { 0f, 0.38f, -0.38f, 0.76f, -0.76f, 1.14f, -1.14f };
            Vector3 side = Vector3.Cross(Vector3.up, faceDir).normalized;
            for (int u = 0; u < up.Length; u++)
            {
                for (int a = 0; a < along.Length; a++)
                {
                    Vector3 candidate = wanted + Vector3.up * up[u] + side * along[a];
                    if (candidate.y < 0.9f || candidate.y > 2.35f) continue;
                    if (SpotIsFree(candidate, faceDir, width, height, all)) return candidate;
                }
            }
            Debug.LogWarning("[TLD] Home Story: no free wall for a print at " + wanted.ToString("F2") +
                             "; leaving it where it was placed.");
            return wanted;
        }

        void AddPhoto(string name, Vector3 position, Vector3 faceDir, string texturePath,
                      float width, float height, float tilt, string journalLine, string caption)
        {
            Renderer[] furniture = roomRenderers;
            position = FreeSpot(position, faceDir, width, height, furniture);
            Texture2D texture = Resources.Load<Texture2D>(texturePath);
            if (texture == null)
            {
                Debug.LogWarning("[TLD] Home Story: texture missing at Resources/" + texturePath);
                return;
            }

            // frame: a thin box behind the print, so the print is not a floating decal
            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = name + "_frame";
            Object.Destroy(frame.GetComponent<Collider>());
            frame.transform.position = position - faceDir * 0.018f;
            frame.transform.rotation = Quaternion.LookRotation(-faceDir, Vector3.up) *
                                       Quaternion.Euler(0f, 0f, tilt);
            frame.transform.localScale = new Vector3(width + 0.045f, height + 0.045f, 0.028f);
            Renderer fr = frame.GetComponent<Renderer>();
            fr.sharedMaterial = FrameMaterial(name);
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject print = GameObject.CreatePrimitive(PrimitiveType.Quad);
            print.name = name;
            Object.Destroy(print.GetComponent<Collider>());
            print.transform.position = position;
            print.transform.rotation = Quaternion.LookRotation(-faceDir, Vector3.up) *
                                       Quaternion.Euler(0f, 0f, tilt);
            print.transform.localScale = new Vector3(width, height, 1f);
            Renderer pr = print.GetComponent<Renderer>();
            pr.sharedMaterial = PrintMaterial(name, texture);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;

            PhotoBeat beat = print.AddComponent<PhotoBeat>();
            beat.journalLine = journalLine;
            beat.caption = caption;
            beat.home = this;
            beats.Add(beat);

            photoSet.Add(print.transform);
            photoBaseSize.Add(new Vector3(width, height, 1f));
            Debug.Log("[TLD] Home Story print " + name + " at " + position.ToString("F2") +
                      " facing " + faceDir.ToString("F1"));
            if (wallDir == Vector3.zero) wallDir = faceDir;
        }

        void BuildScarf(Vector3 position)
        {
            // A hook, and Dalia's scarf hanging from it: a narrow red length of wool.
            GameObject hook = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hook.name = "ScarfHook";
            Object.Destroy(hook.GetComponent<Collider>());
            hook.transform.position = position + new Vector3(0f, 0.16f, -0.04f);
            hook.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            hook.transform.localScale = new Vector3(0.02f, 0.05f, 0.02f);
            hook.GetComponent<Renderer>().sharedMaterial = FrameMaterial("Hook");

            GameObject scarf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            scarf.name = "DaliaScarf";
            scarf.transform.position = position;
            scarf.transform.rotation = Quaternion.Euler(0f, 0f, 6f);
            scarf.transform.localScale = new Vector3(0.085f, 0.34f, 0.035f);
            Renderer sr = scarf.GetComponent<Renderer>();
            Material wool = new Material(Shader.Find("Standard"));
            wool.name = "ScarfWool";
            wool.color = new Color(0.62f, 0.10f, 0.09f, 1f);
            wool.SetFloat("_Glossiness", 0.08f);
            wool.SetFloat("_Metallic", 0f);
            sr.sharedMaterial = wool;

            BoxCollider pick = scarf.AddComponent<BoxCollider>();
            pick.size = new Vector3(3f, 1.4f, 3f);
            pick.isTrigger = true;

            ScarfPickup pickup = scarf.AddComponent<ScarfPickup>();
            pickup.scarf = scarf;
        }

        static Material FrameMaterial(string name)
        {
            Material m = new Material(Shader.Find("Standard"));
            m.name = name + "_wood";
            m.color = new Color(0.20f, 0.15f, 0.11f, 1f);
            m.SetFloat("_Glossiness", 0.25f);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        static Material PrintMaterial(string name, Texture2D texture)
        {
            Shader unlit = Resources.Load<Shader>("Shaders/UnlitTexture");
            Material m;
            if (unlit != null && unlit.isSupported)
            {
                m = new Material(unlit);
            }
            else
            {
                m = new Material(Shader.Find("Unlit/Texture"));
            }
            m.name = name + "_print";
            m.mainTexture = texture;
            m.color = new Color(0.94f, 0.93f, 0.90f, 1f);
            return m;
        }

        /// For judging the props: stand back from the photo wall and look at the middle print.
        void AimAtTheWall()
        {
            if (photoSet.Count == 0 || wallDir == Vector3.zero) return;
            Vector3 centre = Vector3.zero;
            int n = 0;
            for (int i = 0; i < photoSet.Count; i++)
            {
                if (photoSet[i] == null) continue;
                centre += photoSet[i].position;
                n++;
            }
            if (n == 0) return;
            centre /= n;

            Camera cam = Camera.main;
            if (cam == null) return;
            PlayerRig rig = Object.FindObjectOfType<PlayerRig>();
            if (rig != null) rig.enabled = false;
            cam.transform.position = centre + wallDir * 1.9f;
            cam.transform.LookAt(centre);
            cam.fieldOfView = 60f;
            Debug.Log("[TLD] Photo wall camera: prints centred at " + centre.ToString("F2"));
        }

        // ------------------------------------------------------------------ the beats

        internal void BeatPlayed(PhotoBeat beat)
        {
            BeatsPlayed++;
            // FIXES 5: the first beat's journal line was lost, because the reveal branch
            // returned before it was written.
            if (!string.IsNullOrEmpty(beat.journalLine)) Journal.Add(beat.journalLine);
            swellTime = 0f;
            if (!Revealed)
            {
                Revealed = true;
                if (StingDirector.PlayDiscovery("D002", beat.transform, beat.caption))
                {
                    return;
                }
            }
            // A stamp on its own: the journal line, no camera move, no second sting.
            stampText = beat.journalLine;
            stampAge = 0f;
            Debug.Log("[TLD] Home Story beat: " + beat.name + " -> journal (" + Journal.Count + " lines)");
        }

        void Update()
        {
            if (stampAge < 99f) stampAge += Time.deltaTime;
            if (swellTime < 0f) return;

            swellTime += Time.deltaTime;
            for (int i = 0; i < photoSet.Count; i++)
            {
                if (photoSet[i] == null) continue;
                // staggered, so the set breathes one print after another
                float stagger = Mathf.Clamp01((swellTime - i * 0.09f) / 1.6f);
                float pulse = Mathf.Sin(stagger * Mathf.PI) * 0.06f;
                Vector3 b = photoBaseSize[i];
                photoSet[i].localScale = new Vector3(b.x * (1f + pulse), b.y * (1f + pulse), 1f);
            }
            if (swellTime > 2.4f)
            {
                swellTime = -1f;
                for (int i = 0; i < photoSet.Count; i++)
                {
                    if (photoSet[i] == null) continue;
                    photoSet[i].localScale = photoBaseSize[i];
                }
            }
        }

        GUIStyle stampStyle;

        void OnGUI()
        {
            if (stampAge > 3.2f || string.IsNullOrEmpty(stampText)) return;
            if (stampStyle == null)
            {
                stampStyle = new GUIStyle(GUI.skin.label);
                stampStyle.wordWrap = true;
                stampStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(Screen.height * 0.024f));
                stampStyle.alignment = TextAnchor.UpperLeft;
            }
            float a = Mathf.Clamp01(stampAge / 0.25f) * Mathf.Clamp01((3.2f - stampAge) / 0.6f);
            float x = Screen.width * 0.06f;
            float w = Screen.width * 0.44f;
            float y = Screen.height * 0.70f;
            Color old = GUI.color;
            GUI.color = new Color(0.85f, 0.72f, 0.48f, 0.9f * a);
            GUI.DrawTexture(new Rect(x, y - 12f, w * 0.22f, 1.5f), Texture2D.whiteTexture);
            GUI.color = new Color(0.92f, 0.90f, 0.85f, a);
            GUI.Label(new Rect(x, y - 30f, w, 22f), "J O U R N A L", stampStyle);
            GUI.Label(new Rect(x, y, w, Screen.height * 0.18f), stampText, stampStyle);
            GUI.color = old;
        }
    }

    /// One proof object. Look at it from close enough and the beat plays once.
    public class PhotoBeat : MonoBehaviour
    {
        public string journalLine = "";
        public string caption = "";
        public HomeStory home;

        public bool played;
        Transform cam;
        Transform player;

        void Update()
        {
            if (played || home == null) return;
            if (StingDirector.Playing) return;
            // FIXES 11: never mid-danger. The GDD forbids a discovery sting while the Hollow
            // is hunting, so the beat waits until the attack is over.
            if (NightAttack.Active) return;

            if (player == null)
            {
                GameObject adam = GameObject.Find("Adam");
                if (adam == null) return;
                player = adam.transform;
            }
            if (cam == null && Camera.main != null) cam = Camera.main.transform;

            Vector3 toObject = transform.position - player.position;
            if (toObject.sqrMagnitude > 2.4f * 2.4f) return;

            if (cam != null)
            {
                float facing = Vector3.Dot(cam.forward, toObject.normalized);
                if (facing < 0.72f) return;
            }

            played = true;
            home.BeatPlayed(this);
        }
    }

    /// Dalia's red scarf, on its hook. E to take it, which plays the R002 reward sting.
    public class ScarfPickup : MonoBehaviour
    {
        public GameObject scarf;
        bool taken;
        Transform player;

        void Update()
        {
            if (taken || scarf == null) return;
            if (StingDirector.Playing) return;

            if (player == null)
            {
                GameObject adam = GameObject.Find("Adam");
                if (adam == null) return;
                player = adam.transform;
            }

            float distance = Vector3.Distance(player.position, scarf.transform.position);
            if (distance > 2.2f) return;
            if (!Input.GetKeyDown(KeyCode.E)) return;

            taken = true;
            // The authored R002 scene carries the item and the journal line; only fill them
            // in here when that scene is missing, so the journal does not get two copies.
            CutsceneDef def = CutsceneLibrary.Get("R002");
            if (def == null || def.awardsItems.Length == 0) Inventory.Add("dalia_red_scarf");
            if (def == null || string.IsNullOrEmpty(def.journalLine))
            {
                Journal.Add("Dalia's scarf, on the hook where she left it.");
            }
            if (!StingDirector.PlayReward("R002", scarf.transform, "Dalia's red scarf",
                                          "He ties it at his throat and does not take it off."))
            {
                Debug.LogWarning("[TLD] scarf taken but the reward sting could not start");
            }
            StartCoroutine(HideAfterSting());
        }

        System.Collections.IEnumerator HideAfterSting()
        {
            while (StingDirector.Playing) yield return null;
            if (scarf != null) scarf.SetActive(false);
        }

        void OnGUI()
        {
            if (taken || scarf == null || player == null) return;
            if (Vector3.Distance(player.position, scarf.transform.position) > 2.2f) return;
            if (StingDirector.Playing) return;
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = Mathf.Max(11, Mathf.RoundToInt(Screen.height * 0.022f));
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = new Color(0.96f, 0.94f, 0.88f, 0.92f);
            GUI.Label(new Rect(0f, Screen.height * 0.56f, Screen.width, 24f), "[E]  take the scarf", style);
        }
    }
}
