using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Game.Presentation.UI.ViewSystem;
using Game.Presentation.UI.ViewSystem.Views;
using Game.Core.Map;
using Game.DeckBuilder;
using Game.Gameplay.UI;

namespace Game.Editor
{
    public static class ExportViewsAsPrefabs
    {
        private const string PrefabDir = "Assets/_Game/Prefabs/UI/ViewSystem";
        private const string PackOpeningScene = "Assets/_Game/Scenes/Hoang/PackOpening.unity";
        private const string DeckBuilderScene = "Assets/_Game/Scenes/Hoang/DeckBuilder.unity";
        private const string WaveCombatScene = "Assets/_Game/Scenes/Viet/WaveCombat_Viet.unity";

        private const string PackOpeningPrefabPath = "Assets/_Game/Prefabs/UI/ViewSystem/PackOpeningView.prefab";
        private const string DeckBuilderPrefabPath = "Assets/_Game/Prefabs/UI/ViewSystem/DeckBuilderView.prefab";
        private const string MapSelectionPrefabPath = "Assets/_Game/Prefabs/UI/ViewSystem/MapSelectionView.prefab";

        [MenuItem("Tools/Card Game/Export and Setup Views in WaveCombat")]
        public static void ExportAndSetup()
        {
            if (!Directory.Exists(PrefabDir))
            {
                Directory.CreateDirectory(PrefabDir);
            }

            const string resourcesDir = "Assets/_Game/Resources/UI/Views";
            if (!Directory.Exists(resourcesDir))
            {
                Directory.CreateDirectory(resourcesDir);
            }
            AssetDatabase.Refresh();

            ExportPackOpeningPrefab();
            ExportDeckBuilderPrefab();

            if (File.Exists(PackOpeningPrefabPath))
            {
                File.Copy(PackOpeningPrefabPath, "Assets/_Game/Resources/UI/Views/PackOpeningView.prefab", true);
            }
            if (File.Exists(DeckBuilderPrefabPath))
            {
                File.Copy(DeckBuilderPrefabPath, "Assets/_Game/Resources/UI/Views/DeckBuilderView.prefab", true);
            }

            SetupWaveCombatScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("<color=green><b>[ExportViewsAsPrefabs] Successfully exported prefabs and configured WaveCombat_Viet scene!</b></color>");
        }

