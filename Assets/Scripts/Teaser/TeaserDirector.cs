using System.Collections;
using System.Collections.Generic;
using CrazyRepair.Managers;
using CrazyRepair.Repair;
using CrazyRepair.Repair.Cleaning;
using TMPro;
using UnityEngine;

namespace CrazyRepair.Teaser
{
    /// <summary>
    /// Non-destructive promotional teaser director for TeaserCaptureScene.unity.
    /// Drives actual Brick Game assets, screw removal, auto-explode, sponge cleaning,
    /// ordered reassembly, power-on, and end card across a ~29s 9:16 portrait sequence.
    /// </summary>
    public class TeaserDirector : MonoBehaviour
    {
        [Header("Scene Rig")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform deviceStage;
        [SerializeField] private MatPlacementManager matPlacement;
        [SerializeField] private GadgetRepairController repairController;
        [SerializeField] private GameObject screwdriverInstance;
        [SerializeField] private GameObject spongeInstance;

        [Header("Lighting")]
        [SerializeField] private Light keyLight;
        [SerializeField] private Light rimLight;

        [Header("UI Overlays")]
        [SerializeField] private CanvasGroup endCardGroup;
        [SerializeField] private CanvasGroup endCardLogoGroup;
        [SerializeField] private CanvasGroup comingSoonGroup;
        [SerializeField] private CanvasGroup fadeOverlayGroup;
        [SerializeField] private TextMeshProUGUI phaseCaptionText;
        [SerializeField] private CanvasGroup phaseCaptionGroup;

        public bool IsFinished { get; private set; }
        public float ElapsedTime { get; private set; }

        private Vector3 camStartPos;
        private Quaternion camStartRot;
        private float camStartFov;

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (screwdriverInstance != null) screwdriverInstance.SetActive(false);
            if (spongeInstance != null) spongeInstance.SetActive(false);
            if (endCardGroup != null) endCardGroup.alpha = 0f;
            if (endCardLogoGroup != null) endCardLogoGroup.alpha = 0f;
            if (comingSoonGroup != null) comingSoonGroup.alpha = 0f;
            if (fadeOverlayGroup != null) fadeOverlayGroup.alpha = 1f;
            if (phaseCaptionGroup != null) phaseCaptionGroup.alpha = 0f;
        }

        private IEnumerator Start()
        {
            // Ensure RepairAudioManager is active and workshop BGM starts cleanly
            RepairAudioManager audioMgr = RepairAudioManager.EnsureInstance();
            audioMgr.PlayWorkshopBGM();

            // Wait 2 frames for BrickGameStateController.Awake & GadgetRepairController.Start
            yield return null;
            yield return null;

            if (repairController != null && repairController.ScrewManager == null)
            {
                BrickGameStateController stateCtrl = deviceStage != null ? deviceStage.GetComponent<BrickGameStateController>() : null;
                Transform liveModel = stateCtrl != null && stateCtrl.ActiveModelInstance != null
                    ? stateCtrl.ActiveModelInstance.transform
                    : deviceStage;
                repairController.InitializeGadget(
                    liveModel,
                    matPlacement,
                    null,
                    stateCtrl != null ? stateCtrl.CleanAssembledPrefab : null);
            }

            StartCoroutine(TrackTimeRoutine());
            yield return StartCoroutine(RunTeaserTimeline());

            IsFinished = true;
            Debug.Log($"[TeaserDirector] TEASER_COMPLETE at {ElapsedTime:F2}s");
        }

        private IEnumerator TrackTimeRoutine()
        {
            while (!IsFinished)
            {
                ElapsedTime += Time.deltaTime;
                yield return null;
            }
        }

