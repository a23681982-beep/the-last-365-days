using UnityEngine;

namespace TLD
{
    /// Third person controller for Adam: WASD + mouse look, Shift to run,
    /// walk animation driven by actual speed.
    public class PlayerRig : MonoBehaviour
    {
        public float walkSpeed = 1.45f;
        public float runSpeed = 4.2f;
        public float acceleration = 10f;
        public float turnSpeed = 12f;
        public float mouseSensitivity = 2.2f;
        public float gravity = -18f;

        Transform cam;
        float yaw = 0f;
        float pitch = 8f;
        float verticalVelocity = 0f;
        Vector3 planarVelocity = Vector3.zero;
        CharacterController cc;
        Animation anim;
        string walkClip = null;
        // procedural fallback bones, used only when no clip could be loaded
        Transform legL, legR, kneeL, kneeR, armL, armR, hips;
        float stride = 0f;
        bool hasMouseAxes = true;
        Vector3 lastMouse;
        float currentSpeed = 0f;
        // min/max X keeps him inside the built corridor, never near the backdrop
        public float minX = -34f;
        public float maxX = 12f;

        public void Setup(Transform self)
        {
            cc = GetComponent<CharacterController>();
            anim = GetComponentInChildren<Animation>();
            if (anim == null) anim = gameObject.AddComponent<Animation>();

            AnimationClip[] clips = Resources.LoadAll<AnimationClip>("Models");
            AnimationClip walk = null;
            AnimationClip idle = null;
            for (int i = 0; i < clips.Length; i++)
            {
                string n = clips[i].name.ToLowerInvariant();
                if (walk == null && n.Contains("walk")) walk = clips[i];
                if (idle == null && (n.Contains("idle") || n.Contains("stand"))) idle = clips[i];
            }
            if (walk != null)
            {
                walkClip = walk.name;
                walk.wrapMode = WrapMode.Loop;
                anim.AddClip(walk, walk.name);
                anim.wrapMode = WrapMode.Loop;
                anim.Play(walk.name);
                Debug.Log("[TLD] Walk clip found: " + walk.name + " length " + walk.length);
            }
            else
            {
                Debug.LogWarning("[TLD] No walk clip found in Resources/Models. Falling back to procedural legs.");
                Transform[] all = GetComponentsInChildren<Transform>();
                for (int i = 0; i < all.Length; i++)
                {
                    string n = all[i].name.ToLowerInvariant();
                    if (legL == null && n.Contains("leftupleg")) legL = all[i];
                    else if (legR == null && n.Contains("rightupleg")) legR = all[i];
                    else if (kneeL == null && n.Contains("leftleg")) kneeL = all[i];
                    else if (kneeR == null && n.Contains("rightleg")) kneeR = all[i];
                    else if (armL == null && n.Contains("leftarm")) armL = all[i];
                    else if (armR == null && n.Contains("rightarm")) armR = all[i];
                    else if (hips == null && n.Contains("hips")) hips = all[i];
                }
            }
            if (idle != null)
            {
                idle.wrapMode = WrapMode.Loop;
                anim.AddClip(idle, idle.name);
            }

            try { Input.GetAxis("Mouse X"); }
            catch { hasMouseAxes = false; Debug.LogWarning("[TLD] Mouse axes missing, using raw mouse delta."); }
            lastMouse = Input.mousePosition;
        }

        public void AttachCamera(Camera camera)
        {
            cam = camera.transform;
            yaw = transform.eulerAngles.y;
            UpdateCamera(true);
        }

        void Update()
        {
            if (cam == null) return;
            ReadLook();
            Move();
            Animate();
            UpdateCamera(false);
        }

        void ReadLook()
        {
            float dx = 0f, dy = 0f;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                if (hasMouseAxes)
                {
                    dx = Input.GetAxis("Mouse X") * mouseSensitivity;
                    dy = Input.GetAxis("Mouse Y") * mouseSensitivity;
                }
                else
                {
                    Vector3 m = Input.mousePosition;
                    dx = (m.x - Screen.width * 0.5f) * 0.05f;
                    dy = (m.y - Screen.height * 0.5f) * 0.05f;
                }
            }
            yaw += dx;
            pitch -= dy;
            pitch = Mathf.Clamp(pitch, -25f, 55f);
        }

