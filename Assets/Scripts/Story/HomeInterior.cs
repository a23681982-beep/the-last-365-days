using UnityEngine;

namespace TLD
{
    /// The home M4 needs: a room Adam can walk into from the street, through a door that
    /// actually opens, dressed as somewhere a family left in a hurry.
    ///
    /// This builds the shell and the door only. Furniture is a placeholder box set until
    /// the prologue agent's exported living room arrives; replacing it means deleting
    /// BuildPlaceholderFurniture and calling the imported set instead.
    public class HomeInterior : MonoBehaviour
    {
        public static bool Entered = false;

        /// The instantiated living room, so the Home Story can hang its photos on real walls.
        public static Transform RoomRoot;

        // the room sits behind the +z facade line, at the near end of the street
        static readonly float RoomX = -20f;
        static readonly float RoomZ = 11.7f;
        const float Width = 6.2f;
        const float Depth = 4.8f;
        const float Height = 2.9f;

        Transform doorLeaf;
        bool doorOpen = false;
        float doorAngle = 0f;
        Transform player;

        public static void Build()
        {
            GameObject root = new GameObject("HomeInterior");
            HomeInterior home = root.AddComponent<HomeInterior>();
            home.BuildRoom();
            return;
        }

        void BuildRoom()
        {
            // The prologue agent's living room, mated to my doorway. Their spec: door opening
            // 0.92 x 2.05 in the wall at local Z = -2.10, outside face of that wall at
            // Z = -2.17, threshold at Y = 0. So the root sits 2.17 m behind the wall plane.
            float wallPlane = StreetContent.WallZPlus;
            float rootZ = wallPlane + 2.17f;

            GameObject prefab = Resources.Load<GameObject>("Home/living_room_unity");
            if (prefab != null)
            {
                GameObject room = Instantiate(prefab) as GameObject;
                room.name = "LivingRoom";
                room.transform.position = new Vector3(RoomX, 0f, rootZ);
                room.transform.rotation = Quaternion.identity;   // their -Z is the door wall
                RoomRoot = room.transform;
                AddColliders(room.transform);
                ApplyPaintedSurfaces(room);
                LightTheRoom(room);
                doorLeaf = FindDeep(room.transform, "door_leaf");

                // Prove the set is actually there and the size the README claims:
                // 6.2 x 4.8 x 2.9 m.
                Renderer[] setRends = room.GetComponentsInChildren<Renderer>();
                if (setRends.Length == 0)
                {
                    Debug.LogError("[TLD] Living room set instantiated with NO renderers.");
                }
                else
                {
                    Bounds b = setRends[0].bounds;
                    for (int i = 1; i < setRends.Length; i++) b.Encapsulate(setRends[i].bounds);
                    Debug.Log("[TLD] Living room set: " + setRends.Length + " renderers, bounds " +
                              b.size.ToString("F2") + " at " + b.center.ToString("F2") +
                              " (README says 6.20 x 2.90 x 4.80)");
                }
            }
            else
            {
                Debug.LogWarning("[TLD] Living room set missing; falling back to the shell.");
                BuildFallbackShell();
            }

            GameObject trigger = new GameObject("DoorTrigger");
            trigger.transform.position = new Vector3(RoomX, 1.2f, wallPlane - 0.7f);
            BoxCollider bc = trigger.AddComponent<BoxCollider>();
            bc.size = new Vector3(2.6f, 2.4f, 2.0f);
            bc.isTrigger = true;
            DoorSensor sensor = trigger.AddComponent<DoorSensor>();
            sensor.home = this;

            Debug.Log("[TLD] Home interior: living room set at " + RoomX + ", outside face " + wallPlane);
        }

        /// A room with no light of its own reads as a black hole at dawn, which is exactly
        /// what the first interior frame looked like. Two warm points and a soft ceiling
        /// bounce are enough to see the furniture without lighting the street through the
        /// doorway.
        void LightTheRoom(GameObject room)
        {
            Bounds b = new Bounds(room.transform.position + new Vector3(0f, 1.4f, 2f), new Vector3(5f, 2.6f, 4f));
            Renderer[] rs = room.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            }

            GameObject ceiling = new GameObject("HomeCeilingLight");
            ceiling.transform.SetParent(room.transform, false);
            ceiling.transform.position = new Vector3(b.center.x, b.max.y - 0.25f, b.center.z);
            Light c = ceiling.AddComponent<Light>();
            c.type = LightType.Point;
            c.range = 6.5f;
            // 3.2 blew the lamp and the ceiling to white. A real room is lit by the window
            // and by bounce off the floor, not by one hard bulb.
            c.intensity = 1.75f;
            c.color = new Color(1.0f, 0.90f, 0.78f, 1f);
            c.shadows = LightShadows.Soft;
            c.shadowStrength = 0.6f;

            GameObject corner = new GameObject("HomeCornerLight");
            corner.transform.SetParent(room.transform, false);
            corner.transform.position = new Vector3(b.min.x + 0.8f, b.max.y - 0.6f, b.max.z - 0.9f);
            Light k = corner.AddComponent<Light>();
            k.type = LightType.Point;
            k.range = 5f;
            k.intensity = 1.6f;
            k.color = new Color(1.0f, 0.84f, 0.66f, 1f);
            k.shadows = LightShadows.None;

