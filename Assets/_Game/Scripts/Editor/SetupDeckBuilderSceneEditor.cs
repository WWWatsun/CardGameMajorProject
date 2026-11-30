using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;
using Game.Core.Cards;
using Game.DeckBuilder;
using Game.DeckBuilder.UI;

namespace Game.Editor
{
    /// <summary>
    /// Creates reusable Deck Builder UI prefabs and builds/wires the complete DeckBuilder scene in Assets/_Game/Scenes/Hoang/DeckBuilder.unity.
    /// </summary>
    public static class SetupDeckBuilderSceneEditor
    {
        private const string ScenePath = "Assets/_Game/Scenes/Hoang/DeckBuilder.unity";
        private const string PrefabFolder = "Assets/_Game/Prefabs/UI/DeckBuilder";
        private const string DatabasePath = "Assets/_Game/ScriptableObjects/CardDatabase.asset";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static readonly Color BgRoot = new Color(0.05f, 0.06f, 0.09f, 1f);
        private static readonly Color BgPanel = new Color(0.09f, 0.11f, 0.16f, 0.96f);
        private static readonly Color BgPanelHeader = new Color(0.13f, 0.16f, 0.23f, 1f);
        private static readonly Color BgControl = new Color(0.16f, 0.19f, 0.27f, 1f);
        private static readonly Color BorderSubtle = new Color(0.24f, 0.30f, 0.42f, 0.9f);
        private static readonly Color AccentGold = new Color(0.96f, 0.80f, 0.32f, 1f);
        private static readonly Color AccentBlue = new Color(0.22f, 0.56f, 0.94f, 1f);
        private static readonly Color AccentGreen = new Color(0.20f, 0.76f, 0.42f, 1f);
        private static readonly Color AccentRed = new Color(0.82f, 0.25f, 0.26f, 1f);

        private static TMP_FontAsset _font;
        private static Sprite _uiSprite;
        private static Sprite _knobSprite;
        private static Sprite _checkmarkSprite;

        [MenuItem("Tools/Card Game/Setup Deck Builder Scene (Hoang)")]
        public static void SetupScene()
        {
            LoadSharedAssets();
            EnsureFolder(PrefabFolder);

            // 1. Build reusable prefabs
            LeaderPickerCardUI leaderCardPrefab = CreateLeaderPickerCardPrefab();
            DeckBuilderCardThumbnailUI cardThumbPrefab = CreateCardThumbnailPrefab();
            DeckListEntryUI deckEntryPrefab = CreateDeckListEntryPrefab();

            // 2. Open DeckBuilder scene if not already active
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
            {
                if (File.Exists(ScenePath))
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
                else
                {
                    EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                }
            }

            // 3. Camera
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                mainCam = camObj.AddComponent<Camera>();
                camObj.tag = "MainCamera";
            }
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = BgRoot;

            // 4. EventSystem (New Input System)
            EventSystem es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }
            else if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                var legacy = es.GetComponent<StandaloneInputModule>();
                if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            // 5. Canvas
            Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            GameObject canvasObj;
            if (canvas == null)
            {
                canvasObj = new GameObject("DeckBuilderCanvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvasObj.AddComponent<GraphicRaycaster>();
            }
            else
            {
                canvasObj = canvas.gameObject;
                canvasObj.name = "DeckBuilderCanvas";
                if (canvasObj.GetComponent<GraphicRaycaster>() == null) canvasObj.AddComponent<GraphicRaycaster>();
            }

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = mainCam;
            canvas.planeDistance = 10f;
            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            for (int i = canvasObj.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(canvasObj.transform.GetChild(i).gameObject);
            }

            // 6. Fullscreen Background
            GameObject bgObj = CreateUIElement("Background", canvasObj.transform);
            SetStretch(bgObj.GetComponent<RectTransform>());
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = BgRoot;
            bgImg.raycastTarget = false;

            // 7. Build UI Sections
            var headerRefs = BuildHeaderBar(canvasObj.transform);
            GameObject mainContent = CreateUIElement("MainContent", canvasObj.transform);
            RectTransform mainRt = mainContent.GetComponent<RectTransform>();
            mainRt.anchorMin = Vector2.zero;
            mainRt.anchorMax = Vector2.one;
            mainRt.offsetMin = new Vector2(16, 72);
            mainRt.offsetMax = new Vector2(-16, -86);
            HorizontalLayoutGroup mainHlg = mainContent.AddComponent<HorizontalLayoutGroup>();
            mainHlg.spacing = 12;
            mainHlg.childControlWidth = true;
            mainHlg.childControlHeight = true;
            mainHlg.childForceExpandWidth = true;
            mainHlg.childForceExpandHeight = true;

            CardPoolPanelUI cardPoolPanel = BuildCardPoolPanel(mainContent.transform, leaderCardPrefab, cardThumbPrefab);
            DeckListPanelUI deckListPanel = BuildDeckListPanel(mainContent.transform, deckEntryPrefab);
            CardInspectorPanelUI inspectorPanel = BuildCardInspectorPanel(mainContent.transform);

            var bottomRefs = BuildBottomBar(canvasObj.transform);
            RectTransform dragLayer = BuildDragLayer(canvasObj.transform);
            var confirmRefs = BuildConfirmModal(canvasObj.transform);

            // 8. Controller setup
            GameObject ctrlObj = GameObject.Find("[Deck_Builder_Controller]");
            if (ctrlObj == null)
            {
                ctrlObj = new GameObject("[Deck_Builder_Controller]");
            }
            DeckBuilderController controller = ctrlObj.GetComponent<DeckBuilderController>();
            if (controller == null) controller = ctrlObj.AddComponent<DeckBuilderController>();

            DeckBuilderDragController dragController = ctrlObj.GetComponent<DeckBuilderDragController>();
            if (dragController == null) dragController = ctrlObj.AddComponent<DeckBuilderDragController>();

            SerializedObject dSo = new SerializedObject(dragController);
            dSo.FindProperty("rootCanvas").objectReferenceValue = canvas;
            dSo.FindProperty("dragLayer").objectReferenceValue = dragLayer;
            dSo.FindProperty("cardThumbnailPrefab").objectReferenceValue = cardThumbPrefab;
            dSo.FindProperty("deckListPanel").objectReferenceValue = deckListPanel;
            dSo.FindProperty("cardInspectorPanel").objectReferenceValue = inspectorPanel;
            dSo.FindProperty("badgeFont").objectReferenceValue = _font;
            dSo.ApplyModifiedProperties();

            CardDatabaseSO database = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>(DatabasePath);
            SerializedObject cSo = new SerializedObject(controller);
            cSo.FindProperty("cardDatabase").objectReferenceValue = database;
            cSo.FindProperty("cardPoolPanel").objectReferenceValue = cardPoolPanel;
            cSo.FindProperty("deckListPanel").objectReferenceValue = deckListPanel;
            cSo.FindProperty("cardInspectorPanel").objectReferenceValue = inspectorPanel;
            cSo.FindProperty("dragController").objectReferenceValue = dragController;

            cSo.FindProperty("deckNameInput").objectReferenceValue = headerRefs.DeckNameInput;
            cSo.FindProperty("headerLeaderNameText").objectReferenceValue = headerRefs.LeaderNameText;
            cSo.FindProperty("headerPrimaryColorBadge").objectReferenceValue = headerRefs.PrimaryBadge;
            cSo.FindProperty("headerPrimaryColorText").objectReferenceValue = headerRefs.PrimaryBadgeText;
            cSo.FindProperty("headerSecondaryColorBadge").objectReferenceValue = headerRefs.SecondaryBadge;
            cSo.FindProperty("headerSecondaryColorText").objectReferenceValue = headerRefs.SecondaryBadgeText;
            cSo.FindProperty("headerLeaderHoverRelay").objectReferenceValue = headerRefs.LeaderHoverRelay;
            cSo.FindProperty("changeLeaderButton").objectReferenceValue = headerRefs.ChangeLeaderButton;
            cSo.FindProperty("headerDeckCountText").objectReferenceValue = headerRefs.DeckCountText;

            cSo.FindProperty("statusMessageText").objectReferenceValue = bottomRefs.StatusText;
            cSo.FindProperty("loadSavedButton").objectReferenceValue = bottomRefs.LoadSavedButton;
            cSo.FindProperty("clearDeckButton").objectReferenceValue = bottomRefs.ClearButton;
            cSo.FindProperty("saveDeckButton").objectReferenceValue = bottomRefs.SaveButton;

            cSo.FindProperty("confirmModal").objectReferenceValue = confirmRefs.ModalRoot;
            cSo.FindProperty("confirmTitleText").objectReferenceValue = confirmRefs.TitleText;
            cSo.FindProperty("confirmMessageText").objectReferenceValue = confirmRefs.MessageText;
            cSo.FindProperty("confirmYesButton").objectReferenceValue = confirmRefs.YesButton;
            cSo.FindProperty("confirmNoButton").objectReferenceValue = confirmRefs.NoButton;
            cSo.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<color=green><b>[SetupDeckBuilderSceneEditor]</b> Deck Builder scene and prefabs created and wired successfully!</color>");
        }

        #region Prefab Creation

