using System;
using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;
using Game.Core.Cards;
using Game.Presentation.UI;
using Game.Gameplay.UI;

namespace Game.Editor
{
    public static class SetupPackOpeningSceneEditor
    {
        [MenuItem("Tools/Card Game/Setup Pack Opening Scene")]
        public static void SetupScene()
        {
            // 1. Get default font & sprites
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (uiSprite == null)
            {
                uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            }

            // 2. Setup Camera
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                mainCam = camObj.AddComponent<Camera>();
                camObj.tag = "MainCamera";
            }
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.06f, 0.07f, 0.10f, 1f); // Dark Slate

            // 3. Setup EventSystem
            EventSystem es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }

            // 4. Setup Canvas
            Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            GameObject canvasObj;
            if (canvas == null)
            {
                canvasObj = new GameObject("PackOpeningCanvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvasObj.AddComponent<GraphicRaycaster>();
            }
            else
            {
                canvasObj = canvas.gameObject;
                canvasObj.name = "PackOpeningCanvas";
            }

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = mainCam;
            canvas.planeDistance = 10f;
            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // Clear old children of canvas to allow clean rebuild
            for (int i = canvasObj.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(canvasObj.transform.GetChild(i).gameObject);
            }

            // 5. Background Vignette
            GameObject bgObj = CreateUIElement("Background", canvasObj.transform);
            SetStretch(bgObj.GetComponent<RectTransform>());
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.05f, 0.06f, 0.09f, 1f);
            bgImg.raycastTarget = false;

            // Ambient Center Glow
            GameObject glowObj = CreateUIElement("CenterAmbientGlow", bgObj.transform);
            RectTransform glowRt = glowObj.GetComponent<RectTransform>();
            glowRt.sizeDelta = new Vector2(1200, 700);
            Image glowImg = glowObj.AddComponent<Image>();
            if (uiSprite != null) glowImg.sprite = uiSprite;
            glowImg.color = new Color(0.12f, 0.18f, 0.32f, 0.35f);
            glowImg.raycastTarget = false;

            // 6. Header Bar
            GameObject headerObj = CreateUIElement("HeaderBar", canvasObj.transform);
            RectTransform headerRt = headerObj.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0.5f, 1f);
            headerRt.anchorMax = new Vector2(0.5f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = new Vector2(0, -35);
            headerRt.sizeDelta = new Vector2(1400, 100);

            TextMeshProUGUI titleTxt = CreateText("TitleText", headerObj.transform, "BOOSTER PACK OPENING", 38, font, FontStyles.Bold, new Color(0.96f, 0.82f, 0.38f, 1f));
            titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            titleTxt.rectTransform.sizeDelta = new Vector2(1400, 48);
            titleTxt.rectTransform.anchoredPosition = new Vector2(0, -10);

            TextMeshProUGUI subTitleTxt = CreateText("SubTitleText", headerObj.transform, "5 CARDS PER PACK  •  GUARANTEED RARE OR HIGHER", 16, font, FontStyles.Normal, new Color(0.6f, 0.7f, 0.82f, 1f));
            subTitleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            subTitleTxt.rectTransform.sizeDelta = new Vector2(1400, 28);
            subTitleTxt.rectTransform.anchoredPosition = new Vector2(0, -55);

            // 7. Booster Pack Stage
            GameObject packStageObj = CreateUIElement("PackStage", canvasObj.transform);
            RectTransform packStageRt = packStageObj.GetComponent<RectTransform>();
            packStageRt.sizeDelta = new Vector2(250, 360);
            packStageRt.anchoredPosition = new Vector2(0, 15);
            PackBoosterVisualUI boosterVisual = packStageObj.AddComponent<PackBoosterVisualUI>();
            packStageObj.AddComponent<CanvasGroup>();

            // Pack Outer Shadow
            GameObject packShadow = CreateUIElement("Shadow", packStageObj.transform);
            RectTransform shadowRt = packShadow.GetComponent<RectTransform>();
            shadowRt.sizeDelta = new Vector2(270, 380);
            Image shadowImg = packShadow.AddComponent<Image>();
            if (uiSprite != null) shadowImg.sprite = uiSprite;
            shadowImg.color = new Color(0.96f, 0.75f, 0.2f, 0.15f);

            // Pack Foil Background
            GameObject packFoil = CreateUIElement("PackFoil", packStageObj.transform);
            SetStretch(packFoil.GetComponent<RectTransform>());
            Image foilImg = packFoil.AddComponent<Image>();
            if (uiSprite != null) foilImg.sprite = uiSprite;
            foilImg.color = new Color(0.12f, 0.16f, 0.26f, 1f);

            // Pack Gold Border
            GameObject packBorder = CreateUIElement("Border", packStageObj.transform);
            SetStretchMargin(packBorder.GetComponent<RectTransform>(), 4);
            Image borderImg = packBorder.AddComponent<Image>();
            if (uiSprite != null) borderImg.sprite = uiSprite;
            borderImg.type = Image.Type.Sliced;
            borderImg.color = new Color(0.85f, 0.70f, 0.28f, 1f);

            // Top Crimped Band
            GameObject crimpTop = CreateUIElement("CrimpTop", packStageObj.transform);
            RectTransform crimpTopRt = crimpTop.GetComponent<RectTransform>();
            crimpTopRt.anchorMin = new Vector2(0, 1);
            crimpTopRt.anchorMax = new Vector2(1, 1);
            crimpTopRt.pivot = new Vector2(0.5f, 1);
            crimpTopRt.sizeDelta = new Vector2(0, 26);
            Image crimpTopImg = crimpTop.AddComponent<Image>();
            crimpTopImg.color = new Color(0.96f, 0.82f, 0.38f, 0.9f);

            // Bottom Crimped Band
            GameObject crimpBot = CreateUIElement("CrimpBottom", packStageObj.transform);
            RectTransform crimpBotRt = crimpBot.GetComponent<RectTransform>();
            crimpBotRt.anchorMin = new Vector2(0, 0);
            crimpBotRt.anchorMax = new Vector2(1, 0);
            crimpBotRt.pivot = new Vector2(0.5f, 0);
            crimpBotRt.sizeDelta = new Vector2(0, 26);
            Image crimpBotImg = crimpBot.AddComponent<Image>();
            crimpBotImg.color = new Color(0.96f, 0.82f, 0.38f, 0.9f);

            // Pack Emblem (Stylized Diamond Crest)
            GameObject emblemObj = CreateUIElement("PackEmblem", packStageObj.transform);
            RectTransform emblemRt = emblemObj.GetComponent<RectTransform>();
            emblemRt.sizeDelta = new Vector2(60, 60);
            emblemRt.anchoredPosition = new Vector2(0, 35);
            emblemRt.localEulerAngles = new Vector3(0, 0, 45f);
            Image emblemImg = emblemObj.AddComponent<Image>();
            if (uiSprite != null) emblemImg.sprite = uiSprite;
            emblemImg.color = new Color(0.98f, 0.84f, 0.35f, 1f);

            GameObject emblemInner = CreateUIElement("InnerDiamond", emblemObj.transform);
            RectTransform innerRt = emblemInner.GetComponent<RectTransform>();
            innerRt.sizeDelta = new Vector2(40, 40);
            Image innerEmblemImg = emblemInner.AddComponent<Image>();
            if (uiSprite != null) innerEmblemImg.sprite = uiSprite;
            innerEmblemImg.color = new Color(0.12f, 0.16f, 0.26f, 1f);

            GameObject emblemCenter = CreateUIElement("CenterDiamond", emblemInner.transform);
            RectTransform centerRt = emblemCenter.GetComponent<RectTransform>();
            centerRt.sizeDelta = new Vector2(22, 22);
            Image centerImg = emblemCenter.AddComponent<Image>();
            if (uiSprite != null) centerImg.sprite = uiSprite;
            centerImg.color = new Color(0.98f, 0.84f, 0.35f, 1f);
            // Pack Name Text
            TextMeshProUGUI packNameTxt = CreateText("PackTitle", packStageObj.transform, "MYTHIC BOOSTER", 20, font, FontStyles.Bold, Color.white);
            packNameTxt.rectTransform.anchoredPosition = new Vector2(0, -40);

            // Pack Subtitle
            TextMeshProUGUI packSubTxt = CreateText("PackSub", packStageObj.transform, "5 CARDS INSIDE", 14, font, FontStyles.Normal, new Color(0.7f, 0.8f, 0.95f, 1f));
            packSubTxt.rectTransform.anchoredPosition = new Vector2(0, -68);

            // Prompt Text
            TextMeshProUGUI promptTxt = CreateText("PromptText", packStageObj.transform, "TAP TO OPEN", 18, font, FontStyles.Bold, new Color(0.35f, 1f, 0.6f, 1f));
            promptTxt.rectTransform.anchoredPosition = new Vector2(0, -115);

            // Bind booster visual fields via serialized object
            SerializedObject boosterSo = new SerializedObject(boosterVisual);
            boosterSo.FindProperty("packFoilImage").objectReferenceValue = foilImg;
            boosterSo.FindProperty("packBorderImage").objectReferenceValue = borderImg;
            boosterSo.FindProperty("packTitleText").objectReferenceValue = packNameTxt;
            boosterSo.FindProperty("promptText").objectReferenceValue = promptTxt;
            boosterSo.ApplyModifiedProperties();

            // 8. Cards Stage Area (5 slots)
            GameObject cardsStageObj = CreateUIElement("CardsStage", canvasObj.transform);
            RectTransform cardsStageRt = cardsStageObj.GetComponent<RectTransform>();
            cardsStageRt.sizeDelta = new Vector2(1200, 320);
            cardsStageRt.anchoredPosition = new Vector2(0, 20);

            // Load CardVisual prefab as visual reference
            GameObject cardVisualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/CardVisual.prefab");

            PackOpeningCardUI[] cardSlots = new PackOpeningCardUI[5];
            for (int i = 0; i < 5; i++)
            {
                cardSlots[i] = CreateCardSlot(cardsStageObj.transform, i, font, uiSprite, cardVisualPrefab);
            }
            cardsStageObj.SetActive(false); // starts hidden until pack bursts

            // 9. Bottom Action Bar & Status Text
            GameObject bottomBarObj = CreateUIElement("BottomActionBar", canvasObj.transform);
            RectTransform bottomRt = bottomBarObj.GetComponent<RectTransform>();
            bottomRt.anchorMin = new Vector2(0.5f, 0f);
            bottomRt.anchorMax = new Vector2(0.5f, 0f);
            bottomRt.pivot = new Vector2(0.5f, 0f);
            bottomRt.anchoredPosition = new Vector2(0, 50);
            bottomRt.sizeDelta = new Vector2(900, 130);

            TextMeshProUGUI statusPrompt = CreateText("StatusPrompt", bottomBarObj.transform, "TAP PACK OR CLICK 'OPEN PACK' TO UNWRAP!", 21, font, FontStyles.Normal, new Color(0.9f, 0.95f, 1f, 1f));
            statusPrompt.textWrappingMode = TextWrappingModes.NoWrap;
            statusPrompt.rectTransform.sizeDelta = new Vector2(1200, 35);
            statusPrompt.rectTransform.anchoredPosition = new Vector2(0, 65);

            // Button Container
            GameObject btnContainer = CreateUIElement("ButtonContainer", bottomBarObj.transform);
            RectTransform btnRt = btnContainer.GetComponent<RectTransform>();
            btnRt.sizeDelta = new Vector2(800, 60);
            btnRt.anchoredPosition = new Vector2(0, 0);

            Button openPackBtn = CreateButton("OpenPackButton", btnContainer.transform, "OPEN PACK", new Vector2(220, 54), new Color(0.92f, 0.72f, 0.20f, 1f), font);
            Button revealAllBtn = CreateButton("RevealAllButton", btnContainer.transform, "REVEAL ALL", new Vector2(210, 54), new Color(0.20f, 0.55f, 0.92f, 1f), font);
            Button openAgainBtn = CreateButton("OpenAgainButton", btnContainer.transform, "OPEN AGAIN", new Vector2(220, 54), new Color(0.22f, 0.75f, 0.40f, 1f), font);

            revealAllBtn.gameObject.SetActive(false);
            openAgainBtn.gameObject.SetActive(false);

            // 10. Inspection Modal
            GameObject modalObj = CreateUIElement("CardInspectorModal", canvasObj.transform);
            SetStretch(modalObj.GetComponent<RectTransform>());
            Image modalBg = modalObj.AddComponent<Image>();
            modalBg.color = new Color(0f, 0f, 0f, 0.85f);

            GameObject inspectCardSlot = CreateUIElement("InspectCardContainer", modalObj.transform);
            RectTransform inspectRt = inspectCardSlot.GetComponent<RectTransform>();
            inspectRt.sizeDelta = new Vector2(260, 370);
            inspectRt.anchoredPosition = new Vector2(0, 30);
            CardDisplayUI inspectorDisplay = CreateCardDisplay(inspectCardSlot.transform, font, uiSprite, cardVisualPrefab);

            Button closeBtn = CreateButton("CloseInspectorButton", modalObj.transform, "✕ CLOSE", new Vector2(170, 48), new Color(0.85f, 0.25f, 0.25f, 1f), font);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchoredPosition = new Vector2(0, -260);

            modalObj.SetActive(false);

            // 11. Controller setup
            GameObject controllerObj = GameObject.Find("[Pack_Opening_Controller]");
            if (controllerObj == null)
            {
                controllerObj = new GameObject("[Pack_Opening_Controller]");
            }
            PackOpeningController controller = controllerObj.GetComponent<PackOpeningController>();
            if (controller == null) controller = controllerObj.AddComponent<PackOpeningController>();

            // Wire serialized fields on Controller
            CardDatabaseSO database = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>("Assets/_Game/ScriptableObjects/CardDatabase.asset");
            PackDataSO packData = AssetDatabase.LoadAssetAtPath<PackDataSO>("Assets/_Game/ScriptableObjects/Packs/Pack_Standard.asset");

            SerializedObject cSo = new SerializedObject(controller);
            cSo.FindProperty("cardDatabase").objectReferenceValue = database;
            cSo.FindProperty("packData").objectReferenceValue = packData;
            cSo.FindProperty("boosterVisual").objectReferenceValue = boosterVisual;
            cSo.FindProperty("cardsContainer").objectReferenceValue = cardsStageRt;
            
            SerializedProperty slotsProp = cSo.FindProperty("cardSlots");
            slotsProp.arraySize = 5;
            for (int i = 0; i < 5; i++)
            {
                slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = cardSlots[i];
            }

            cSo.FindProperty("openPackButton").objectReferenceValue = openPackBtn;
            cSo.FindProperty("revealAllButton").objectReferenceValue = revealAllBtn;
            cSo.FindProperty("openAgainButton").objectReferenceValue = openAgainBtn;
            cSo.FindProperty("statusPromptText").objectReferenceValue = statusPrompt;
            cSo.FindProperty("packTitleText").objectReferenceValue = titleTxt;
            cSo.FindProperty("inspectorModal").objectReferenceValue = modalObj;
            cSo.FindProperty("inspectorCardDisplay").objectReferenceValue = inspectorDisplay;
            cSo.FindProperty("inspectorCloseButton").objectReferenceValue = closeBtn;
            cSo.ApplyModifiedProperties();

            // Mark dirty & save
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            Debug.Log("[SetupPackOpeningSceneEditor] Pack Opening Scene successfully configured!");
        }

        private static PackOpeningCardUI CreateCardSlot(Transform parent, int index, TMP_FontAsset font, Sprite uiSprite, GameObject cardVisualPrefab)
        {
            GameObject slotObj = CreateUIElement($"CardSlot_{index}", parent);
            RectTransform slotRt = slotObj.GetComponent<RectTransform>();
            slotRt.sizeDelta = new Vector2(180, 255);
            PackOpeningCardUI cardUI = slotObj.AddComponent<PackOpeningCardUI>();

            // 1. Rarity Glow (halo)
            GameObject glowObj = CreateUIElement("RarityGlow", slotObj.transform);
            RectTransform glowRt = glowObj.GetComponent<RectTransform>();
            glowRt.sizeDelta = new Vector2(215, 290);
            Image glowImg = glowObj.AddComponent<Image>();
            if (uiSprite != null) glowImg.sprite = uiSprite;
            glowImg.color = new Color(1f, 0.85f, 0.2f, 0.6f);
            glowImg.raycastTarget = false;
            glowObj.SetActive(false);

            // 2. Card Back
            GameObject backObj = CreateUIElement("CardBack", slotObj.transform);
            SetStretch(backObj.GetComponent<RectTransform>());

            Image backBg = backObj.AddComponent<Image>();
            if (uiSprite != null) backBg.sprite = uiSprite;
            backBg.color = new Color(0.10f, 0.12f, 0.18f, 1f);

            GameObject backBorder = CreateUIElement("Border", backObj.transform);
            SetStretchMargin(backBorder.GetComponent<RectTransform>(), 4);
            Image borderImg = backBorder.AddComponent<Image>();
            if (uiSprite != null) borderImg.sprite = uiSprite;
            borderImg.color = new Color(0.75f, 0.62f, 0.32f, 1f);

            GameObject innerBack = CreateUIElement("InnerBack", backBorder.transform);
            SetStretchMargin(innerBack.GetComponent<RectTransform>(), 4);
            Image innerImg = innerBack.AddComponent<Image>();
            if (uiSprite != null) innerImg.sprite = uiSprite;
            innerImg.color = new Color(0.08f, 0.10f, 0.15f, 1f);

            GameObject backEmblem = CreateUIElement("EmblemDiamond", innerBack.transform);
            RectTransform beRt = backEmblem.GetComponent<RectTransform>();
            beRt.sizeDelta = new Vector2(46, 46);
            beRt.anchoredPosition = new Vector2(0, 15);
            beRt.localEulerAngles = new Vector3(0, 0, 45f);
            Image beImg = backEmblem.AddComponent<Image>();
            if (uiSprite != null) beImg.sprite = uiSprite;
            beImg.color = new Color(0.85f, 0.72f, 0.35f, 1f);

            GameObject beInner = CreateUIElement("InnerDiamond", backEmblem.transform);
            RectTransform beiRt = beInner.GetComponent<RectTransform>();
            beiRt.sizeDelta = new Vector2(30, 30);
            Image beiImg = beInner.AddComponent<Image>();
            if (uiSprite != null) beiImg.sprite = uiSprite;
            beiImg.color = new Color(0.08f, 0.10f, 0.15f, 1f);

            TextMeshProUGUI label = CreateText("Label", innerBack.transform, "CARD", 12, font, FontStyles.Normal, new Color(0.6f, 0.65f, 0.75f, 1f));
            label.characterSpacing = 8;
            label.rectTransform.anchoredPosition = new Vector2(0, -35);

            // 3. Card Front
            CardDisplayUI frontDisplay = CreateCardDisplay(slotObj.transform, font, uiSprite, cardVisualPrefab);
            frontDisplay.name = "CardFront";
            SetStretch(frontDisplay.GetComponent<RectTransform>());
            frontDisplay.gameObject.SetActive(false); // starts face-down

            // 4. Acquisition Badge
            GameObject acqBadgeObj = CreateUIElement("AcquisitionBadge", frontDisplay.transform);
            RectTransform acqRt = acqBadgeObj.GetComponent<RectTransform>();
            acqRt.anchorMin = new Vector2(0f, 1f);
            acqRt.anchorMax = new Vector2(0f, 1f);
            acqRt.pivot = new Vector2(0f, 1f);
            acqRt.anchoredPosition = new Vector2(8f, -8f);
            acqRt.sizeDelta = new Vector2(78f, 26f);
            Image acqBg = acqBadgeObj.AddComponent<Image>();
            if (uiSprite != null) acqBg.sprite = uiSprite;
            acqBg.type = Image.Type.Sliced;
            acqBg.color = new Color(0.96f, 0.76f, 0.15f, 1f);
            acqBg.raycastTarget = false;

            TextMeshProUGUI acqTxt = CreateText("BadgeText", acqBadgeObj.transform, "★ NEW", 12, font, FontStyles.Bold, new Color(0.1f, 0.11f, 0.15f, 1f));
            SetStretch(acqTxt.rectTransform);
            acqTxt.raycastTarget = false;
            acqBadgeObj.SetActive(false);

            // Wire fields in PackOpeningCardUI
            SerializedObject slotSo = new SerializedObject(cardUI);
            slotSo.FindProperty("cardBack").objectReferenceValue = backObj;
            slotSo.FindProperty("cardFront").objectReferenceValue = frontDisplay;
            slotSo.FindProperty("rarityGlowImage").objectReferenceValue = glowImg;
            slotSo.FindProperty("acquisitionBadge").objectReferenceValue = acqBadgeObj;
            slotSo.FindProperty("acquisitionBadgeBg").objectReferenceValue = acqBg;
            slotSo.FindProperty("acquisitionBadgeText").objectReferenceValue = acqTxt;
            slotSo.ApplyModifiedProperties();

            return cardUI;
        }

        private static CardDisplayUI CreateCardDisplay(Transform parent, TMP_FontAsset font, Sprite uiSprite, GameObject cardVisualPrefab)
        {
            GameObject displayObj;
            if (cardVisualPrefab != null)
            {
                displayObj = (GameObject)PrefabUtility.InstantiatePrefab(cardVisualPrefab, parent);
                displayObj.name = "CardVisualDisplay";
                SetStretch(displayObj.GetComponent<RectTransform>());

                // Disable combat-specific CardVisualUI component on static menu instances
                CardVisualUI combatUi = displayObj.GetComponent<CardVisualUI>();
                if (combatUi != null) combatUi.enabled = false;

                // Ensure CooldownOverlay starts hidden
                Transform cdOverlay = displayObj.transform.Find("ArtMask/CooldownOverlay") ?? displayObj.transform.Find("CooldownOverlay");
                if (cdOverlay != null) cdOverlay.gameObject.SetActive(false);

                CardDisplayUI existingDisplay = displayObj.GetComponent<CardDisplayUI>();
                if (existingDisplay != null)
                {
                    return existingDisplay;
                }
            }
            else
            {
                displayObj = CreateUIElement("CardVisualDisplay", parent);
                SetStretch(displayObj.GetComponent<RectTransform>());
            }

            CardDisplayUI displayUI = displayObj.AddComponent<CardDisplayUI>();

            // Fallback wiring if CardVisual.prefab did not already carry CardDisplayUI
            Image bgImg = displayObj.transform.Find("Background")?.GetComponent<Image>();
            Image borderImg = displayObj.transform.Find("BorderFrame")?.GetComponent<Image>();
            Transform inner = displayObj.transform.Find("BorderFrame/InnerBackground");
            Image artworkImg = (displayObj.transform.Find("ArtMask/Artwork") ?? inner?.Find("Artwork"))?.GetComponent<Image>();
            TextMeshProUGUI titleTxt = (displayObj.transform.Find("TitleText") ?? inner?.Find("TitleText"))?.GetComponent<TextMeshProUGUI>();
            Transform typeBadge = inner?.Find("TypeBadge");
            Image typeBadgeBg = typeBadge?.GetComponent<Image>();
            TextMeshProUGUI typeBadgeTxt = typeBadge?.Find("BadgeText")?.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI descTxt = (displayObj.transform.Find("TextBackground/DescriptionText") ?? inner?.Find("DescriptionText"))?.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI icdTxt = (displayObj.transform.Find("HeaderBadge/InitialCooldownBadge/IcdText") ?? inner?.Find("InitialCooldownBadge/IcdText"))?.GetComponent<TextMeshProUGUI>();
            Image readyGlow = displayObj.transform.Find("ReadyGlow")?.GetComponent<Image>();

            SerializedObject dSo = new SerializedObject(displayUI);
            dSo.FindProperty("backgroundImage").objectReferenceValue = bgImg;
            dSo.FindProperty("frameBorderImage").objectReferenceValue = borderImg;
            dSo.FindProperty("artworkImage").objectReferenceValue = artworkImg;
            dSo.FindProperty("titleText").objectReferenceValue = titleTxt;
            dSo.FindProperty("typeBadgeText").objectReferenceValue = typeBadgeTxt;
            dSo.FindProperty("typeBadgeBackground").objectReferenceValue = typeBadgeBg;
            dSo.FindProperty("descriptionText").objectReferenceValue = descTxt;
            dSo.FindProperty("cooldownBadgeText").objectReferenceValue = icdTxt;
            dSo.FindProperty("rarityGlowImage").objectReferenceValue = readyGlow;
            dSo.ApplyModifiedProperties();

            return displayUI;
        }

        private static GameObject CreateUIElement(string name, Transform parent)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, TMP_FontAsset font, FontStyles style, Color color)
        {
            GameObject obj = CreateUIElement(name, parent);
            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, string labelText, Vector2 size, Color btnColor, TMP_FontAsset font)
        {
            GameObject obj = CreateUIElement(name, parent);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            Image img = obj.AddComponent<Image>();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (uiSprite != null) img.sprite = uiSprite;
            img.type = Image.Type.Sliced;
            img.color = btnColor;

            Button btn = obj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = cb;

            TextMeshProUGUI txt = CreateText("Label", obj.transform, labelText, 18, font, FontStyles.Bold, Color.white);
            SetStretch(txt.rectTransform);

            return btn;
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
    }
}
