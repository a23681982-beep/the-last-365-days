using System.Collections;
using UnityEngine;

namespace TLD
{
    /// Captures the real framebuffer at 1 s, 3 s and 6 s so a headless run can be
    /// judged from the engine's own render rather than a window grab, and so a
    /// late-first-frame problem is distinguishable from a black scene.
    public class ScreenshotProbe : MonoBehaviour
    {
        IEnumerator Start()
        {
            Debug.Log("[TLD] ScreenshotProbe started, frame " + Time.frameCount);
            yield return new WaitForSeconds(1f);
            ScreenCapture.CaptureScreenshot("/tmp/shot_1s.png");
            yield return new WaitForSeconds(2f);
            ScreenCapture.CaptureScreenshot("/tmp/shot_3s.png");
            yield return new WaitForSeconds(3f);
            ScreenCapture.CaptureScreenshot("/tmp/shot_6s.png");
            Debug.Log("[TLD] Engine screenshots requested at 1s, 3s and 6s");
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }
    }
}
