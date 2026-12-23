using UnityEngine;

namespace TLD
{
    /// Refreshes the street reflection probe on a timer. Every frame would be waste; the
    /// street changes slowly and the probe only needs to be current enough for paint and glass.
    public class StreetReflection : MonoBehaviour
    {
        public ReflectionProbe probe;
        float next;

        void Start()
        {
            if (probe != null) probe.RenderProbe();
            next = Time.time + 4f;
        }

        void Update()
        {
            if (probe == null || Time.time < next) return;
            next = Time.time + 4f;
            probe.RenderProbe();
        }
    }
}