        private IEnumerator RunTeaserTimeline()
        {
            // =========================================================================
            // SHOT 1 (0.0s - 3.5s): Dirty Brick Game Console Introduction
            // =========================================================================
            Debug.Log("[TeaserDirector] SHOT 1: Dirty Brick Game Intro");
            SetCaption("FIX IT. CLEAN IT.", 0.35f);
            Vector3 introCamA = new Vector3(0.14f, 0.24f, -0.44f);
            Vector3 introCamB = new Vector3(-0.04f, 0.44f, -0.60f);
            Vector3 deviceFocus = deviceStage != null ? deviceStage.position + new Vector3(0f, 0.02f, 0f) : Vector3.zero;

            StartCoroutine(FadeOverlay(1f, 0f, 0.45f));
            yield return StartCoroutine(MoveCameraRoutine(introCamA, deviceFocus, 36f, introCamB, deviceFocus, 41f, 3.5f));

            // =========================================================================
            // SHOT 2 (3.5s - 8.0s): Screwdriver Removing Screws Individually
            // =========================================================================
            Debug.Log("[TeaserDirector] SHOT 2: Screw Removal");
            SetCaption("UNSCREW", 0.25f);
            Vector3 screwCamA = new Vector3(-0.06f, 0.35f, -0.42f);
            Vector3 screwCamB = new Vector3(0.05f, 0.38f, -0.44f);
            Coroutine camShot2 = StartCoroutine(MoveCameraRoutine(screwCamA, deviceFocus, 38f, screwCamB, deviceFocus, 39f, 4.5f));

            yield return StartCoroutine(AnimateScrewRemovalRoutine(4.5f));
            yield return camShot2;

            // =========================================================================
            // SHOT 3 (8.0s - 12.0s): Automatic Exploded Disassembly
            // =========================================================================
            Debug.Log("[TeaserDirector] SHOT 3: Exploded Disassembly");
            SetCaption("DISASSEMBLE", 0.25f);
            if (screwdriverInstance != null) screwdriverInstance.SetActive(false);

            if (repairController != null && !repairController.HasAutoExploded)
            {
                repairController.TriggerAutoExplode();
            }

            Vector3 explodeCamA = new Vector3(-0.18f, 0.48f, -0.68f);
            Vector3 explodeCamB = new Vector3(0.14f, 0.52f, -0.70f);
            Vector3 matCenter = new Vector3(0f, 0.04f, 0.04f);
            yield return StartCoroutine(MoveCameraRoutine(explodeCamA, matCenter, 44f, explodeCamB, matCenter, 44f, 4.0f));

            // =========================================================================
            // SHOT 4 (12.0s - 17.0s): Sponge Cleaning Dirty Components
            // =========================================================================
            Debug.Log("[TeaserDirector] SHOT 4: Sponge Cleaning");
            SetCaption("SCRUB & CLEAN", 0.25f);
            if (repairController != null)
            {
                repairController.EnterCleaningStage();
            }
            yield return null;

            yield return StartCoroutine(AnimateSpongeCleaningRoutine(5.0f));

            // =========================================================================
            // SHOT 5 (17.0s - 22.0s): Component Reassembly & Screw Tightening
            // =========================================================================
            Debug.Log("[TeaserDirector] SHOT 5: Reassembly & Screw Tightening");
            SetCaption("REASSEMBLE", 0.25f);
            if (spongeInstance != null) spongeInstance.SetActive(false);

            if (repairController != null)
            {
                repairController.BeginReassemblyPhase();
            }

            Vector3 reassembleCamA = new Vector3(0.10f, 0.46f, -0.58f);
            Vector3 reassembleCamB = new Vector3(0.0f, 0.44f, -0.54f);
            Coroutine camShot5 = StartCoroutine(MoveCameraRoutine(reassembleCamA, deviceFocus, 41f, reassembleCamB, deviceFocus, 40f, 5.0f));

            yield return StartCoroutine(AnimateReassemblyAndScrewsRoutine(5.0f));
            yield return camShot5;

            // =========================================================================
            // SHOT 6 (22.0s - 25.0s): Console Powering On
            // =========================================================================
            Debug.Log("[TeaserDirector] SHOT 6: Power On");
            SetCaption("POWER ON!", 0.25f);
            if (screwdriverInstance != null) screwdriverInstance.SetActive(false);

            BrickGameStateController powerStateCtrl = deviceStage != null ? deviceStage.GetComponent<BrickGameStateController>() : null;
            if (powerStateCtrl != null)
            {
                powerStateCtrl.SetState(BrickGameStateController.ConsoleVisualState.CleanAssembled);
            }

            Vector3 powerCamA = new Vector3(0f, 0.38f, -0.48f);
            Vector3 powerCamB = new Vector3(0f, 0.32f, -0.40f);
            Coroutine camShot6 = StartCoroutine(MoveCameraRoutine(powerCamA, deviceFocus, 37f, powerCamB, deviceFocus, 34f, 3.0f));

            yield return new WaitForSeconds(0.25f);
            if (repairController != null)
            {
                repairController.TriggerPowerOn();
            }
            yield return camShot6;

            // =========================================================================
            // SHOT 7 (25.0s - 28.5s): Final Crazy Repair Logo & Coming Soon
            // =========================================================================
            Debug.Log("[TeaserDirector] SHOT 7: Final End Card");
            HideCaption(0.20f);
            RepairAudioManager.EnsureInstance().PlayVictoryFanfare();

            if (endCardGroup != null)
            {
                yield return StartCoroutine(FadeCanvasGroup(endCardGroup, 0f, 1f, 0.35f));
            }
            if (endCardLogoGroup != null)
            {
                StartCoroutine(FadeCanvasGroup(endCardLogoGroup, 0f, 1f, 0.35f));
            }
            yield return new WaitForSeconds(0.35f);
            if (comingSoonGroup != null)
            {
                yield return StartCoroutine(FadeCanvasGroup(comingSoonGroup, 0f, 1f, 0.35f));
            }

            yield return new WaitForSeconds(2.05f);
            yield return StartCoroutine(FadeOverlay(0f, 1f, 0.40f));
        }