        private static void ExportPackOpeningPrefab()
        {
            if (!File.Exists(PackOpeningScene))
            {
                Debug.LogWarning($"[ExportViewsAsPrefabs] Scene {PackOpeningScene} not found.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(PackOpeningScene, OpenSceneMode.Single);
            var canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            var cg = canvas.GetComponent<CanvasGroup>();
            if (cg == null) cg = canvas.gameObject.AddComponent<CanvasGroup>();

            var view = canvas.GetComponent<PackOpeningView>();
            if (view == null) view = canvas.gameObject.AddComponent<PackOpeningView>();

            var ctrl = Object.FindFirstObjectByType<PackOpeningController>();
            if (ctrl != null)
            {
                // Wire serialized fields on PackOpeningView using SerializedObject
                var so = new SerializedObject(view);
                var ctrlSo = new SerializedObject(ctrl);

                CopyProperty(ctrlSo, so, "cardDatabase");
                CopyProperty(ctrlSo, so, "packData", "defaultPackData");
                CopyProperty(ctrlSo, so, "boosterVisual");
                CopyProperty(ctrlSo, so, "cardsContainer");
                CopyProperty(ctrlSo, so, "cardSlots");
                CopyProperty(ctrlSo, so, "openPackButton");
                CopyProperty(ctrlSo, so, "revealAllButton");
                CopyProperty(ctrlSo, so, "openAgainButton");
                CopyProperty(ctrlSo, so, "statusPromptText");
                CopyProperty(ctrlSo, so, "packTitleText", "headerTitleText");
                CopyProperty(ctrlSo, so, "inspectorModal");
                CopyProperty(ctrlSo, so, "inspectorCardDisplay");
                CopyProperty(ctrlSo, so, "inspectorCloseButton");

                so.FindProperty("viewId").stringValue = "PackOpeningView";
                so.FindProperty("layer").enumValueIndex = (int)UILayer.Screen;
                so.FindProperty("hideOnAwake").boolValue = true;
                so.ApplyModifiedProperties();
            }

            // Create navigation buttons in PackOpeningView
            var btnContainer = view.transform.Find("BottomActionBar/ButtonContainer");
            if (btnContainer != null)
            {
                var hlg = btnContainer.GetComponent<HorizontalLayoutGroup>();
                if (hlg == null)
                {
                    hlg = btnContainer.gameObject.AddComponent<HorizontalLayoutGroup>();
                    hlg.spacing = 16f;
                    hlg.childAlignment = TextAnchor.MiddleCenter;
                    hlg.childControlWidth = false;
                    hlg.childControlHeight = false;
                    hlg.childForceExpandWidth = false;
                    hlg.childForceExpandHeight = false;
                }

                var btnSo = new SerializedObject(view);

                var editBtnTf = btnContainer.Find("Btn_EditDeck");
                Button editBtn = null;
                if (editBtnTf == null)
                {
                    editBtn = CreateEditorButton(btnContainer, "Btn_EditDeck", "CHỈNH BỘ BÀI (DECK)", new Color(0.88f, 0.58f, 0.18f, 1f), new Vector2(230f, 54f));
                }
                else
                {
                    editBtn = editBtnTf.GetComponent<Button>();
                }
                btnSo.FindProperty("editDeckButton").objectReferenceValue = editBtn;

                var contBtnTf = btnContainer.Find("Btn_ContinueMap");
                Button contBtn = null;
                if (contBtnTf == null)
                {
                    contBtn = CreateEditorButton(btnContainer, "Btn_ContinueMap", "TIẾP TỤC (BẢN ĐỒ)", new Color(0.18f, 0.68f, 0.38f, 1f), new Vector2(230f, 54f));
                }
                else
                {
                    contBtn = contBtnTf.GetComponent<Button>();
                }
                btnSo.FindProperty("continueButton").objectReferenceValue = contBtn;

                if (contBtn != null)
                {
                    contBtn.transform.SetAsFirstSibling();
                    contBtn.gameObject.SetActive(false);
                }
                if (editBtn != null)
                {
                    editBtn.transform.SetAsLastSibling();
                    editBtn.gameObject.SetActive(false);
                }

                var openAgainTf = btnContainer.Find("OpenAgainButton") ?? btnContainer.Find("Btn_OpenAgain");
                if (openAgainTf != null)
                {
                    openAgainTf.gameObject.SetActive(false);
                }

                // Header buttons
                var headerBar = view.transform.Find("HeaderBar");
                if (headerBar != null)
                {
                    var hMapTf = headerBar.Find("Btn_HeaderMap");
                    Button hMapBtn = null;
                    if (hMapTf == null)
                    {
                        hMapBtn = CreateEditorHeaderButton(headerBar, "Btn_HeaderMap", "◀ BẢN ĐỒ", new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Color(0.18f, 0.68f, 0.38f, 1f));
                    }
                    else
                    {
                        hMapBtn = hMapTf.GetComponent<Button>();
                    }
                    if (hMapBtn != null) hMapBtn.gameObject.SetActive(false);
                    btnSo.FindProperty("headerMapButton").objectReferenceValue = hMapBtn;

                    var hDeckTf = headerBar.Find("Btn_HeaderDeck");
                    Button hDeckBtn = null;
                    if (hDeckTf == null)
                    {
                        hDeckBtn = CreateEditorHeaderButton(headerBar, "Btn_HeaderDeck", "BỘ BÀI (DECK) ▶", new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Color(0.88f, 0.58f, 0.18f, 1f));
                    }
                    else
                    {
                        hDeckBtn = hDeckTf.GetComponent<Button>();
                    }
                    if (hDeckBtn != null) hDeckBtn.gameObject.SetActive(false);
                    btnSo.FindProperty("headerDeckButton").objectReferenceValue = hDeckBtn;
                }

                btnSo.ApplyModifiedProperties();
            }

            var packScaler = canvas.GetComponent<CanvasScaler>();
            if (packScaler != null) Object.DestroyImmediate(packScaler);
            var packRaycaster = canvas.GetComponent<GraphicRaycaster>();
            if (packRaycaster != null) Object.DestroyImmediate(packRaycaster);
            Object.DestroyImmediate(canvas);

            var packRt = view.GetComponent<RectTransform>();
            if (packRt != null)
            {
                packRt.anchorMin = Vector2.zero;
                packRt.anchorMax = Vector2.one;
                packRt.offsetMin = Vector2.zero;
                packRt.offsetMax = Vector2.zero;
                packRt.sizeDelta = Vector2.zero;
                packRt.localScale = Vector3.one;
            }

            PrefabUtility.SaveAsPrefabAssetAndConnect(view.gameObject, PackOpeningPrefabPath, InteractionMode.AutomatedAction);
            Debug.Log($"<color=green>[ExportViewsAsPrefabs] Saved {PackOpeningPrefabPath}</color>");
        }

        private static void ExportDeckBuilderPrefab()
        {
            if (!File.Exists(DeckBuilderScene))
            {
                Debug.LogWarning($"[ExportViewsAsPrefabs] Scene {DeckBuilderScene} not found.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(DeckBuilderScene, OpenSceneMode.Single);
            var canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            var cg = canvas.GetComponent<CanvasGroup>();
            if (cg == null) cg = canvas.gameObject.AddComponent<CanvasGroup>();

            var view = canvas.GetComponent<DeckBuilderView>();
            if (view == null) view = canvas.gameObject.AddComponent<DeckBuilderView>();

            var ctrl = view.GetComponent<DeckBuilderController>();
            if (ctrl == null)
            {
                var existingCtrl = Object.FindFirstObjectByType<DeckBuilderController>();
                ctrl = view.gameObject.AddComponent<DeckBuilderController>();
                if (existingCtrl != null)
                {
                    EditorUtility.CopySerialized(existingCtrl, ctrl);
                }
            }
            ctrl.AutoWireReferences();

            var viewSo = new SerializedObject(view);
            viewSo.FindProperty("controller").objectReferenceValue = ctrl;
            viewSo.FindProperty("viewId").stringValue = "DeckBuilderView";
            viewSo.FindProperty("layer").enumValueIndex = (int)UILayer.Screen;
            viewSo.FindProperty("hideOnAwake").boolValue = true;

            // Find or create return button in bottom bar
            var bottomBar = canvas.transform.Find("BottomBar");
            if (bottomBar != null)
            {
                var returnBtnTransform = bottomBar.Find("Btn_ReturnToMap");
                Button returnBtn = null;
                TextMeshProUGUI returnBtnText = null;
                if (returnBtnTransform == null)
                {
                    var btnObj = new GameObject("Btn_ReturnToMap", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                    btnObj.transform.SetParent(bottomBar, false);
                    var rt = btnObj.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 0.5f);
                    rt.anchorMax = new Vector2(0f, 0.5f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.anchoredPosition = new Vector2(20f, 0f);
                    rt.sizeDelta = new Vector2(230f, 44f);

                    var layoutElem = btnObj.GetComponent<LayoutElement>();
                    layoutElem.preferredWidth = 230f;
                    layoutElem.preferredHeight = 44f;
                    layoutElem.minWidth = 200f;
                    layoutElem.minHeight = 40f;

                    var img = btnObj.GetComponent<Image>();
                    img.color = new Color(0.2f, 0.72f, 0.38f, 1f);

                    returnBtn = btnObj.GetComponent<Button>();

                    var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtObj.transform.SetParent(btnObj.transform, false);
                    var txtRt = txtObj.GetComponent<RectTransform>();
                    txtRt.anchorMin = Vector2.zero;
                    txtRt.anchorMax = Vector2.one;
                    txtRt.sizeDelta = Vector2.zero;

                    returnBtnText = txtObj.GetComponent<TextMeshProUGUI>();
                    returnBtnText.text = "LƯU & VỀ BẢN ĐỒ (20/20)";
                    returnBtnText.fontSize = 15;
                    returnBtnText.fontStyle = FontStyles.Bold;
                    returnBtnText.alignment = TextAlignmentOptions.Center;
                    returnBtnText.color = Color.white;
                }
                else
                {
                    returnBtn = returnBtnTransform.GetComponent<Button>();
                    var layoutElem = returnBtnTransform.GetComponent<LayoutElement>();
                    if (layoutElem == null) layoutElem = returnBtnTransform.gameObject.AddComponent<LayoutElement>();
                    layoutElem.preferredWidth = 230f;
                    layoutElem.preferredHeight = 44f;
                    layoutElem.minWidth = 200f;
                    layoutElem.minHeight = 40f;

                    returnBtnText = returnBtnTransform.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (returnBtnText != null)
                    {
                        returnBtnText.text = "LƯU & VỀ BẢN ĐỒ (20/20)";
                    }
                }

                viewSo.FindProperty("returnToMapButton").objectReferenceValue = returnBtn;
                viewSo.FindProperty("returnToMapButtonText").objectReferenceValue = returnBtnText;
            }

            viewSo.ApplyModifiedProperties();

            var deckScaler = canvas.GetComponent<CanvasScaler>();
            if (deckScaler != null) Object.DestroyImmediate(deckScaler);
            var deckRaycaster = canvas.GetComponent<GraphicRaycaster>();
            if (deckRaycaster != null) Object.DestroyImmediate(deckRaycaster);
            Object.DestroyImmediate(canvas);

            var deckRt = view.GetComponent<RectTransform>();
            if (deckRt != null)
            {
                deckRt.anchorMin = Vector2.zero;
                deckRt.anchorMax = Vector2.one;
                deckRt.offsetMin = Vector2.zero;
                deckRt.offsetMax = Vector2.zero;
                deckRt.sizeDelta = Vector2.zero;
                deckRt.localScale = Vector3.one;
            }

            PrefabUtility.SaveAsPrefabAssetAndConnect(view.gameObject, DeckBuilderPrefabPath, InteractionMode.AutomatedAction);
            Debug.Log($"<color=green>[ExportViewsAsPrefabs] Saved {DeckBuilderPrefabPath}</color>");
        }

        private static void SetupWaveCombatScene()
        {
            if (!File.Exists(WaveCombatScene))
            {
                Debug.LogWarning($"[ExportViewsAsPrefabs] Scene {WaveCombatScene} not found.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(WaveCombatScene, OpenSceneMode.Single);

            // Find CombatCanvas
            var canvas = GameObject.Find("CombatCanvas")?.GetComponent<Canvas>() ?? Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("[ExportViewsAsPrefabs] No Canvas found in WaveCombat_Viet!");
                return;
            }

            // 1. Setup UIViewManager root under CombatCanvas
            var mgrObj = canvas.transform.Find("[UI_View_Manager]")?.gameObject;
            if (mgrObj == null)
            {
                mgrObj = new GameObject("[UI_View_Manager]", typeof(RectTransform), typeof(UIViewManager));
                mgrObj.transform.SetParent(canvas.transform, false);
                var mgrRt = mgrObj.GetComponent<RectTransform>();
                mgrRt.anchorMin = Vector2.zero;
                mgrRt.anchorMax = Vector2.one;
                mgrRt.sizeDelta = Vector2.zero;
            }

            var uiMgr = mgrObj.GetComponent<UIViewManager>();

            // Setup layer roots
            RectTransform screenLayer = EnsureLayer(mgrObj.transform, "ScreenLayer");
            RectTransform popupLayer = EnsureLayer(mgrObj.transform, "PopupLayer");
            RectTransform hudLayer = EnsureLayer(mgrObj.transform, "HudLayer");
            RectTransform overlayLayer = EnsureLayer(mgrObj.transform, "OverlayLayer");

            var mgrSo = new SerializedObject(uiMgr);
            mgrSo.FindProperty("screenLayer").objectReferenceValue = screenLayer;
            mgrSo.FindProperty("popupLayer").objectReferenceValue = popupLayer;
            mgrSo.FindProperty("hudLayer").objectReferenceValue = hudLayer;
            mgrSo.FindProperty("overlayLayer").objectReferenceValue = overlayLayer;

            // 2. Instantiate / ensure PackOpeningView prefab under screenLayer
            GameObject packPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PackOpeningPrefabPath);
            PackOpeningView packViewInstance = null;
            if (packPrefab != null)
            {
                var existing = screenLayer.Find("PackOpeningView");
                if (existing != null) Object.DestroyImmediate(existing.gameObject);

                var packObj = PrefabUtility.InstantiatePrefab(packPrefab, screenLayer) as GameObject;
                packObj.name = "PackOpeningView";
                packObj.SetActive(false);
                packViewInstance = packObj.GetComponent<PackOpeningView>();
            }

            // 3. Instantiate / ensure DeckBuilderView prefab under screenLayer
            GameObject deckPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DeckBuilderPrefabPath);
            DeckBuilderView deckViewInstance = null;
            if (deckPrefab != null)
            {
                var existing = screenLayer.Find("DeckBuilderView");
                if (existing != null) Object.DestroyImmediate(existing.gameObject);

                var deckObj = PrefabUtility.InstantiatePrefab(deckPrefab, screenLayer) as GameObject;
                deckObj.name = "DeckBuilderView";
                deckObj.SetActive(false);
                deckViewInstance = deckObj.GetComponent<DeckBuilderView>();
            }

            // 4. Configure MapSelectionUI as MapSelectionView
            var mapGenerator = Object.FindFirstObjectByType<MapGenerator>();
            var mapUI = Object.FindFirstObjectByType<MapSelectionUI>();
            if (mapUI != null)
            {
                // Ensure it has RectTransform and CanvasGroup
                var mapCg = mapUI.GetComponent<CanvasGroup>();
                if (mapCg == null) mapCg = mapUI.gameObject.AddComponent<CanvasGroup>();
                mapCg.alpha = 1f;
                mapCg.interactable = true;
                mapCg.blocksRaycasts = true;

                // Move under screenLayer
                mapUI.transform.SetParent(screenLayer, false);
                var mapRt = mapUI.GetComponent<RectTransform>();
                if (mapRt != null)
                {
                    mapRt.anchorMin = Vector2.zero;
                    mapRt.anchorMax = Vector2.one;
                    mapRt.sizeDelta = Vector2.zero;
                    mapRt.anchoredPosition = Vector2.zero;
                }

                var mapSo = new SerializedObject(mapUI);
                mapSo.FindProperty("viewId").stringValue = "MapSelectionView";
                mapSo.FindProperty("layer").enumValueIndex = (int)UILayer.Screen;
                mapSo.FindProperty("hideOnAwake").boolValue = false;
                if (mapGenerator != null)
                {
                    mapSo.FindProperty("mapGenerator").objectReferenceValue = mapGenerator;
                }
                mapSo.ApplyModifiedProperties();

                PrefabUtility.SaveAsPrefabAssetAndConnect(mapUI.gameObject, MapSelectionPrefabPath, InteractionMode.AutomatedAction);
                Debug.Log($"<color=green>[ExportViewsAsPrefabs] Saved {MapSelectionPrefabPath}</color>");
            }

            // Register views in UIViewManager
            var regProp = mgrSo.FindProperty("registeredViews");
            regProp.ClearArray();
            int idx = 0;
            if (packViewInstance != null)
            {
                regProp.InsertArrayElementAtIndex(idx);
                regProp.GetArrayElementAtIndex(idx).objectReferenceValue = packViewInstance;
                idx++;
            }
            if (deckViewInstance != null)
            {
                regProp.InsertArrayElementAtIndex(idx);
                regProp.GetArrayElementAtIndex(idx).objectReferenceValue = deckViewInstance;
                idx++;
            }
            if (mapUI != null)
            {
                regProp.InsertArrayElementAtIndex(idx);
                regProp.GetArrayElementAtIndex(idx).objectReferenceValue = mapUI;
                idx++;
            }
            mgrSo.ApplyModifiedProperties();

            // 5. Ensure PlayerRunInventory object in scene
            var invObj = GameObject.Find("[Player_Run_Inventory]");
            if (invObj == null)
            {
                invObj = new GameObject("[Player_Run_Inventory]", typeof(Game.Core.Deck.PlayerRunInventory));
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, WaveCombatScene);
            Debug.Log($"<color=green>[ExportViewsAsPrefabs] Saved and updated {WaveCombatScene}</color>");
        }

        private static RectTransform EnsureLayer(Transform parent, string name)
        {
            var layerTf = parent.Find(name);
            if (layerTf == null)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.sizeDelta = Vector2.zero;
                return rt;
            }
            return layerTf.GetComponent<RectTransform>();
        }

        private static void CopyProperty(SerializedObject source, SerializedObject target, string srcPropName, string dstPropName = null)
        {
            if (dstPropName == null) dstPropName = srcPropName;
            var src = source.FindProperty(srcPropName);
            var dst = target.FindProperty(dstPropName);
            if (src != null && dst != null)
            {
                if (src.isArray && src.propertyType != SerializedPropertyType.String)
                {
                    dst.arraySize = src.arraySize;
                    for (int i = 0; i < src.arraySize; i++)
                    {
                        dst.GetArrayElementAtIndex(i).objectReferenceValue = src.GetArrayElementAtIndex(i).objectReferenceValue;
                    }
                }
                else
                {
                    dst.objectReferenceValue = src.objectReferenceValue;
                }
            }
        }

        private static Button CreateEditorButton(Transform parent, string name, string label, Color bgColor, Vector2 size)
        {
            var btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            var rt = btnObj.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            var img = btnObj.GetComponent<Image>();
            img.color = bgColor;
            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }

            var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            var txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;

            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = label;
            txt.fontSize = 15;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = Color.white;

            return btnObj.GetComponent<Button>();
        }

        private static Button CreateEditorHeaderButton(Transform parent, string name, string label, Vector2 anchor, Vector2 anchoredPos, Color textColor)
        {
            var btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            var rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(150f, 42f);

            var img = btnObj.GetComponent<Image>();
            img.color = new Color(0.10f, 0.14f, 0.22f, 0.95f);
            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }

            var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            var txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;

            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = label;
            txt.fontSize = 14;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = textColor;

            return btnObj.GetComponent<Button>();
        }
    }
}
