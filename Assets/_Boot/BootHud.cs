using UnityEngine;

namespace TheLast365Days.Boot
{
    /// <summary>
    /// Draws what the build needs to prove about itself: it runs, it knows which Unity it was
    /// built with, and its frame loop is alive. Replaced by the real UI once the game lands.
    /// </summary>
    public class BootHud : MonoBehaviour
    {
        float startedAt;

        void Start()
        {
            startedAt = Time.time;
        }

        void OnGUI()
        {
            float scale = Screen.height / 720f;
            if (scale < 1f) scale = 1f;

            var title = new GUIStyle(GUI.skin.label);
            title.fontSize = Mathf.RoundToInt(34f * scale);
            title.alignment = TextAnchor.MiddleCenter;
            title.fontStyle = FontStyle.Bold;
            title.normal.textColor = new Color(0.93f, 0.9f, 0.82f);

            var detail = new GUIStyle(GUI.skin.label);
            detail.fontSize = Mathf.RoundToInt(17f * scale);
            detail.alignment = TextAnchor.MiddleCenter;
            detail.normal.textColor = new Color(0.72f, 0.75f, 0.82f);

            GUI.Label(new Rect(0f, Screen.height * 0.18f, Screen.width, 48f * scale),
                "THE LAST 365 DAYS", title);
            GUI.Label(new Rect(0f, Screen.height * 0.18f + 46f * scale, Screen.width, 26f * scale),
                "pipeline smoke test - not game content", detail);
            GUI.Label(new Rect(0f, Screen.height - 74f * scale, Screen.width, 24f * scale),
                "Unity " + Application.unityVersion + "   |   " + Application.platform +
                "   |   " + Mathf.FloorToInt(Time.time - startedAt) + "s running", detail);
        }
    }
}
