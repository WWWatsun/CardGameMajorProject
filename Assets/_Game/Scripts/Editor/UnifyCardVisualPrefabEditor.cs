using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Game.DeckBuilder.UI;
using Game.Gameplay.UI;
using Game.Presentation.UI;
using Game.Presentation.UI.ViewSystem.Views;

namespace Game.Editor
{
    /// <summary>
    /// Ensures Battle, Pack Opening, and Deck Builder all use Assets/_Game/Prefabs/UI/CardVisual.prefab
    /// to render cards, with clean nested prefab references and zero stale component/font overrides.
    /// </summary>
    public static class UnifyCardVisualPrefabEditor
    {
        private const string CardVisualPath = "Assets/_Game/Prefabs/UI/CardVisual.prefab";
        private const string ThumbnailPath = "Assets/_Game/Prefabs/UI/DeckBuilder/DeckBuilderCardThumbnail.prefab";
        private const string PackOpeningViewPath = "Assets/_Game/Prefabs/UI/ViewSystem/PackOpeningView.prefab";
        private const string PackOpeningResourcesPath = "Assets/_Game/Resources/UI/Views/PackOpeningView.prefab";
        private const string DeckBuilderViewPath = "Assets/_Game/Prefabs/UI/ViewSystem/DeckBuilderView.prefab";
        private const string DeckBuilderResourcesPath = "Assets/_Game/Resources/UI/Views/DeckBuilderView.prefab";
        private const string PackOpeningScenePath = "Assets/_Game/Scenes/Hoang/PackOpening.unity";
        private const string DeckBuilderScenePath = "Assets/_Game/Scenes/Hoang/DeckBuilder.unity";
        private const string LobbyScenePath = "Assets/_Game/Scenes/Viet/Lobby_Viet.unity";

