using UnityEngine;

namespace TheLast365Days.Boot
{
    /// <summary>
    /// Smoke-test scene, deliberately temporary.
    ///
    /// Its only job is to prove the pipeline end to end: that Unity compiles, that a player is
    /// produced, that the player runs in a browser. It is not game content. When the real
    /// prologue (P01-P12) lands, delete Assets/_Boot and point BuildScript at the real scene.
    /// </summary>
    public static class BootScene
    {
        public static GameObject Build()
        {
            var root = new GameObject("BootRoot");

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(root.transform);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            Paint(ground, new Color(0.16f, 0.17f, 0.2f), 0.1f);

            var marker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            marker.name = "Marker";
            marker.transform.SetParent(root.transform);
            marker.transform.position = new Vector3(0f, 1f, 0f);
            marker.transform.localScale = new Vector3(0.8f, 0.8f, 0.8f);
            Paint(marker, new Color(0.72f, 0.62f, 0.36f), 0.35f);
            marker.AddComponent<BootSpin>();

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.SetParent(root.transform);
            cameraGo.transform.position = new Vector3(0f, 3.2f, -7f);
            cameraGo.transform.LookAt(new Vector3(0f, 1f, 0f));
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            camera.fieldOfView = 55f;
            cameraGo.AddComponent<AudioListener>();

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root.transform);
            sunGo.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;

            var hud = new GameObject("BootHud");
            hud.transform.SetParent(root.transform);
            hud.AddComponent<BootHud>();

            return root;
        }

        static void Paint(GameObject target, Color color, float smoothness)
        {
            var renderer = target.GetComponent<Renderer>();
            if (renderer == null) return;

            Shader shader = Shader.Find("TL365/Kit");
            if (shader == null) shader = Shader.Find("Standard");

            var material = new Material(shader);
            material.name = target.name + "Material";
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            renderer.sharedMaterial = material;
        }
    }

    /// <summary>Proves the frame loop is running: if this turns, Update() is being called.</summary>
    public class BootSpin : MonoBehaviour
    {
        void Update()
        {
            transform.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
        }
    }
}
