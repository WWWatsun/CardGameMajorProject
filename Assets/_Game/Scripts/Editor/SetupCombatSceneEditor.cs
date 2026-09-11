using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Presentation.UI;
using Game.Presentation.Visuals;

namespace Game.Editor
{
    public static class SetupCombatSceneEditor
    {
        [MenuItem("Tools/Card Game/Setup Player and Boss Arena")]
        public static void SetupArena()
        {
            // 1. Get default white square sprite
            Sprite squareSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            if (squareSprite == null)
            {
                squareSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            }

            // Fallback: create procedural 1x1 white sprite texture if needed
            if (squareSprite == null)
            {
                var tex = Texture2D.whiteTexture;
                squareSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }

            // 2. Find or create World_Arena root
            GameObject arenaRoot = GameObject.Find("World_Arena");
            if (arenaRoot == null)
            {
                arenaRoot = new GameObject("World_Arena");
                Undo.RegisterCreatedObjectUndo(arenaRoot, "Create World_Arena");
            }

            // 3. Create or Update Player_Square
            Transform playerTrans = arenaRoot.transform.Find("Player_Square");
            GameObject playerObj;
            if (playerTrans == null)
            {
                playerObj = new GameObject("Player_Square");
                playerObj.transform.SetParent(arenaRoot.transform);
                Undo.RegisterCreatedObjectUndo(playerObj, "Create Player_Square");
            }
            else
            {
                playerObj = playerTrans.gameObject;
            }

            playerObj.transform.position = new Vector3(-4.5f, 0.8f, 0f);
            playerObj.transform.localScale = new Vector3(1.6f, 1.6f, 1f);

            var playerSr = GetOrAdd<SpriteRenderer>(playerObj);
            playerSr.sprite = squareSprite;
            playerSr.color = new Color(0.22f, 0.55f, 0.95f, 1f); // Vibrant Blue
            playerSr.sortingOrder = 1;

            var playerCollider = GetOrAdd<BoxCollider2D>(playerObj);
            playerCollider.size = Vector2.one;

            var playerEntity = GetOrAdd<PlayerCombatEntity>(playerObj);
            var playerAnimator = GetOrAdd<EntityVisualAnimator>(playerObj);
            var playerTargetReceiver = GetOrAdd<CombatTargetReceiver>(playerObj);

            // Setup Player Overhead UI (World Space Canvas)
            Transform playerUiTrans = playerObj.transform.Find("Player_Overhead_UI");
            GameObject playerUiObj;
            if (playerUiTrans == null)
            {
                playerUiObj = new GameObject("Player_Overhead_UI");
                playerUiObj.transform.SetParent(playerObj.transform, false);
            }
            else
            {
                playerUiObj = playerUiTrans.gameObject;
            }

            playerUiObj.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            playerUiObj.transform.localScale = Vector3.one * 0.012f;

            var playerCanvas = GetOrAdd<Canvas>(playerUiObj);
            playerCanvas.renderMode = RenderMode.WorldSpace;
            var playerRt = playerUiObj.GetComponent<RectTransform>();
            playerRt.sizeDelta = new Vector2(180, 50);

            SetupPlayerHealthBarUI(playerUiObj, playerEntity, squareSprite);

            // 4. Create or Update Boss_Square
            Transform bossTrans = arenaRoot.transform.Find("Boss_Square");
            GameObject bossObj;
            if (bossTrans == null)
            {
                bossObj = new GameObject("Boss_Square");
                bossObj.transform.SetParent(arenaRoot.transform);
                Undo.RegisterCreatedObjectUndo(bossObj, "Create Boss_Square");
            }
            else
            {
                bossObj = bossTrans.gameObject;
            }

            bossObj.transform.position = new Vector3(4.5f, 1.0f, 0f);
            bossObj.transform.localScale = new Vector3(2.2f, 2.2f, 1f);

            var bossSr = GetOrAdd<SpriteRenderer>(bossObj);
            bossSr.sprite = squareSprite;
            bossSr.color = new Color(0.92f, 0.26f, 0.26f, 1f); // Crimson Red
            bossSr.sortingOrder = 1;

            var bossCollider = GetOrAdd<BoxCollider2D>(bossObj);
            bossCollider.size = Vector2.one;

            var bossEntity = GetOrAdd<BossCombatEntity>(bossObj);
            var bossAnimator = GetOrAdd<EntityVisualAnimator>(bossObj);
            var bossTargetReceiver = GetOrAdd<CombatTargetReceiver>(bossObj);

            // Setup Boss Overhead UI (World Space Canvas)
            Transform bossUiTrans = bossObj.transform.Find("Boss_Overhead_UI");
            GameObject bossUiObj;
            if (bossUiTrans == null)
            {
                bossUiObj = new GameObject("Boss_Overhead_UI");
                bossUiObj.transform.SetParent(bossObj.transform, false);
            }
            else
            {
                bossUiObj = bossUiTrans.gameObject;
            }

            bossUiObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            bossUiObj.transform.localScale = Vector3.one * 0.012f;

            var bossCanvas = GetOrAdd<Canvas>(bossUiObj);
            bossCanvas.renderMode = RenderMode.WorldSpace;
            var bossRt = bossUiObj.GetComponent<RectTransform>();
            bossRt.sizeDelta = new Vector2(240, 95);

            SetupBossWorldUI(bossUiObj, bossEntity, squareSprite);

            // 5. Connect PlayerDeckController with PlayerCombatEntity
            var deckController = Object.FindFirstObjectByType<PlayerDeckController>();
            if (deckController != null)
            {
                deckController.SetCombatEntity(playerEntity);
                EditorUtility.SetDirty(deckController);
            }

            // 6. Setup InvalidTargetBanner in CombatCanvas
            var canvasObj = GameObject.Find("CombatCanvas");
            if (canvasObj != null)
            {
                SetupInvalidTargetBanner(canvasObj, squareSprite);
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            Debug.Log("<color=green>[SetupArena] Player Square, Boss Square, Overhead UI bars, and Invalid Target Banner successfully created and configured!</color>");
        }

        private static void SetupPlayerHealthBarUI(GameObject uiRoot, PlayerCombatEntity playerEntity, Sprite squareSprite)
        {
            var healthBarComp = GetOrAdd<EntityWorldHealthBarUI>(uiRoot);

            // Background
            var bgObj = GetOrCreateChild(uiRoot, "HP_Background");
            var bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.sizeDelta = new Vector2(160, 20);
            bgRt.anchoredPosition = new Vector2(0, 0);
            var bgImg = GetOrAdd<Image>(bgObj);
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
            var fillImg = GetOrAdd<Image>(fillObj);
            fillImg.sprite = squareSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.color = new Color(0.25f, 0.85f, 0.4f, 1f); // Green

            // HP Text
            var textObj = GetOrCreateChild(bgObj, "HP_Text");
            var textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;
            var tmp = GetOrAdd<TextMeshProUGUI>(textObj);
            tmp.fontSize = 13;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.text = "100 / 100";

            // Name Label
            var nameObj = GetOrCreateChild(uiRoot, "Name_Text");
            var nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.sizeDelta = new Vector2(160, 20);
            nameRt.anchoredPosition = new Vector2(0, 18);
            var nameTmp = GetOrAdd<TextMeshProUGUI>(nameObj);
            nameTmp.fontSize = 14;
            nameTmp.fontStyle = FontStyles.Bold;
            nameTmp.alignment = TextAlignmentOptions.Center;
            nameTmp.color = new Color(0.6f, 0.85f, 1f, 1f);
            nameTmp.text = "PLAYER";

            // Inject references via reflection or SerializedObject
            var so = new SerializedObject(healthBarComp);
            so.FindProperty("combatEntity").objectReferenceValue = playerEntity;
            so.FindProperty("healthFillImage").objectReferenceValue = fillImg;
            so.FindProperty("healthText").objectReferenceValue = tmp;
            so.FindProperty("nameText").objectReferenceValue = nameTmp;
            so.ApplyModifiedProperties();
        }

        private static void SetupBossWorldUI(GameObject uiRoot, BossCombatEntity bossEntity, Sprite squareSprite)
        {
            var bossUiComp = GetOrAdd<BossWorldUIController>(uiRoot);

            // 1. Boss Name Label
            var nameObj = GetOrCreateChild(uiRoot, "Boss_Name");
            var nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.sizeDelta = new Vector2(220, 22);
            nameRt.anchoredPosition = new Vector2(0, 36);
            var nameTmp = GetOrAdd<TextMeshProUGUI>(nameObj);
            nameTmp.fontSize = 16;
            nameTmp.fontStyle = FontStyles.Bold;
            nameTmp.alignment = TextAlignmentOptions.Center;
            nameTmp.color = new Color(1f, 0.4f, 0.4f, 1f);
            nameTmp.text = "CORRUPTED OVERLORD";

            // 2. Boss HP Bar
            var hpBgObj = GetOrCreateChild(uiRoot, "Boss_HP_Background");
            var hpBgRt = hpBgObj.GetComponent<RectTransform>();
            hpBgRt.sizeDelta = new Vector2(220, 20);
            hpBgRt.anchoredPosition = new Vector2(0, 12);
            var hpBgImg = GetOrAdd<Image>(hpBgObj);
            hpBgImg.sprite = squareSprite;
            hpBgImg.color = new Color(0.15f, 0.08f, 0.08f, 0.9f);

            var hpFillObj = GetOrCreateChild(hpBgObj, "HP_Fill");
            var hpFillRt = hpFillObj.GetComponent<RectTransform>();
            hpFillRt.anchorMin = Vector2.zero;
            hpFillRt.anchorMax = Vector2.one;
            hpFillRt.sizeDelta = Vector2.zero;
            var hpFillImg = GetOrAdd<Image>(hpFillObj);
            hpFillImg.sprite = squareSprite;
            hpFillImg.type = Image.Type.Filled;
            hpFillImg.fillMethod = Image.FillMethod.Horizontal;
            hpFillImg.color = new Color(0.95f, 0.25f, 0.25f, 1f); // Red

            var hpTextObj = GetOrCreateChild(hpBgObj, "HP_Text");
            var hpTextRt = hpTextObj.GetComponent<RectTransform>();
            hpTextRt.anchorMin = Vector2.zero;
            hpTextRt.anchorMax = Vector2.one;
            hpTextRt.sizeDelta = Vector2.zero;
            var hpTmp = GetOrAdd<TextMeshProUGUI>(hpTextObj);
            hpTmp.fontSize = 13;
            hpTmp.alignment = TextAlignmentOptions.Center;
            hpTmp.color = Color.white;
            hpTmp.text = "500 / 500";

            // 3. Break Gauge Bar
            var breakBgObj = GetOrCreateChild(uiRoot, "Boss_Break_Background");
            var breakBgRt = breakBgObj.GetComponent<RectTransform>();
            breakBgRt.sizeDelta = new Vector2(220, 14);
            breakBgRt.anchoredPosition = new Vector2(0, -8);
            var breakBgImg = GetOrAdd<Image>(breakBgObj);
            breakBgImg.sprite = squareSprite;
            breakBgImg.color = new Color(0.12f, 0.12f, 0.08f, 0.9f);

            var breakFillObj = GetOrCreateChild(breakBgObj, "Break_Fill");
            var breakFillRt = breakFillObj.GetComponent<RectTransform>();
            breakFillRt.anchorMin = Vector2.zero;
            breakFillRt.anchorMax = Vector2.one;
            breakFillRt.sizeDelta = Vector2.zero;
            var breakFillImg = GetOrAdd<Image>(breakFillObj);
            breakFillImg.sprite = squareSprite;
            breakFillImg.type = Image.Type.Filled;
            breakFillImg.fillMethod = Image.FillMethod.Horizontal;
            breakFillImg.color = new Color(0.95f, 0.75f, 0.15f, 1f); // Gold

            var breakTextObj = GetOrCreateChild(breakBgObj, "Break_Text");
            var breakTextRt = breakTextObj.GetComponent<RectTransform>();
            breakTextRt.anchorMin = Vector2.zero;
            breakTextRt.anchorMax = Vector2.one;
            breakTextRt.sizeDelta = Vector2.zero;
            var breakTmp = GetOrAdd<TextMeshProUGUI>(breakTextObj);
            breakTmp.fontSize = 10;
            breakTmp.fontStyle = FontStyles.Bold;
            breakTmp.alignment = TextAlignmentOptions.Center;
            breakTmp.color = Color.white;
            breakTmp.text = "BREAK: 100 / 100";

            // 4. Attack Timer Bar
            var atkBgObj = GetOrCreateChild(uiRoot, "Boss_Atk_Background");
            var atkBgRt = atkBgObj.GetComponent<RectTransform>();
            atkBgRt.sizeDelta = new Vector2(220, 12);
            atkBgRt.anchoredPosition = new Vector2(0, -24);
            var atkBgImg = GetOrAdd<Image>(atkBgObj);
            atkBgImg.sprite = squareSprite;
            atkBgImg.color = new Color(0.08f, 0.1f, 0.15f, 0.85f);

            var atkFillObj = GetOrCreateChild(atkBgObj, "Atk_Fill");
            var atkFillRt = atkFillObj.GetComponent<RectTransform>();
            atkFillRt.anchorMin = Vector2.zero;
            atkFillRt.anchorMax = Vector2.one;
            atkFillRt.sizeDelta = Vector2.zero;
            var atkFillImg = GetOrAdd<Image>(atkFillObj);
            atkFillImg.sprite = squareSprite;
            atkFillImg.type = Image.Type.Filled;
            atkFillImg.fillMethod = Image.FillMethod.Horizontal;
            atkFillImg.color = new Color(0.3f, 0.8f, 1f, 1f); // Cyan

            var atkTextObj = GetOrCreateChild(atkBgObj, "Atk_Text");
            var atkTextRt = atkTextObj.GetComponent<RectTransform>();
            atkTextRt.anchorMin = Vector2.zero;
            atkTextRt.anchorMax = Vector2.one;
            atkTextRt.sizeDelta = Vector2.zero;
            var atkTmp = GetOrAdd<TextMeshProUGUI>(atkTextObj);
            atkTmp.fontSize = 9;
            atkTmp.alignment = TextAlignmentOptions.Center;
            atkTmp.color = Color.white;
            atkTmp.text = "Attack in: 4.0s";

            // Inject references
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
        }

        private static void SetupInvalidTargetBanner(GameObject canvasObj, Sprite squareSprite)
        {
            var bannerObj = GetOrCreateChild(canvasObj, "InvalidTargetBanner");
            var bannerRt = bannerObj.GetComponent<RectTransform>();
            bannerRt.anchorMin = new Vector2(0.5f, 1f);
            bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.sizeDelta = new Vector2(560, 52);
            bannerRt.anchoredPosition = new Vector2(0f, 80f);

            var bgImg = GetOrAdd<Image>(bannerObj);
            bgImg.sprite = squareSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.12f, 0.12f, 0.18f, 0.96f);

            var cg = GetOrAdd<CanvasGroup>(bannerObj);
            cg.alpha = 0f;
            cg.blocksRaycasts = false;

            var bannerComp = GetOrAdd<InvalidTargetBannerUI>(bannerObj);

            // Message text
            var msgObj = GetOrCreateChild(bannerObj, "Message_Text");
            var msgRt = msgObj.GetComponent<RectTransform>();
            msgRt.anchorMin = Vector2.zero;
            msgRt.anchorMax = Vector2.one;
            msgRt.sizeDelta = new Vector2(-20, 0);
            msgRt.anchoredPosition = Vector2.zero;
            var tmp = GetOrAdd<TextMeshProUGUI>(msgObj);
            tmp.fontSize = 20;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.text = "<color=#FF5555>[!] INVALID TARGET:</color> Cannot attack an ally!";

            var so = new SerializedObject(bannerComp);
            so.FindProperty("messageText").objectReferenceValue = tmp;
            so.FindProperty("bannerBackground").objectReferenceValue = bgImg;
            so.FindProperty("showYPosition").floatValue = -60f;
            so.FindProperty("hiddenYPosition").floatValue = 80f;
            so.ApplyModifiedProperties();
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

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var comp = go.GetComponent<T>();
            if (comp == null) comp = go.AddComponent<T>();
            return comp;
        }
    }
}
