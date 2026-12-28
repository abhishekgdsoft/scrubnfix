using CrazyRepair.Clock;
using CrazyRepair.Managers;
using CrazyRepair.Repair;
using CrazyRepair.Repair.Cleaning;
using UnityEngine;

namespace CrazyRepair.BrickGameV2
{
    /// <summary>
    /// Bridges Clock's SpongeTool & WorkshopToolStageRotator movement onto Brick Game's
    /// progressive UV-mask CleanableComponent during the Clean phase, keeping Clock's sponge feel
    /// (squish + foam particles + scrub haptics).
    /// </summary>
    public class BrickGameCloneSpongeBridge : MonoBehaviour
    {
        [SerializeField] private SpongeTool spongeTool;
        [SerializeField] private WorkshopToolStageRotator stageRotator;
        [SerializeField] private BrickGameClockCloneStateMachine stateMachine;
        [SerializeField] private float brushRadius = 0.24f;
        [SerializeField] private float brushStrength = 0.80f;
        [SerializeField] private float minMoveStep = 0.002f;

        private Camera cachedCam;
        private Vector3 lastScrubPos;
        private bool hasLastScrubPos;
        private ParticleSystem foamParticles;
        private float hapticCooldown;

        public void Configure(SpongeTool sponge, WorkshopToolStageRotator rotator, BrickGameClockCloneStateMachine sm)
        {
            spongeTool = sponge;
            stageRotator = rotator;
            stateMachine = sm;
        }

        private void OnDisable()
        {
            hasLastScrubPos = false;
            if (foamParticles != null && foamParticles.isPlaying)
                foamParticles.Stop();
        }

        private void Update()
        {
            if (hapticCooldown > 0f) hapticCooldown -= Time.unscaledDeltaTime;

            if (spongeTool == null || !spongeTool.IsActiveTool || stateMachine == null)
            {
                hasLastScrubPos = false;
                return;
            }

            if (stageRotator != null && !stageRotator.IsMovingTool)
            {
                hasLastScrubPos = false;
                return;
            }

            CleanableComponent target = stateMachine.GetCenteredCleanable();
            if (target == null || target.IsCleanComplete) return;

            if (cachedCam == null) cachedCam = Camera.main;
            if (cachedCam == null) return;

            Vector3 spongeCenter = transform.position + new Vector3(0f, 0.015f, 0f);
            if (hasLastScrubPos && Vector3.Distance(spongeCenter, lastScrubPos) < minMoveStep)
                return;

            Vector3[] offsets =
            {
                Vector3.zero,
                new Vector3(0.012f, 0f, 0f),
                new Vector3(-0.012f, 0f, 0f),
                new Vector3(0f, 0.012f, 0f),
                new Vector3(0f, -0.012f, 0f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 samplePt = spongeCenter + offsets[i];
                Ray scrubRay = new Ray(cachedCam.transform.position, (samplePt - cachedCam.transform.position).normalized);
                if (target.TryScrubAlongRay(scrubRay, 5f, brushRadius, brushStrength, out Vector3 hitPoint, out Vector3 hitNormal))
                {
                    if (Vector3.Distance(spongeCenter, hitPoint) <= 0.11f)
                    {
                        lastScrubPos = spongeCenter;
                        hasLastScrubPos = true;
                        EmitFoamAt(hitPoint + hitNormal * 0.005f);
                        if (Application.isPlaying && hapticCooldown <= 0f)
                        {
                            hapticCooldown = 0.14f;
                            RepairAudioManager.EnsureInstance().PlaySpongeScrub();
                            HapticFeedbackManager.EnsureInstance().PlayScrubTick();
                        }
                        break;
                    }
                }
            }
        }

        private void EmitFoamAt(Vector3 worldPos)
        {
            if (foamParticles == null)
            {
                GameObject psGo = new GameObject("BrickCloneSpongeFoam");
                psGo.transform.SetParent(transform, false);
                foamParticles = psGo.AddComponent<ParticleSystem>();
                var main = foamParticles.main;
                main.startLifetime = 0.45f;
                main.startSpeed = 0.04f;
                main.startSize = 0.010f;
                main.startColor = new Color(1f, 1f, 1f, 0.85f);
                main.maxParticles = 30;
                main.playOnAwake = false;
                var emission = foamParticles.emission;
                emission.enabled = false;
            }
            foamParticles.transform.position = worldPos;
            foamParticles.Emit(3);
        }
    }
}
