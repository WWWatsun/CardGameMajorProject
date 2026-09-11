using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Splines;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using Game.Presentation.UI;
using Game.Gameplay.Combat;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Editor utility for setting up the Card Hand Visual (Canvas, Spline Container, Card Prefab, and Player Hand View)
    /// in the active scene with a single click.
    /// Accessible via menu: Tools -> Card Game -> Setup Spline Hand Visual.
    /// </summary>
    public static class CardHandVisualSetupWindow
    {
        private const string PrefabFolderPath = "Assets/_Game/Prefabs/UI";
        private const string PrefabPath = "Assets/_Game/Prefabs/UI/CardVisual.prefab";

        [MenuItem("Tools/Card Game/Setup Spline Hand Visual in Scene")]
        public static void SetupSplineHandVisual()
        {
            // 1. Ensure or create CardVisualUI Prefab
            CardVisualUI cardPrefab = EnsureCardPrefab();

            // 2. Ensure Canvas & EventSystem
            Canvas canvas = EnsureCanvasHierarchy(out EventSystem _);

            // 3. Ensure Player with PlayerDeckController
            PlayerDeckController deckController = EnsurePlayerDeckController();

            // 4. Ensure Draw Pile anchor (on bottom-right)
            RectTransform drawPileAnchor = EnsurePileAnchor(canvas.transform, "DrawPileUI", new Vector2(-160f, 120f), new Vector2(1f, 0f));

            // Clean up any legacy DiscardPileUI if present
            Transform existingDiscard = canvas.transform.Find("DiscardPileUI");
            if (existingDiscard != null)
            {
                Undo.DestroyObjectImmediate(existingDiscard.gameObject);
            }

            // 5. Ensure Hand Visual GameObject with SplineContainer & CardHandSplineVisual
            CardHandSplineVisual handVisual = EnsureHandVisualHierarchy(canvas.transform, cardPrefab, deckController, drawPileAnchor);

            // 6. Mark Scene Dirty & Select Hand Visual
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = handVisual.gameObject;

            Debug.Log("<color=#55ff66><b>[SplineHandSetup] Successfully setup Spline-based Card Hand Visual in scene!</b></color>");
        }

        public static CardVisualUI EnsureCardPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<CardVisualUI>(PrefabPath);
            if (existing != null)
            {
                return existing;
            }

            if (!Directory.Exists(PrefabFolderPath))
            {
                Directory.CreateDirectory(PrefabFolderPath);
                AssetDatabase.Refresh();
            }

            // Create temporary GameObject hierarchy to build prefab
            GameObject root = new GameObject("CardVisual", typeof(RectTransform), typeof(CanvasGroup), typeof(CardVisualUI));
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(170f, 240f);

            CanvasGroup cg = root.GetComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.blocksRaycasts = true;

            CardVisualUI cardUI = root.GetComponent<CardVisualUI>();

            // 1. Shadow / Glow
            GameObject readyGlow = CreateUIObject("ReadyGlow", root.transform);
            RectTransform glowRect = readyGlow.GetComponent<RectTransform>();
            glowRect.anchorMin = Vector2.zero;
            glowRect.anchorMax = Vector2.one;
            glowRect.offsetMin = new Vector2(-8f, -8f);
            glowRect.offsetMax = new Vector2(8f, 8f);
            Image glowImg = readyGlow.AddComponent<Image>();
            glowImg.color = new Color(0.3f, 1f, 0.5f, 0.7f);
            readyGlow.SetActive(false);

            // 2. Background Panel
            GameObject bgObj = CreateUIObject("Background", root.transform);
            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.12f, 0.14f, 0.18f, 0.95f);

            // 3. Border Frame
            GameObject borderObj = CreateUIObject("BorderFrame", root.transform);
            RectTransform borderRect = borderObj.GetComponent<RectTransform>();
            borderRect.anchorMin = Vector2.zero;
            borderRect.anchorMax = Vector2.one;
            borderRect.offsetMin = new Vector2(2f, 2f);
            borderRect.offsetMax = new Vector2(-2f, -2f);
            Image borderImg = borderObj.AddComponent<Image>();
            borderImg.color = new Color(0.7f, 0.75f, 0.85f, 1f);
            borderImg.raycastTarget = false;

            // Inner background mask
            GameObject innerBgObj = CreateUIObject("InnerBackground", borderObj.transform);
            RectTransform innerBgRect = innerBgObj.GetComponent<RectTransform>();
            innerBgRect.anchorMin = Vector2.zero;
            innerBgRect.anchorMax = Vector2.one;
            innerBgRect.offsetMin = new Vector2(3f, 3f);
            innerBgRect.offsetMax = new Vector2(-3f, -3f);
            Image innerBgImg = innerBgObj.AddComponent<Image>();
            innerBgImg.color = new Color(0.15f, 0.17f, 0.22f, 1f);
            innerBgImg.raycastTarget = false;

            // 4. Artwork
            GameObject artObj = CreateUIObject("Artwork", innerBgObj.transform);
            RectTransform artRect = artObj.GetComponent<RectTransform>();
            artRect.anchorMin = new Vector2(0.05f, 0.42f);
            artRect.anchorMax = new Vector2(0.95f, 0.85f);
            artRect.offsetMin = Vector2.zero;
            artRect.offsetMax = Vector2.zero;
            Image artImg = artObj.AddComponent<Image>();
            artImg.color = new Color(0.35f, 0.45f, 0.6f, 1f);
            artImg.raycastTarget = false;

            // 5. Title Text
            GameObject titleObj = CreateUIObject("TitleText", innerBgObj.transform);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.05f, 0.86f);
            titleRect.anchorMax = new Vector2(0.95f, 0.98f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            TextMeshProUGUI titleTMP = titleObj.AddComponent<TextMeshProUGUI>();
            titleTMP.text = "Card Title";
            titleTMP.fontSize = 13f;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.alignment = TextAlignmentOptions.Center;
            titleTMP.color = Color.white;
            titleTMP.raycastTarget = false;

            // 6. Type / Element Badge
            GameObject badgeObj = CreateUIObject("TypeBadge", innerBgObj.transform);
            RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0.06f, 0.35f);
            badgeRect.anchorMax = new Vector2(0.65f, 0.43f);
            badgeRect.offsetMin = Vector2.zero;
            badgeRect.offsetMax = Vector2.zero;
            Image badgeBg = badgeObj.AddComponent<Image>();
            badgeBg.color = new Color(0.3f, 0.5f, 0.8f, 0.9f);
            badgeBg.raycastTarget = false;

            GameObject badgeTxtObj = CreateUIObject("BadgeText", badgeObj.transform);
            RectTransform badgeTxtRect = badgeTxtObj.GetComponent<RectTransform>();
            badgeTxtRect.anchorMin = Vector2.zero;
            badgeTxtRect.anchorMax = Vector2.one;
            badgeTxtRect.offsetMin = Vector2.zero;
            badgeTxtRect.offsetMax = Vector2.zero;
            TextMeshProUGUI badgeTMP = badgeTxtObj.AddComponent<TextMeshProUGUI>();
            badgeTMP.text = "Fire Attack";
            badgeTMP.fontSize = 9.5f;
            badgeTMP.fontStyle = FontStyles.Bold;
            badgeTMP.alignment = TextAlignmentOptions.Center;
            badgeTMP.color = Color.white;
            badgeTMP.raycastTarget = false;

            // 7. Initial Cooldown Tag
            GameObject icdObj = CreateUIObject("InitialCooldownBadge", innerBgObj.transform);
            RectTransform icdRect = icdObj.GetComponent<RectTransform>();
            icdRect.anchorMin = new Vector2(0.68f, 0.35f);
            icdRect.anchorMax = new Vector2(0.94f, 0.43f);
            icdRect.offsetMin = Vector2.zero;
            icdRect.offsetMax = Vector2.zero;
            Image icdBg = icdObj.AddComponent<Image>();
            icdBg.color = new Color(0.2f, 0.2f, 0.25f, 0.9f);
            icdBg.raycastTarget = false;

            GameObject icdTxtObj = CreateUIObject("IcdText", icdObj.transform);
            RectTransform icdTxtRect = icdTxtObj.GetComponent<RectTransform>();
            icdTxtRect.anchorMin = Vector2.zero;
            icdTxtRect.anchorMax = Vector2.one;
            icdTxtRect.offsetMin = Vector2.zero;
            icdTxtRect.offsetMax = Vector2.zero;
            TextMeshProUGUI icdTMP = icdTxtObj.AddComponent<TextMeshProUGUI>();
            icdTMP.text = "1.0s";
            icdTMP.fontSize = 9.5f;
            icdTMP.fontStyle = FontStyles.Bold;
            icdTMP.alignment = TextAlignmentOptions.Center;
            icdTMP.color = new Color(0.9f, 0.8f, 0.2f, 1f);
            icdTMP.raycastTarget = false;

            // 8. Description Text
            GameObject descObj = CreateUIObject("DescriptionText", innerBgObj.transform);
            RectTransform descRect = descObj.GetComponent<RectTransform>();
            descRect.anchorMin = new Vector2(0.06f, 0.04f);
            descRect.anchorMax = new Vector2(0.94f, 0.33f);
            descRect.offsetMin = Vector2.zero;
            descRect.offsetMax = Vector2.zero;
            TextMeshProUGUI descTMP = descObj.AddComponent<TextMeshProUGUI>();
            descTMP.text = "Card Description goes here...";
            descTMP.fontSize = 10f;
            descTMP.alignment = TextAlignmentOptions.Center;
            descTMP.color = new Color(0.85f, 0.88f, 0.92f, 1f);
            descTMP.textWrappingMode = TextWrappingModes.Normal;
            descTMP.raycastTarget = false;

            // 9. Cooldown Lockout Overlay
            GameObject cdOverlay = CreateUIObject("CooldownOverlay", root.transform);
            RectTransform cdOverlayRect = cdOverlay.GetComponent<RectTransform>();
            cdOverlayRect.anchorMin = Vector2.zero;
            cdOverlayRect.anchorMax = Vector2.one;
            cdOverlayRect.offsetMin = Vector2.zero;
            cdOverlayRect.offsetMax = Vector2.zero;
            Image cdDarkBg = cdOverlay.AddComponent<Image>();
            cdDarkBg.color = new Color(0.05f, 0.05f, 0.08f, 0.78f);

            // Cooldown Progress Bar
            GameObject cdFillObj = CreateUIObject("CooldownProgressBar", cdOverlay.transform);
            RectTransform cdFillRect = cdFillObj.GetComponent<RectTransform>();
            cdFillRect.anchorMin = new Vector2(0.1f, 0.46f);
            cdFillRect.anchorMax = new Vector2(0.9f, 0.54f);
            cdFillRect.offsetMin = Vector2.zero;
            cdFillRect.offsetMax = Vector2.zero;
            Image cdFillImg = cdFillObj.AddComponent<Image>();
            cdFillImg.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            cdFillImg.type = Image.Type.Filled;
            cdFillImg.fillMethod = Image.FillMethod.Horizontal;
            cdFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            cdFillImg.fillAmount = 0.5f;

            // Cooldown Countdown Text
            GameObject cdTextObj = CreateUIObject("CooldownTimerText", cdOverlay.transform);
            RectTransform cdTextRect = cdTextObj.GetComponent<RectTransform>();
            cdTextRect.anchorMin = new Vector2(0.1f, 0.56f);
            cdTextRect.anchorMax = new Vector2(0.9f, 0.72f);
            cdTextRect.offsetMin = Vector2.zero;
            cdTextRect.offsetMax = Vector2.zero;
            TextMeshProUGUI cdTimerTMP = cdTextObj.AddComponent<TextMeshProUGUI>();
            cdTimerTMP.text = "1.0s";
            cdTimerTMP.fontSize = 20f;
            cdTimerTMP.fontStyle = FontStyles.Bold;
            cdTimerTMP.alignment = TextAlignmentOptions.Center;
            cdTimerTMP.color = Color.white;

            cdOverlay.SetActive(false);

            // Wire serialized fields on CardVisualUI via SerializedObject
            SerializedObject so = new SerializedObject(cardUI);
            so.FindProperty("backgroundImage").objectReferenceValue = bgImg;
            so.FindProperty("frameBorderImage").objectReferenceValue = borderImg;
            so.FindProperty("artworkImage").objectReferenceValue = artImg;
            so.FindProperty("titleText").objectReferenceValue = titleTMP;
            so.FindProperty("typeBadgeText").objectReferenceValue = badgeTMP;
            so.FindProperty("typeBadgeBackground").objectReferenceValue = badgeBg;
            so.FindProperty("descriptionText").objectReferenceValue = descTMP;
            so.FindProperty("initialCooldownBadgeText").objectReferenceValue = icdTMP;
            so.FindProperty("cooldownOverlay").objectReferenceValue = cdOverlay;
            so.FindProperty("cooldownFillImage").objectReferenceValue = cdFillImg;
            so.FindProperty("cooldownTimerText").objectReferenceValue = cdTimerTMP;
            so.FindProperty("readyGlowObject").objectReferenceValue = readyGlow;
            so.FindProperty("readyGlowImage").objectReferenceValue = glowImg;
            so.ApplyModifiedProperties();

            // Save Prefab
            GameObject savedPrefabObj = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return savedPrefabObj.GetComponent<CardVisualUI>();
        }

        private static Canvas EnsureCanvasHierarchy(out EventSystem eventSystem)
        {
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("CombatCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasObj.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                Undo.RegisterCreatedObjectUndo(canvasObj, "Create CombatCanvas");
            }

            eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject esObj = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                eventSystem = esObj.GetComponent<EventSystem>();
                Undo.RegisterCreatedObjectUndo(esObj, "Create EventSystem");
            }
            else
            {
                // Ensure InputSystemUIInputModule is present if modern input system is used
                if (eventSystem.GetComponent<InputSystemUIInputModule>() == null &&
                    eventSystem.GetComponent<BaseInputModule>() == null)
                {
                    eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
                }
            }

            return canvas;
        }

        private static PlayerDeckController EnsurePlayerDeckController()
        {
            var controller = Object.FindFirstObjectByType<PlayerDeckController>();
            if (controller != null)
            {
                return controller;
            }

            GameObject playerObj = GameObject.Find("Player");
            if (playerObj == null)
            {
                playerObj = new GameObject("Player");
                Undo.RegisterCreatedObjectUndo(playerObj, "Create Player GameObject");
            }

            controller = playerObj.AddComponent<PlayerDeckController>();
            playerObj.AddComponent<DeckDebugTester>(); // Bonus: Add tester for easy debugging in PlayMode

            return controller;
        }

        private static RectTransform EnsurePileAnchor(Transform parent, string name, Vector2 anchoredPos, Vector2 anchorPreset)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                RectTransform existingRt = existing.GetComponent<RectTransform>();
                existingRt.anchorMin = anchorPreset;
                existingRt.anchorMax = anchorPreset;
                existingRt.pivot = anchorPreset;
                existingRt.anchoredPosition = anchoredPos;
                return existingRt;
            }

            GameObject anchorObj = new GameObject(name, typeof(RectTransform));
            anchorObj.transform.SetParent(parent, false);

            RectTransform rt = anchorObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorPreset;
            rt.anchorMax = anchorPreset;
            rt.pivot = anchorPreset;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(120f, 160f);

            // Add subtle label or border for visual reference
            Image img = anchorObj.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.08f);

            GameObject textObj = CreateUIObject("Label", anchorObj.transform);
            RectTransform trt = textObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.text = name.Contains("Draw") ? "DRAW PILE" : "DISCARD PILE";
            tmp.fontSize = 11f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 1f, 1f, 0.4f);

            Undo.RegisterCreatedObjectUndo(anchorObj, $"Create {name}");
            return rt;
        }

        private static CardHandSplineVisual EnsureHandVisualHierarchy(
            Transform canvasTransform,
            CardVisualUI cardPrefab,
            PlayerDeckController deckController,
            RectTransform drawPileAnchor)
        {
            CardHandSplineVisual handVisual = Object.FindFirstObjectByType<CardHandSplineVisual>();
            if (handVisual == null)
            {
                GameObject handObj = new GameObject("PlayerHandVisual", typeof(RectTransform), typeof(SplineContainer), typeof(CardHandSplineVisual));
                handObj.transform.SetParent(canvasTransform, false);

                RectTransform rt = handObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 180f);
                rt.sizeDelta = new Vector2(1200f, 300f);

                handVisual = handObj.GetComponent<CardHandSplineVisual>();
                Undo.RegisterCreatedObjectUndo(handObj, "Create PlayerHandVisual");
            }
            else
            {
                RectTransform rt = handVisual.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0f, 180f);
            }

            // Create default 3-knot spline curve
            handVisual.EnsureDefaultSplineKnots();

            // Link references and tuned settings via SerializedObject
            SerializedObject so = new SerializedObject(handVisual);
            so.FindProperty("deckController").objectReferenceValue = deckController;
            so.FindProperty("cardPrefab").objectReferenceValue = cardPrefab;
            so.FindProperty("cardContainer").objectReferenceValue = handVisual.GetComponent<RectTransform>();
            so.FindProperty("drawPileAnchor").objectReferenceValue = drawPileAnchor;
            so.FindProperty("cardSpacingT").floatValue = 0.16f;
            so.FindProperty("maxSplineSpan").floatValue = 0.85f;
            so.FindProperty("rotationMultiplier").floatValue = 1.15f;
            so.FindProperty("hoverLiftY").floatValue = 90f;
            so.ApplyModifiedProperties();

            return handVisual;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
