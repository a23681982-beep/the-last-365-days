using System.Collections;
using UnityEngine;

namespace TLD
{
    /// Captures the real framebuffer a few seconds in, so a headless run can be
    /// judged from the engine's own render rather than a window grab.
    public class ScreenshotProbe : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return new WaitForSeconds(3f);
            string path = "/tmp/shot_engine.png";
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[TLD] Engine screenshot requested: " + path);
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }
    }
}