            // The window as a light source: cool evening sky coming in from the window wall.
            GameObject win = new GameObject("HomeWindowLight");
            win.transform.SetParent(room.transform, false);
            win.transform.position = new Vector3(b.center.x, 1.75f, b.max.z - 0.30f);
            win.transform.rotation = Quaternion.Euler(62f, 180f, 0f);
            Light w = win.AddComponent<Light>();
            w.type = LightType.Spot;
            w.range = 10f;
            w.spotAngle = 95f;
            w.intensity = 1.15f;
            w.color = new Color(0.60f, 0.71f, 0.95f, 1f);
            w.shadows = LightShadows.None;

            // Bounce: a dim warm light low in the room, standing in for light coming back off
            // the floor. Without it the walls go black the moment the bulb is turned down.
            GameObject bounce = new GameObject("HomeBounceLight");
            bounce.transform.SetParent(room.transform, false);
            bounce.transform.position = new Vector3(b.center.x, b.min.y + 0.55f, b.center.z);
            Light bo = bounce.AddComponent<Light>();
            bo.type = LightType.Point;
            bo.range = 6.5f;
            bo.intensity = 0.65f;
            bo.color = new Color(1.0f, 0.86f, 0.70f, 1f);
            bo.shadows = LightShadows.None;

            // The lamp itself: if the set carries a lamp globe, keep it warm and dim rather
            // than a white ball that the bloom turns into a hole in the frame.
            Renderer[] lampRends = room.GetComponentsInChildren<Renderer>();
            int lampFixed = 0;
            for (int i = 0; i < lampRends.Length; i++)
            {
                string rn = lampRends[i].name.ToLowerInvariant();
                bool isLamp = rn.Contains("lamp") || rn.Contains("globe") || rn.Contains("bulb") ||
                              rn.Contains("ceiling_light") || rn.Contains("pendant");
                if (!isLamp) continue;
                Material[] lm = lampRends[i].sharedMaterials;
                for (int li = 0; li < lm.Length; li++)
                {
                    if (lm[li] == null) continue;
                    lm[li].color = new Color(1.0f, 0.86f, 0.62f, 1f);
                    lm[li].EnableKeyword("_EMISSION");
                    lm[li].SetColor("_EmissionColor", new Color(0.55f, 0.40f, 0.22f, 1f));
                    lampFixed++;
                }
                lampRends[i].sharedMaterials = lm;
            }

            Debug.Log("[TLD] Home lights: ceiling at " + ceiling.transform.position.ToString("F2") +
                      ", corner at " + corner.transform.position.ToString("F2") +
                      ", window at " + win.transform.position.ToString("F2") +
                      ", bounce at " + bounce.transform.position.ToString("F2") +
                      ", lamp materials tamed " + lampFixed);
        }

