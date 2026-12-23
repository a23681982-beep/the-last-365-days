using UnityEngine;

namespace TLD
{
    /// FIXES 12: Rafiq with a body. A CC0 sable shepherd from getcarve (698 KB, rigged, ten
    /// clips, no account needed), imported through glTFast, following Adam on the street.
    ///
    /// This is the body and the follow behaviour only. Growling at a real threat, limping from
    /// D168 and leaving after D183 are layered on top of these clips later.
    public class RafiqDog : MonoBehaviour
    {
        Transform player;
        Animation anim;
        Transform body;
        string walkClip, runClip, idleClip;
        float speed;

        public static void Build()
        {
            GameObject prefab = Resources.Load<GameObject>("Models/rafiq_shepherd");
            if (prefab == null)
            {
                Debug.LogWarning("[TLD] Rafiq: the shepherd model did not import.");
                return;
            }

            GameObject go = Instantiate(prefab) as GameObject;
            go.name = "Rafiq";
            RafiqDog dog = go.AddComponent<RafiqDog>();
            dog.body = go.transform;

            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            SkinnedMeshRenderer smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            Debug.Log("[TLD] Rafiq: " + rs.Length + " renderers, " +
                      (smr == null ? "NOT skinned" : smr.bones.Length + " bones"));

            dog.anim = go.GetComponentInChildren<Animation>();
            if (dog.anim == null)
            {
                Animator an = go.GetComponentInChildren<Animator>();
                Debug.Log("[TLD] Rafiq: no Animation component; Animator " +
                          (an == null ? "none" : "present, clips " + an.runtimeAnimatorController));
            }
            else
            {
                string names = "";
                foreach (AnimationState st in dog.anim)
                {
                    names += st.name + " (" + st.length.ToString("F2") + "s) ";
                    string n = st.name.ToLowerInvariant();
                    if (dog.walkClip == null && n.Contains("walk")) dog.walkClip = st.name;
                    if (dog.runClip == null && (n.Contains("run") || n.Contains("trot"))) dog.runClip = st.name;
                    if (dog.idleClip == null && (n.Contains("idle") || n.Contains("sit") || n.Contains("stand"))) dog.idleClip = st.name;
                }
                Debug.Log("[TLD] Rafiq clips: " + names);
                Debug.Log("[TLD] Rafiq chosen: walk=" + dog.walkClip + " run=" + dog.runClip + " idle=" + dog.idleClip);
            }
        }

        void Update()
        {
            if (player == null)
            {
                GameObject adam = GameObject.Find("Adam");
                if (adam == null) return;
                player = adam.transform;
                body.position = player.position - player.forward * 2.2f;
            }

            // Follow at a heel distance: close enough to be with him, far enough not to push
            // him off the pavement.
            Vector3 target = player.position - player.forward * 1.9f - player.right * 0.7f;
            Vector3 to = target - body.position;
            to.y = 0f;
            float distance = to.magnitude;

            float want = 0f;
            if (distance > 1.2f) want = Mathf.Clamp(distance * 1.1f, 0.8f, 5.2f);
            speed = Mathf.Lerp(speed, want, 4f * Time.deltaTime);

            if (speed > 0.05f)
            {
                body.position += to.normalized * speed * Time.deltaTime;
                if (to.sqrMagnitude > 0.01f)
                {
                    Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
                    body.rotation = Quaternion.Slerp(body.rotation, look, 6f * Time.deltaTime);
                }
            }

            if (anim != null)
            {
                string clip = speed > 2.6f ? runClip : (speed > 0.25f ? walkClip : idleClip);
                if (clip != null && !anim.IsPlaying(clip))
                {
                    anim.wrapMode = WrapMode.Loop;
                    anim.CrossFade(clip, 0.25f);
                }
                if (anim.IsPlaying(walkClip)) anim[walkClip].speed = Mathf.Clamp(speed / 1.2f, 0.6f, 1.6f);
                if (anim.IsPlaying(runClip)) anim[runClip].speed = Mathf.Clamp(speed / 4.5f, 0.7f, 1.6f);
            }
        }
    }
}
