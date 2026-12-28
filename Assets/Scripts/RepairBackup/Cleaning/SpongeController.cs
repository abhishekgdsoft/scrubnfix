using TMPro;
using UnityEngine;

namespace CrazyRepair.RepairBackup.Cleaning
{
    /// <summary>
    /// Controls the 3D Cleaning Sponge interaction:
    /// detects surface contact on CleanableComponent while dragging, converts contact to UV,
    /// stamps soft circular brush strokes along the sponge path, and emits subtle foam bubbles.
    /// </summary>
    public class SpongeController : MonoBehaviour
    {
        [SerializeField] private CleanableComponent targetCleanable;
        [SerializeField] private WorkshopToolStageRotator stageRotator;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private float brushRadius = 0.22f;
        [SerializeField] private float brushStrength = 1.0f;
        [SerializeField] private float minMoveStep = 0.002f;

        private Vector3 lastScrubWorldPos;
        private bool hasLastScrubPos;
        private ParticleSystem foamParticles;
        private Camera cachedCam;

        public void Configure(CleanableComponent cleanable, WorkshopToolStageRotator rotator, TextMeshProUGUI hintText)
        {
            if (targetCleanable != null)
            {
                targetCleanable.OnProgressChanged -= HandleProgressChanged;
                targetCleanable.OnCleaningCompleted -= HandleCleaningCompleted;
            }

            targetCleanable = cleanable;
            stageRotator = rotator;
            statusText = hintText;

            if (targetCleanable != null)
            {
                targetCleanable.OnProgressChanged += HandleProgressChanged;
                targetCleanable.OnCleaningCompleted += HandleCleaningCompleted;
            }

            EnsureFoamParticles();
        }

        private void OnEnable()
        {
            cachedCam = Camera.main;
            hasLastScrubPos = false;
        }

        private void OnDisable()
        {
            hasLastScrubPos = false;
            if (foamParticles != null && foamParticles.isPlaying)
                foamParticles.Stop();
        }

        private void OnDestroy()
        {
            if (targetCleanable != null)
            {
                targetCleanable.OnProgressChanged -= HandleProgressChanged;
                targetCleanable.OnCleaningCompleted -= HandleCleaningCompleted;
            }
        }

        private void Update()
        {
            if (targetCleanable == null || targetCleanable.IsCleanComplete) return;
            if (stageRotator != null && !stageRotator.IsMovingTool)
            {
                hasLastScrubPos = false;
                return;
            }

            if (cachedCam == null) cachedCam = Camera.main;
            if (cachedCam == null) return;

            Vector3 spongeCenter = transform.position + new Vector3(0f, 0.015f, 0f);
            if (hasLastScrubPos && Vector3.Distance(spongeCenter, lastScrubWorldPos) < minMoveStep)
                return;

            // Cast ray from camera through the sponge center (plus small radial offsets around cutouts)
            Vector3[] offsets =
            {
                Vector3.zero,
                new Vector3(0.010f, 0f, 0f),
                new Vector3(-0.010f, 0f, 0f),
                new Vector3(0f, 0.010f, 0f),
                new Vector3(0f, -0.010f, 0f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 samplePt = spongeCenter + offsets[i];
                Vector3 dirToSponge = (samplePt - cachedCam.transform.position).normalized;
                Ray scrubRay = new Ray(cachedCam.transform.position, dirToSponge);

                if (targetCleanable.TryScrubAlongRay(scrubRay, 5f, brushRadius, brushStrength, out Vector3 hitPoint, out Vector3 hitNormal))
                {
                    if (Vector3.Distance(spongeCenter, hitPoint) <= 0.09f)
                    {
                        lastScrubWorldPos = spongeCenter;
                        hasLastScrubPos = true;
                        EmitFoamAt(hitPoint + hitNormal * 0.005f);
                        if (Application.isPlaying)
                            CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayScrubTick();
                        break;
                    }
                }
            }
        }

        public void SetTargetCleanable(CleanableComponent cleanable)
        {
            if (targetCleanable != null)
            {
                targetCleanable.OnProgressChanged -= HandleProgressChanged;
                targetCleanable.OnCleaningCompleted -= HandleCleaningCompleted;
            }

            targetCleanable = cleanable;
            hasLastScrubPos = false;

            if (targetCleanable != null)
            {
                targetCleanable.OnProgressChanged += HandleProgressChanged;
                targetCleanable.OnCleaningCompleted += HandleCleaningCompleted;
                if (statusText != null && gameObject.activeInHierarchy)
                {
                    statusText.text = targetCleanable.IsCleanComplete
                        ? $"{targetCleanable.ComponentDisplayName} Clean! 100%"
                        : $"{targetCleanable.ComponentDisplayName} Cleaning: {targetCleanable.CleanedPercent}%";
                }
            }
        }

        private void HandleProgressChanged(int percent)
        {
            if (statusText != null && gameObject.activeInHierarchy && targetCleanable != null)
                statusText.text = $"{targetCleanable.ComponentDisplayName} Cleaning: {percent}%";
        }

        private void HandleCleaningCompleted(CleanableComponent comp)
        {
            if (Application.isPlaying) CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayCleanCompleteDing();
            if (statusText != null && gameObject.activeInHierarchy && comp != null)
                statusText.text = $"{comp.ComponentDisplayName} Clean! 100%";
        }

        private void EnsureFoamParticles()
        {
            if (foamParticles != null) return;

            GameObject psGo = new GameObject("SpongeFoamParticles");
            psGo.transform.SetParent(transform, false);
            foamParticles = psGo.AddComponent<ParticleSystem>();
            foamParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = foamParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = 0.45f;
            main.startSpeed = 0.03f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
            main.startColor = new Color(0.90f, 0.98f, 1f, 0.78f);
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = foamParticles.emission;
            emission.enabled = false;

            var shape = foamParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.012f;

            var sizeOverLife = foamParticles.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve curve = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (unlit != null)
            {
                Material m = new Material(unlit);
                m.color = new Color(0.92f, 0.98f, 1f, 0.8f);
                psr.sharedMaterial = m;
            }
        }

        private void EmitFoamAt(Vector3 worldPos)
        {
            if (Application.isPlaying) CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlaySpongeScrub();
            if (foamParticles == null) return;
            foamParticles.transform.position = worldPos;
            foamParticles.Emit(2);
        }
    }
}
