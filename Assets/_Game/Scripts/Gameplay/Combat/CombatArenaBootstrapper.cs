using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Gameplay.Combat.Entities;
using Game.Presentation.UI;
using Game.Presentation.Visuals;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace Game.Gameplay.Combat
{
    /// <summary>
    /// Bootstraps and guarantees the presence of the Player Square, Boss Square,
    /// overhead World-Space UIs, and InvalidTargetBanner in the scene.
    /// Runs automatically in PlayMode and can also be triggered from the Unity Editor menu.
    /// </summary>
    public class CombatArenaBootstrapper : MonoBehaviour
    {
        [Header("Auto-Bootstrap Settings")]
        [Tooltip("If false, objects must exist statically in the scene and will not be spawned at runtime.")]
        [SerializeField] private bool autoSetupIfMissing = false;

        private void Awake()
        {
            if (autoSetupIfMissing)
            {
                EnsureArenaSetup();
            }
        }

        /// <summary>
        /// Ensures Player Square, Boss Square, and Canvas Banner exist and are hooked up.
        /// </summary>
        public static void EnsureArenaSetup()
        {
            Sprite squareSprite = GetSquareSprite();

            // 1. World Arena Root
            GameObject arenaRoot = GameObject.Find("World_Arena");
            if (arenaRoot == null)
            {
                arenaRoot = new GameObject("World_Arena");
                arenaRoot.transform.position = Vector3.zero;
            }

            // 2. Player Square
            Transform playerTrans = arenaRoot.transform.Find("Player_Square");
            GameObject playerObj;
            if (playerTrans == null)
            {
                playerObj = new GameObject("Player_Square");
                playerObj.transform.SetParent(arenaRoot.transform, false);
            }
            else
            {
                playerObj = playerTrans.gameObject;
            }

            playerObj.transform.position = new Vector3(-4.5f, 0.8f, 0f);
            playerObj.transform.localScale = new Vector3(1.6f, 1.6f, 1f);

            var playerSr = GetOrAddComponent<SpriteRenderer>(playerObj);
            playerSr.sprite = squareSprite;
            playerSr.color = new Color(0.22f, 0.55f, 0.95f, 1f); // Blue
            playerSr.sortingOrder = 1;

            var playerCollider = GetOrAddComponent<BoxCollider2D>(playerObj);
            playerCollider.size = Vector2.one;

            var playerEntity = GetOrAddComponent<PlayerCombatEntity>(playerObj);
            var playerAnimator = GetOrAddComponent<EntityVisualAnimator>(playerObj);
            var playerReceiver = GetOrAddComponent<CombatTargetReceiver>(playerObj);

            SetupPlayerOverheadUI(playerObj, playerEntity, squareSprite);

            // 3. Boss Square
            Transform bossTrans = arenaRoot.transform.Find("Boss_Square");
            GameObject bossObj;
            if (bossTrans == null)
            {
                bossObj = new GameObject("Boss_Square");
                bossObj.transform.SetParent(arenaRoot.transform, false);
            }
            else
            {
                bossObj = bossTrans.gameObject;
            }

            bossObj.transform.position = new Vector3(4.5f, 1.0f, 0f);
            bossObj.transform.localScale = new Vector3(2.2f, 2.2f, 1f);

            var bossSr = GetOrAddComponent<SpriteRenderer>(bossObj);
            bossSr.sprite = squareSprite;
            bossSr.color = new Color(0.92f, 0.26f, 0.26f, 1f); // Crimson Red
            bossSr.sortingOrder = 1;

            var bossCollider = GetOrAddComponent<BoxCollider2D>(bossObj);
            bossCollider.size = Vector2.one;

            var bossEntity = GetOrAddComponent<BossCombatEntity>(bossObj);
            var bossAnimator = GetOrAddComponent<EntityVisualAnimator>(bossObj);
            var bossReceiver = GetOrAddComponent<CombatTargetReceiver>(bossObj);

            SetupBossOverheadUI(bossObj, bossEntity, squareSprite);

            // 4. Wire PlayerDeckController with PlayerCombatEntity
            var deckController = Object.FindFirstObjectByType<PlayerDeckController>();
            if (deckController != null)
            {
                deckController.SetCombatEntity(playerEntity);
            }

            // 5. Setup InvalidTargetBanner in CombatCanvas
            var canvasObj = GameObject.Find("CombatCanvas");
            if (canvasObj != null)
            {
                SetupInvalidTargetBanner(canvasObj, squareSprite);
            }

            Debug.Log("<color=green>[CombatArenaBootstrapper] Combat Arena successfully initialized: Player Square, Boss Square, World-Space UIs, and InvalidTargetBanner ready.</color>");
        }

        private static void SetupPlayerOverheadUI(GameObject playerObj, PlayerCombatEntity playerEntity, Sprite squareSprite)
        {
            Transform uiTrans = playerObj.transform.Find("Player_Overhead_UI");
            GameObject uiObj = (uiTrans != null) ? uiTrans.gameObject : new GameObject("Player_Overhead_UI");
            uiObj.transform.SetParent(playerObj.transform, false);
            uiObj.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            uiObj.transform.localScale = Vector3.one * 0.012f;

            var canvas = GetOrAddComponent<Canvas>(uiObj);
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = uiObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(180, 50);

            var healthBarComp = GetOrAddComponent<EntityWorldHealthBarUI>(uiObj);

            // Background
            var bgObj = GetOrCreateChild(uiObj, "HP_Background");
            var bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.sizeDelta = new Vector2(160, 20);
            bgRt.anchoredPosition = Vector2.zero;
            var bgImg = GetOrAddComponent<Image>(bgObj);
            bgImg.sprite = squareSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.1f, 0.1f, 0.15f, 0.85f);

            // Fill
            var fillObj = GetOrCreateChild(bgObj, "HP_Fill");
            var fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.sizeDelta = Vector2.zero;
            fillRt.anchoredPosition = Vector2.zero;
            var fillImg = GetOrAddComponent<Image>(fillObj);
            fillImg.sprite = squareSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.color = new Color(0.25f, 0.85f, 0.4f, 1f);

            // HP Text
            var textObj = GetOrCreateChild(bgObj, "HP_Text");
            var textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;
            var tmp = GetOrAddComponent<TextMeshProUGUI>(textObj);
            tmp.fontSize = 13;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.text = $"{playerEntity.CurrentHp} / {playerEntity.MaxHp}";

            // Name Label
            var nameObj = GetOrCreateChild(uiObj, "Name_Text");
            var nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.sizeDelta = new Vector2(160, 20);
            nameRt.anchoredPosition = new Vector2(0, 18);
            var nameTmp = GetOrAddComponent<TextMeshProUGUI>(nameObj);
            nameTmp.fontSize = 14;
            nameTmp.fontStyle = FontStyles.Bold;
            nameTmp.alignment = TextAlignmentOptions.Center;
            nameTmp.color = new Color(0.6f, 0.85f, 1f, 1f);
            nameTmp.text = "PLAYER";

#if UNITY_EDITOR
            var so = new SerializedObject(healthBarComp);
            so.FindProperty("combatEntity").objectReferenceValue = playerEntity;
            so.FindProperty("healthFillImage").objectReferenceValue = fillImg;
            so.FindProperty("healthText").objectReferenceValue = tmp;
            so.FindProperty("nameText").objectReferenceValue = nameTmp;
            so.ApplyModifiedProperties();
#endif
        }

        private static void SetupBossOverheadUI(GameObject bossObj, BossCombatEntity bossEntity, Sprite squareSprite)
        {
            Transform uiTrans = bossObj.transform.Find("Boss_Overhead_UI");
            GameObject uiObj = (uiTrans != null) ? uiTrans.gameObject : new GameObject("Boss_Overhead_UI");
            uiObj.transform.SetParent(bossObj.transform, false);
            uiObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            uiObj.transform.localScale = Vector3.one * 0.012f;

            var canvas = GetOrAddComponent<Canvas>(uiObj);
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = uiObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(240, 95);

            var bossUiComp = GetOrAddComponent<BossWorldUIController>(uiObj);

            // Name
            var nameObj = GetOrCreateChild(uiObj, "Boss_Name");
            var nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.sizeDelta = new Vector2(220, 22);
            nameRt.anchoredPosition = new Vector2(0, 36);
            var nameTmp = GetOrAddComponent<TextMeshProUGUI>(nameObj);
            nameTmp.fontSize = 16;
            nameTmp.fontStyle = FontStyles.Bold;
            nameTmp.alignment = TextAlignmentOptions.Center;
            nameTmp.color = new Color(1f, 0.4f, 0.4f, 1f);
            nameTmp.text = "CORRUPTED OVERLORD";

            // HP Bar
            var hpBgObj = GetOrCreateChild(uiObj, "Boss_HP_Background");
            var hpBgRt = hpBgObj.GetComponent<RectTransform>();
            hpBgRt.sizeDelta = new Vector2(220, 20);
            hpBgRt.anchoredPosition = new Vector2(0, 12);
            var hpBgImg = GetOrAddComponent<Image>(hpBgObj);
            hpBgImg.sprite = squareSprite;
            hpBgImg.color = new Color(0.15f, 0.08f, 0.08f, 0.9f);

            var hpFillObj = GetOrCreateChild(hpBgObj, "HP_Fill");
            var hpFillRt = hpFillObj.GetComponent<RectTransform>();
            hpFillRt.anchorMin = Vector2.zero;
            hpFillRt.anchorMax = Vector2.one;
            hpFillRt.sizeDelta = Vector2.zero;
            var hpFillImg = GetOrAddComponent<Image>(hpFillObj);
            hpFillImg.sprite = squareSprite;
            hpFillImg.type = Image.Type.Filled;
            hpFillImg.fillMethod = Image.FillMethod.Horizontal;
            hpFillImg.color = new Color(0.95f, 0.25f, 0.25f, 1f);

            var hpTextObj = GetOrCreateChild(hpBgObj, "HP_Text");
            var hpTextRt = hpTextObj.GetComponent<RectTransform>();
            hpTextRt.anchorMin = Vector2.zero;
            hpTextRt.anchorMax = Vector2.one;
            hpTextRt.sizeDelta = Vector2.zero;
            var hpTmp = GetOrAddComponent<TextMeshProUGUI>(hpTextObj);
            hpTmp.fontSize = 13;
            hpTmp.alignment = TextAlignmentOptions.Center;
            hpTmp.color = Color.white;
            hpTmp.text = $"{bossEntity.CurrentHp} / {bossEntity.MaxHp}";

            // Break Bar
            var breakBgObj = GetOrCreateChild(uiObj, "Boss_Break_Background");
            var breakBgRt = breakBgObj.GetComponent<RectTransform>();
            breakBgRt.sizeDelta = new Vector2(220, 14);
            breakBgRt.anchoredPosition = new Vector2(0, -8);
            var breakBgImg = GetOrAddComponent<Image>(breakBgObj);
            breakBgImg.sprite = squareSprite;
            breakBgImg.color = new Color(0.12f, 0.12f, 0.08f, 0.9f);

            var breakFillObj = GetOrCreateChild(breakBgObj, "Break_Fill");
            var breakFillRt = breakFillObj.GetComponent<RectTransform>();
            breakFillRt.anchorMin = Vector2.zero;
            breakFillRt.anchorMax = Vector2.one;
            breakFillRt.sizeDelta = Vector2.zero;
            var breakFillImg = GetOrAddComponent<Image>(breakFillObj);
            breakFillImg.sprite = squareSprite;
            breakFillImg.type = Image.Type.Filled;
            breakFillImg.fillMethod = Image.FillMethod.Horizontal;
            breakFillImg.color = new Color(0.95f, 0.75f, 0.15f, 1f);

            var breakTextObj = GetOrCreateChild(breakBgObj, "Break_Text");
            var breakTextRt = breakTextObj.GetComponent<RectTransform>();
            breakTextRt.anchorMin = Vector2.zero;
            breakTextRt.anchorMax = Vector2.one;
            breakTextRt.sizeDelta = Vector2.zero;
            var breakTmp = GetOrAddComponent<TextMeshProUGUI>(breakTextObj);
            breakTmp.fontSize = 10;
            breakTmp.fontStyle = FontStyles.Bold;
            breakTmp.alignment = TextAlignmentOptions.Center;
            breakTmp.color = Color.white;
            breakTmp.text = $"BREAK: {Mathf.CeilToInt(bossEntity.CurrentBreakGauge)} / {Mathf.CeilToInt(bossEntity.MaxBreakGauge)}";

            // Attack Timer Bar
            var atkBgObj = GetOrCreateChild(uiObj, "Boss_Atk_Background");
            var atkBgRt = atkBgObj.GetComponent<RectTransform>();
            atkBgRt.sizeDelta = new Vector2(220, 12);
            atkBgRt.anchoredPosition = new Vector2(0, -24);
            var atkBgImg = GetOrAddComponent<Image>(atkBgObj);
            atkBgImg.sprite = squareSprite;
            atkBgImg.color = new Color(0.08f, 0.1f, 0.15f, 0.85f);

            var atkFillObj = GetOrCreateChild(atkBgObj, "Atk_Fill");
            var atkFillRt = atkFillObj.GetComponent<RectTransform>();
            atkFillRt.anchorMin = Vector2.zero;
            atkFillRt.anchorMax = Vector2.one;
            atkFillRt.sizeDelta = Vector2.zero;
            var atkFillImg = GetOrAddComponent<Image>(atkFillObj);
            atkFillImg.sprite = squareSprite;
            atkFillImg.type = Image.Type.Filled;
            atkFillImg.fillMethod = Image.FillMethod.Horizontal;
            atkFillImg.color = new Color(0.3f, 0.8f, 1f, 1f);

            var atkTextObj = GetOrCreateChild(atkBgObj, "Atk_Text");
            var atkTextRt = atkTextObj.GetComponent<RectTransform>();
            atkTextRt.anchorMin = Vector2.zero;
            atkTextRt.anchorMax = Vector2.one;
            atkTextRt.sizeDelta = Vector2.zero;
            var atkTmp = GetOrAddComponent<TextMeshProUGUI>(atkTextObj);
            atkTmp.fontSize = 9;
            atkTmp.alignment = TextAlignmentOptions.Center;
            atkTmp.color = Color.white;
            atkTmp.text = $"Attack in: {bossEntity.AttackInterval:F1}s";

#if UNITY_EDITOR
            var so = new SerializedObject(bossUiComp);
            so.FindProperty("bossEntity").objectReferenceValue = bossEntity;
            so.FindProperty("hpFillImage").objectReferenceValue = hpFillImg;
            so.FindProperty("hpText").objectReferenceValue = hpTmp;
            so.FindProperty("nameText").objectReferenceValue = nameTmp;
            so.FindProperty("breakFillImage").objectReferenceValue = breakFillImg;
            so.FindProperty("breakText").objectReferenceValue = breakTmp;
            so.FindProperty("attackFillImage").objectReferenceValue = atkFillImg;
            so.FindProperty("attackTimerText").objectReferenceValue = atkTmp;
            so.ApplyModifiedProperties();
#endif
        }

        private static void SetupInvalidTargetBanner(GameObject canvasObj, Sprite squareSprite)
        {
            Transform bannerTrans = canvasObj.transform.Find("InvalidTargetBanner");
            GameObject bannerObj = (bannerTrans != null) ? bannerTrans.gameObject : new GameObject("InvalidTargetBanner");
            bannerObj.transform.SetParent(canvasObj.transform, false);

            var bannerRt = GetOrAddComponent<RectTransform>(bannerObj);
            bannerRt.anchorMin = new Vector2(0.5f, 1f);
            bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.sizeDelta = new Vector2(560, 52);
            bannerRt.anchoredPosition = new Vector2(0f, 80f);

            var bgImg = GetOrAddComponent<Image>(bannerObj);
            bgImg.sprite = squareSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.12f, 0.12f, 0.18f, 0.96f);

            var cg = GetOrAddComponent<CanvasGroup>(bannerObj);
            cg.alpha = 0f;
            cg.blocksRaycasts = false;

            var bannerComp = GetOrAddComponent<InvalidTargetBannerUI>(bannerObj);

            // Message text
            var msgObj = GetOrCreateChild(bannerObj, "Message_Text");
            var msgRt = msgObj.GetComponent<RectTransform>();
            msgRt.anchorMin = Vector2.zero;
            msgRt.anchorMax = Vector2.one;
            msgRt.sizeDelta = new Vector2(-20, 0);
            msgRt.anchoredPosition = Vector2.zero;
            var tmp = GetOrAddComponent<TextMeshProUGUI>(msgObj);
            tmp.fontSize = 20;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.text = "<color=#FF5555>[!] INVALID TARGET:</color> Cannot attack an ally!";

#if UNITY_EDITOR
            var so = new SerializedObject(bannerComp);
            so.FindProperty("messageText").objectReferenceValue = tmp;
            so.FindProperty("bannerBackground").objectReferenceValue = bgImg;
            so.FindProperty("showYPosition").floatValue = -60f;
            so.FindProperty("hiddenYPosition").floatValue = 80f;
            so.ApplyModifiedProperties();
#endif
        }

        private static Sprite GetSquareSprite()
        {
#if UNITY_EDITOR
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (sprite != null) return sprite;
#endif
            var tex = Texture2D.whiteTexture;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static GameObject GetOrCreateChild(GameObject parent, string name)
        {
            var childTrans = parent.transform.Find(name);
            if (childTrans != null) return childTrans.gameObject;

            var newChild = new GameObject(name);
            newChild.transform.SetParent(parent.transform, false);
            newChild.AddComponent<RectTransform>();
            return newChild;
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            var comp = go.GetComponent<T>();
            if (comp == null) comp = go.AddComponent<T>();
            return comp;
        }

#if UNITY_EDITOR
        [MenuItem("Tools/Card Game/Create Player and Boss in Scene")]
        public static void MenuSetup()
        {
            EnsureArenaSetup();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("<color=green>[CombatArena] Saved Player and Boss squares into the scene.</color>");
        }
    }

    [InitializeOnLoad]
    public static class CombatArenaEditorAutoSetup
    {
        static CombatArenaEditorAutoSetup()
        {
            EditorApplication.delayCall += EnsureSceneContainsArena;
        }

        private static void EnsureSceneContainsArena()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.isLoaded) return;

            // Only run if this scene has CombatCanvas or is SampleScene
            if (GameObject.Find("CombatCanvas") != null || activeScene.name == "SampleScene")
            {
                var existingArena = GameObject.Find("World_Arena");
                if (existingArena == null)
                {
                    CombatArenaBootstrapper.EnsureArenaSetup();
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    EditorSceneManager.SaveOpenScenes();
                    Debug.Log("<color=green>[CombatArenaEditorAutoSetup] Automatically created Player and Boss in the scene hierarchy and saved to disk!</color>");
                }
            }
        }
#endif
    }
}
