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
            yield return new WaitForSeconds(55f);
            ScreenCapture.CaptureScreenshot("/tmp/shot_55s.png");
            Debug.Log("[TLD] capture at 55s, frame " + Time.frameCount);
            yield return new WaitForSeconds(40f);
            ScreenCapture.CaptureScreenshot("/tmp/shot_95s.png");
            Debug.Log("[TLD] capture at 95s, frame " + Time.frameCount);
            yield return new WaitForSeconds(6f);
            Application.Quit();
        }
    }
}
