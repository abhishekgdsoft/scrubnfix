using System.Collections.Generic;
using CrazyRepair.Managers;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Active Cleaning Sponge tool for the Twin-Bell Clock level:
    /// - Scrubs back & forth on dirty parts (WipeCleaner 0..1).
    /// - Squishes per stroke and emits pooled soap-bubble particles.
    /// - Jiggles + hints if used on a non-cleanable object.
    /// </summary>
    public class SpongeTool : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private PartMover partMover;
        [SerializeField] private float cleanRatePerMeter = 2.8f;

        public bool IsActiveTool { get; set; }

        private System.Action<string> onWrongTargetHint;
        [SerializeField] private HandInputController handInput;
        private bool isDraggingSponge;

        private void Awake()
        {
            if (handInput == null) handInput = FindFirstObjectByType<HandInputController>();
        }
        private Vector2 prevPointerPos;
        private Vector3 baseScale = Vector3.one;
        private readonly Queue<ParticleSystem> bubblePool = new Queue<ParticleSystem>();
        private float squishTimer;
        private float scrubHapticCooldown;
        private float blockedHintCooldown;
        private System.Func<bool> canCleanCheck;
        private System.Func<Transform> getCenterRootCallback;
        private System.Action<string> onCleanBlocked;

        public void SetCleanGate(System.Func<bool> canClean, System.Func<Transform> getCenterRoot, System.Action<string> blockedCallback = null)
        {
            canCleanCheck = canClean;
            getCenterRootCallback = getCenterRoot;
            onCleanBlocked = blockedCallback;
        }

        public void Configure(Camera cam, PartMover mover, System.Action<string> wrongHintCallback, HandInputController hand = null)
        {
            worldCamera = cam;
            partMover = mover;
            onWrongTargetHint = wrongHintCallback;
            handInput = hand;
            baseScale = transform.localScale;
        }

        private void Update()
        {
            if (scrubHapticCooldown > 0f)
                scrubHapticCooldown -= Time.unscaledDeltaTime;
            if (blockedHintCooldown > 0f)
                blockedHintCooldown -= Time.unscaledDeltaTime;

            if (squishTimer > 0f)
            {
                squishTimer -= Time.unscaledDeltaTime;
                float s = 1f - Mathf.Sin(Mathf.Clamp01(squishTimer / 0.16f) * Mathf.PI) * 0.18f;
                transform.localScale = new Vector3(baseScale.x * (2f - s), baseScale.y * s, baseScale.z * (2f - s));
            }
            else
            {
                transform.localScale = baseScale;
            }

            if (!IsActiveTool) return;
            Pointer ptr = Pointer.current;
            if (ptr == null) return;
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return;

            Vector2 pos = ptr.position.ReadValue();
            if (ptr.press.wasPressedThisFrame)
            {
                if (UnityEngine.EventSystems.EventSystem.current != null &&
                    UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                    return;

                prevPointerPos = pos;
                Ray ray = cam.ScreenPointToRay(pos);
                if (Physics.Raycast(ray, out RaycastHit hit, 10f))
                {
                    bool hitSelf = hit.transform.IsChildOf(transform);
                    bool hitDirty = hit.transform.GetComponentInParent<WipeCleaner>() != null;
                    if (hitSelf || hitDirty)
                    {
                        isDraggingSponge = true;
                        if (handInput != null) handInput.IsToolBusy = true;
                    }
                    else
                    {
                        isDraggingSponge = false;
                        if (handInput != null) handInput.IsToolBusy = false;
                    }
                }
            }
            else if (ptr.press.isPressed && isDraggingSponge)
            {
                float pixelMove = Vector2.Distance(pos, prevPointerPos);
                prevPointerPos = pos;
                if (pixelMove < 2f) return;

                // Block cleaning completely until Clock disassembly & repairs finish (ClockPhase.Clean)
                if (canCleanCheck != null && !canCleanCheck())
                {
                    if (blockedHintCooldown <= 0f)
                    {
                        blockedHintCooldown = 1.2f;
                        if (Application.isPlaying)
                        {
                            try
                            {
                                HapticFeedbackManager.EnsureInstance().PlayError();
                                RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
                            }
                            catch { }
                        }
                        if (onCleanBlocked != null) onCleanBlocked.Invoke("First disassemble the Clock!");
                        else onWrongTargetHint?.Invoke("First disassemble the Clock!");
                    }
                    return;
                }

                // Direct physical contact with Main Work Center ONLY (no remote cleaning, no backside/parked bleed)
                Transform centerRoot = getCenterRootCallback != null ? getCenterRootCallback() : null;
                Vector3 spongeCenter = transform.position + new Vector3(0f, 0.01f, 0f);
                Ray ray = new Ray(cam.transform.position, (spongeCenter - cam.transform.position).normalized);
                RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                for (int i = 0; i < hits.Length; i++)
                {
                    Transform ht = hits[i].transform;
                    if (ht == null || ht.IsChildOf(transform)) continue;

                    // Stop at the first solid surface hit so sponge never passes through to clean hidden backside parts
                    bool frontFacing = Vector3.Dot(hits[i].normal, -ray.direction) > 0.15f;
                    bool inPhysicalRange = Vector3.Distance(spongeCenter, hits[i].point) <= 0.055f;
                    WipeCleaner cleaner = ht.GetComponentInParent<WipeCleaner>();
                    bool inCenter = centerRoot == null || (cleaner != null && (cleaner.transform == centerRoot || cleaner.transform.IsChildOf(centerRoot)));

                    if (cleaner != null && !cleaner.IsCleaned && frontFacing && inPhysicalRange && inCenter)
                    {
                        float strokeAmount = (pixelMove / Mathf.Max(400f, Screen.width)) * cleanRatePerMeter;
                        cleaner.AddScrubAmount(strokeAmount);
                        ScrubSiblingSubParts(cleaner, strokeAmount);
                        squishTimer = 0.16f;
                        SpawnPooledBubbles(hits[i].point + hits[i].normal * 0.006f);
                        if (Application.isPlaying && scrubHapticCooldown <= 0f)
                        {
                            scrubHapticCooldown = 0.14f;
                            try
                            {
                                RepairAudioManager.EnsureInstance().PlaySpongeScrub();
                                HapticFeedbackManager.EnsureInstance().PlayScrubTick();
                            }
                            catch { }
                        }
                    }
                    break;
                }
            }
            else if (ptr.press.wasReleasedThisFrame)
            {
                isDraggingSponge = false;
                if (handInput != null) handInput.IsToolBusy = false;
            }
        }

        private void LateUpdate()
        {
            if (!IsActiveTool) return;
            Vector3 wp = transform.position;
            float clampedX = Mathf.Clamp(wp.x, -0.135f, 0.135f);
            float clampedZ = Mathf.Clamp(wp.z, -0.155f, 0.195f);
            Vector3 delta = new Vector3(clampedX - wp.x, 0f, clampedZ - wp.z);
            if (delta.sqrMagnitude > 0.000001f)
            {
                if (transform.parent != null)
                    transform.parent.position += delta;
                else
                    transform.position += delta;
            }
        }

        private static void ScrubSiblingSubParts(WipeCleaner primary, float strokeAmount)
        {
            string n = primary.gameObject.name;
            if (n == "Rear_Shell")
            {
                ScrubNamedSibling(primary.transform.parent, "Knob_Time", strokeAmount);
                ScrubNamedSibling(primary.transform.parent, "Knob_Alarm", strokeAmount);
            }
            else if (n == "Bell_Left")
            {
                ScrubNamedSibling(primary.transform.parent, "Bell_Right", strokeAmount);
            }
            else if (n == "Bell_Right")
            {
                ScrubNamedSibling(primary.transform.parent, "Bell_Left", strokeAmount);
            }
        }

        private static void ScrubNamedSibling(Transform parent, string siblingName, float strokeAmount)
        {
            if (parent == null) return;
            Transform sib = parent.Find(siblingName);
            if (sib == null) return;
            WipeCleaner wc = sib.GetComponent<WipeCleaner>();
            if (wc != null && !wc.IsCleaned) wc.AddScrubAmount(strokeAmount);
        }

        private float SampleSurfaceY(Vector3 worldXZ)
        {
            float highestY = 0.055f;
            Ray downRay = new Ray(new Vector3(worldXZ.x, 0.6f, worldXZ.z), Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(downRay, 1.0f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.IsChildOf(transform)) continue;
                if (hits[i].point.y + 0.012f > highestY)
                    highestY = hits[i].point.y + 0.012f;
            }
            return highestY;
        }

        private void SpawnPooledBubbles(Vector3 worldPos)
        {
            ParticleSystem ps = bubblePool.Count > 0 ? bubblePool.Dequeue() : CreateBubbleSystem();
            ps.transform.position = worldPos;
            ps.gameObject.SetActive(true);
            ps.Play();
            StartCoroutine(ReturnBubbleAfter(ps, 0.7f));
        }

        private System.Collections.IEnumerator ReturnBubbleAfter(ParticleSystem ps, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (ps != null)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.gameObject.SetActive(false);
                bubblePool.Enqueue(ps);
            }
        }

        private ParticleSystem CreateBubbleSystem()
        {
            GameObject go = new GameObject("PooledSoapBubbles");
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.55f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f);
            main.startColor = new Color(0.85f, 0.96f, 1f, 0.85f);
            main.maxParticles = 12;
            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.012f;
            return ps;
        }
    }
}