        /// FBX does not carry emission, so the five painted or glowing surfaces get it back
        /// from the prologue agent's spec.
        void ApplyPaintedSurfaces(GameObject room)
        {
            Renderer[] rs = room.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                Material[] mats = rs[i].sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    if (mats[k] == null) continue;
                    string n = mats[k].name.ToLowerInvariant();
                    float e = -1f;
                    if (n.Contains("wall_plate")) e = 0.90f;
                    else if (n.Contains("street_outside")) e = 0.55f;
                    else if (n.Contains("ceiling_plate")) e = 0.65f;
                    else if (n.Contains("tv_screen")) e = 3.00f;
                    else if (n.Contains("picture_canvas")) e = 1.00f;
                    if (e < 0f) continue;

                    // Unlit rather than Standard-with-emission: a painted plate is meant to
                    // read as lit wherever the sun is, and an emissive Standard material
                    // spills into the street through the doorway - which is how a wall plate
                    // ended up as a white shape lying on the road.
                    Color baseCol = mats[k].color;
                    Material m = null;
                    Shader unlit = Resources.Load<Shader>("Shaders/UnlitTexture");
                    if (unlit != null && unlit.isSupported)
                    {
                        m = new Material(unlit);
                        m.name = mats[k].name + "_unlit";
                        m.mainTexture = mats[k].mainTexture;
                        float k2 = Mathf.Clamp(e, 0.55f, 1.35f);
                        m.color = new Color(baseCol.r * k2, baseCol.g * k2, baseCol.b * k2, 1f);
                    }
                    else
                    {
                        m = new Material(mats[k]);
                        m.name = mats[k].name + "_emissive";
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", new Color(baseCol.r * e, baseCol.g * e, baseCol.b * e, 1f));
                        m.globalIlluminationFlags = UnityEngine.MaterialGlobalIlluminationFlags.None;
                    }
                    mats[k] = m;
                }
                rs[i].sharedMaterials = mats;
            }
        }

        /// Every number here is the prologue agent's measured bounding box, from their
        /// collider table, not an eyeball estimate.
        void AddColliders(Transform root)
        {
            Box("ColFloor", root, 0f, -0.03f, 0f, 5.20f, 0.06f, 4.20f);
            Box("ColCeiling", root, 0f, 2.72f, 0f, 5.20f, 0.05f, 4.20f);
            Box("ColWallW", root, -2.65f, 1.35f, 0f, 0.10f, 2.70f, 4.20f);
            Box("ColWallE", root, 2.65f, 1.35f, 0f, 0.10f, 2.70f, 4.20f);
            Box("ColWallWindow", root, 0f, 1.35f, 2.15f, 5.20f, 2.70f, 0.10f);
            Box("ColDoorL", root, -1.53f, 1.35f, -2.15f, 2.14f, 2.70f, 0.10f);
            Box("ColDoorR", root, 1.53f, 1.35f, -2.15f, 2.14f, 2.70f, 0.10f);
            Box("ColDoorHeader", root, 0f, 2.375f, -2.15f, 0.92f, 0.65f, 0.10f);
            Box("ColSofa", root, 0f, 0.56f, -1.15f, 2.73f, 1.12f, 0.93f);
            Box("ColTable", root, 0f, 0.20f, -0.15f, 1.20f, 0.39f, 0.60f);
            Box("ColTvStand", root, 0f, 0.14f, 1.75f, 0.84f, 0.27f, 0.42f);
            Box("ColTv", root, 0f, 0.50f, 1.60f, 0.60f, 0.46f, 0.47f);
            Box("ColArmChair", root, -1.93f, 0.51f, -0.30f, 0.99f, 1.02f, 0.82f);
            Box("ColLoungeChair", root, 1.92f, 0.58f, -0.30f, 1.19f, 1.17f, 1.01f);
            Box("ColBookshelf", root, -2.35f, 1.03f, 0.60f, 0.58f, 2.06f, 1.37f);
            Box("ColCabinet", root, 2.30f, 1.29f, 0.80f, 0.65f, 2.58f, 2.02f);
        }

        static void Box(string name, Transform root, float x, float y, float z, float sx, float sy, float sz)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(x, y, z);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(sx, sy, sz);
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name.ToLowerInvariant().Contains(name)) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform hit = FindDeep(t.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        void BuildFallbackShell()
        {
            Material wallMat = Solid("HomeWall", new Color(0.62f, 0.60f, 0.55f, 1f), 0.2f);
            float x0 = RoomX - Width * 0.5f, x1 = RoomX + Width * 0.5f;
            float z0 = RoomZ - Depth * 0.5f, z1 = RoomZ + Depth * 0.5f;
            Slab("Floor", new Vector3(RoomX, 0.02f, RoomZ), new Vector3(Width, 0.04f, Depth), wallMat);
            Slab("WallBack", new Vector3(RoomX, Height * 0.5f, z1), new Vector3(Width, Height, 0.12f), wallMat);
            Slab("WallLeft", new Vector3(x0, Height * 0.5f, RoomZ), new Vector3(0.12f, Height, Depth), wallMat);
            Slab("WallRight", new Vector3(x1, Height * 0.5f, RoomZ), new Vector3(0.12f, Height, Depth), wallMat);
        }

        void Update()
        {
            if (doorLeaf == null) return;
            // the leaf's pivot is on the hinge, so this is one rotation about its own Y
            float target = doorOpen ? -96f : 0f;
            doorAngle = Mathf.Lerp(doorAngle, target, Time.deltaTime * 4f);
            doorLeaf.localRotation = Quaternion.Euler(0f, doorAngle, 0f);
        }

        public void SetDoorOpen(bool open)
        {
            doorOpen = open;
            if (open) Entered = true;
        }

        // ------------------------------------------------------------------ helpers
        static Material Solid(string name, Color c, float gloss)
        {
            Shader std = Shader.Find("Standard");
            Material m = new Material(std);
            m.name = name;
            m.color = c;
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        static GameObject Slab(string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            return go;
        }

        static GameObject Quad(string name, Vector3 pos, Quaternion rot, float w, float h)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            go.transform.rotation = rot;
            Mesh m = new Mesh();
            m.name = name;
            float hw = w * 0.5f, hh = h * 0.5f;
            m.vertices = new Vector3[]
            {
                new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f),
                new Vector3(-hw, hh, 0f), new Vector3(hw, hh, 0f)
            };
            m.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = m;
            go.AddComponent<MeshRenderer>();
            return go;
        }
    }

    /// Opens the door when the player walks up to it, and closes it again behind him.
    public class DoorSensor : MonoBehaviour
    {
        public HomeInterior home;
        bool inside;

        void OnTriggerEnter(Collider other)
        {
            if (other == null) return;
            if (!other.name.ToLowerInvariant().Contains("adam") && other.GetComponent<CharacterController>() == null) return;
            inside = true;
            if (home != null) home.SetDoorOpen(true);
        }

        void OnTriggerExit(Collider other)
        {
            if (other == null) return;
            if (!other.name.ToLowerInvariant().Contains("adam") && other.GetComponent<CharacterController>() == null) return;
            inside = false;
            if (home != null) home.SetDoorOpen(false);
        }
    }
}