        private static LeaderPickerCardUI CreateLeaderPickerCardPrefab()
        {
            GameObject root = new GameObject("LeaderPickerCard", typeof(RectTransform));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(285, 380);
            LayoutElement le = root.AddComponent<LayoutElement>();
            le.preferredWidth = 285;
            le.preferredHeight = 380;

            Image bg = root.AddComponent<Image>();
            if (_uiSprite != null) bg.sprite = _uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = BgPanel;

            // Selection border (outer glow)
            GameObject selBorderObj = CreateUIElement("SelectionBorder", root.transform);
            SetStretchMargin(selBorderObj.GetComponent<RectTransform>(), -4);
            Image selBorder = selBorderObj.AddComponent<Image>();
            if (_uiSprite != null) selBorder.sprite = _uiSprite;
            selBorder.type = Image.Type.Sliced;
            selBorder.color = AccentGold;
            selBorder.raycastTarget = false;
            selBorderObj.transform.SetAsFirstSibling();
            selBorderObj.SetActive(false);

            // Hover highlight
            GameObject hoverObj = CreateUIElement("HoverHighlight", root.transform);
            SetStretch(hoverObj.GetComponent<RectTransform>());
            Image hoverImg = hoverObj.AddComponent<Image>();
            if (_uiSprite != null) hoverImg.sprite = _uiSprite;
            hoverImg.type = Image.Type.Sliced;
            hoverImg.color = new Color(1f, 1f, 1f, 0.08f);
            hoverImg.raycastTarget = false;
            hoverObj.SetActive(false);

            // Inner layout
            GameObject inner = CreateUIElement("Content", root.transform);
            SetStretchMargin(inner.GetComponent<RectTransform>(), 10);
            VerticalLayoutGroup vlg = inner.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Portrait area with dual color split banner
            GameObject portArea = CreateUIElement("PortraitArea", inner.transform);
            SetFixedHeight(portArea, 92);
            Image portFallbackBg = portArea.AddComponent<Image>();
            portFallbackBg.color = new Color(0.11f, 0.13f, 0.19f, 1f);
            portFallbackBg.raycastTarget = false;

            // Left / Right color bands at top of portrait
            GameObject bandsRow = CreateUIElement("ColorBands", portArea.transform);
            RectTransform bandsRt = bandsRow.GetComponent<RectTransform>();
            bandsRt.anchorMin = new Vector2(0, 1);
            bandsRt.anchorMax = new Vector2(1, 1);
            bandsRt.pivot = new Vector2(0.5f, 1);
            bandsRt.sizeDelta = new Vector2(0, 10);
            HorizontalLayoutGroup bandsHlg = bandsRow.AddComponent<HorizontalLayoutGroup>();
            bandsHlg.childControlWidth = true;
            bandsHlg.childControlHeight = true;
            bandsHlg.childForceExpandWidth = true;
            bandsHlg.childForceExpandHeight = true;

            GameObject pBandObj = CreateUIElement("PrimaryBand", bandsRow.transform);
            Image pBand = pBandObj.AddComponent<Image>();
            pBand.raycastTarget = false;
            GameObject sBandObj = CreateUIElement("SecondaryBand", bandsRow.transform);
            Image sBand = sBandObj.AddComponent<Image>();
            sBand.raycastTarget = false;

            GameObject portImgObj = CreateUIElement("PortraitImage", portArea.transform);
            SetStretchMargin(portImgObj.GetComponent<RectTransform>(), 6);
            Image portImg = portImgObj.AddComponent<Image>();
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;

            TextMeshProUGUI initialsTxt = CreateText("Initials", portArea.transform, "LD", 38, FontStyles.Bold, Color.white);
            SetStretch(initialsTxt.rectTransform);

            // Leader Name
            TextMeshProUGUI nameTxt = CreateText("LeaderName", inner.transform, "Leader Name", 17, FontStyles.Bold, Color.white);
            SetFixedHeight(nameTxt.gameObject, 26);
            nameTxt.enableAutoSizing = true;
            nameTxt.fontSizeMin = 13;
            nameTxt.fontSizeMax = 17;

            // Dual Element Badges Row
            GameObject badgesRow = CreateUIElement("ElementBadges", inner.transform);
            SetFixedHeight(badgesRow, 26);
            HorizontalLayoutGroup bHlg = badgesRow.AddComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 6;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = true;
            bHlg.childForceExpandHeight = true;

            var (pBadgeImg, pBadgeTxt) = CreateBadge("PrimaryBadge", badgesRow.transform, "EARTH", Color.gray);
            pBadgeTxt.fontSize = 11;
            var (sBadgeImg, sBadgeTxt) = CreateBadge("SecondaryBadge", badgesRow.transform, "LIGHT", Color.gray);
            sBadgeTxt.fontSize = 11;

            // Stats line
            TextMeshProUGUI statsTxt = CreateText("StatsText", inner.transform, "Bonus HP: +100 | CD: 1.0x", 12, FontStyles.Normal, new Color(0.85f, 0.90f, 0.96f, 1f));
            SetFixedHeight(statsTxt.gameObject, 20);

            // Passive Box
            GameObject pasBox = CreateUIElement("PassiveBox", inner.transform);
            pasBox.AddComponent<LayoutElement>().flexibleHeight = 1;
            Image pasBg = pasBox.AddComponent<Image>();
            pasBg.color = new Color(0.06f, 0.08f, 0.12f, 0.85f);
            pasBg.raycastTarget = false;
            TextMeshProUGUI pasTxt = CreateText("PassiveText", pasBox.transform, "Passive...", 12, FontStyles.Normal, new Color(0.86f, 0.89f, 0.94f, 1f));
            SetStretchMargin(pasTxt.rectTransform, 6);
            pasTxt.alignment = TextAlignmentOptions.TopLeft;
            pasTxt.textWrappingMode = TextWrappingModes.Normal;
            pasTxt.enableAutoSizing = true;
            pasTxt.fontSizeMin = 10;
            pasTxt.fontSizeMax = 12;

            // Ultimate line
            TextMeshProUGUI ultTxt = CreateText("UltimateText", inner.transform, "Ultimate: ...", 12, FontStyles.Normal, new Color(1f, 0.78f, 0.50f, 1f));
            SetFixedHeight(ultTxt.gameObject, 20);
            ultTxt.overflowMode = TextOverflowModes.Ellipsis;
            ultTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // Select Button
            Button selectBtn = CreateButton("SelectButton", inner.transform, "PICK LEADER", new Vector2(0, 38), AccentBlue, 14);
            SetFixedHeight(selectBtn.gameObject, 38);

            LeaderPickerCardUI comp = root.AddComponent<LeaderPickerCardUI>();
            SerializedObject so = new SerializedObject(comp);
            so.FindProperty("cardBackground").objectReferenceValue = bg;
            so.FindProperty("selectionBorder").objectReferenceValue = selBorder;
            so.FindProperty("hoverHighlight").objectReferenceValue = hoverImg;
            so.FindProperty("portraitImage").objectReferenceValue = portImg;
            so.FindProperty("portraitFallbackBg").objectReferenceValue = portFallbackBg;
            so.FindProperty("primaryArtBand").objectReferenceValue = pBand;
            so.FindProperty("secondaryArtBand").objectReferenceValue = sBand;
            so.FindProperty("portraitInitialsText").objectReferenceValue = initialsTxt;
            so.FindProperty("nameText").objectReferenceValue = nameTxt;
            so.FindProperty("primaryElementBadge").objectReferenceValue = pBadgeImg;
            so.FindProperty("primaryElementText").objectReferenceValue = pBadgeTxt;
            so.FindProperty("secondaryElementBadge").objectReferenceValue = sBadgeImg;
            so.FindProperty("secondaryElementText").objectReferenceValue = sBadgeTxt;
            so.FindProperty("statsText").objectReferenceValue = statsTxt;
            so.FindProperty("passiveText").objectReferenceValue = pasTxt;
            so.FindProperty("ultimateText").objectReferenceValue = ultTxt;
            so.FindProperty("selectButton").objectReferenceValue = selectBtn;
            so.ApplyModifiedProperties();

            string path = $"{PrefabFolder}/LeaderPickerCard.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab.GetComponent<LeaderPickerCardUI>();
        }