        private IEnumerator AnimateScrewRemovalRoutine(float totalDuration)
        {
            ScrewInteractable[] screws = repairController != null && repairController.ScrewManager != null
                ? repairController.GetComponentsInChildren<ScrewInteractable>(true)
                : FindObjectsByType<ScrewInteractable>(FindObjectsSortMode.None);

            if (screws == null || screws.Length == 0)
            {
                yield return new WaitForSeconds(totalDuration);
                yield break;
            }

            if (screwdriverInstance != null)
            {
                screwdriverInstance.SetActive(true);
                screwdriverInstance.transform.localScale = Vector3.one * 0.78f;
            }

            float perScrew = totalDuration / screws.Length;
            RepairAudioManager audioMgr = RepairAudioManager.EnsureInstance();

            for (int i = 0; i < screws.Length; i++)
            {
                ScrewInteractable screw = screws[i];
                if (screw == null) continue;

                Vector3 targetPos = screw.transform.position + new Vector3(0.02f, 0.08f, -0.05f);
                Vector3 startPos = screwdriverInstance != null ? screwdriverInstance.transform.position : targetPos;
                Quaternion targetRot = Quaternion.Euler(48f, -15f, 0f);

                float moveT = Mathf.Min(0.28f, perScrew * 0.30f);
                float t = 0f;
                while (t < moveT)
                {
                    t += Time.deltaTime;
                    if (screwdriverInstance != null)
                    {
                        float p = Mathf.SmoothStep(0f, 1f, t / moveT);
                        screwdriverInstance.transform.position = Vector3.Lerp(startPos, targetPos, p);
                        screwdriverInstance.transform.rotation = Quaternion.Slerp(screwdriverInstance.transform.rotation, targetRot, p);
                    }
                    yield return null;
                }

                // Spin and unscrew
                float spinDur = Mathf.Max(0.35f, perScrew - moveT - 0.15f);
                float st = 0f;
                float tickAccum = 0f;
                while (st < spinDur)
                {
                    st += Time.deltaTime;
                    tickAccum += Time.deltaTime;
                    if (screwdriverInstance != null)
                    {
                        screwdriverInstance.transform.Rotate(Vector3.forward, -840f * Time.deltaTime, Space.Self);
                    }
                    if (tickAccum >= 0.14f)
                    {
                        tickAccum = 0f;
                        audioMgr.PlayRatchetTick();
                    }
                    yield return null;
                }

                screw.ExecuteUnscrew();
                yield return new WaitForSeconds(0.15f);
            }
        }

        private IEnumerator AnimateSpongeCleaningRoutine(float totalDuration)
        {
            CleanableComponent target = repairController != null && repairController.CleaningManager != null
                ? repairController.CleaningManager.ActiveComponent
                : (repairController != null ? repairController.FrontCasingCleanable : null);

            if (target == null)
            {
                target = FindFirstObjectByType<CleanableComponent>();
            }

            Vector3 targetCenter = target != null ? target.transform.position : new Vector3(0f, 0.04f, -0.02f);
            Vector3 cleanCamA = targetCenter + new Vector3(-0.06f, 0.42f, -0.44f);
            Vector3 cleanCamB = targetCenter + new Vector3(0.05f, 0.40f, -0.42f);
            Coroutine camMove = StartCoroutine(MoveCameraRoutine(cleanCamA, targetCenter, 40f, cleanCamB, targetCenter, 38f, totalDuration));

            if (spongeInstance != null)
            {
                spongeInstance.SetActive(true);
                spongeInstance.transform.localScale = Vector3.one * 0.72f;
                spongeInstance.transform.rotation = Quaternion.Euler(18f, 12f, 0f);
            }

            float elapsed = 0f;
            float scrubAudioAccum = 0f;
            RepairAudioManager audioMgr = RepairAudioManager.EnsureInstance();

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;
                scrubAudioAccum += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / totalDuration);

                // Figure-8 / zig-zag scrubbing across the active dirty component
                float xOff = Mathf.Sin(p * Mathf.PI * 6f) * 0.065f;
                float zOff = Mathf.Cos(p * Mathf.PI * 3f) * 0.085f;
                Vector3 scrubPos = targetCenter + new Vector3(xOff, 0.032f, zOff);

                if (spongeInstance != null)
                {
                    spongeInstance.transform.position = scrubPos;
                    spongeInstance.transform.rotation = Quaternion.Euler(16f, Mathf.Sin(p * 18f) * 14f, 0f);
                }

                if (target != null)
                {
                    Ray ray = new Ray(scrubPos + Vector3.up * 0.14f, Vector3.down);
                    target.TryScrubAlongRay(ray, 0.45f, 0.11f, 0.75f, out _, out _);
                }