        void Move()
        {
            float h = 0f, v = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;

            Vector3 input = new Vector3(h, 0f, v);
            if (input.sqrMagnitude > 1f) input.Normalize();

            bool running = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float targetSpeed = running ? runSpeed : walkSpeed;

            Quaternion camYaw = Quaternion.Euler(0f, yaw, 0f);
            Vector3 wish = camYaw * input * targetSpeed;
            planarVelocity = Vector3.Lerp(planarVelocity, wish, acceleration * Time.deltaTime);

            if (planarVelocity.sqrMagnitude > 0.02f)
            {
                Quaternion want = Quaternion.LookRotation(planarVelocity.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, want, turnSpeed * Time.deltaTime);
            }

            if (cc != null && cc.enabled)
            {
                if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
                verticalVelocity += gravity * Time.deltaTime;
                Vector3 motion = planarVelocity;
                motion.y = verticalVelocity;
                cc.Move(motion * Time.deltaTime);

                Vector3 p = transform.position;
                p.x = Mathf.Clamp(p.x, minX, maxX);
                if (p.y < -5f) { p.y = 1.2f; p.x = -26f; p.z = 0f; }
                transform.position = p;
            }

            currentSpeed = planarVelocity.magnitude;
        }

        void Animate()
        {
            if (walkClip == null)
            {
                AnimateProcedural();
                return;
            }
            if (anim == null) return;
            AnimationState st = anim[walkClip];
            if (st == null) return;
            float s = Mathf.Clamp(currentSpeed / walkSpeed, 0f, 2.6f);
            st.speed = Mathf.Max(0.12f, s);
            st.weight = Mathf.Clamp01(currentSpeed * 2.5f + 0.15f);
        }

        /// Last-resort gait: swings the upper legs and arms with the character's speed so a
        /// missing clip degrades to something that reads as walking, not a T-pose sliding.
        void AnimateProcedural()
        {
            if (legL == null) return;
            float speed01 = Mathf.Clamp01(currentSpeed / runSpeed);
            stride += Time.deltaTime * Mathf.Lerp(1.6f, 6.4f, speed01);
            float swing = Mathf.Sin(stride) * Mathf.Lerp(0f, 34f, speed01);
            float knee = Mathf.Max(0f, Mathf.Sin(stride + 1.2f)) * Mathf.Lerp(0f, 42f, speed01);
            legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (kneeL != null) kneeL.localRotation = Quaternion.Euler(-knee, 0f, 0f);
            if (kneeR != null) kneeR.localRotation = Quaternion.Euler(-Mathf.Max(0f, Mathf.Sin(stride + 1.2f + 3.14159f)) * Mathf.Lerp(0f, 42f, speed01), 0f, 0f);
            if (armL != null) armL.localRotation = Quaternion.Euler(-swing * 0.6f, 0f, 0f);
            if (armR != null) armR.localRotation = Quaternion.Euler(swing * 0.6f, 0f, 0f);
        }

        void UpdateCamera(bool instant)
        {
            if (cam == null) return;
            float dist = 2.9f;
            float height = 1.62f;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = transform.position + Vector3.up * height;
            Vector3 back = rot * new Vector3(0f, 0f, -dist);
            Vector3 pos = focus + back + Vector3.up * (pitch * -0.004f);
            // FIXES 7: no collision meant the camera passed through the house walls. Cast from
            // the head to where the camera wants to be and stop at whatever is in the way.
            Vector3 dir = pos - focus;
            float len = dir.magnitude;
            if (len > 0.01f)
            {
                RaycastHit hit;
                if (Physics.SphereCast(focus, 0.2f, dir.normalized, out hit, len, ~0, QueryTriggerInteraction.Ignore))
                {
                    pos = focus + dir.normalized * Mathf.Max(0.35f, hit.distance - 0.05f);
                }
            }
            if (instant) cam.position = pos;
            else cam.position = Vector3.Lerp(cam.position, pos, 1f - Mathf.Exp(-12f * Time.deltaTime));
            cam.rotation = rot;
        }

        void LateUpdate()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
