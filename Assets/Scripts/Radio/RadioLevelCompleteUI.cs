using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.Radio
{
    /// <summary>
    /// Exact ScrubNFix cream-notebook Level Complete screen for Level 3: Retro Radio,
    /// matching Brick Game's built RepairCompletePopup (arched stars, tilted Polaroid with
    /// Retro_Radio_HD, Reward pills, golden-bordered green Next Level button with centered
    /// NextLevelContent, and equal orange Home & Replay row).
    /// </summary>
    public class RadioLevelCompleteUI : MonoBehaviour
    {
        [Header("Reused ScrubNFix HD Sprites")]
        [SerializeField] private Sprite notebookBgSprite;
        [SerializeField] private Sprite goldStarSprite;
        [SerializeField] private Sprite polaroidCardSprite;
        [SerializeField] private Sprite radioPreviewSprite;
        [SerializeField] private Sprite cashIconSprite;
        [SerializeField] private Sprite homeIconSprite;
        [SerializeField] private Sprite replayIconSprite;

        private GameObject rootOverlay;
        private Coroutine starRoutine;
        private Coroutine pulseRoutine;
        private Transform nextBtnTf;

        private static Sprite cachedPillSprite;
        private static Sprite cachedGreenBtnSprite;
        private static Sprite cachedOrangeBtnSprite;
        private static Sprite cachedGoldBorderSprite;
        private static Sprite cachedUnderlineSprite;
        private static Sprite cachedPlayTriSprite;

        public void Show(
            int stars,
            int reward,
            TMP_FontAsset normalFont,
            Action onNextLevel,
            Action onHome,
            Action onReplay)
        {
            Canvas canvas = FindTargetCanvas();
            if (canvas == null) return;

            if (rootOverlay != null)
                Destroy(rootOverlay);

            int clampedStars = Mathf.Clamp(stars, 1, 3);

            // 1. Fullscreen dimmed overlay
            rootOverlay = new GameObject("RadioBuiltLevelCompletePopup", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rootOverlay.transform.SetParent(canvas.transform, false);
            rootOverlay.transform.SetAsLastSibling();
            RectTransform overlayRt = rootOverlay.GetComponent<RectTransform>();
            SetFullStretch(overlayRt);
            Image overlayImg = rootOverlay.GetComponent<Image>();
            overlayImg.color = new Color(0.05f, 0.06f, 0.11f, 0.72f);
            overlayImg.raycastTarget = true;

            // 2. CardSlot (matches Brick Game exact proportions)
            GameObject slotGo = new GameObject("CardSlot", typeof(RectTransform));
            slotGo.transform.SetParent(rootOverlay.transform, false);
            RectTransform slotRt = slotGo.GetComponent<RectTransform>();
            SetAnchors(slotRt, new Vector2(0.03f, 0.11f), new Vector2(0.97f, 0.87f));

            // 3. Cream Notebook Card
            GameObject cardGo = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AspectRatioFitter));
            cardGo.transform.SetParent(slotRt, false);
            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            SetFullStretch(cardRt);
            Image cardImg = cardGo.GetComponent<Image>();
            cardImg.sprite = notebookBgSprite;
            cardImg.color = Color.white;
            cardImg.preserveAspect = false;
            cardImg.raycastTarget = true;
            AspectRatioFitter arf = cardGo.GetComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 0.78f;

            // 4. Three Arched Celebration Stars
            Image[] starImgs = new Image[3];
            starImgs[0] = CreateStar(cardRt, "Star1", new Vector2(0.24f, 0.86f), new Vector2(0.415f, 1.01f), clampedStars >= 1);
            starImgs[1] = CreateStar(cardRt, "Star2", new Vector2(0.415f, 0.90f), new Vector2(0.645f, 1.08f), clampedStars >= 2);
            starImgs[2] = CreateStar(cardRt, "Star3", new Vector2(0.645f, 0.86f), new Vector2(0.82f, 1.01f), clampedStars >= 3);

            // 5. Title + Golden Underline
            TextMeshProUGUI titleTmp = CreateText(cardRt, "Title", "Level Complete!", normalFont, FontStyles.Bold, new Color(0.28f, 0.13f, 0.05f, 1f), 42f, TextAlignmentOptions.Center);
            SetAnchors(titleTmp.rectTransform, new Vector2(0.18f, 0.735f), new Vector2(0.88f, 0.845f));
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 34f;
            titleTmp.fontSizeMax = 48f;

            Image underline = CreateImage(cardRt, "TitleGoldUnderline", GetUnderlineSprite(), new Color(1f, 0.72f, 0.08f, 0.95f), false);
            SetAnchors(underline.rectTransform, new Vector2(0.28f, 0.715f), new Vector2(0.78f, 0.735f));

            // 6. Tilted Polaroid with Retro_Radio_HD preview
            Image polaroid = CreateImage(cardRt, "PolaroidPhoto", polaroidCardSprite, Color.white, true);
            SetAnchors(polaroid.rectTransform, new Vector2(0.175f, 0.405f), new Vector2(0.515f, 0.700f));
            polaroid.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);

            Image radioPhoto = CreateImage(polaroid.rectTransform, "RadioPreview", radioPreviewSprite, Color.white, true);
            SetAnchors(radioPhoto.rectTransform, new Vector2(0.12f, 0.24f), new Vector2(0.88f, 0.88f));

            // 7. Cream Reward Box + Pills
            Image rewardBox = CreateImage(cardRt, "RewardPanelBg", GetPillSprite(24), new Color(0.98f, 0.93f, 0.82f, 0.90f), false);
            SetAnchors(rewardBox.rectTransform, new Vector2(0.530f, 0.405f), new Vector2(0.885f, 0.645f));
            rewardBox.type = Image.Type.Sliced;
            Outline boxOutline = rewardBox.gameObject.AddComponent<Outline>();
            boxOutline.effectColor = new Color(0.78f, 0.62f, 0.36f, 0.65f);
            boxOutline.effectDistance = new Vector2(1.5f, -1.5f);

            Image rewardPill = CreateImage(cardRt, "RewardTitlePill", GetPillSprite(30), new Color(0.96f, 0.82f, 0.50f, 1f), false);
            SetAnchors(rewardPill.rectTransform, new Vector2(0.595f, 0.612f), new Vector2(0.820f, 0.678f));
            rewardPill.type = Image.Type.Sliced;
            rewardPill.pixelsPerUnitMultiplier = 1.6f;

            TextMeshProUGUI rewardLbl = CreateText(cardRt, "RewardLabel", "Reward", normalFont, FontStyles.Normal, new Color(0.32f, 0.16f, 0.04f, 1f), 24f, TextAlignmentOptions.Center);
            SetAnchors(rewardLbl.rectTransform, new Vector2(0.595f, 0.612f), new Vector2(0.820f, 0.678f));
            rewardLbl.enableAutoSizing = true;
            rewardLbl.fontSizeMin = 20f;
            rewardLbl.fontSizeMax = 26f;

            Image cashPill = CreateImage(cardRt, "CashValuePill", GetPillSprite(24), new Color(1f, 0.98f, 0.92f, 0.96f), false);
            SetAnchors(cashPill.rectTransform, new Vector2(0.548f, 0.422f), new Vector2(0.700f, 0.482f));
            cashPill.type = Image.Type.Sliced;
            cashPill.pixelsPerUnitMultiplier = 1.8f;

            Image starPill = CreateImage(cardRt, "StarValuePill", GetPillSprite(24), new Color(1f, 0.98f, 0.92f, 0.96f), false);
            SetAnchors(starPill.rectTransform, new Vector2(0.716f, 0.422f), new Vector2(0.868f, 0.482f));
            starPill.type = Image.Type.Sliced;
            starPill.pixelsPerUnitMultiplier = 1.8f;

            Image cashIcon = CreateImage(cardRt, "CashIcon", cashIconSprite, Color.white, true);
            SetAnchors(cashIcon.rectTransform, new Vector2(0.550f, 0.490f), new Vector2(0.698f, 0.598f));

            TextMeshProUGUI cashTxt = CreateText(cardRt, "CashAmount", "+" + reward, normalFont, FontStyles.Normal, new Color(0.13f, 0.47f, 0.14f, 1f), 26f, TextAlignmentOptions.Center);
            SetAnchors(cashTxt.rectTransform, new Vector2(0.548f, 0.422f), new Vector2(0.700f, 0.482f));
            cashTxt.enableAutoSizing = true;
            cashTxt.fontSizeMin = 22f;
            cashTxt.fontSizeMax = 29f;

            Image starIcon = CreateImage(cardRt, "StarIcon", goldStarSprite, Color.white, true);
            SetAnchors(starIcon.rectTransform, new Vector2(0.718f, 0.490f), new Vector2(0.866f, 0.598f));

            TextMeshProUGUI starTxt = CreateText(cardRt, "StarAmount", "+" + clampedStars, normalFont, FontStyles.Normal, new Color(0.60f, 0.36f, 0.04f, 1f), 26f, TextAlignmentOptions.Center);
            SetAnchors(starTxt.rectTransform, new Vector2(0.716f, 0.422f), new Vector2(0.868f, 0.482f));
            starTxt.enableAutoSizing = true;
            starTxt.fontSizeMin = 22f;
            starTxt.fontSizeMax = 29f;

            // 8. Golden-bordered Primary Green Next Level Button with Centered NextLevelContent
            Image goldBorder = CreateImage(cardRt, "NextLevelGoldBorder", GetGoldBorderSprite(), Color.white, false);
            SetAnchors(goldBorder.rectTransform, new Vector2(0.148f, 0.205f), new Vector2(0.878f, 0.355f));
            goldBorder.type = Image.Type.Sliced;

            Button nextBtn = CreateButton(cardRt, "NextLevelButton", GetGreenButtonSprite(), new Vector2(0.160f, 0.215f), new Vector2(0.866f, 0.345f));
            nextBtn.onClick.AddListener(() => onNextLevel?.Invoke());
            nextBtnTf = nextBtn.transform;

            GameObject nextContentGo = new GameObject("NextLevelContent", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            nextContentGo.transform.SetParent(nextBtn.transform, false);
            RectTransform ncRt = nextContentGo.GetComponent<RectTransform>();
            ncRt.anchorMin = ncRt.anchorMax = ncRt.pivot = new Vector2(0.5f, 0.5f);
            ncRt.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup nHlg = nextContentGo.GetComponent<HorizontalLayoutGroup>();
            nHlg.childAlignment = TextAnchor.MiddleCenter;
            nHlg.spacing = 22f;
            nHlg.childControlWidth = true;
            nHlg.childControlHeight = true;
            nHlg.childForceExpandWidth = false;
            nHlg.childForceExpandHeight = false;
            ContentSizeFitter nCsf = nextContentGo.GetComponent<ContentSizeFitter>();
            nCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            nCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image playTri = CreateImage(ncRt, "CleanPlayTriangle", GetPlayTriangleSprite(), Color.white, true);
            SetLayoutElement(playTri.gameObject, 60f, 68f, 60f, 68f, 0f, 0f);
            Shadow triSh = playTri.gameObject.AddComponent<Shadow>();
            triSh.effectColor = new Color(0.04f, 0.25f, 0.06f, 0.45f);
            triSh.effectDistance = new Vector2(1.5f, -1.5f);

            TextMeshProUGUI nextLbl = CreateText(ncRt, "Label", "Next Level", normalFont, FontStyles.Normal, Color.white, 68f, TextAlignmentOptions.MidlineLeft);
            nextLbl.enableAutoSizing = false;
            nextLbl.textWrappingMode = TextWrappingModes.NoWrap;
            nextLbl.ForceMeshUpdate();
            Vector2 pref = nextLbl.GetPreferredValues("Next Level", float.PositiveInfinity, float.PositiveInfinity);
            SetLayoutElement(nextLbl.gameObject, Mathf.Ceil(pref.x), Mathf.Ceil(pref.y), Mathf.Ceil(pref.x), Mathf.Ceil(pref.y), 0f, 0f);
            Shadow lblSh = nextLbl.gameObject.AddComponent<Shadow>();
            lblSh.effectColor = new Color(0.04f, 0.25f, 0.06f, 0.50f);
            lblSh.effectDistance = new Vector2(1.5f, -1.5f);

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(ncRt);
            float maxUsableW = Mathf.Max(1f, nextBtn.GetComponent<RectTransform>().rect.width - 64f);
            if (ncRt.rect.width > maxUsableW && maxUsableW > 1f)
                ncRt.localScale = Vector3.one * (maxUsableW / ncRt.rect.width);

            // 9. Equal-Size Orange Home & Replay Row
            GameObject rowGo = new GameObject("HomeReplayRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(cardRt, false);
            RectTransform rowRt = rowGo.GetComponent<RectTransform>();
            SetAnchors(rowRt, new Vector2(0.160f, 0.072f), new Vector2(0.866f, 0.172f));
            HorizontalLayoutGroup rowHlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            rowHlg.spacing = 28f;
            rowHlg.childAlignment = TextAnchor.MiddleCenter;
            rowHlg.childControlWidth = true;
            rowHlg.childControlHeight = true;
            rowHlg.childForceExpandWidth = true;
            rowHlg.childForceExpandHeight = true;

            Button homeBtn = CreateActionButton(rowRt, "HomeButton", homeIconSprite, "Home", normalFont, () => onHome?.Invoke());
            Button replayBtn = CreateActionButton(rowRt, "ReplayButton", replayIconSprite, "Replay", normalFont, () => onReplay?.Invoke());
            SetLayoutElement(homeBtn.gameObject, 0f, 0f, 0f, 0f, 1f, 1f);
            SetLayoutElement(replayBtn.gameObject, 0f, 0f, 0f, 0f, 1f, 1f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowRt);

            if (starRoutine != null) StopCoroutine(starRoutine);
            if (pulseRoutine != null) StopCoroutine(pulseRoutine);
            starRoutine = StartCoroutine(AnimatePopAndStarsRoutine(cardRt, starImgs, clampedStars));
            pulseRoutine = StartCoroutine(PulseNextButtonRoutine(nextBtnTf));
        }

        public void Hide()
        {
            if (starRoutine != null) { StopCoroutine(starRoutine); starRoutine = null; }
            if (pulseRoutine != null) { StopCoroutine(pulseRoutine); pulseRoutine = null; }
            if (rootOverlay != null)
            {
                Destroy(rootOverlay);
                rootOverlay = null;
            }
        }

        private void OnDisable() => Hide();

        private Button CreateActionButton(RectTransform parent, string name, Sprite iconSprite, string label, TMP_FontAsset font, Action onClick)
        {
            Button btn = CreateButton(parent, name, GetOrangeButtonSprite(), Vector2.zero, Vector2.one);
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject cg = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            cg.transform.SetParent(btn.transform, false);
            RectTransform rt = cg.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup hlg = cg.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 14f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            ContentSizeFitter csf = cg.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image icon = CreateImage(rt, "Icon", iconSprite, Color.white, true);
            SetLayoutElement(icon.gameObject, 38f, 38f, 38f, 38f, 0f, 0f);

            TextMeshProUGUI lbl = CreateText(rt, "Label", label, font, FontStyles.Normal, Color.white, 34f, TextAlignmentOptions.MidlineLeft);
            lbl.enableAutoSizing = false;
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.ForceMeshUpdate();
            Vector2 pref = lbl.GetPreferredValues(label, float.PositiveInfinity, float.PositiveInfinity);
            SetLayoutElement(lbl.gameObject, Mathf.Ceil(pref.x), Mathf.Ceil(pref.y), Mathf.Ceil(pref.x), Mathf.Ceil(pref.y), 0f, 0f);
            Shadow sh = lbl.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.32f, 0.14f, 0.02f, 0.45f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
            return btn;
        }

        private Image CreateStar(RectTransform parent, string name, Vector2 min, Vector2 max, bool earned)
        {
            Color col = earned ? Color.white : new Color(0.35f, 0.35f, 0.38f, 0.45f);
            Image img = CreateImage(parent, name, goldStarSprite, col, true);
            SetAnchors(img.rectTransform, min, max);
            return img;
        }

        private IEnumerator AnimatePopAndStarsRoutine(RectTransform cardRt, Image[] stars, int earned)
        {
            cardRt.localScale = Vector3.one * 0.78f;
            for (int i = 0; i < stars.Length; i++)
                if (stars[i] != null) stars[i].transform.localScale = Vector3.zero;

            float t = 0f;
            while (t < 0.28f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 0.28f);
                float ease = 1f + 1.8f * Mathf.Pow(p - 1f, 3f) + 0.8f * Mathf.Pow(p - 1f, 2f);
                cardRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.78f, 1f, ease);
                yield return null;
            }
            cardRt.localScale = Vector3.one;

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;
                float st = 0f;
                float targetScale = i < earned ? 1f : 0.86f;
                while (st < 0.20f)
                {
                    st += Time.unscaledDeltaTime;
                    float p = Mathf.Clamp01(st / 0.20f);
                    float ease = 1f + 2.0f * Mathf.Pow(p - 1f, 3f) + 1.0f * Mathf.Pow(p - 1f, 2f);
                    stars[i].transform.localScale = Vector3.one * (targetScale * Mathf.Max(0f, ease));
                    yield return null;
                }
                stars[i].transform.localScale = Vector3.one * targetScale;
            }

            while (rootOverlay != null && rootOverlay.activeInHierarchy)
            {
                float wave = Time.unscaledTime * 2.8f;
                for (int i = 0; i < earned && i < stars.Length; i++)
                {
                    if (stars[i] == null) continue;
                    float s = 1f + 0.055f * Mathf.Sin(wave + i * 0.9f);
                    stars[i].transform.localScale = Vector3.one * s;
                }
                yield return null;
            }
        }

        private IEnumerator PulseNextButtonRoutine(Transform tf)
        {
            while (tf != null && rootOverlay != null && rootOverlay.activeInHierarchy)
            {
                float s = 1f + 0.024f * Mathf.Sin(Time.unscaledTime * 3.2f);
                tf.localScale = Vector3.one * s;
                yield return null;
            }
        }

        private static Canvas FindTargetCanvas()
        {
            GameObject go = GameObject.Find("RadioHUDCanvas");
            Canvas c = go != null ? go.GetComponent<Canvas>() : null;
            if (c == null) c = FindFirstObjectByType<Canvas>();
            return c;
        }

        private static void SetFullStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Image CreateImage(RectTransform parent, string name, Sprite sprite, Color color, bool preserveAspect)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            return img;
        }

        private static Button CreateButton(RectTransform parent, string name, Sprite sprite, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetAnchors(rt, min, max);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            return btn;
        }

        private static TextMeshProUGUI CreateText(RectTransform parent, string name, string text, TMP_FontAsset font, FontStyles style, Color color, float size, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetLayoutElement(GameObject go, float minW, float minH, float prefW, float prefH, float flexW, float flexH)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minWidth = minW;
            le.minHeight = minH;
            le.preferredWidth = prefW;
            le.preferredHeight = prefH;
            le.flexibleWidth = flexW;
            le.flexibleHeight = flexH;
        }

        private static Sprite GetPillSprite(int radius)
        {
            if (cachedPillSprite != null) return cachedPillSprite;
            int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            float r = Mathf.Clamp(radius, 8, 30);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (s - 1) * 0.5f) - ((s - 1) * 0.5f - r));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (s - 1) * 0.5f) - ((s - 1) * 0.5f - r));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
                }
            }
            tex.Apply();
            cachedPillSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return cachedPillSprite;
        }

        private static Sprite GetGreenButtonSprite()
        {
            if (cachedGreenBtnSprite != null) return cachedGreenBtnSprite;
            cachedGreenBtnSprite = CreateGradientButtonSprite(new Color(0.32f, 0.88f, 0.24f), new Color(0.11f, 0.62f, 0.14f), new Color(0.06f, 0.40f, 0.08f));
            return cachedGreenBtnSprite;
        }

        private static Sprite GetOrangeButtonSprite()
        {
            if (cachedOrangeBtnSprite != null) return cachedOrangeBtnSprite;
            cachedOrangeBtnSprite = CreateGradientButtonSprite(new Color(1f, 0.72f, 0.20f), new Color(0.95f, 0.45f, 0.08f), new Color(0.68f, 0.26f, 0.03f));
            return cachedOrangeBtnSprite;
        }

        private static Sprite CreateGradientButtonSprite(Color top, Color bottom, Color border)
        {
            int s = 96;
            float r = 26f;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                float t = (float)y / (s - 1);
                Color body = Color.Lerp(bottom, top, t);
                for (int x = 0; x < s; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (s - 1) * 0.5f) - ((s - 1) * 0.5f - r));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (s - 1) * 0.5f) - ((s - 1) * 0.5f - r));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    Color col = d > r - 4f ? border : body;
                    col.a = a;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(28, 28, 28, 28));
        }

        private static Sprite GetGoldBorderSprite()
        {
            if (cachedGoldBorderSprite != null) return cachedGoldBorderSprite;
            int s = 96;
            float r = 30f;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                float t = (float)y / (s - 1);
                Color gold = Color.Lerp(new Color(0.86f, 0.58f, 0.08f), new Color(1f, 0.88f, 0.34f), t);
                for (int x = 0; x < s; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (s - 1) * 0.5f) - ((s - 1) * 0.5f - r));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (s - 1) * 0.5f) - ((s - 1) * 0.5f - r));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    gold.a = Mathf.Clamp01(r - d + 0.5f);
                    tex.SetPixel(x, y, gold);
                }
            }
            tex.Apply();
            cachedGoldBorderSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(30, 30, 30, 30));
            return cachedGoldBorderSprite;
        }

        private static Sprite GetUnderlineSprite()
        {
            if (cachedUnderlineSprite != null) return cachedUnderlineSprite;
            int w = 128, h = 12;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float ny = (y / (float)(h - 1)) * 2f - 1f;
                    float arch = 1f - nx * nx;
                    float a = Mathf.Clamp01(1f - Mathf.Abs(ny) / Mathf.Max(0.18f, arch)) * arch;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.4f)));
                }
            }
            tex.Apply();
            cachedUnderlineSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return cachedUnderlineSprite;
        }

        private static Sprite GetPlayTriangleSprite()
        {
            if (cachedPlayTriSprite != null) return cachedPlayTriSprite;
            int w = 84, h = 96;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Abs((y / (float)(h - 1)) * 2f - 1f);
                float maxX = (1f - ny) * (w - 4f) + 2f;
                for (int x = 0; x < w; x++)
                {
                    float a = Mathf.Clamp01(maxX - x) * Mathf.Clamp01(x - 1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            cachedPlayTriSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return cachedPlayTriSprite;
        }
    }
}