                if (scrubAudioAccum >= 0.18f)
                {
                    scrubAudioAccum = 0f;
                    audioMgr.PlaySpongeScrub();
                }

                yield return null;
            }

            yield return camMove;
        }

        private IEnumerator AnimateReassemblyAndScrewsRoutine(float totalDuration)
        {
            float partPhaseDur = totalDuration * 0.70f;
            float screwPhaseDur = totalDuration * 0.30f;

            if (repairController != null)
            {
                List<RemovableComponent> sorted = new List<RemovableComponent>(repairController.Components);
                sorted.Sort((a, b) => a.AssemblyOrder.CompareTo(b.AssemblyOrder));

                int totalSteps = sorted.Count + (repairController.CoverController != null ? 1 : 0);
                float perPart = totalSteps > 0 ? partPhaseDur / totalSteps : partPhaseDur;

                for (int i = 0; i < sorted.Count; i++)
                {
                    RemovableComponent comp = sorted[i];
                    if (comp != null && comp.State == RemovableComponent.ComponentState.RemovedOnMat)
                    {
                        Vector3 startPos = comp.transform.position;
                        Vector3 destPos = deviceStage != null ? deviceStage.position + new Vector3(0f, 0.04f, 0f) : Vector3.zero;
                        float t = 0f;
                        float glide = perPart * 0.75f;
                        while (t < glide)
                        {
                            t += Time.deltaTime;
                            comp.transform.position = Vector3.Lerp(startPos, destPos, Mathf.SmoothStep(0f, 1f, t / glide));
                            yield return null;
                        }
                        comp.TryReassemble();
                        yield return new WaitForSeconds(perPart * 0.25f);
                    }
                }

                if (repairController.CoverController != null &&
                    repairController.CoverController.State != GadgetCoverController.CoverState.Closed)
                {
                    yield return new WaitForSeconds(perPart * 0.4f);
                    repairController.CoverController.SnapBackToClosed();
                    yield return new WaitForSeconds(perPart * 0.6f);
                }
            }
            else
            {
                yield return new WaitForSeconds(partPhaseDur);
            }

            // Quick screw tightening pass
            ScrewInteractable[] screws = repairController != null
                ? repairController.GetComponentsInChildren<ScrewInteractable>(true)
                : FindObjectsByType<ScrewInteractable>(FindObjectsSortMode.None);

            if (screws != null && screws.Length > 0)
            {
                if (screwdriverInstance != null)
                {
                    screwdriverInstance.SetActive(true);
                }
                float perScrew = screwPhaseDur / screws.Length;
                for (int i = 0; i < screws.Length; i++)
                {
                    ScrewInteractable screw = screws[i];
                    if (screw == null) continue;
                    if (screwdriverInstance != null)
                    {
                        screwdriverInstance.transform.position = screw.transform.position + new Vector3(0.02f, 0.08f, -0.05f);
                    }
                    screw.ExecuteReinstall();
                    yield return new WaitForSeconds(perScrew);
                }
            }
            else
            {
                yield return new WaitForSeconds(screwPhaseDur);
            }
        }

        private IEnumerator MoveCameraRoutine(
            Vector3 fromPos, Vector3 fromLook, float fromFov,
            Vector3 toPos, Vector3 toLook, float toFov,
            float duration)
        {
            if (mainCamera == null)
            {
                yield return new WaitForSeconds(duration);
                yield break;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.01f, duration)));
                Vector3 pos = Vector3.Lerp(fromPos, toPos, p);
                Vector3 look = Vector3.Lerp(fromLook, toLook, p);
                mainCamera.transform.position = pos;
                mainCamera.transform.LookAt(look);
                mainCamera.fieldOfView = Mathf.Lerp(fromFov, toFov, p);
                yield return null;
            }
        }

        private void SetCaption(string text, float fadeDur)
        {
            if (phaseCaptionText != null) phaseCaptionText.text = text;
            if (phaseCaptionGroup != null) StartCoroutine(FadeCanvasGroup(phaseCaptionGroup, phaseCaptionGroup.alpha, 1f, fadeDur));
        }

        private void HideCaption(float fadeDur)
        {
            if (phaseCaptionGroup != null) StartCoroutine(FadeCanvasGroup(phaseCaptionGroup, phaseCaptionGroup.alpha, 0f, fadeDur));
        }

        private IEnumerator FadeOverlay(float from, float to, float duration)
        {
            if (fadeOverlayGroup == null) yield break;
            yield return StartCoroutine(FadeCanvasGroup(fadeOverlayGroup, from, to, duration));
        }

        private IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
        {
            if (group == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / Mathf.Max(0.01f, duration)));
                yield return null;
            }
            group.alpha = to;
        }
    }
}
