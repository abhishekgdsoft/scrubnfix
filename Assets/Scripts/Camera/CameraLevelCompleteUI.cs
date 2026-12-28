using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Exact ScrubNFix cream-notebook Level Complete screen for Level 4: Camera,
    /// matching Brick Game & Radio (arched stars, tilted Polaroid with Camera_HD,
    /// Reward pills, golden-bordered green Next Level button, and equal Home/Replay row).
    /// </summary>
    public class CameraLevelCompleteUI : MonoBehaviour
    {
        [Header("Reused ScrubNFix HD Sprites")]
        [SerializeField] private Sprite notebookBgSprite;
        [SerializeField] private Sprite goldStarSprite;
        [SerializeField] private Sprite polaroidCardSprite;
        [SerializeField] private Sprite cameraPreviewSprite;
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

        public void SetSprites(
            Sprite notebookBg, Sprite star, Sprite polaroid, Sprite preview,
            Sprite cash, Sprite home, Sprite replay)
        {
            notebookBgSprite = notebookBg;
            goldStarSprite = star;
            polaroidCardSprite = polaroid;
            cameraPreviewSprite = preview;
            cashIconSprite = cash;
            homeIconSprite = home;
            replayIconSprite = replay;
        }

        public void Show(
            int stars,
            int reward,
            float elapsedSeconds,
            TMP_FontAsset normalFont,
            Action onNextLevel,
            Action onHome,
            Action onReplay)
        {
            Canvas canvas = FindTargetCanvas();
            if (canvas == null) return;
            if (rootOverlay != null) Destroy(rootOverlay);

            int clampedStars = Mathf.Clamp(stars, 1, 3);

            rootOverlay = new GameObject("CameraBuiltLevelCompletePopup", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rootOverlay.transform.SetParent(canvas.transform, false);
            rootOverlay.transform.SetAsLastSibling();
            SetFullStretch(rootOverlay.GetComponent<RectTransform>());
            Image overlayImg = rootOverlay.GetComponent<Image>();
            overlayImg.color = new Color(0.05f, 0.06f, 0.11f, 0.72f);
            overlayImg.raycastTarget = true;

            GameObject slotGo = new GameObject("CardSlot", typeof(RectTransform));
            slotGo.transform.SetParent(rootOverlay.transform, false);
            RectTransform slotRt = slotGo.GetComponent<RectTransform>();
            SetAnchors(slotRt, new Vector2(0.03f, 0.11f), new Vector2(0.97f, 0.87f));

            GameObject cardGo = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AspectRatioFitter));
            cardGo.transform.SetParent(slotRt, false);
            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            SetFullStretch(cardRt);
            Image cardImg = cardGo.GetComponent<Image>();
            cardImg.sprite = notebookBgSprite;
            cardImg.color = Color.white;
            cardImg.raycastTarget = true;
            AspectRatioFitter arf = cardGo.GetComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 0.78f;

            Image[] starImgs = new Image[3];
            starImgs[0] = CreateStar(cardRt, "Star1", new Vector2(0.24f, 0.86f), new Vector2(0.415f, 1.01f), clampedStars >= 1);
            starImgs[1] = CreateStar(cardRt, "Star2", new Vector2(0.415f, 0.90f), new Vector2(0.645f, 1.08f), clampedStars >= 2);
            starImgs[2] = CreateStar(cardRt, "Star3", new Vector2(0.645f, 0.86f), new Vector2(0.82f, 1.01f), clampedStars >= 3);

            TextMeshProUGUI titleTmp = CreateText(cardRt, "Title", "Level Complete!", normalFont, FontStyles.Bold, new Color(0.28f, 0.13f, 0.05f, 1f), 42f, TextAlignmentOptions.Center);
            SetAnchors(titleTmp.rectTransform, new Vector2(0.18f, 0.735f), new Vector2(0.88f, 0.845f));
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 34f;
            titleTmp.fontSizeMax = 48f;

            Image underline = CreateImage(cardRt, "TitleGoldUnderline", GetUnderlineSprite(), new Color(1f, 0.72f, 0.08f, 0.95f), false);
            SetAnchors(underline.rectTransform, new Vector2(0.28f, 0.715f), new Vector2(0.78f, 0.735f));

            // Tilted Polaroid preview
            Image pol = CreateImage(cardRt, "Polaroid", polaroidCardSprite, Color.white, true);
            SetAnchors(pol.rectTransform, new Vector2(0.125f, 0.395f), new Vector2(0.495f, 0.695f));
            pol.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
            Image camPic = CreateImage(pol.rectTransform, "CameraPreview", cameraPreviewSprite, Color.white, true);
            SetAnchors(camPic.rectTransform, new Vector2(0.10f, 0.22f), new Vector2(0.90f, 0.90f));

            // Reward Panel
            Image rewardBox = CreateImage(cardRt, "RewardPanelBg", GetRoundedPillSprite(24), new Color(0.98f, 0.93f, 0.82f, 0.92f), false);
            rewardBox.type = Image.Type.Sliced;
            SetAnchors(rewardBox.rectTransform, new Vector2(0.530f, 0.405f), new Vector2(0.885f, 0.645f));
            Outline boxOl = rewardBox.gameObject.AddComponent<Outline>();
            boxOl.effectColor = new Color(0.78f, 0.60f, 0.32f, 0.65f);
            boxOl.effectDistance = new Vector2(2f, -2f);

            Image rewardPill = CreateImage(cardRt, "RewardTitlePill", GetRoundedPillSprite(30), new Color(0.96f, 0.82f, 0.50f, 1f), false);
            rewardPill.type = Image.Type.Sliced;
            SetAnchors(rewardPill.rectTransform, new Vector2(0.595f, 0.612f), new Vector2(0.820f, 0.678f));
            TextMeshProUGUI rewardLbl = CreateText(rewardPill.rectTransform, "RewardLabel", "Reward", normalFont, FontStyles.Normal, new Color(0.32f, 0.16f, 0.04f, 1f), 22f, TextAlignmentOptions.Center);
            SetFullStretch(rewardLbl.rectTransform);

            Image cashPill = CreateImage(cardRt, "CashValuePill", GetRoundedPillSprite(22), new Color(0.86f, 0.95f, 0.82f, 0.95f), false);
            cashPill.type = Image.Type.Sliced;
            SetAnchors(cashPill.rectTransform, new Vector2(0.550f, 0.475f), new Vector2(0.865f, 0.585f));
            Image cashIcon = CreateImage(cashPill.rectTransform, "CashIcon", cashIconSprite, Color.white, true);
            SetAnchors(cashIcon.rectTransform, new Vector2(0.06f, 0.12f), new Vector2(0.38f, 0.88f));
            TextMeshProUGUI cashTxt = CreateText(cashPill.rectTransform, "CashAmount", $"+{reward}", normalFont, FontStyles.Bold, new Color(0.13f, 0.47f, 0.14f, 1f), 28f, TextAlignmentOptions.Center);
            SetAnchors(cashTxt.rectTransform, new Vector2(0.38f, 0f), new Vector2(0.96f, 1f));

            int mins = Mathf.FloorToInt(elapsedSeconds / 60f);
            int secs = Mathf.FloorToInt(elapsedSeconds % 60f);
            TextMeshProUGUI timeTxt = CreateText(cardRt, "TimeText", $"Time: {mins:00}:{secs:00}", normalFont, FontStyles.Normal, new Color(0.45f, 0.30f, 0.14f, 1f), 20f, TextAlignmentOptions.Center);
            SetAnchors(timeTxt.rectTransform, new Vector2(0.535f, 0.415f), new Vector2(0.880f, 0.468f));

            // Next Level Green Button (centered NextLevelContent group)
            Button nextBtn = CreateStyledButton(cardRt, "NextLevelButton", GetGreenBtnSprite(), new Vector2(0.160f, 0.215f), new Vector2(0.866f, 0.345f), onNextLevel);
            nextBtnTf = nextBtn.transform;
            Image nextBorder = CreateImage(nextBtn.transform as RectTransform, "GoldBorder", GetGoldBorderSprite(), new Color(1f, 0.84f, 0.24f, 0.98f), false);
            nextBorder.type = Image.Type.Sliced;
            SetFullStretch(nextBorder.rectTransform);
            nextBorder.rectTransform.offsetMin = new Vector2(-4f, -4f);
            nextBorder.rectTransform.offsetMax = new Vector2(4f, 4f);

            GameObject nextContent = new GameObject("NextLevelContent", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            nextContent.transform.SetParent(nextBtn.transform, false);
            RectTransform ncRt = nextContent.GetComponent<RectTransform>();
            ncRt.anchorMin = ncRt.anchorMax = ncRt.pivot = new Vector2(0.5f, 0.5f);
            ncRt.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup nHlg = nextContent.GetComponent<HorizontalLayoutGroup>();
            nHlg.childAlignment = TextAnchor.MiddleCenter;
            nHlg.spacing = 14f;
            nHlg.childControlWidth = false;
            nHlg.childControlHeight = false;
            nHlg.childForceExpandWidth = false;
            nHlg.childForceExpandHeight = false;
            ContentSizeFitter nCsf = nextContent.GetComponent<ContentSizeFitter>();
            nCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            nCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image playIcon = CreateImage(ncRt, "PlayIcon", GetPlayTriSprite(), Color.white, true);
            playIcon.rectTransform.sizeDelta = new Vector2(42f, 42f);
            TextMeshProUGUI nextLbl = CreateText(ncRt, "Label", "Next Level", normalFont, FontStyles.Normal, Color.white, 40f, TextAlignmentOptions.MidlineLeft);
            nextLbl.enableAutoSizing = false;
            nextLbl.rectTransform.sizeDelta = new Vector2(nextLbl.preferredWidth + 8f, 54f);

            // Equal Home & Replay Row
            CreateIconTextButton(cardRt, "HomeButton", "Home", homeIconSprite, normalFont, new Vector2(0.160f, 0.075f), new Vector2(0.493f, 0.185f), onHome);
            CreateIconTextButton(cardRt, "ReplayButton", "Replay", replayIconSprite, normalFont, new Vector2(0.533f, 0.075f), new Vector2(0.866f, 0.185f), onReplay);

            if (starRoutine != null) StopCoroutine(starRoutine);
            starRoutine = StartCoroutine(AnimateStarsRoutine(starImgs, clampedStars));
            if (pulseRoutine != null) StopCoroutine(pulseRoutine);
            pulseRoutine = StartCoroutine(PulseNextRoutine());
        }

        private void CreateIconTextButton(RectTransform parent, string name, string label, Sprite icon, TMP_FontAsset font, Vector2 aMin, Vector2 aMax, Action onClick)
        {
            Button btn = CreateStyledButton(parent, name, GetOrangeBtnSprite(), aMin, aMax, onClick);
            GameObject group = new GameObject(name + "Content", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            group.transform.SetParent(btn.transform, false);
            RectTransform grt = group.GetComponent<RectTransform>();
            grt.anchorMin = grt.anchorMax = grt.pivot = new Vector2(0.5f, 0.5f);
            grt.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup hlg = group.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 10f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            ContentSizeFitter csf = group.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image ico = CreateImage(grt, "Icon", icon, Color.white, true);
            ico.rectTransform.sizeDelta = new Vector2(36f, 36f);
            TextMeshProUGUI txt = CreateText(grt, "Label", label, font, FontStyles.Normal, Color.white, 30f, TextAlignmentOptions.MidlineLeft);
            txt.rectTransform.sizeDelta = new Vector2(txt.preferredWidth + 6f, 44f);
        }

        private IEnumerator AnimateStarsRoutine(Image[] stars, int earned)
        {
            float[] baseZ = { 12f, 0f, -12f };
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].rectTransform.localScale = Vector3.zero;
                stars[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, baseZ[i]);
            }
            for (int i = 0; i < stars.Length; i++)
            {
                float t = 0f;
                const float dur = 0.25f;
                float targetScale = i < earned ? 1f : 0.78f;
                while (t < dur)
                {
                    t += Time.unscaledDeltaTime;
                    float p = Mathf.Clamp01(t / dur);
                    float s = Mathf.Sin(p * Mathf.PI * 0.65f) * 1.12f * targetScale;
                    if (p > 0.75f) s = Mathf.Lerp(1.12f * targetScale, targetScale, (p - 0.75f) / 0.25f);
                    stars[i].rectTransform.localScale = Vector3.one * s;
                    yield return null;
                }
                stars[i].rectTransform.localScale = Vector3.one * targetScale;
                yield return new WaitForSecondsRealtime(0.08f);
            }
        }

        private IEnumerator PulseNextRoutine()
        {
            float phase = 0f;
            while (nextBtnTf != null)
            {
                phase += Time.unscaledDeltaTime * 3.2f;
                nextBtnTf.localScale = Vector3.one * (1f + Mathf.Sin(phase) * 0.025f);
                yield return null;
            }
        }

        private Image CreateStar(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, bool lit)
        {
            Image img = CreateImage(parent, name, goldStarSprite, lit ? Color.white : new Color(0.45f, 0.42f, 0.38f, 0.55f), true);
            SetAnchors(img.rectTransform, aMin, aMax);
            return img;
        }

        private Button CreateStyledButton(RectTransform parent, string name, Sprite sprite, Vector2 aMin, Vector2 aMax, Action onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            SetAnchors(go.GetComponent<RectTransform>(), aMin, aMax);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private static Canvas FindTargetCanvas()
        {
            GameObject cGo = GameObject.Find("CameraHUDCanvas");
            Canvas c = cGo != null ? cGo.GetComponent<Canvas>() : null;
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

        private static Image CreateImage(RectTransform parent, string name, Sprite sprite, Color col, bool preserveAspect)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = col;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreateText(RectTransform parent, string name, string text, TMP_FontAsset font, FontStyles style, Color col, float size, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Sprite GetRoundedPillSprite(int radius)
        {
            if (cachedPillSprite != null) return cachedPillSprite;
            cachedPillSprite = BuildRoundedRectSprite(64, 64, Mathf.Min(radius, 28), Color.white, Color.white);
            return cachedPillSprite;
        }

        private static Sprite GetGreenBtnSprite()
        {
            if (cachedGreenBtnSprite != null) return cachedGreenBtnSprite;
            cachedGreenBtnSprite = BuildGradientButtonSprite(64, 64, 18, new Color(0.28f, 0.84f, 0.30f, 1f), new Color(0.11f, 0.58f, 0.16f, 1f));
            return cachedGreenBtnSprite;
        }

        private static Sprite GetOrangeBtnSprite()
        {
            if (cachedOrangeBtnSprite != null) return cachedOrangeBtnSprite;
            cachedOrangeBtnSprite = BuildGradientButtonSprite(64, 64, 18, new Color(1f, 0.72f, 0.22f, 1f), new Color(0.88f, 0.44f, 0.08f, 1f));
            return cachedOrangeBtnSprite;
        }

        private static Sprite GetGoldBorderSprite()
        {
            if (cachedGoldBorderSprite != null) return cachedGoldBorderSprite;
            cachedGoldBorderSprite = BuildBorderSprite(64, 64, 18, 5);
            return cachedGoldBorderSprite;
        }

        private static Sprite GetUnderlineSprite()
        {
            if (cachedUnderlineSprite != null) return cachedUnderlineSprite;
            Texture2D tex = new Texture2D(32, 4, TextureFormat.RGBA32, false);
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 32; x++)
                    tex.SetPixel(x, y, Color.white);
            tex.Apply();
            cachedUnderlineSprite = Sprite.Create(tex, new Rect(0, 0, 32, 4), new Vector2(0.5f, 0.5f), 100f);
            return cachedUnderlineSprite;
        }

        private static Sprite GetPlayTriSprite()
        {
            if (cachedPlayTriSprite != null) return cachedPlayTriSprite;
            int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                float ny = (float)y / (s - 1);
                float maxX = 1f - Mathf.Abs(ny - 0.5f) * 2f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (float)x / (s - 1);
                    float a = (nx >= 0.14f && nx <= 0.14f + maxX * 0.78f) ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            cachedPlayTriSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return cachedPlayTriSprite;
        }

        private static Sprite BuildRoundedRectSprite(int w, int h, int r, Color top, Color bot)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                Color c = Color.Lerp(bot, top, (float)y / (h - 1));
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (w - 1 - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (h - 1 - r)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    c.a = d <= r ? 1f : 0f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        private static Sprite BuildGradientButtonSprite(int w, int h, int r, Color top, Color bot) => BuildRoundedRectSprite(w, h, r, top, bot);

        private static Sprite BuildBorderSprite(int w, int h, int r, int thickness)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (w - 1 - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (h - 1 - r)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool inOuter = d <= r;
                    bool inInner = x >= thickness && x <= w - 1 - thickness && y >= thickness && y <= h - 1 - thickness &&
                                   (d <= Mathf.Max(1f, r - thickness));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, (inOuter && !inInner) ? 1f : 0f));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }
    }
}
