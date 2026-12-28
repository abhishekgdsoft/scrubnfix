using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Displays pulsing indicator dots over unseen defects during INSPECT & REPAIR.
    /// </summary>
    public class InspectHints : MonoBehaviour
    {
        private readonly Dictionary<string, GameObject> dots = new Dictionary<string, GameObject>();
        private GameObject reassembleBeacon;

        public void CreateDotForClean(string id, Transform target)
        {
            CreateDotInternal("clean_" + id, target, new Color(1.0f, 0.80f, 0.14f, 1f), false);
        }

        public void SetCleanDotsVisible(bool visible)
        {
            foreach (var kvp in dots)
            {
                if (kvp.Key.StartsWith("clean_") && kvp.Value != null)
                    kvp.Value.SetActive(visible);
            }
        }

        public void CreateDotForKnob(string id, Transform target)
        {
            CreateDotInternal("knob_" + id, target, new Color(1.0f, 0.80f, 0.14f, 1f), true);
        }

        public void HideDot(string id)
        {
            if (dots.TryGetValue(id, out GameObject dot) && dot != null)
                dot.SetActive(false);
        }

        public void CreateDotForDefect(string id, Transform target)
        {
            CreateDotInternal(id, target, new Color(0.15f, 0.92f, 1f, 1f), true);
        }

        private void CreateDotInternal(string id, Transform target, Color dotColor, bool startActive)
        {
            if (target == null || dots.ContainsKey(id)) return;
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "HintDot_" + id;
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(target, false);
            dot.transform.localPosition = new Vector3(0f, 0f, -0.008f);
            dot.transform.localScale = Vector3.one * 0.007f;

            Renderer r = dot.GetComponent<Renderer>();
            if (r != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    Material m = new Material(sh);
                    m.color = dotColor;
                    r.sharedMaterial = m;
                }
            }
            dot.SetActive(startActive);
            dots[id] = dot;
        }

        public void MarkSeenOrFixed(string id)
        {
            if (dots.TryGetValue(id, out GameObject dot) && dot != null)
            {
                dot.SetActive(false);
            }
        }

        public void HighlightReassembleTarget(Transform target)
        {
            if (target == null)
            {
                HideReassembleHighlight();
                return;
            }
            if (reassembleBeacon == null)
            {
                reassembleBeacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                reassembleBeacon.name = "ReassembleTargetBeacon";
                Destroy(reassembleBeacon.GetComponent<Collider>());
                Renderer r = reassembleBeacon.GetComponent<Renderer>();
                if (r != null)
                {
                    Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                    if (sh != null)
                    {
                        Material m = new Material(sh);
                        m.color = new Color(0.18f, 0.96f, 0.48f, 1f);
                        r.sharedMaterial = m;
                    }
                }
            }
            reassembleBeacon.transform.SetParent(target, false);
            reassembleBeacon.transform.localPosition = new Vector3(0f, 0.015f, -0.015f);
            reassembleBeacon.SetActive(true);
        }

        public void HideReassembleHighlight()
        {
            if (reassembleBeacon != null)
                reassembleBeacon.SetActive(false);
        }

        private void Update()
        {
            float s = 0.0065f + 0.002f * Mathf.Sin(Time.unscaledTime * 5f);
            foreach (var kvp in dots)
            {
                if (kvp.Value != null && kvp.Value.activeSelf)
                {
                    kvp.Value.transform.localScale = Vector3.one * s;
                }
            }
            if (reassembleBeacon != null && reassembleBeacon.activeSelf)
            {
                float bs = 0.018f + 0.006f * Mathf.Sin(Time.unscaledTime * 6f);
                reassembleBeacon.transform.localScale = Vector3.one * bs;
            }
        }
    }
}