        private static DeckBuilderCardThumbnailUI CreateCardThumbnailPrefab()
        {
            GameObject root = new GameObject("DeckBuilderCardThumbnail", typeof(RectTransform));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(158, 214);
            root.AddComponent<CanvasGroup>();

            // Rarity border frame
            Image borderImg = root.AddComponent<Image>();
            if (_uiSprite != null) borderImg.sprite = _uiSprite;
            borderImg.type = Image.Type.Sliced;
            borderImg.color = Color.gray;

            // Inner card body
            GameObject body = CreateUIElement("Background", root.transform);
            SetStretchMargin(body.GetComponent<RectTransform>(), 3);
            Image bgImg = body.AddComponent<Image>();
            bgImg.color = new Color(0.11f, 0.13f, 0.18f, 1f);
            bgImg.raycastTarget = false;

            // Top Element Strip
            GameObject strip = CreateUIElement("ElementStrip", body.transform);
            RectTransform stripRt = strip.GetComponent<RectTransform>();
            stripRt.anchorMin = new Vector2(0, 1);
            stripRt.anchorMax = new Vector2(1, 1);
            stripRt.pivot = new Vector2(0.5f, 1);
            stripRt.sizeDelta = new Vector2(0, 7);
            Image stripImg = strip.AddComponent<Image>();
            stripImg.raycastTarget = false;

            // Artwork container
            GameObject artBox = CreateUIElement("ArtworkBox", body.transform);
            RectTransform artRt = artBox.GetComponent<RectTransform>();
            artRt.anchorMin = new Vector2(0.06f, 0.44f);
            artRt.anchorMax = new Vector2(0.94f, 0.91f);
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            Image artFallbackBg = artBox.AddComponent<Image>();
            artFallbackBg.color = new Color(0.15f, 0.18f, 0.25f, 1f);
            artFallbackBg.raycastTarget = false;

            GameObject artImgObj = CreateUIElement("ArtworkImage", artBox.transform);
            SetStretch(artImgObj.GetComponent<RectTransform>());
            Image artImg = artImgObj.AddComponent<Image>();
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            TextMeshProUGUI artFallbackTxt = CreateText("FallbackType", artBox.transform, "ATK", 24, FontStyles.Bold, Color.white);
            SetStretch(artFallbackTxt.rectTransform);

            // Cooldown badge top-right inside art
            GameObject cdBadge = CreateUIElement("CooldownBadge", artBox.transform);
            RectTransform cdRt = cdBadge.GetComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(1, 1);
            cdRt.anchorMax = new Vector2(1, 1);
            cdRt.pivot = new Vector2(1, 1);
            cdRt.anchoredPosition = new Vector2(-4, -4);
            cdRt.sizeDelta = new Vector2(44, 22);
            Image cdBg = cdBadge.AddComponent<Image>();
            cdBg.color = new Color(0.05f, 0.06f, 0.09f, 0.88f);
            cdBg.raycastTarget = false;
            TextMeshProUGUI cdTxt = CreateText("CooldownText", cdBadge.transform, "1.5s", 12, FontStyles.Bold, new Color(0.45f, 0.90f, 1f, 1f));
            SetStretch(cdTxt.rectTransform);

            // Card Name
            TextMeshProUGUI nameTxt = CreateText("NameText", body.transform, "Card Name", 14, FontStyles.Bold, Color.white);
            RectTransform nameRt = nameTxt.rectTransform;
            nameRt.anchorMin = new Vector2(0.05f, 0.24f);
            nameRt.anchorMax = new Vector2(0.95f, 0.42f);
            nameRt.offsetMin = Vector2.zero;
            nameRt.offsetMax = Vector2.zero;
            nameTxt.enableAutoSizing = true;
            nameTxt.fontSizeMin = 10;
            nameTxt.fontSizeMax = 14;
            nameTxt.textWrappingMode = TextWrappingModes.Normal;

            // Element badge bottom-left
            var (elBadgeImg, elBadgeTxt) = CreateBadge("ElementBadge", body.transform, "FIRE", Color.red);
            RectTransform elRt = elBadgeImg.rectTransform;
            elRt.anchorMin = new Vector2(0.05f, 0.05f);
            elRt.anchorMax = new Vector2(0.56f, 0.19f);
            elRt.offsetMin = Vector2.zero;
            elRt.offsetMax = Vector2.zero;
            elBadgeTxt.fontSize = 11;

            // Type label above or beside
            TextMeshProUGUI typeTxt = CreateText("TypeText", body.transform, "Attack", 11, FontStyles.Bold, Color.white);
            RectTransform typeRt = typeTxt.rectTransform;
            typeRt.anchorMin = new Vector2(0.05f, 0.19f);
            typeRt.anchorMax = new Vector2(0.60f, 0.25f);
            typeRt.offsetMin = Vector2.zero;
            typeRt.offsetMax = Vector2.zero;
            typeTxt.alignment = TextAlignmentOptions.Left;

            // Copy count badge bottom-right
            GameObject copyBadge = CreateUIElement("CopyCountBadge", body.transform);
            RectTransform copyRt = copyBadge.GetComponent<RectTransform>();
            copyRt.anchorMin = new Vector2(0.60f, 0.05f);
            copyRt.anchorMax = new Vector2(0.95f, 0.20f);
            copyRt.offsetMin = Vector2.zero;
            copyRt.offsetMax = Vector2.zero;
            Image copyBg = copyBadge.AddComponent<Image>();
            if (_uiSprite != null) copyBg.sprite = _uiSprite;
            copyBg.type = Image.Type.Sliced;
            copyBg.color = new Color(0.18f, 0.21f, 0.28f, 0.95f);
            copyBg.raycastTarget = false;
            TextMeshProUGUI copyTxt = CreateText("CopyCountText", copyBadge.transform, "0/3", 13, FontStyles.Bold, Color.white);
            SetStretch(copyTxt.rectTransform);

            // Status Overlay (WRONG COLOR / MAX 3/3 / DECK FULL)
            GameObject overlay = CreateUIElement("StatusOverlay", root.transform);
            SetStretchMargin(overlay.GetComponent<RectTransform>(), 3);
            Image overlayImg = overlay.AddComponent<Image>();
            overlayImg.color = new Color(0.04f, 0.05f, 0.08f, 0.55f);
            overlayImg.raycastTarget = false;

            GameObject pill = CreateUIElement("OverlayPill", overlay.transform);
            RectTransform pillRt = pill.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(0.06f, 0.44f);
            pillRt.anchorMax = new Vector2(0.94f, 0.56f);
            pillRt.offsetMin = Vector2.zero;
            pillRt.offsetMax = Vector2.zero;
            Image pillImg = pill.AddComponent<Image>();
            pillImg.color = new Color(0.08f, 0.09f, 0.13f, 0.95f);
            pillImg.raycastTarget = false;
            TextMeshProUGUI overlayTxt = CreateText("StatusText", pill.transform, "WRONG COLOR", 11, FontStyles.Bold, new Color(1f, 0.85f, 0.35f, 1f));
            SetStretch(overlayTxt.rectTransform);
            overlay.SetActive(false);

            // Hover Highlight
            GameObject hoverObj = CreateUIElement("HoverHighlight", root.transform);
            SetStretch(hoverObj.GetComponent<RectTransform>());
            Image hoverImg = hoverObj.AddComponent<Image>();
            if (_uiSprite != null) hoverImg.sprite = _uiSprite;
            hoverImg.type = Image.Type.Sliced;
            hoverImg.color = new Color(1f, 1f, 1f, 0.14f);
            hoverImg.raycastTarget = false;
            hoverObj.SetActive(false);

            // Acquisition Badge (NEW / +COPY)
            GameObject acqBadge = CreateUIElement("AcquisitionBadge", body.transform);
            RectTransform acqRt = acqBadge.GetComponent<RectTransform>();
            acqRt.anchorMin = new Vector2(0f, 1f);
            acqRt.anchorMax = new Vector2(0f, 1f);
            acqRt.pivot = new Vector2(0f, 1f);
            acqRt.anchoredPosition = new Vector2(5f, -11f);
            acqRt.sizeDelta = new Vector2(56f, 20f);
            Image acqBg = acqBadge.AddComponent<Image>();
            if (_uiSprite != null) acqBg.sprite = _uiSprite;
            acqBg.type = Image.Type.Sliced;
            acqBg.color = new Color(0.96f, 0.74f, 0.15f, 0.98f);
            acqBg.raycastTarget = false;

            TextMeshProUGUI acqTxt = CreateText("BadgeText", acqBadge.transform, "NEW", 11, FontStyles.Bold, new Color(0.1f, 0.11f, 0.15f, 1f));
            SetStretch(acqTxt.rectTransform);
            acqTxt.raycastTarget = false;
            acqBadge.SetActive(false);

            DeckBuilderCardThumbnailUI comp = root.AddComponent<DeckBuilderCardThumbnailUI>();
            SerializedObject so = new SerializedObject(comp);
            so.FindProperty("backgroundImage").objectReferenceValue = bgImg;
            so.FindProperty("frameBorderImage").objectReferenceValue = borderImg;
            so.FindProperty("elementStripImage").objectReferenceValue = stripImg;
            so.FindProperty("artworkImage").objectReferenceValue = artImg;
            so.FindProperty("artworkFallbackBg").objectReferenceValue = artFallbackBg;
            so.FindProperty("artworkFallbackText").objectReferenceValue = artFallbackTxt;
            so.FindProperty("nameText").objectReferenceValue = nameTxt;
            so.FindProperty("elementBadgeImage").objectReferenceValue = elBadgeImg;
            so.FindProperty("elementBadgeText").objectReferenceValue = elBadgeTxt;
            so.FindProperty("typeText").objectReferenceValue = typeTxt;
            so.FindProperty("cooldownBadgeText").objectReferenceValue = cdTxt;
            so.FindProperty("copyCountBadgeBg").objectReferenceValue = copyBg;
            so.FindProperty("copyCountText").objectReferenceValue = copyTxt;
            so.FindProperty("statusOverlay").objectReferenceValue = overlay;
            so.FindProperty("statusOverlayText").objectReferenceValue = overlayTxt;
            so.FindProperty("hoverHighlight").objectReferenceValue = hoverImg;
            so.FindProperty("acquisitionBadge").objectReferenceValue = acqBadge;
            so.FindProperty("acquisitionBadgeBg").objectReferenceValue = acqBg;
            so.FindProperty("acquisitionBadgeText").objectReferenceValue = acqTxt;
            so.ApplyModifiedProperties();

            string path = $"{PrefabFolder}/DeckBuilderCardThumbnail.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab.GetComponent<DeckBuilderCardThumbnailUI>();
        }

        private static DeckListEntryUI CreateDeckListEntryPrefab()
        {
            GameObject root = new GameObject("DeckListEntry", typeof(RectTransform));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(360, 48);
            root.AddComponent<CanvasGroup>();
            LayoutElement le = root.AddComponent<LayoutElement>();
            le.preferredHeight = 48;
            le.minHeight = 48;

            Image rowBg = root.AddComponent<Image>();
            if (_uiSprite != null) rowBg.sprite = _uiSprite;
            rowBg.type = Image.Type.Sliced;
            rowBg.color = new Color(0.13f, 0.16f, 0.22f, 1f);

            // Hover highlight overlay
            GameObject hoverObj = CreateUIElement("HoverHighlight", root.transform);
            SetStretch(hoverObj.GetComponent<RectTransform>());
            Image hoverImg = hoverObj.AddComponent<Image>();
            hoverImg.color = new Color(1f, 1f, 1f, 0.08f);
            hoverImg.raycastTarget = false;
            hoverObj.SetActive(false);

            GameObject rowContent = CreateUIElement("Row", root.transform);
            SetStretch(rowContent.GetComponent<RectTransform>());
            HorizontalLayoutGroup hlg = rowContent.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(0, 8, 4, 4);
            hlg.spacing = 8;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            // Left Element Bar
            GameObject barObj = CreateUIElement("ElementBar", rowContent.transform);
            barObj.AddComponent<LayoutElement>().preferredWidth = 8;
            Image barImg = barObj.AddComponent<Image>();
            barImg.raycastTarget = false;

            // Name & Meta container
            GameObject textCol = CreateUIElement("TextColumn", rowContent.transform);
            textCol.AddComponent<LayoutElement>().flexibleWidth = 1;
            VerticalLayoutGroup textVlg = textCol.AddComponent<VerticalLayoutGroup>();
            textVlg.childControlWidth = true;
            textVlg.childControlHeight = true;
            textVlg.childForceExpandWidth = true;
            textVlg.childForceExpandHeight = true;

            TextMeshProUGUI nameTxt = CreateText("NameText", textCol.transform, "Card Name", 14, FontStyles.Bold, Color.white);
            nameTxt.alignment = TextAlignmentOptions.BottomLeft;
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;

            TextMeshProUGUI metaTxt = CreateText("MetaText", textCol.transform, "[Attack] Fire · 1.5s", 11, FontStyles.Normal, new Color(0.75f, 0.82f, 0.90f, 1f));
            metaTxt.alignment = TextAlignmentOptions.TopLeft;
            metaTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // Copy count
            TextMeshProUGUI copyTxt = CreateText("CopyCount", rowContent.transform, "×2", 16, FontStyles.Bold, AccentGold);
            copyTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 34;

            // + / - buttons
            Button addBtn = CreateButton("AddBtn", rowContent.transform, "+", new Vector2(30, 30), AccentGreen, 16);
            LayoutElement addLe = addBtn.gameObject.AddComponent<LayoutElement>();
            addLe.preferredWidth = 30;
            addLe.preferredHeight = 30;

            Button removeBtn = CreateButton("RemoveBtn", rowContent.transform, "−", new Vector2(30, 30), AccentRed, 18);
            LayoutElement remLe = removeBtn.gameObject.AddComponent<LayoutElement>();
            remLe.preferredWidth = 30;
            remLe.preferredHeight = 30;

            DeckListEntryUI comp = root.AddComponent<DeckListEntryUI>();
            SerializedObject so = new SerializedObject(comp);
            so.FindProperty("rowBackground").objectReferenceValue = rowBg;
            so.FindProperty("elementBar").objectReferenceValue = barImg;
            so.FindProperty("hoverHighlight").objectReferenceValue = hoverImg;
            so.FindProperty("nameText").objectReferenceValue = nameTxt;
            so.FindProperty("metaText").objectReferenceValue = metaTxt;
            so.FindProperty("copyCountText").objectReferenceValue = copyTxt;
            so.FindProperty("addButton").objectReferenceValue = addBtn;
            so.FindProperty("removeButton").objectReferenceValue = removeBtn;
            so.ApplyModifiedProperties();

            string path = $"{PrefabFolder}/DeckListEntry.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab.GetComponent<DeckListEntryUI>();
        }

