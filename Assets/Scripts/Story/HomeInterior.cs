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

        // the room sits behind the +z facade line, at the near end of the street
        static readonly float RoomX = -20f;
        static readonly float RoomZ = 11.7f;
        const float Width = 6.2f;
        const float Depth = 4.8f;
        const float Height = 2.9f;

        GameObject doorPivot;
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
            Material wallMat = Solid("HomeWall", new Color(0.62f, 0.60f, 0.55f, 1f), 0.2f);
            Material floorMat = Solid("HomeFloor", new Color(0.26f, 0.20f, 0.15f, 1f), 0.35f);
            Material ceilMat = Solid("HomeCeil", new Color(0.50f, 0.49f, 0.47f, 1f), 0.1f);
            Material woodMat = Solid("HomeWood", new Color(0.30f, 0.21f, 0.14f, 1f), 0.3f);
            Material fabricMat = Solid("HomeFabric", new Color(0.30f, 0.33f, 0.38f, 1f), 0.1f);

            float x0 = RoomX - Width * 0.5f, x1 = RoomX + Width * 0.5f;
            float z0 = RoomZ - Depth * 0.5f, z1 = RoomZ + Depth * 0.5f;

            // shell: floor, ceiling, back wall and two side walls
            Slab("Floor", new Vector3(RoomX, 0.02f, RoomZ), new Vector3(Width, 0.04f, Depth), floorMat);
            Slab("Ceiling", new Vector3(RoomX, Height, RoomZ), new Vector3(Width, 0.05f, Depth), ceilMat);
            Slab("WallBack", new Vector3(RoomX, Height * 0.5f, z1), new Vector3(Width, Height, 0.12f), wallMat);
            Slab("WallLeft", new Vector3(x0, Height * 0.5f, RoomZ), new Vector3(0.12f, Height, Depth), wallMat);
            Slab("WallRight", new Vector3(x1, Height * 0.5f, RoomZ), new Vector3(0.12f, Height, Depth), wallMat);

            // the street wall, built around a door opening so the doorway is a real hole
            float doorW = 1.0f, doorH = 2.15f;
            float dx0 = RoomX - doorW * 0.5f, dx1 = RoomX + doorW * 0.5f;
            Slab("WallFrontL", new Vector3((x0 + dx0) * 0.5f, Height * 0.5f, z0), new Vector3(dx0 - x0, Height, 0.12f), wallMat);
            Slab("WallFrontR", new Vector3((dx1 + x1) * 0.5f, Height * 0.5f, z0), new Vector3(x1 - dx1, Height, 0.12f), wallMat);
            Slab("WallFrontTop", new Vector3(RoomX, (doorH + Height) * 0.5f, z0), new Vector3(doorW, Height - doorH, 0.12f), wallMat);

            // frame and a door that swings inward
            Slab("DoorFrameL", new Vector3(dx0 - 0.04f, doorH * 0.5f, z0), new Vector3(0.08f, doorH, 0.16f), woodMat);
            Slab("DoorFrameR", new Vector3(dx1 + 0.04f, doorH * 0.5f, z0), new Vector3(0.08f, doorH, 0.16f), woodMat);
            Slab("DoorFrameTop", new Vector3(RoomX, doorH + 0.04f, z0), new Vector3(doorW + 0.16f, 0.08f, 0.16f), woodMat);

            GameObject pivot = new GameObject("DoorPivot");
            pivot.transform.position = new Vector3(dx0, 0f, z0);
            doorPivot = pivot;
            GameObject door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.name = "Door";
            door.transform.SetParent(pivot.transform, false);
            door.transform.localScale = new Vector3(doorW - 0.04f, doorH - 0.04f, 0.06f);
            door.transform.localPosition = new Vector3((doorW - 0.04f) * 0.5f, (doorH - 0.04f) * 0.5f, 0f);
            Renderer dr = door.GetComponent<Renderer>();
            if (dr != null) dr.sharedMaterial = woodMat;
            Collider dc = door.GetComponent<Collider>();
            if (dc != null) Destroy(dc);

            // a lamp in the hall, which is the thing the child's drawing on the fridge shows
            GameObject lamp = new GameObject("HallLamp");
            lamp.transform.position = new Vector3(RoomX, Height - 0.25f, RoomZ - Depth * 0.35f);
            Light l = lamp.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 7f;
            l.intensity = 1.5f;
            l.color = new Color(1.0f, 0.82f, 0.62f, 1f);
            l.shadows = LightShadows.None;

            BuildPlaceholderFurniture(woodMat, fabricMat, z0, z1);

            // the door is opened by walking up to it
            GameObject trigger = new GameObject("DoorTrigger");
            trigger.transform.position = new Vector3(RoomX, 1.2f, z0 - 0.9f);
            BoxCollider bc = trigger.AddComponent<BoxCollider>();
            bc.size = new Vector3(2.4f, 2.4f, 2.2f);
            bc.isTrigger = true;
            DoorSensor sensor = trigger.AddComponent<DoorSensor>();
            sensor.home = this;

            Debug.Log("[TLD] Home interior built at " + RoomX + "," + RoomZ);
        }

        /// Placeholder boxes only. The imported set replaces these wholesale.
        void BuildPlaceholderFurniture(Material wood, Material fabric, float z0, float z1)
        {
            Material paper = Solid("HomePaper", new Color(0.78f, 0.76f, 0.70f, 1f), 0.1f);

            // table and two chairs, one of them on its side: someone left in a hurry
            Slab("Table", new Vector3(RoomX + 1.1f, 0.72f, RoomZ + 0.6f), new Vector3(1.6f, 0.06f, 0.9f), wood);
            Slab("TableLeg1", new Vector3(RoomX + 0.45f, 0.36f, RoomZ + 0.25f), new Vector3(0.07f, 0.72f, 0.07f), wood);
            Slab("TableLeg2", new Vector3(RoomX + 1.75f, 0.36f, RoomZ + 0.25f), new Vector3(0.07f, 0.72f, 0.07f), wood);
            Slab("TableLeg3", new Vector3(RoomX + 0.45f, 0.36f, RoomZ + 0.95f), new Vector3(0.07f, 0.72f, 0.07f), wood);
            Slab("TableLeg4", new Vector3(RoomX + 1.75f, 0.36f, RoomZ + 0.95f), new Vector3(0.07f, 0.72f, 0.07f), wood);

            Slab("ChairUpright", new Vector3(RoomX + 0.35f, 0.45f, RoomZ + 0.35f), new Vector3(0.45f, 0.05f, 0.45f), wood);
            Slab("ChairBack", new Vector3(RoomX + 0.35f, 0.72f, RoomZ + 0.16f), new Vector3(0.45f, 0.55f, 0.05f), wood);

            GameObject fallen = Slab("ChairFallen", new Vector3(RoomX - 1.3f, 0.22f, RoomZ + 0.2f), new Vector3(0.45f, 0.05f, 0.45f), wood);
            fallen.transform.rotation = Quaternion.Euler(0f, 32f, 74f);

            // sofa against the back wall, and a bed pushed into the corner
            Slab("SofaBase", new Vector3(RoomX - 1.5f, 0.28f, z1 - 0.55f), new Vector3(1.9f, 0.45f, 0.8f), fabric);
            Slab("SofaBack", new Vector3(RoomX - 1.5f, 0.62f, z1 - 0.95f), new Vector3(1.9f, 0.7f, 0.2f), fabric);
            Slab("Bed", new Vector3(RoomX + 1.8f, 0.26f, z1 - 0.9f), new Vector3(1.4f, 0.35f, 1.9f), fabric);

            // papers on the floor, and a fridge with a child's drawing stuck to it
            for (int i = 0; i < 7; i++)
            {
                GameObject p = Slab("Paper" + i,
                    new Vector3(RoomX + Random.Range(-2.4f, 2.4f), 0.05f, RoomZ + Random.Range(-1.6f, 1.8f)),
                    new Vector3(0.21f, 0.004f, 0.29f), paper);
                p.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            }

            Slab("Fridge", new Vector3(RoomX - 2.5f, 0.85f, RoomZ + 1.2f), new Vector3(0.7f, 1.7f, 0.65f),
                 Solid("FridgeBody", new Color(0.72f, 0.72f, 0.70f, 1f), 0.4f));

            // the drawing: a generated texture of a lamp, a child's hand, on the fridge door
            Texture2D drawing = Resources.Load<Texture2D>("Textures/child_drawing");
            if (drawing != null)
            {
                GameObject q = Quad("ChildDrawing", new Vector3(RoomX - 2.13f, 1.15f, RoomZ + 1.2f),
                                    Quaternion.Euler(0f, 90f, 0f), 0.28f, 0.36f);
                Material m = Solid("DrawingMat", Color.white, 0.1f);
                m.mainTexture = drawing;
                Renderer r = q.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = m;
            }
        }

        void Update()
        {
            if (doorPivot == null) return;
            float target = doorOpen ? 96f : 0f;
            doorAngle = Mathf.Lerp(doorAngle, target, Time.deltaTime * 4f);
            doorPivot.transform.localRotation = Quaternion.Euler(0f, doorAngle, 0f);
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
