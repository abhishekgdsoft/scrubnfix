using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.Radio
{
    /// <summary>
    /// Radio-only Option C Hybrid clearance helper (leaves Brick Game / Clock scripts untouched).
    /// Ensures Radio's Screwdriver and Sponge physically hover cleanly above the Radio cabinet
    /// AND all detached Radio parts (Back_Panel_Plate, Dial_Glass, Volume_Knob, etc.),
    /// complementing the dedicated WorkshopTools URP Overlay camera.
    /// </summary>
    public class RadioToolClearance : MonoBehaviour
    {
        [SerializeField] private Transform radioRoot;
        [SerializeField] private bool isScrewdriver;
        [SerializeField] private float extraHoverGap = 0.012f;

        private readonly List<Renderer> trackedParts = new List<Renderer>();
        private float nextCacheRefresh;
        private bool hasOverlayCamera;

        public void Configure(Transform radio, bool screwdriver)
        {
            radioRoot = radio;
            isScrewdriver = screwdriver;
            hasOverlayCamera = GameObject.Find("RadioToolOverlayCamera") != null;
            RefreshTrackedRenderers();
        }

        private void Awake()
        {
            hasOverlayCamera = GameObject.Find("RadioToolOverlayCamera") != null;
        }

        public void RegisterDetachedPart(Transform part)
        {
            if (part == null) return;
            MeshRenderer[] mrs = part.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i] != null && !trackedParts.Contains(mrs[i]))
                    trackedParts.Add(mrs[i]);
            }
        }

        private void RefreshTrackedRenderers()
        {
            trackedParts.Clear();
            if (radioRoot == null) return;
            MeshRenderer[] mrs = radioRoot.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < mrs.Length; i++)
            {
                MeshRenderer mr = mrs[i];
                if (mr == null || mr.name.Contains("Ghost") || mr.name.Contains("Dot") || mr.name.Contains("Ring") || mr.name.Contains("Antenna"))
                    continue;
                trackedParts.Add(mr);
            }
        }

        private void LateUpdate()
        {
            if (!gameObject.activeInHierarchy) return;
            // When RadioToolOverlayCamera renders the WorkshopTools layer on top,
            // zero visual clipping is already guaranteed — never shove Y sky-high above the Radio
            // or the tool will drift off the finger and stop moving toward bottom screws.
            if (hasOverlayCamera) return;
            if (Time.unscaledTime >= nextCacheRefresh)
            {
                nextCacheRefresh = Time.unscaledTime + 0.5f;
                if (trackedParts.Count == 0 && radioRoot != null)
                    RefreshTrackedRenderers();
            }

            Bounds toolBounds = default;
            bool hasTool = false;
            MeshRenderer[] ownMrs = GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < ownMrs.Length; i++)
            {
                if (ownMrs[i] == null || !ownMrs[i].enabled) continue;
                if (!hasTool) { toolBounds = ownMrs[i].bounds; hasTool = true; }
                else toolBounds.Encapsulate(ownMrs[i].bounds);
            }
            if (!hasTool) return;

            float bottomExtent = Mathf.Clamp(transform.position.y - toolBounds.min.y, 0f, 0.08f);
            float highestY = float.NegativeInfinity;

            for (int i = 0; i < trackedParts.Count; i++)
            {
                Renderer r = trackedParts[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                if (toolBounds.max.x >= b.min.x && toolBounds.min.x <= b.max.x &&
                    toolBounds.max.z >= b.min.z && toolBounds.min.z <= b.max.z)
                {
                    if (b.max.y > highestY)
                        highestY = b.max.y;
                }
            }

            if (highestY <= float.NegativeInfinity) return;

            float clearance = isScrewdriver
                ? 0.016f + Mathf.Min(0.016f, bottomExtent * 0.35f)
                : bottomExtent + extraHoverGap;
            float minY = highestY + clearance;
            if (transform.position.y < minY)
            {
                Vector3 p = transform.position;
                p.y = minY;
                transform.position = p;
            }
        }
    }
}