        #endregion

        #region Scene Panels

        private struct HeaderRefs
        {
            public TMP_InputField DeckNameInput;
            public TextMeshProUGUI LeaderNameText;
            public Image PrimaryBadge;
            public TextMeshProUGUI PrimaryBadgeText;
            public Image SecondaryBadge;
            public TextMeshProUGUI SecondaryBadgeText;
            public PointerHoverRelay LeaderHoverRelay;
            public Button ChangeLeaderButton;
            public TextMeshProUGUI DeckCountText;
        }

        private static HeaderRefs BuildHeaderBar(Transform parent)
        {
            GameObject bar = CreateUIElement("HeaderBar", parent);
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.anchoredPosition = new Vector2(0, -10);
            rt.sizeDelta = new Vector2(-32, 68);

            Image bg = bar.AddComponent<Image>();
            if (_uiSprite != null) bg.sprite = _uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = BgPanel;

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(18, 18, 10, 10);
            hlg.spacing = 14;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            TextMeshProUGUI title = CreateText("TitleText", bar.transform, "DECK BUILDER", 24, FontStyles.Bold, AccentGold);
            title.alignment = TextAlignmentOptions.Left;
            title.gameObject.AddComponent<LayoutElement>().preferredWidth = 200;

            // Active Leader pill (hoverable)
            GameObject leaderPill = CreateUIElement("LeaderPill", bar.transform);
            LayoutElement pillLe = leaderPill.AddComponent<LayoutElement>();
            pillLe.preferredWidth = 440;
            pillLe.preferredHeight = 44;
            Image pillBg = leaderPill.AddComponent<Image>();
            if (_uiSprite != null) pillBg.sprite = _uiSprite;
            pillBg.type = Image.Type.Sliced;
            pillBg.color = BgControl;
            PointerHoverRelay hoverRelay = leaderPill.AddComponent<PointerHoverRelay>();

            HorizontalLayoutGroup pillHlg = leaderPill.AddComponent<HorizontalLayoutGroup>();
            pillHlg.padding = new RectOffset(12, 10, 6, 6);
            pillHlg.spacing = 8;
            pillHlg.childAlignment = TextAnchor.MiddleLeft;
            pillHlg.childControlWidth = true;
            pillHlg.childControlHeight = true;
            pillHlg.childForceExpandWidth = false;
            pillHlg.childForceExpandHeight = true;

            TextMeshProUGUI leaderNameTxt = CreateText("LeaderNameText", leaderPill.transform, "No Leader Selected", 15, FontStyles.Bold, Color.white);
            leaderNameTxt.alignment = TextAlignmentOptions.Left;
            leaderNameTxt.overflowMode = TextOverflowModes.Ellipsis;
            leaderNameTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            var (pBadge, pTxt) = CreateBadge("PrimaryBadge", leaderPill.transform, "EARTH", Color.gray);
            pBadge.gameObject.AddComponent<LayoutElement>().preferredWidth = 82;
            pTxt.fontSize = 11;

            var (sBadge, sTxt) = CreateBadge("SecondaryBadge", leaderPill.transform, "LIGHT", Color.gray);
            sBadge.gameObject.AddComponent<LayoutElement>().preferredWidth = 82;
            sTxt.fontSize = 11;

            Button changeLeaderBtn = CreateButton("ChangeLeaderButton", bar.transform, "Change Leader", new Vector2(148, 42), new Color(0.24f, 0.31f, 0.45f, 1f), 14);
            LayoutElement clLe = changeLeaderBtn.gameObject.AddComponent<LayoutElement>();
            clLe.preferredWidth = 148;
            clLe.preferredHeight = 42;

            // Spacer
            GameObject spacer = CreateUIElement("Spacer", bar.transform);
            spacer.AddComponent<LayoutElement>().flexibleWidth = 1;

            // Deck Name input
            TextMeshProUGUI nameLbl = CreateText("DeckNameLabel", bar.transform, "Deck Name:", 14, FontStyles.Bold, new Color(0.75f, 0.82f, 0.92f, 1f));
            nameLbl.alignment = TextAlignmentOptions.Right;
            nameLbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 95;

            TMP_InputField deckNameInput = CreateInputField("DeckNameInput", bar.transform, "Enter deck name...", new Vector2(280, 40));
            LayoutElement dniLe = deckNameInput.gameObject.AddComponent<LayoutElement>();
            dniLe.preferredWidth = 280;
            dniLe.preferredHeight = 40;

            TextMeshProUGUI deckCountTxt = CreateText("HeaderDeckCount", bar.transform, "0 / 20", 20, FontStyles.Bold, AccentGold);
            deckCountTxt.alignment = TextAlignmentOptions.Right;
            deckCountTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 110;

            return new HeaderRefs
            {
                DeckNameInput = deckNameInput,
                LeaderNameText = leaderNameTxt,
                PrimaryBadge = pBadge,
                PrimaryBadgeText = pTxt,
                SecondaryBadge = sBadge,
                SecondaryBadgeText = sTxt,
                LeaderHoverRelay = hoverRelay,
                ChangeLeaderButton = changeLeaderBtn,
                DeckCountText = deckCountTxt
            };
        }

        private static CardPoolPanelUI BuildCardPoolPanel(Transform parent, LeaderPickerCardUI leaderCardPrefab, DeckBuilderCardThumbnailUI thumbPrefab)
        {
            GameObject panel = CreatePanelContainer("CardPoolPanel", parent, 5.0f);
            VerticalLayoutGroup vlg = panel.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 10);
            vlg.spacing = 8;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Header row
            GameObject headerRow = CreateUIElement("HeaderRow", panel.transform);
            SetFixedHeight(headerRow, 32);
            HorizontalLayoutGroup hHlg = headerRow.AddComponent<HorizontalLayoutGroup>();
            hHlg.spacing = 10;
            hHlg.childControlWidth = true;
            hHlg.childControlHeight = true;
            hHlg.childForceExpandWidth = false;
            hHlg.childForceExpandHeight = true;

            TextMeshProUGUI headerTxt = CreateText("HeaderCount", headerRow.transform, "STEP 1: PICK A LEADER", 17, FontStyles.Bold, AccentGold);
            headerTxt.alignment = TextAlignmentOptions.Left;
            headerTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            // Leader Instruction Banner (shown when no leader is selected)
            GameObject leaderBanner = CreateUIElement("LeaderInstructionBanner", panel.transform);
            SetFixedHeight(leaderBanner, 38);
            Image bannerBg = leaderBanner.AddComponent<Image>();
            bannerBg.color = new Color(0.14f, 0.19f, 0.29f, 0.95f);
            bannerBg.raycastTarget = false;
            TextMeshProUGUI bannerTxt = CreateText("BannerText", leaderBanner.transform,
                "Pick a Leader card below first. Only cards matching your Leader's 2 colors (+ Neutral) can enter your 20-card deck.",
                13, FontStyles.Normal, new Color(0.85f, 0.92f, 1f, 1f));
            SetStretchMargin(bannerTxt.rectTransform, 8);
            bannerTxt.alignment = TextAlignmentOptions.Left;
            bannerTxt.textWrappingMode = TextWrappingModes.Normal;

            // Search + Card Filters row
            GameObject filterRow = CreateUIElement("FilterRow", panel.transform);
            SetFixedHeight(filterRow, 38);
            HorizontalLayoutGroup fHlg = filterRow.AddComponent<HorizontalLayoutGroup>();
            fHlg.spacing = 8;
            fHlg.childControlWidth = true;
            fHlg.childControlHeight = true;
            fHlg.childForceExpandWidth = false;
            fHlg.childForceExpandHeight = true;

            TMP_InputField searchInput = CreateInputField("SearchInput", filterRow.transform, "Search by name or effect...", new Vector2(200, 38));
            searchInput.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            GameObject cardFiltersGroup = CreateUIElement("CardFiltersGroup", filterRow.transform);
            LayoutElement cfgLe = cardFiltersGroup.AddComponent<LayoutElement>();
            cfgLe.preferredWidth = 344;
            cfgLe.flexibleWidth = 0;
            HorizontalLayoutGroup cfgHlg = cardFiltersGroup.AddComponent<HorizontalLayoutGroup>();
            cfgHlg.spacing = 8;
            cfgHlg.childControlWidth = true;
            cfgHlg.childControlHeight = true;
            cfgHlg.childForceExpandWidth = false;
            cfgHlg.childForceExpandHeight = true;