        [MenuItem("Tools/Card Game/Unify CardVisual Prefab Everywhere")]
        public static void UnifyAll()
        {
            string previousScene = EditorSceneManager.GetActiveScene().path;

            EnsureCardVisualHasCardDisplayUI();
            RebuildDeckBuilderThumbnailWithCardVisual();

            CleanPackOpeningPrefab(PackOpeningViewPath);
            CopyPrefabAsset(PackOpeningViewPath, PackOpeningResourcesPath);

            CleanDeckBuilderPrefab(DeckBuilderViewPath);
            CopyPrefabAsset(DeckBuilderViewPath, DeckBuilderResourcesPath);

            UpdatePackOpeningScene();
            UpdateDeckBuilderScene(DeckBuilderScenePath);
            UpdateDeckBuilderScene(LobbyScenePath);

            if (!string.IsNullOrEmpty(previousScene) && File.Exists(previousScene))
            {
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("<color=#55ff88><b>[UnifyCardVisualPrefabEditor]</b> Unified CardVisual.prefab across Battle, Pack Opening, and Deck Builder!</color>");
        }

        private static void EnsureCardVisualHasCardDisplayUI()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(CardVisualPath);
            try
            {
                var combatUi = root.GetComponent<CardVisualUI>();
                var displayUi = root.GetComponent<CardDisplayUI>();
                if (displayUi == null)
                {
                    displayUi = root.AddComponent<CardDisplayUI>();
                }

                var dSo = new SerializedObject(displayUi);
                if (combatUi != null)
                {
                    var cSo = new SerializedObject(combatUi);
                    CopyProp(cSo, dSo, "backgroundImage");
                    CopyProp(cSo, dSo, "frameBorderImage");
                    CopyProp(cSo, dSo, "artworkImage");
                    CopyProp(cSo, dSo, "titleText");
                    CopyProp(cSo, dSo, "typeBadgeText");
                    CopyProp(cSo, dSo, "typeBadgeBackground");
                    CopyProp(cSo, dSo, "descriptionText");
                    CopyProp(cSo, dSo, "initialCooldownBadgeText", "cooldownBadgeText");
                    CopyProp(cSo, dSo, "cardTypeSymbolImage");
                    CopyProp(cSo, dSo, "attackSymbolSprite");
                    CopyProp(cSo, dSo, "defendSymbolSprite");
                    CopyProp(cSo, dSo, "elementSymbolImage");
                    CopyProp(cSo, dSo, "fireSymbolSprite");
                    CopyProp(cSo, dSo, "waterSymbolSprite");
                    CopyProp(cSo, dSo, "earthSymbolSprite");
                    CopyProp(cSo, dSo, "airSymbolSprite");
                    CopyProp(cSo, dSo, "lightSymbolSprite");
                    CopyProp(cSo, dSo, "darkSymbolSprite");
                    dSo.FindProperty("rarityGlowImage").objectReferenceValue = null;
                    combatUi.enabled = true;
                }
                dSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, CardVisualPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void RebuildDeckBuilderThumbnailWithCardVisual()
        {
            GameObject cardVisualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CardVisualPath);
            if (cardVisualAsset == null) return;

            GameObject root = PrefabUtility.LoadPrefabContents(ThumbnailPath);
            try
            {
                // Preserve existing HoverHighlight, CopyCountBadge, and StatusOverlay visuals if present
                Transform hoverTf = FindDescendant(root.transform, "HoverHighlight");
                Transform statusTf = FindDescendant(root.transform, "StatusOverlay");
                Transform copyBadgeTf = FindDescendant(root.transform, "CopyCountBadge");

                // Detach preserved overlays temporarily
                if (hoverTf != null) hoverTf.SetParent(null, false);
                if (statusTf != null) statusTf.SetParent(null, false);
                if (copyBadgeTf != null) copyBadgeTf.SetParent(null, false);

                // Remove all old duplicated card visual children
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                }

                // 1. HoverHighlight (behind CardVisual)
                if (hoverTf != null)
                {
                    hoverTf.SetParent(root.transform, false);
                    hoverTf.gameObject.SetActive(false);
                }

                // 2. Nested CardVisual prefab instance
                GameObject cardInst = (GameObject)PrefabUtility.InstantiatePrefab(cardVisualAsset, root.transform);
                cardInst.name = "CardVisual";
                var cardRt = cardInst.GetComponent<RectTransform>();
                cardRt.anchorMin = Vector2.zero;
                cardRt.anchorMax = Vector2.one;
                cardRt.offsetMin = Vector2.zero;
                cardRt.offsetMax = Vector2.zero;
                cardRt.localScale = Vector3.one;
                if (cardInst.TryGetComponent<CardVisualUI>(out var combatUi))
                {
                    combatUi.enabled = false;
                }
                var cardDisplay = cardInst.GetComponent<CardDisplayUI>();

                // 3. CopyCountBadge (bottom-right overlay)
                if (copyBadgeTf != null)
                {
                    copyBadgeTf.SetParent(root.transform, false);
                    var copyRt = copyBadgeTf.GetComponent<RectTransform>();
                    copyRt.anchorMin = new Vector2(1f, 0f);
                    copyRt.anchorMax = new Vector2(1f, 0f);
                    copyRt.pivot = new Vector2(1f, 0f);
                    copyRt.anchoredPosition = new Vector2(-4f, 4f);
                    copyRt.sizeDelta = new Vector2(42f, 18f);
                    copyBadgeTf.gameObject.SetActive(true);
                }

                // 4. StatusOverlay (top-most dim + status pill)
                if (statusTf == null)
                {
                    var overlayObj = new GameObject("StatusOverlay", typeof(RectTransform), typeof(Image));
                    var overlayImg = overlayObj.GetComponent<Image>();
                    overlayImg.color = new Color(0.05f, 0.06f, 0.09f, 0.72f);
                    overlayImg.raycastTarget = false;

                    var txtObj = new GameObject("StatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtObj.transform.SetParent(overlayObj.transform, false);
                    var txtRt = txtObj.GetComponent<RectTransform>();
                    txtRt.anchorMin = new Vector2(0.08f, 0.25f);
                    txtRt.anchorMax = new Vector2(0.92f, 0.75f);
                    txtRt.offsetMin = Vector2.zero;
                    txtRt.offsetMax = Vector2.zero;

                    var tmp = txtObj.GetComponent<TextMeshProUGUI>();
                    var defaultFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                    if (defaultFont != null) tmp.font = defaultFont;
                    tmp.text = "MAX 3/3";
                    tmp.fontSize = 11f;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 7f;
                    tmp.fontSizeMax = 13f;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = new Color(1f, 0.85f, 0.30f, 1f);
                    tmp.raycastTarget = false;

                    statusTf = overlayObj.transform;
                }

                statusTf.SetParent(root.transform, false);
                var stRt = statusTf.GetComponent<RectTransform>();
                stRt.anchorMin = Vector2.zero;
                stRt.anchorMax = Vector2.one;
                stRt.offsetMin = Vector2.zero;
                stRt.offsetMax = Vector2.zero;
                statusTf.gameObject.SetActive(false);

                // Wire DeckBuilderCardThumbnailUI
                var thumb = root.GetComponent<DeckBuilderCardThumbnailUI>();
                if (thumb != null)
                {
                    var so = new SerializedObject(thumb);
                    so.FindProperty("cardDisplay").objectReferenceValue = cardDisplay;
                    so.FindProperty("cardVisualPrefab").objectReferenceValue = cardVisualAsset.GetComponent<CardDisplayUI>();
                    so.FindProperty("backgroundImage").objectReferenceValue = null;
                    so.FindProperty("frameBorderImage").objectReferenceValue = null;
                    so.FindProperty("elementStripImage").objectReferenceValue = null;
                    so.FindProperty("artworkImage").objectReferenceValue = null;
                    so.FindProperty("artworkFallbackBg").objectReferenceValue = null;
                    so.FindProperty("artworkFallbackText").objectReferenceValue = null;
                    so.FindProperty("nameText").objectReferenceValue = null;
                    so.FindProperty("elementBadgeImage").objectReferenceValue = null;
                    so.FindProperty("elementBadgeText").objectReferenceValue = null;
                    so.FindProperty("typeText").objectReferenceValue = null;
                    so.FindProperty("cooldownBadgeText").objectReferenceValue = null;
                    so.FindProperty("cardTypeSymbolImage").objectReferenceValue = null;
                    so.FindProperty("elementSymbolImage").objectReferenceValue = null;

                    if (copyBadgeTf != null)
                    {
                        so.FindProperty("copyCountBadgeBg").objectReferenceValue = copyBadgeTf.GetComponent<Image>();
                        so.FindProperty("copyCountText").objectReferenceValue = copyBadgeTf.GetComponentInChildren<TextMeshProUGUI>(true);
                    }
                    if (statusTf != null)
                    {
                        so.FindProperty("statusOverlay").objectReferenceValue = statusTf.gameObject;
                        so.FindProperty("statusOverlayText").objectReferenceValue = statusTf.GetComponentInChildren<TextMeshProUGUI>(true);
                    }
                    if (hoverTf != null)
                    {
                        so.FindProperty("hoverHighlight").objectReferenceValue = hoverTf.GetComponent<Image>();
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, ThumbnailPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void CleanPackOpeningPrefab(string prefabPath)
        {
            GameObject cardVisualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CardVisualPath);
            if (cardVisualAsset == null) return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                CleanPackOpeningHierarchy(root, cardVisualAsset);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void CleanPackOpeningHierarchy(GameObject root, GameObject cardVisualAsset)
        {
            var packView = root.GetComponentInChildren<PackOpeningView>(true);
            var packCtrl = root.GetComponentInChildren<PackOpeningController>(true);

            // Replace every CardOpening slot's CardFront with a clean CardVisual.prefab instance
            var slots = root.GetComponentsInChildren<PackOpeningCardUI>(true);
            foreach (var slot in slots)
            {
                if (slot == null) continue;
                Transform acqBadge = slot.transform.Find("CardFront/AcquisitionBadge") ?? slot.transform.Find("AcquisitionBadge");
                if (acqBadge != null) acqBadge.SetParent(slot.transform, false);

                CardDisplayUI oldFront = slot.transform.Find("CardFront")?.GetComponent<CardDisplayUI>()
                                         ?? slot.GetComponentInChildren<CardDisplayUI>(true);
                if (oldFront != null)
                {
                    Object.DestroyImmediate(oldFront.gameObject);
                }

                GameObject newFront = (GameObject)PrefabUtility.InstantiatePrefab(cardVisualAsset, slot.transform);
                newFront.name = "CardFront";
                var rt = newFront.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
                if (newFront.TryGetComponent<CardVisualUI>(out var cv))
                {
                    cv.enabled = false;
                }
                newFront.SetActive(false);

                if (acqBadge != null) acqBadge.SetAsLastSibling();

                var slotSo = new SerializedObject(slot);
                slotSo.FindProperty("cardFront").objectReferenceValue = newFront.GetComponent<CardDisplayUI>();
                slotSo.FindProperty("cardFrontPrefab").objectReferenceValue = cardVisualAsset.GetComponent<CardDisplayUI>();
                slotSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Replace Inspector CardVisualDisplay with clean CardVisual.prefab instance
            Transform inspectContainer = FindDescendant(root.transform, "InspectCardContainer");
            if (inspectContainer != null)
            {
                for (int i = inspectContainer.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(inspectContainer.GetChild(i).gameObject);
                }

                GameObject newInspectCard = (GameObject)PrefabUtility.InstantiatePrefab(cardVisualAsset, inspectContainer);
                newInspectCard.name = "CardVisualDisplay";
                var rt = newInspectCard.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
                if (newInspectCard.TryGetComponent<CardVisualUI>(out var cv))
                {
                    cv.enabled = false;
                }

                var inspectDisplay = newInspectCard.GetComponent<CardDisplayUI>();
                if (packView != null)
                {
                    var vSo = new SerializedObject(packView);
                    vSo.FindProperty("inspectorCardDisplay").objectReferenceValue = inspectDisplay;
                    vSo.FindProperty("cardVisualPrefab").objectReferenceValue = cardVisualAsset.GetComponent<CardDisplayUI>();
                    vSo.ApplyModifiedPropertiesWithoutUndo();
                }
                if (packCtrl != null)
                {
                    var cSo = new SerializedObject(packCtrl);
                    cSo.FindProperty("inspectorCardDisplay").objectReferenceValue = inspectDisplay;
                    cSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static void CleanDeckBuilderPrefab(string prefabPath)
        {
            GameObject cardVisualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CardVisualPath);
            if (cardVisualAsset == null) return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                CleanDeckBuilderHierarchy(root, cardVisualAsset);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void CleanDeckBuilderHierarchy(GameObject root, GameObject cardVisualAsset)
        {
            var thumbAsset = AssetDatabase.LoadAssetAtPath<DeckBuilderCardThumbnailUI>(ThumbnailPath);
            var cardDisplayAsset = cardVisualAsset.GetComponent<CardDisplayUI>();

            var poolPanels = root.GetComponentsInChildren<CardPoolPanelUI>(true);
            foreach (var pool in poolPanels)
            {
                var so = new SerializedObject(pool);
                if (thumbAsset != null)
                {
                    so.FindProperty("cardThumbnailPrefab").objectReferenceValue = thumbAsset;
                }
                so.FindProperty("cardVisualPrefab").objectReferenceValue = cardDisplayAsset;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var dragCtrls = root.GetComponentsInChildren<DeckBuilderDragController>(true);
            foreach (var drag in dragCtrls)
            {
                var so = new SerializedObject(drag);
                if (thumbAsset != null)
                {
                    so.FindProperty("cardThumbnailPrefab").objectReferenceValue = thumbAsset;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var inspectors = root.GetComponentsInChildren<CardInspectorPanelUI>(true);
            foreach (var inspector in inspectors)
            {
                EnsureInspectorCardPreview(inspector, cardVisualAsset);
            }
        }

        private static void EnsureInspectorCardPreview(CardInspectorPanelUI inspector, GameObject cardVisualAsset)
        {
            if (inspector == null || cardVisualAsset == null) return;

            var so = new SerializedObject(inspector);
            Transform contentGroup = (so.FindProperty("cardContentGroup").objectReferenceValue as GameObject)?.transform
                                     ?? FindDescendant(inspector.transform, "CardContentGroup");
            if (contentGroup == null) return;

            Transform previewRow = FindDescendant(contentGroup, "CardPreviewRow");
            if (previewRow == null)
            {
                var rowObj = new GameObject("CardPreviewRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                rowObj.transform.SetParent(contentGroup, false);

                var hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(0, 0, 2, 2);
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                var le = rowObj.GetComponent<LayoutElement>();
                le.minHeight = 244f;
                le.preferredHeight = 244f;
                le.flexibleWidth = 1f;

                Transform artFrameTf = (so.FindProperty("artworkFrame").objectReferenceValue as Image)?.transform
                                       ?? FindDescendant(contentGroup, "ArtworkFrame");
                if (artFrameTf != null)
                {
                    rowObj.transform.SetSiblingIndex(artFrameTf.GetSiblingIndex());
                }

                previewRow = rowObj.transform;
                rowObj.SetActive(false);
            }

            // Clean up any pre-existing missing scripts on previewRow (e.g. broken LayoutElement GUID)
            int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(previewRow.gameObject);
            if (removed > 0)
            {
                var le = previewRow.GetComponent<LayoutElement>() ?? previewRow.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 244f;
                le.preferredHeight = 244f;
                le.flexibleWidth = 1f;
            }

            // Replace child with a clean CardVisual.prefab instance
            for (int i = previewRow.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(previewRow.GetChild(i).gameObject);
            }

            GameObject previewInst = (GameObject)PrefabUtility.InstantiatePrefab(cardVisualAsset, previewRow);
            previewInst.name = "CardPreview";
            if (previewInst.TryGetComponent<CardVisualUI>(out var cv))
            {
                cv.enabled = false;
            }

            so.FindProperty("cardPreviewContainer").objectReferenceValue = previewRow.gameObject;
            so.FindProperty("cardPreview").objectReferenceValue = previewInst.GetComponent<CardDisplayUI>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void UpdatePackOpeningScene()
        {
            if (!File.Exists(PackOpeningScenePath)) return;
            GameObject cardVisualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CardVisualPath);
            if (cardVisualAsset == null) return;

            Scene scene = EditorSceneManager.OpenScene(PackOpeningScenePath, OpenSceneMode.Single);
            foreach (var rootGo in scene.GetRootGameObjects())
            {
                CleanPackOpeningHierarchy(rootGo, cardVisualAsset);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, PackOpeningScenePath);
        }

        private static void UpdateDeckBuilderScene(string scenePath)
        {
            if (!File.Exists(scenePath)) return;
            GameObject cardVisualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CardVisualPath);
            if (cardVisualAsset == null) return;

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (var rootGo in scene.GetRootGameObjects())
            {
                CleanDeckBuilderHierarchy(rootGo, cardVisualAsset);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void CopyPrefabAsset(string srcPath, string dstPath)
        {
            if (!File.Exists(srcPath)) return;
            string dir = Path.GetDirectoryName(dstPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.Copy(srcPath, dstPath, true);
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDescendant(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static void CopyProp(SerializedObject src, SerializedObject dst, string srcName, string dstName = null)
        {
            if (dstName == null) dstName = srcName;
            var s = src.FindProperty(srcName);
            var d = dst.FindProperty(dstName);
            if (s != null && d != null)
            {
                d.objectReferenceValue = s.objectReferenceValue;
            }
        }
    }
}
