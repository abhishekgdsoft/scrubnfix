using UnityEngine;

namespace CrazyRepair.Radio
{
    /// <summary>
    /// Drives vacuum tube emissive glow on Retro Radio:
    /// Tube_2 flickers burnt-red while broken, then switches to healthy warm amber once replaced.
    /// </summary>
    public class RadioGlowController : MonoBehaviour
    {
        private Renderer tube1Renderer;
        private Renderer tube2Renderer;
        private bool tube2Fixed;
        private bool poweredOn;
        private MaterialPropertyBlock mpb1;
        private MaterialPropertyBlock mpb2;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static readonly Color BurntRed = new Color(0.85f, 0.08f, 0.06f, 1f);
        private static readonly Color WarmAmber = new Color(1.00f, 0.56f, 0.14f, 1f);

        public void Initialize(RadioController radio)
        {
            if (radio == null) return;
            tube1Renderer = radio.Tube1Glow != null ? radio.Tube1Glow.GetComponent<Renderer>() : null;
            tube2Renderer = radio.Tube2Glow != null ? radio.Tube2Glow.GetComponent<Renderer>() : null;
            mpb1 = new MaterialPropertyBlock();
            mpb2 = new MaterialPropertyBlock();
            tube2Fixed = false;
            poweredOn = false;
            ApplyGlow(tube1Renderer, mpb1, WarmAmber * 0.55f);
            ApplyGlow(tube2Renderer, mpb2, BurntRed * 0.85f);
        }

        public void SetTube2Fixed(bool isFixed)
        {
            tube2Fixed = isFixed;
            if (isFixed)
                ApplyGlow(tube2Renderer, mpb2, WarmAmber * 0.75f);
        }

        public void SetPoweredOn(bool on)
        {
            poweredOn = on;
            if (on)
            {
                ApplyGlow(tube1Renderer, mpb1, WarmAmber * 1.45f);
                ApplyGlow(tube2Renderer, mpb2, WarmAmber * 1.45f);
            }
        }

        private void Update()
        {
            if (!tube2Fixed && tube2Renderer != null)
            {
                float flicker = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11.5f) * Mathf.Cos(Time.unscaledTime * 5.2f));
                ApplyGlow(tube2Renderer, mpb2, BurntRed * (0.4f + flicker * 1.1f));
            }
            else if (poweredOn)
            {
                float breathe = 1.25f + 0.22f * Mathf.Sin(Time.unscaledTime * 2.6f);
                ApplyGlow(tube1Renderer, mpb1, WarmAmber * breathe);
                ApplyGlow(tube2Renderer, mpb2, WarmAmber * breathe);
            }
        }

        private static void ApplyGlow(Renderer r, MaterialPropertyBlock mpb, Color col)
        {
            if (r == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionColorId, col);
            mpb.SetColor(BaseColorId, new Color(Mathf.Clamp01(col.r), Mathf.Clamp01(col.g), Mathf.Clamp01(col.b), 0.90f));
            r.SetPropertyBlock(mpb);
        }
    }
}