            TMP_Dropdown typeDropdown = CreateDropdown("TypeDropdown", cardFiltersGroup.transform, new Vector2(148, 38));
            typeDropdown.gameObject.AddComponent<LayoutElement>().preferredWidth = 148;

            TMP_Dropdown sortDropdown = CreateDropdown("SortDropdown", cardFiltersGroup.transform, new Vector2(188, 38));
            sortDropdown.gameObject.AddComponent<LayoutElement>().preferredWidth = 188;

            // Element Filter Buttons Strip (only visible after leader chosen)
            GameObject elementRow = CreateUIElement("ElementFilterRow", panel.transform);
            SetFixedHeight(elementRow, 34);
            HorizontalLayoutGroup elHlg = elementRow.AddComponent<HorizontalLayoutGroup>();
            elHlg.spacing = 6;
            elHlg.childControlWidth = true;
            elHlg.childControlHeight = true;
            elHlg.childForceExpandWidth = true;
            elHlg.childForceExpandHeight = true;

            Button[] elButtons = new Button[8];
            Image[] elOutlines = new Image[8];

            string[] labels = { "ALL", "NEUTRAL", "FIRE", "WATER", "EARTH", "AIR", "LIGHT", "DARK" };
            Color[] colors =
            {
                new Color(0.24f, 0.28f, 0.36f, 1f),
                CardColorUtility.GetElementColor(ElementType.Neutral),
                CardColorUtility.GetElementColor(ElementType.Fire),
                CardColorUtility.GetElementColor(ElementType.Water),
                CardColorUtility.GetElementColor(ElementType.Earth),
                CardColorUtility.GetElementColor(ElementType.Air),
                CardColorUtility.GetElementColor(ElementType.Light),
                CardColorUtility.GetElementColor(ElementType.Dark)
            };

            for (int i = 0; i < 8; i++)
            {
                Button btn = CreateButton($"Filter_{labels[i]}", elementRow.transform, labels[i], new Vector2(80, 34), colors[i], 12);
                btn.gameObject.AddComponent<CanvasGroup>();

                float lum = 0.299f * colors[i].r + 0.587f * colors[i].g + 0.114f * colors[i].b;
                var txt = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null && lum > 0.62f) txt.color = new Color(0.08f, 0.09f, 0.12f, 1f);

                GameObject outlineObj = CreateUIElement("SelectedIndicator", btn.transform);
                RectTransform indRt = outlineObj.GetComponent<RectTransform>();
                indRt.anchorMin = new Vector2(0, 0);
                indRt.anchorMax = new Vector2(1, 0);
                indRt.pivot = new Vector2(0.5f, 0);
                indRt.anchoredPosition = Vector2.zero;
                indRt.sizeDelta = new Vector2(0, 5);
                Image outImg = outlineObj.AddComponent<Image>();
                outImg.color = Color.white;
                outImg.raycastTarget = false;
                outImg.enabled = (i == 0);

                elButtons[i] = btn;
                elOutlines[i] = outImg;
            }

            // Stage container holding either LeadersScrollView or CardsScrollView
            GameObject gridStage = CreateUIElement("GridStage", panel.transform);
            gridStage.AddComponent<LayoutElement>().flexibleHeight = 1;

            // Leaders ScrollView (State A: no leader chosen yet)
            var (leadersScroll, leadersContentRt) = CreateScrollView("LeadersScrollView", gridStage.transform);
            SetStretch(leadersScroll.GetComponent<RectTransform>());
            GridLayoutGroup leadersGrid = leadersContentRt.gameObject.AddComponent<GridLayoutGroup>();
            leadersGrid.cellSize = new Vector2(285, 380);
            leadersGrid.spacing = new Vector2(14, 14);
            leadersGrid.padding = new RectOffset(10, 10, 10, 10);
            leadersGrid.constraint = GridLayoutGroup.Constraint.Flexible;
            ContentSizeFitter leadersCsf = leadersContentRt.gameObject.AddComponent<ContentSizeFitter>();
            leadersCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Cards ScrollView (State B: leader chosen)
            var (cardsScroll, cardsContentRt) = CreateScrollView("CardsScrollView", gridStage.transform);
            SetStretch(cardsScroll.GetComponent<RectTransform>());
            GridLayoutGroup cardsGrid = cardsContentRt.gameObject.AddComponent<GridLayoutGroup>();
            cardsGrid.cellSize = new Vector2(158, 214);
            cardsGrid.spacing = new Vector2(10, 10);
            cardsGrid.padding = new RectOffset(8, 8, 8, 8);
            cardsGrid.constraint = GridLayoutGroup.Constraint.Flexible;
            ContentSizeFitter cardsCsf = cardsContentRt.gameObject.AddComponent<ContentSizeFitter>();
            cardsCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TextMeshProUGUI emptyTxt = CreateText("EmptyStateText", gridStage.transform, "No cards match the current filter.", 18, FontStyles.Normal, new Color(0.60f, 0.68f, 0.78f, 1f));
            SetStretch(emptyTxt.rectTransform);
            emptyTxt.gameObject.SetActive(false);

            CardPoolPanelUI comp = panel.AddComponent<CardPoolPanelUI>();
            SerializedObject so = new SerializedObject(comp);
            so.FindProperty("leadersScrollView").objectReferenceValue = leadersScroll.gameObject;
            so.FindProperty("leadersGridContainer").objectReferenceValue = leadersContentRt;
            so.FindProperty("leaderCardPrefab").objectReferenceValue = leaderCardPrefab;
            so.FindProperty("leaderInstructionBanner").objectReferenceValue = leaderBanner;

            so.FindProperty("cardsScrollView").objectReferenceValue = cardsScroll.gameObject;
            so.FindProperty("cardsGridContainer").objectReferenceValue = cardsContentRt;
            so.FindProperty("cardThumbnailPrefab").objectReferenceValue = thumbPrefab;

            so.FindProperty("headerCountText").objectReferenceValue = headerTxt;
            so.FindProperty("emptyStateText").objectReferenceValue = emptyTxt;
            so.FindProperty("searchInputField").objectReferenceValue = searchInput;
            so.FindProperty("cardFiltersGroup").objectReferenceValue = cardFiltersGroup;
            so.FindProperty("typeFilterDropdown").objectReferenceValue = typeDropdown;
            so.FindProperty("sortDropdown").objectReferenceValue = sortDropdown;
            so.FindProperty("elementFilterRow").objectReferenceValue = elementRow;

            SerializedProperty btnsProp = so.FindProperty("elementFilterButtons");
            SerializedProperty outsProp = so.FindProperty("elementFilterOutlines");
            btnsProp.arraySize = 8;
            outsProp.arraySize = 8;
            for (int i = 0; i < 8; i++)
            {
                btnsProp.GetArrayElementAtIndex(i).objectReferenceValue = elButtons[i];
                outsProp.GetArrayElementAtIndex(i).objectReferenceValue = elOutlines[i];
            }
            so.ApplyModifiedProperties();

            return comp;
        }

        private static DeckListPanelUI BuildDeckListPanel(Transform parent, DeckListEntryUI entryPrefab)
        {
            GameObject panel = CreatePanelContainer("DeckListPanel", parent, 2.3f);
            VerticalLayoutGroup vlg = panel.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 10);
            vlg.spacing = 6;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Title & Count
            GameObject headerRow = CreateUIElement("HeaderRow", panel.transform);
            SetFixedHeight(headerRow, 32);
            HorizontalLayoutGroup hHlg = headerRow.AddComponent<HorizontalLayoutGroup>();
            hHlg.childControlWidth = true;
            hHlg.childControlHeight = true;
            hHlg.childForceExpandWidth = false;
            hHlg.childForceExpandHeight = true;

            TextMeshProUGUI titleTxt = CreateText("Title", headerRow.transform, "CURRENT DECK", 17, FontStyles.Bold, AccentGold);
            titleTxt.alignment = TextAlignmentOptions.Left;
            titleTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            TextMeshProUGUI countTxt = CreateText("DeckCount", headerRow.transform, "0 / 20 Cards", 16, FontStyles.Bold, AccentGold);
            countTxt.alignment = TextAlignmentOptions.Right;
            countTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 135;

            // Progress Bar
            GameObject progBgObj = CreateUIElement("ProgressBarBg", panel.transform);
            SetFixedHeight(progBgObj, 8);
            Image progBg = progBgObj.AddComponent<Image>();
            progBg.color = new Color(0.05f, 0.06f, 0.09f, 1f);
            progBg.raycastTarget = false;

            GameObject progFillObj = CreateUIElement("ProgressFill", progBgObj.transform);
            SetStretch(progFillObj.GetComponent<RectTransform>());
            Image progFill = progFillObj.AddComponent<Image>();
            if (_uiSprite != null) progFill.sprite = _uiSprite;
            progFill.type = Image.Type.Filled;
            progFill.fillMethod = Image.FillMethod.Horizontal;
            progFill.fillAmount = 0f;
            progFill.color = AccentBlue;
            progFill.raycastTarget = false;

            TextMeshProUGUI allowedColorsTxt = CreateText("AllowedColors", panel.transform, "No Leader Selected", 13, FontStyles.Normal, Color.white);
            allowedColorsTxt.alignment = TextAlignmentOptions.Left;
            SetFixedHeight(allowedColorsTxt.gameObject, 22);

            TextMeshProUGUI statsTxt = CreateText("StatsSummary", panel.transform, "Atk:0 | Skl:0 | Pwr:0 | Smn:0 | Avg CD: 0.0s", 12, FontStyles.Normal, new Color(0.82f, 0.88f, 0.95f, 1f));
            statsTxt.alignment = TextAlignmentOptions.Left;
            SetFixedHeight(statsTxt.gameObject, 20);

            // ScrollView List
            var (scrollRect, contentRt) = CreateScrollView("DeckEntriesScrollView", panel.transform);
            scrollRect.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;

            VerticalLayoutGroup listVlg = contentRt.gameObject.AddComponent<VerticalLayoutGroup>();
            listVlg.spacing = 6;
            listVlg.padding = new RectOffset(4, 4, 4, 4);
            listVlg.childControlWidth = true;
            listVlg.childControlHeight = false;
            listVlg.childForceExpandWidth = true;
            listVlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentRt.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject emptyHintObj = CreateUIElement("EmptyDeckHint", scrollRect.viewport);
            SetStretchMargin(emptyHintObj.GetComponent<RectTransform>(), 18);
            TextMeshProUGUI emptyHintTxt = emptyHintObj.AddComponent<TextMeshProUGUI>();
            if (_font != null) emptyHintTxt.font = _font;
            emptyHintTxt.text = "Your deck is empty.\n\nClick or drag cards from the Card Database here to add up to 3 copies of each card until you reach 20 cards.";
            emptyHintTxt.fontSize = 15;
            emptyHintTxt.color = new Color(0.60f, 0.68f, 0.78f, 1f);
            emptyHintTxt.alignment = TextAlignmentOptions.Center;
            emptyHintTxt.textWrappingMode = TextWrappingModes.Normal;
            emptyHintTxt.raycastTarget = false;

            // Drop highlight overlay (ignored by VerticalLayoutGroup)
            GameObject dropOverlayObj = CreateUIElement("DropHighlightOverlay", panel.transform);
            SetStretch(dropOverlayObj.GetComponent<RectTransform>());
            dropOverlayObj.AddComponent<LayoutElement>().ignoreLayout = true;
            Image dropOverlayImg = dropOverlayObj.AddComponent<Image>();
            dropOverlayImg.color = new Color(0.22f, 0.88f, 0.48f, 0.14f);
            dropOverlayImg.raycastTarget = false;

            CreateOverlayEdge(dropOverlayObj.transform, "EdgeTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero);
            CreateOverlayEdge(dropOverlayObj.transform, "EdgeBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f));
            CreateOverlayEdge(dropOverlayObj.transform, "EdgeLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f));
            CreateOverlayEdge(dropOverlayObj.transform, "EdgeRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-3f, 0f), Vector2.zero);

            GameObject dropBannerObj = CreateUIElement("DropPromptBanner", dropOverlayObj.transform);
            RectTransform dropBannerRt = dropBannerObj.GetComponent<RectTransform>();
            dropBannerRt.anchorMin = new Vector2(0.5f, 0f);
            dropBannerRt.anchorMax = new Vector2(0.5f, 0f);
            dropBannerRt.pivot = new Vector2(0.5f, 0f);
            dropBannerRt.anchoredPosition = new Vector2(0f, 16f);
            dropBannerRt.sizeDelta = new Vector2(230f, 34f);
            Image dropBannerImg = dropBannerObj.AddComponent<Image>();
            if (_uiSprite != null) dropBannerImg.sprite = _uiSprite;
            dropBannerImg.type = Image.Type.Sliced;
            dropBannerImg.color = new Color(0.06f, 0.14f, 0.10f, 0.94f);
            dropBannerImg.raycastTarget = false;

            TextMeshProUGUI dropBannerTxt = CreateText("DropPromptText", dropBannerObj.transform, "DROP TO ADD (+1)", 13, FontStyles.Bold, Color.white);
            SetStretchMargin(dropBannerTxt.rectTransform, 6);
            dropOverlayObj.SetActive(false);

            DeckListPanelUI comp = panel.AddComponent<DeckListPanelUI>();
            SerializedObject so = new SerializedObject(comp);
            so.FindProperty("entriesContainer").objectReferenceValue = contentRt;
            so.FindProperty("entryPrefab").objectReferenceValue = entryPrefab;
            so.FindProperty("deckCountText").objectReferenceValue = countTxt;
            so.FindProperty("progressFillImage").objectReferenceValue = progFill;
            so.FindProperty("allowedColorsText").objectReferenceValue = allowedColorsTxt;
            so.FindProperty("statsSummaryText").objectReferenceValue = statsTxt;
            so.FindProperty("emptyDeckHint").objectReferenceValue = emptyHintObj;
            so.FindProperty("emptyDeckHintText").objectReferenceValue = emptyHintTxt;
            so.FindProperty("dropAreaRect").objectReferenceValue = panel.GetComponent<RectTransform>();
            so.FindProperty("dropHighlightOverlay").objectReferenceValue = dropOverlayImg;
            so.FindProperty("dropPromptBanner").objectReferenceValue = dropBannerObj;
            so.FindProperty("dropPromptText").objectReferenceValue = dropBannerTxt;
            so.ApplyModifiedProperties();

            return comp;
        }

        private static CardInspectorPanelUI BuildCardInspectorPanel(Transform parent)
        {
            GameObject panel = CreatePanelContainer("CardInspectorPanel", parent, 2.7f);
            VerticalLayoutGroup panelVlg = panel.AddComponent<VerticalLayoutGroup>();
            panelVlg.padding = new RectOffset(12, 12, 10, 10);
            panelVlg.spacing = 8;
            panelVlg.childControlWidth = true;
            panelVlg.childControlHeight = true;
            panelVlg.childForceExpandWidth = true;
            panelVlg.childForceExpandHeight = false;

            TextMeshProUGUI headerTxt = CreateText("InspectorHeader", panel.transform, "CARD INSPECTOR", 17, FontStyles.Bold, AccentGold);
            headerTxt.alignment = TextAlignmentOptions.Left;
            SetFixedHeight(headerTxt.gameObject, 30);

            // Body container holding either EmptyState or CardContent
            GameObject body = CreateUIElement("InspectorBody", panel.transform);
            body.AddComponent<LayoutElement>().flexibleHeight = 1;

            // Empty State
            GameObject emptyGroup = CreateUIElement("EmptyStateGroup", body.transform);
            SetStretchMargin(emptyGroup.GetComponent<RectTransform>(), 10);
            TextMeshProUGUI emptyTxt = emptyGroup.AddComponent<TextMeshProUGUI>();
            if (_font != null) emptyTxt.font = _font;
            emptyTxt.text = "Hover over any card to inspect its description and effects.";
            emptyTxt.fontSize = 16;
            emptyTxt.color = new Color(0.76f, 0.83f, 0.92f, 1f);
            emptyTxt.alignment = TextAlignmentOptions.Center;
            emptyTxt.textWrappingMode = TextWrappingModes.Normal;
            emptyTxt.raycastTarget = false;

            // Card Content Group
            GameObject contentGroup = CreateUIElement("CardContentGroup", body.transform);
            SetStretch(contentGroup.GetComponent<RectTransform>());
            VerticalLayoutGroup cVlg = contentGroup.AddComponent<VerticalLayoutGroup>();
            cVlg.spacing = 8;
            cVlg.childControlWidth = true;
            cVlg.childControlHeight = true;
            cVlg.childForceExpandWidth = true;
            cVlg.childForceExpandHeight = false;

            // Rarity bar
            GameObject rarityBarObj = CreateUIElement("RarityHeaderBar", contentGroup.transform);
            SetFixedHeight(rarityBarObj, 6);
            Image rarityBar = rarityBarObj.AddComponent<Image>();
            rarityBar.raycastTarget = false;

            // Card Name
            TextMeshProUGUI cardNameTxt = CreateText("CardName", contentGroup.transform, "Card Name", 24, FontStyles.Bold, Color.white);
            cardNameTxt.alignment = TextAlignmentOptions.Left;
            cardNameTxt.enableAutoSizing = true;
            cardNameTxt.fontSizeMin = 16;
            cardNameTxt.fontSizeMax = 24;
            SetFixedHeight(cardNameTxt.gameObject, 34);

            // Meta Row: Element Badge + Rarity/Type
            GameObject metaRow = CreateUIElement("MetaRow", contentGroup.transform);
            SetFixedHeight(metaRow, 28);
            HorizontalLayoutGroup mHlg = metaRow.AddComponent<HorizontalLayoutGroup>();
            mHlg.spacing = 10;
            mHlg.childControlWidth = true;
            mHlg.childControlHeight = true;
            mHlg.childForceExpandWidth = false;
            mHlg.childForceExpandHeight = true;

            var (elBadge, elTxt) = CreateBadge("ElementBadge", metaRow.transform, "FIRE", Color.red);
            elBadge.gameObject.AddComponent<LayoutElement>().preferredWidth = 96;
            elTxt.fontSize = 12;

            TextMeshProUGUI rarTypeTxt = CreateText("RarityTypeText", metaRow.transform, "Rare · Attack", 15, FontStyles.Bold, Color.white);
            rarTypeTxt.alignment = TextAlignmentOptions.Left;
            rarTypeTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            // Artwork Frame
            GameObject artFrameObj = CreateUIElement("ArtworkFrame", contentGroup.transform);
            SetFixedHeight(artFrameObj, 130);
            Image artFrame = artFrameObj.AddComponent<Image>();
            artFrame.color = Color.gray;
            artFrame.raycastTarget = false;

            GameObject artInner = CreateUIElement("ArtworkFallbackBg", artFrameObj.transform);
            SetStretchMargin(artInner.GetComponent<RectTransform>(), 3);
            Image artFallbackBg = artInner.AddComponent<Image>();
            artFallbackBg.color = new Color(0.10f, 0.12f, 0.18f, 1f);
            artFallbackBg.raycastTarget = false;

            GameObject artImgObj = CreateUIElement("ArtworkImage", artInner.transform);
            SetStretch(artImgObj.GetComponent<RectTransform>());
            Image artImg = artImgObj.AddComponent<Image>();
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            TextMeshProUGUI artFallbackTxt = CreateText("ArtworkFallbackText", artInner.transform, "FIRE\nATTACK", 20, FontStyles.Bold, Color.white);
            SetStretch(artFallbackTxt.rectTransform);

            // Stats 2x2 Grid (2 horizontal rows)
            TextMeshProUGUI cdValTxt = CreateStatPairRow(contentGroup.transform, "INITIAL COOLDOWN", "CAST TIME", out TextMeshProUGUI castValTxt);
            TextMeshProUGUI targetValTxt = CreateStatPairRow(contentGroup.transform, "TARGET", "RANGE", out TextMeshProUGUI rangeValTxt);

            // Description Box
            GameObject descBox = CreateUIElement("DescriptionBox", contentGroup.transform);
            SetFixedHeight(descBox, 115);
            Image descBg = descBox.AddComponent<Image>();
            descBg.color = new Color(0.06f, 0.08f, 0.12f, 0.95f);
            descBg.raycastTarget = false;
            VerticalLayoutGroup descVlg = descBox.AddComponent<VerticalLayoutGroup>();
            descVlg.padding = new RectOffset(10, 10, 8, 8);
            descVlg.spacing = 4;
            descVlg.childControlWidth = true;
            descVlg.childControlHeight = true;
            descVlg.childForceExpandWidth = true;
            descVlg.childForceExpandHeight = false;

            TextMeshProUGUI descHeader = CreateText("DescHeader", descBox.transform, "CARD TEXT", 12, FontStyles.Bold, AccentGold);
            descHeader.alignment = TextAlignmentOptions.Left;
            SetFixedHeight(descHeader.gameObject, 18);

            TextMeshProUGUI descTxt = CreateText("DescriptionText", descBox.transform, "Card description...", 16, FontStyles.Normal, Color.white);
            descTxt.alignment = TextAlignmentOptions.TopLeft;
            descTxt.textWrappingMode = TextWrappingModes.Normal;
            descTxt.enableAutoSizing = true;
            descTxt.fontSizeMin = 13;
            descTxt.fontSizeMax = 16;
            descTxt.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;

            // Mechanical Effects Breakdown Box
            GameObject effBox = CreateUIElement("EffectsBreakdownBox", contentGroup.transform);
            effBox.AddComponent<LayoutElement>().flexibleHeight = 1;
            Image effBg = effBox.AddComponent<Image>();
            effBg.color = new Color(0.06f, 0.08f, 0.12f, 0.95f);
            effBg.raycastTarget = false;
            VerticalLayoutGroup effVlg = effBox.AddComponent<VerticalLayoutGroup>();
            effVlg.padding = new RectOffset(10, 10, 8, 8);
            effVlg.spacing = 4;
            effVlg.childControlWidth = true;
            effVlg.childControlHeight = true;
            effVlg.childForceExpandWidth = true;
            effVlg.childForceExpandHeight = false;

            TextMeshProUGUI effHeader = CreateText("EffectsHeader", effBox.transform, "EFFECT BREAKDOWN", 12, FontStyles.Bold, new Color(0.45f, 0.85f, 1f, 1f));
            effHeader.alignment = TextAlignmentOptions.Left;
            SetFixedHeight(effHeader.gameObject, 18);

            TextMeshProUGUI effTxt = CreateText("EffectsBreakdownText", effBox.transform, "• Deals 12 Fire Damage", 15, FontStyles.Normal, new Color(0.90f, 0.94f, 0.98f, 1f));
            effTxt.alignment = TextAlignmentOptions.TopLeft;
            effTxt.textWrappingMode = TextWrappingModes.Normal;
            effTxt.enableAutoSizing = true;
            effTxt.fontSizeMin = 12;
            effTxt.fontSizeMax = 15;
            effTxt.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;

            // Deck Status Banner
            GameObject statusBannerObj = CreateUIElement("DeckStatusBanner", contentGroup.transform);
            SetFixedHeight(statusBannerObj, 38);
            Image statusBanner = statusBannerObj.AddComponent<Image>();
            if (_uiSprite != null) statusBanner.sprite = _uiSprite;
            statusBanner.type = Image.Type.Sliced;
            statusBanner.color = new Color(0.14f, 0.34f, 0.24f, 1f);
            statusBanner.raycastTarget = false;

            TextMeshProUGUI statusTxt = CreateText("DeckStatusText", statusBannerObj.transform, "In Deck: 0/3", 13, FontStyles.Bold, Color.white);
            SetStretchMargin(statusTxt.rectTransform, 6);

            contentGroup.SetActive(false);

            CardInspectorPanelUI comp = panel.AddComponent<CardInspectorPanelUI>();
            SerializedObject so = new SerializedObject(comp);
            so.FindProperty("emptyStateGroup").objectReferenceValue = emptyGroup;
            so.FindProperty("emptyStateText").objectReferenceValue = emptyTxt;
            so.FindProperty("cardContentGroup").objectReferenceValue = contentGroup;
            so.FindProperty("rarityHeaderBar").objectReferenceValue = rarityBar;
            so.FindProperty("cardNameText").objectReferenceValue = cardNameTxt;
            so.FindProperty("elementBadgeImage").objectReferenceValue = elBadge;
            so.FindProperty("elementBadgeText").objectReferenceValue = elTxt;
            so.FindProperty("rarityTypeText").objectReferenceValue = rarTypeTxt;
            so.FindProperty("artworkFrame").objectReferenceValue = artFrame;
            so.FindProperty("artworkImage").objectReferenceValue = artImg;
            so.FindProperty("artworkFallbackBg").objectReferenceValue = artFallbackBg;
            so.FindProperty("artworkFallbackText").objectReferenceValue = artFallbackTxt;
            so.FindProperty("cooldownValueText").objectReferenceValue = cdValTxt;
            so.FindProperty("castTimeValueText").objectReferenceValue = castValTxt;
            so.FindProperty("targetValueText").objectReferenceValue = targetValTxt;
            so.FindProperty("rangeValueText").objectReferenceValue = rangeValTxt;
            so.FindProperty("descriptionText").objectReferenceValue = descTxt;
            so.FindProperty("effectsBreakdownText").objectReferenceValue = effTxt;
            so.FindProperty("deckStatusBanner").objectReferenceValue = statusBanner;
            so.FindProperty("deckStatusText").objectReferenceValue = statusTxt;
            so.ApplyModifiedProperties();

            return comp;
        }

        private static TextMeshProUGUI CreateStatPairRow(Transform parent, string label1, string label2, out TextMeshProUGUI val2)
        {
            GameObject row = CreateUIElement("StatsRow", parent);
            SetFixedHeight(row, 50);
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            TextMeshProUGUI val1 = CreateStatTile(row.transform, label1);
            val2 = CreateStatTile(row.transform, label2);
            return val1;
        }

        private static TextMeshProUGUI CreateStatTile(Transform parent, string title)
        {
            GameObject tile = CreateUIElement($"Stat_{title}", parent);
            Image bg = tile.AddComponent<Image>();
            bg.color = BgControl;
            bg.raycastTarget = false;

            VerticalLayoutGroup vlg = tile.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            TextMeshProUGUI lbl = CreateText("Label", tile.transform, title, 11, FontStyles.Bold, new Color(0.62f, 0.72f, 0.85f, 1f));
            lbl.alignment = TextAlignmentOptions.Left;

            TextMeshProUGUI val = CreateText("Value", tile.transform, "-", 16, FontStyles.Bold, Color.white);
            val.alignment = TextAlignmentOptions.Left;
            val.enableAutoSizing = true;
            val.fontSizeMin = 12;
            val.fontSizeMax = 16;
            return val;
        }

        private struct BottomRefs
        {
            public TextMeshProUGUI StatusText;
            public Button LoadSavedButton;
            public Button ClearButton;
            public Button SaveButton;
        }

        private static BottomRefs BuildBottomBar(Transform parent)
        {
            GameObject bar = CreateUIElement("BottomBar", parent);
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.anchoredPosition = new Vector2(0, 10);
            rt.sizeDelta = new Vector2(-32, 54);

            Image bg = bar.AddComponent<Image>();
            if (_uiSprite != null) bg.sprite = _uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = BgPanel;

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(18, 18, 6, 6);
            hlg.spacing = 12;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            TextMeshProUGUI statusTxt = CreateText("StatusMessage", bar.transform, "", 16, FontStyles.Normal, AccentGold);
            statusTxt.alignment = TextAlignmentOptions.Left;
            statusTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            Button loadSavedBtn = CreateButton("LoadSavedButton", bar.transform, "Load Saved Deck", new Vector2(175, 40), AccentBlue, 15);
            LayoutElement lsLe = loadSavedBtn.gameObject.AddComponent<LayoutElement>();
            lsLe.preferredWidth = 175;
            lsLe.preferredHeight = 40;

            Button clearBtn = CreateButton("ClearDeckButton", bar.transform, "Clear Deck", new Vector2(150, 40), AccentRed, 15);
            LayoutElement cLe = clearBtn.gameObject.AddComponent<LayoutElement>();
            cLe.preferredWidth = 150;
            cLe.preferredHeight = 40;

            Button saveBtn = CreateButton("SaveDeckButton", bar.transform, "Save Deck (20/20)", new Vector2(210, 40), AccentGreen, 15);
            LayoutElement sLe = saveBtn.gameObject.AddComponent<LayoutElement>();
            sLe.preferredWidth = 210;
            sLe.preferredHeight = 40;

            return new BottomRefs
            {
                StatusText = statusTxt,
                LoadSavedButton = loadSavedBtn,
                ClearButton = clearBtn,
                SaveButton = saveBtn
            };
        }

        private static RectTransform BuildDragLayer(Transform parent)
        {
            GameObject layer = CreateUIElement("DragLayer", parent);
            RectTransform rt = layer.GetComponent<RectTransform>();
            SetStretch(rt);
            CanvasGroup cg = layer.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            return rt;
        }

        private static void CreateOverlayEdge(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject edge = CreateUIElement(name, parent);
            RectTransform rt = edge.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            Image img = edge.AddComponent<Image>();
            img.raycastTarget = false;
        }

        private struct ConfirmRefs
        {
            public GameObject ModalRoot;
            public TextMeshProUGUI TitleText;
            public TextMeshProUGUI MessageText;
            public Button YesButton;
            public Button NoButton;
        }

        private static ConfirmRefs BuildConfirmModal(Transform parent)
        {
            GameObject modal = CreateUIElement("ConfirmModal", parent);
            SetStretch(modal.GetComponent<RectTransform>());
            Image backdrop = modal.AddComponent<Image>();
            backdrop.color = new Color(0f, 0f, 0f, 0.78f);

            GameObject dialog = CreateUIElement("Dialog", modal.transform);
            RectTransform dRt = dialog.GetComponent<RectTransform>();
            dRt.sizeDelta = new Vector2(540, 240);
            Image dBg = dialog.AddComponent<Image>();
            if (_uiSprite != null) dBg.sprite = _uiSprite;
            dBg.type = Image.Type.Sliced;
            dBg.color = BgPanelHeader;

            VerticalLayoutGroup vlg = dialog.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 20, 20);
            vlg.spacing = 14;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            TextMeshProUGUI titleTxt = CreateText("Title", dialog.transform, "Confirm Action", 22, FontStyles.Bold, AccentGold);
            SetFixedHeight(titleTxt.gameObject, 32);

            TextMeshProUGUI msgTxt = CreateText("Message", dialog.transform, "Are you sure?", 16, FontStyles.Normal, Color.white);
            msgTxt.textWrappingMode = TextWrappingModes.Normal;
            msgTxt.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;

            GameObject btnRow = CreateUIElement("Buttons", dialog.transform);
            SetFixedHeight(btnRow, 44);
            HorizontalLayoutGroup hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            Button yesBtn = CreateButton("YesButton", btnRow.transform, "Confirm", new Vector2(160, 42), AccentRed, 15);
            Button noBtn = CreateButton("NoButton", btnRow.transform, "Cancel", new Vector2(160, 42), new Color(0.30f, 0.35f, 0.44f, 1f), 15);

            modal.SetActive(false);

            return new ConfirmRefs
            {
                ModalRoot = modal,
                TitleText = titleTxt,
                MessageText = msgTxt,
                YesButton = yesBtn,
                NoButton = noBtn
            };
        }

        #endregion

        #region UI Builders & Helpers

        private static void LoadSharedAssets()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (_uiSprite == null) _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            _knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            _checkmarkSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd");
        }

        private static GameObject CreatePanelContainer(string name, Transform parent, float flexibleWidth)
        {
            GameObject panel = CreateUIElement(name, parent);
            LayoutElement le = panel.AddComponent<LayoutElement>();
            le.preferredWidth = 0f;
            le.flexibleWidth = flexibleWidth;
            Image bg = panel.AddComponent<Image>();
            if (_uiSprite != null) bg.sprite = _uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = BgPanel;
            return panel;
        }

        private static (Image badgeImg, TextMeshProUGUI label) CreateBadge(string name, Transform parent, string text, Color bgColor)
        {
            GameObject badgeObj = CreateUIElement(name, parent);
            Image bg = badgeObj.AddComponent<Image>();
            if (_uiSprite != null) bg.sprite = _uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = bgColor;
            bg.raycastTarget = false;

            TextMeshProUGUI txt = CreateText("Text", badgeObj.transform, text, 12, FontStyles.Bold, Color.white);
            SetStretch(txt.rectTransform);
            return (bg, txt);
        }

        private static (ScrollRect scrollRect, RectTransform contentRt) CreateScrollView(string name, Transform parent, bool horizontal = false, bool vertical = true)
        {
            GameObject svObj = CreateUIElement(name, parent);
            Image svBg = svObj.AddComponent<Image>();
            svBg.color = new Color(0.05f, 0.06f, 0.09f, 0.65f);

            ScrollRect sr = svObj.AddComponent<ScrollRect>();
            sr.horizontal = horizontal;
            sr.vertical = vertical;
            sr.scrollSensitivity = 35f;
            sr.movementType = ScrollRect.MovementType.Clamped;

            GameObject viewport = CreateUIElement("Viewport", svObj.transform);
            SetStretch(viewport.GetComponent<RectTransform>());
            viewport.AddComponent<RectMask2D>();
            Image vpImg = viewport.AddComponent<Image>();
            vpImg.color = Color.clear;

            GameObject content = CreateUIElement("Content", viewport.transform);
            RectTransform cRt = content.GetComponent<RectTransform>();
            if (vertical && !horizontal)
            {
                cRt.anchorMin = new Vector2(0, 1);
                cRt.anchorMax = new Vector2(1, 1);
                cRt.pivot = new Vector2(0.5f, 1);
                cRt.anchoredPosition = Vector2.zero;
                cRt.sizeDelta = new Vector2(0, 0);
            }
            else
            {
                cRt.anchorMin = new Vector2(0, 0.5f);
                cRt.anchorMax = new Vector2(0, 0.5f);
                cRt.pivot = new Vector2(0, 0.5f);
                cRt.anchoredPosition = Vector2.zero;
                cRt.sizeDelta = new Vector2(0, 540);
            }

            sr.viewport = viewport.GetComponent<RectTransform>();
            sr.content = cRt;
            return (sr, cRt);
        }

        private static TMP_InputField CreateInputField(string name, Transform parent, string placeholder, Vector2 size)
        {
            TMP_DefaultControls.Resources res = GetTmpResources();
            GameObject obj = TMP_DefaultControls.CreateInputField(res);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.GetComponent<RectTransform>().sizeDelta = size;

            Image bg = obj.GetComponent<Image>();
            if (bg != null) bg.color = BgControl;

            TMP_InputField input = obj.GetComponent<TMP_InputField>();
            if (input.textComponent != null)
            {
                if (_font != null) input.textComponent.font = _font;
                input.textComponent.fontSize = 15;
                input.textComponent.color = Color.white;
            }

            if (input.placeholder is TextMeshProUGUI ph)
            {
                if (_font != null) ph.font = _font;
                ph.fontSize = 14;
                ph.text = placeholder;
                ph.color = new Color(0.55f, 0.62f, 0.72f, 0.85f);
            }

            return input;
        }

        private static TMP_Dropdown CreateDropdown(string name, Transform parent, Vector2 size)
        {
            TMP_DefaultControls.Resources res = GetTmpResources();
            GameObject obj = TMP_DefaultControls.CreateDropdown(res);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.GetComponent<RectTransform>().sizeDelta = size;

            Image bg = obj.GetComponent<Image>();
            if (bg != null) bg.color = BgControl;

            TMP_Dropdown dd = obj.GetComponent<TMP_Dropdown>();
            dd.ClearOptions();

            if (dd.captionText != null)
            {
                if (_font != null) dd.captionText.font = _font;
                dd.captionText.fontSize = 14;
                dd.captionText.color = Color.white;
            }

            if (dd.itemText != null)
            {
                if (_font != null) dd.itemText.font = _font;
                dd.itemText.fontSize = 14;
                dd.itemText.color = Color.white;
            }

            if (dd.template != null)
            {
                Image tmplBg = dd.template.GetComponent<Image>();
                if (tmplBg != null) tmplBg.color = BgPanelHeader;

                Transform itemBgTr = dd.template.Find("Viewport/Content/Item/Item Background");
                if (itemBgTr != null)
                {
                    Image itemBg = itemBgTr.GetComponent<Image>();
                    if (itemBg != null) itemBg.color = BgControl;
                }
            }

            return dd;
        }

        private static Toggle CreateToggle(string name, Transform parent, string labelText, float width)
        {
            DefaultControls.Resources res = new DefaultControls.Resources
            {
                standard = _uiSprite,
                background = _uiSprite,
                checkmark = _checkmarkSprite,
                knob = _knobSprite
            };

            GameObject obj = DefaultControls.CreateToggle(res);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.AddComponent<LayoutElement>().preferredWidth = width;

            Toggle tgl = obj.GetComponent<Toggle>();
            tgl.isOn = false;

            Transform bgTr = obj.transform.Find("Background");
            if (bgTr != null)
            {
                RectTransform bgRt = bgTr.GetComponent<RectTransform>();
                bgRt.anchorMin = new Vector2(0, 0.5f);
                bgRt.anchorMax = new Vector2(0, 0.5f);
                bgRt.pivot = new Vector2(0, 0.5f);
                bgRt.anchoredPosition = new Vector2(0, 0);
                bgRt.sizeDelta = new Vector2(22, 22);
                Image bgImg = bgTr.GetComponent<Image>();
                if (bgImg != null) bgImg.color = BgControl;
            }

            Transform legacyLabel = obj.transform.Find("Label");
            if (legacyLabel != null) UnityEngine.Object.DestroyImmediate(legacyLabel.gameObject);

            TextMeshProUGUI tmpLabel = CreateText("LabelTMP", obj.transform, labelText, 14, FontStyles.Bold, new Color(0.82f, 0.90f, 1f, 1f));
            tmpLabel.alignment = TextAlignmentOptions.Left;
            RectTransform lblRt = tmpLabel.rectTransform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(28, 0);
            lblRt.offsetMax = Vector2.zero;

            return tgl;
        }

        private static TMP_DefaultControls.Resources GetTmpResources()
        {
            return new TMP_DefaultControls.Resources
            {
                standard = _uiSprite,
                background = _uiSprite,
                inputField = _uiSprite,
                knob = _knobSprite,
                checkmark = _checkmarkSprite,
                dropdown = _uiSprite,
                mask = _uiSprite
            };
        }

        private static GameObject CreateUIElement(string name, Transform parent)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, FontStyles style, Color color)
        {
            GameObject obj = CreateUIElement(name, parent);
            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, string labelText, Vector2 size, Color btnColor, float fontSize)
        {
            GameObject obj = CreateUIElement(name, parent);
            obj.GetComponent<RectTransform>().sizeDelta = size;

            Image img = obj.AddComponent<Image>();
            if (_uiSprite != null) img.sprite = _uiSprite;
            img.type = Image.Type.Sliced;
            img.color = btnColor;

            Button btn = obj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            cb.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.5f);
            btn.colors = cb;

            TextMeshProUGUI txt = CreateText("Label", obj.transform, labelText, fontSize, FontStyles.Bold, Color.white);
            SetStretch(txt.rectTransform);
            return btn;
        }

        private static void SetFixedHeight(GameObject go, float height)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
        }

        private static void SetStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetStretchMargin(RectTransform rt, float margin)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(margin, margin);
            rt.offsetMax = new Vector2(-margin, -margin);
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace("\\", "/");
                string folder = Path.GetFileName(path);
                if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, folder);
            }
        }

        #endregion
    }
}
