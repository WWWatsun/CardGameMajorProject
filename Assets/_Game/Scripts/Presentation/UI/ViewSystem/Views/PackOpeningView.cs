using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Presentation.UI;

namespace Game.Presentation.UI.ViewSystem.Views
{
    public class PackOpeningPayload
    {
        public bool IsShop = false;
        public string Title = "PHẦN THƯỞNG CHIẾN THẮNG";
        public PackDataSO PackData = null;
    }

    /// <summary>
    /// UI View implementation of Booster Pack Opening.
    /// Operates as a full-screen view inside the UIViewManager system.
    /// When pack is opened, 5 cards are rolled and permanently added to the local PlayerRunInventory.
    /// </summary>
    public class PackOpeningView : UIView
    {
        public static PackOpeningView Instance { get; private set; }

        [Header("Data References")]
        [SerializeField] private CardDatabaseSO cardDatabase;
        [SerializeField] private PackDataSO defaultPackData;

        [Header("UI References (Optional - procedural fallback if unassigned)")]
        [SerializeField] private Canvas canvasRoot;
        [SerializeField] private PackBoosterVisualUI boosterVisual;
        [SerializeField] private RectTransform cardsContainer;
        [SerializeField] private PackOpeningCardUI[] cardSlots = new PackOpeningCardUI[5];
        [SerializeField] private TextMeshProUGUI headerTitleText;
        [SerializeField] private TextMeshProUGUI headerSubText;
        [SerializeField] private TextMeshProUGUI statusPromptText;
        [SerializeField] private Button openPackButton;
        [SerializeField] private Button revealAllButton;
        [SerializeField] private Button editDeckButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button openAgainButton;
        [SerializeField] private Button headerMapButton;
        [SerializeField] private Button headerDeckButton;

        [Header("Inspector Modal")]
        [SerializeField] private GameObject inspectorModal;
        [SerializeField] private CardDisplayUI inspectorCardDisplay;
        [SerializeField] private Button inspectorCloseButton;

        private PackDataSO _activePackData;
        private bool _isShopMode = false;
        private List<CardDataSO> _currentRolledCards = new List<CardDataSO>();
        private PackOpeningSessionResult _currentSession = null;
        private int _revealedCount = 0;
        private bool _isOpeningInProgress = false;
        private bool _hasAddedToInventory = false;
        private bool _isTransitioningToDeckBuilder = false;

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(ViewId))
            {
                var idField = typeof(UIView).GetField("viewId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                idField?.SetValue(this, "PackOpeningView");
            }
            base.Awake();
            if (Instance == null) Instance = this;

            EnsureViewSetup();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) Instance = null;
            UnbindEvents();
        }

        protected override void OnBeforeShow(object payload)
        {
            base.OnBeforeShow(payload);

            var rt = GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
                rt.localScale = Vector3.one;
            }

            var cg = GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
                cg.interactable = true;
            }

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            _isTransitioningToDeckBuilder = false;
            Game.Networking.Connection.NetworkActionDispatcher.Instance?.SubmitDeckEditingStatus(true);

            _isShopMode = false;
            string customTitle = "PHẦN THƯỞNG CHIẾN THẮNG: MỞ GÓI BÀI";

            if (payload is PackOpeningPayload packPayload)
            {
                _isShopMode = packPayload.IsShop;
                if (!string.IsNullOrEmpty(packPayload.Title)) customTitle = packPayload.Title;
                if (packPayload.PackData != null) _activePackData = packPayload.PackData;
            }

            if (headerTitleText != null)
            {
                headerTitleText.text = customTitle;
            }

            if (headerSubText != null)
            {
                headerSubText.text = _isShopMode
                    ? "CỬA HÀNG THẺ BÀI  •  5 LÁ BÀI MỖI GÓI  •  CÁC LÁ BÀI SẼ ĐƯỢC THÊM VÀO KHO ĐỒ RIÊNG CỦA BẠN"
                    : "5 LÁ BÀI MỖI GÓI  •  CÁC LÁ BÀI SẼ ĐƯỢC THÊM VÀO KHO ĐỒ RIÊNG CỦA BẠN";
            }

            EnsureDataLoaded();
            ResetToReadyState();
        }

        private void EnsureDataLoaded()
        {
            if (PlayerRunInventory.Instance != null)
            {
                PlayerRunInventory.Instance.EnsureInitializedWithStartingDeck();
            }

            if (cardDatabase == null)
            {
                cardDatabase = SelectedDeckHolder.GetDatabase();
            }
            if (cardDatabase != null)
            {
                cardDatabase.Initialize();
            }

            if (_activePackData == null && defaultPackData == null)
            {
#if UNITY_EDITOR
                defaultPackData = UnityEditor.AssetDatabase.LoadAssetAtPath<PackDataSO>("Assets/_Game/ScriptableObjects/Packs/Pack_Standard.asset");
#endif
                if (defaultPackData == null)
                {
                    defaultPackData = ScriptableObject.CreateInstance<PackDataSO>();
                    var pnField = typeof(PackDataSO).GetField("packName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (pnField != null) pnField.SetValue(defaultPackData, "Booster Pack");
                }
            }

            if (_activePackData == null)
            {
                _activePackData = defaultPackData;
            }

            if (boosterVisual != null && _activePackData != null)
            {
                boosterVisual.SetPackInfo(_activePackData.PackName, _activePackData.PackAccentColor);
            }
        }

        private void ResetToReadyState()
        {
            _revealedCount = 0;
            _currentRolledCards.Clear();
            _currentSession = null;
            _isOpeningInProgress = false;
            _hasAddedToInventory = false;

            CloseInspector();

            if (cardsContainer != null) cardsContainer.gameObject.SetActive(false);
            if (boosterVisual != null)
            {
                boosterVisual.gameObject.SetActive(true);
                boosterVisual.PlayIdle();
            }

            if (openPackButton != null) openPackButton.gameObject.SetActive(true);
            if (revealAllButton != null) revealAllButton.gameObject.SetActive(false);
            if (editDeckButton != null) editDeckButton.gameObject.SetActive(false);
            if (continueButton != null) continueButton.gameObject.SetActive(false);
            if (headerMapButton != null) headerMapButton.gameObject.SetActive(false);
            if (headerDeckButton != null) headerDeckButton.gameObject.SetActive(false);
            if (openAgainButton != null) openAgainButton.gameObject.SetActive(false);

            if (statusPromptText != null)
            {
                statusPromptText.text = "NHẤN VÀO GÓI BÀI ĐỂ XÉ GÓI!";
            }
        }

        public void HandleBoosterClicked()
        {
            if (_isOpeningInProgress) return;
            OpenPack();
        }

        public void OpenPack()
        {
            if (_isOpeningInProgress) return;
            _isOpeningInProgress = true;

            if (openPackButton != null) openPackButton.gameObject.SetActive(false);

            EnsureDataLoaded();

            // Resolve leader for tailoring pack drops
            LeaderCardSO activeLeader = SelectedDeckHolder.SelectedLeader;
            if (activeLeader == null)
            {
                var combatDeckCtrl = FindFirstObjectByType<Game.Gameplay.Combat.PlayerDeckController>();
                if (combatDeckCtrl != null)
                {
                    if (combatDeckCtrl.PlayerDeckData != null) activeLeader = combatDeckCtrl.PlayerDeckData.LeaderCard;
                    if (activeLeader == null) activeLeader = combatDeckCtrl.LeaderCard;
                }
            }
            if (activeLeader == null)
            {
                int leaderIdx = PlayerPrefs.GetInt("Lobby_SelectedLeaderIndex", 0);
                string savedLeaderId = PlayerPrefs.GetString("PlayerSelectedDeck_LeaderId", string.Empty);
                PlayerDeckDataSO chosenDeck = null;
                if (!string.IsNullOrEmpty(savedLeaderId))
                {
                    chosenDeck = SelectedDeckHolder.GetPrebuiltDeckForLeaderId(savedLeaderId);
                }
                if (chosenDeck == null)
                {
                    chosenDeck = SelectedDeckHolder.GetPrebuiltDeck(leaderIdx);
                }
                if (chosenDeck != null)
                {
                    activeLeader = chosenDeck.LeaderCard;
                }
            }

            if (_activePackData != null && cardDatabase != null)
            {
                _currentRolledCards = _activePackData.OpenPack(cardDatabase, activeLeader);
            }

            if (_currentRolledCards == null || _currentRolledCards.Count == 0)
            {
                // Fallback: pick 5 random cards from database matching activeLeader if possible
                _currentRolledCards = new List<CardDataSO>();
                if (cardDatabase != null && cardDatabase.AllCards.Count > 0)
                {
                    var eligiblePool = new List<CardDataSO>();
                    if (activeLeader != null)
                    {
                        foreach (var c in cardDatabase.AllCards)
                        {
                            if (c != null && activeLeader.SupportsElement(c.Element))
                            {
                                eligiblePool.Add(c);
                            }
                        }
                    }
                    if (eligiblePool.Count == 0)
                    {
                        eligiblePool = new List<CardDataSO>(cardDatabase.AllCards);
                    }

                    for (int i = 0; i < 5; i++)
                    {
                        var pick = eligiblePool[UnityEngine.Random.Range(0, eligiblePool.Count)];
                        if (pick != null) _currentRolledCards.Add(pick);
                    }
                }
            }

            if (_currentRolledCards.Count == 0)
            {
                Debug.LogWarning("[PackOpeningView] No cards available to roll!");
                _isOpeningInProgress = false;
                return;
            }

            if (PlayerRunInventory.Instance != null)
            {
                PlayerRunInventory.Instance.EnsureInitializedWithStartingDeck();
                _currentSession = PlayerRunInventory.Instance.CreatePackOpeningSession(_currentRolledCards);
            }

            if (statusPromptText != null)
            {
                statusPromptText.text = "ĐANG XÉ GÓI BÀI...";
            }

            if (boosterVisual != null)
            {
                boosterVisual.AnimateOpen(() => StartCoroutine(DealCardsRoutine()));
            }
            else
            {
                StartCoroutine(DealCardsRoutine());
            }
        }

        private IEnumerator DealCardsRoutine()
        {
            if (cardsContainer != null) cardsContainer.gameObject.SetActive(true);

            Vector3 packOrigin = boosterVisual != null ? boosterVisual.transform.localPosition : Vector3.zero;
            int count = Mathf.Min(cardSlots.Length, _currentRolledCards.Count);

            Vector3[] defaultSlotPositions = new Vector3[]
            {
                new Vector3(-440f, -10f, 0f),
                new Vector3(-220f, 2f, 0f),
                new Vector3(0f, 10f, 0f),
                new Vector3(220f, 2f, 0f),
                new Vector3(440f, -10f, 0f)
            };

            Vector3[] defaultSlotRotations = new Vector3[]
            {
                new Vector3(0f, 0f, 4f),
                new Vector3(0f, 0f, 2f),
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, -2f),
                new Vector3(0f, 0f, -4f)
            };

            for (int i = 0; i < count; i++)
            {
                if (cardSlots[i] != null)
                {
                    cardSlots[i].gameObject.SetActive(true);
                    Vector3 pos = i < defaultSlotPositions.Length ? defaultSlotPositions[i] : new Vector3((i - 2) * 220f, 0, 0);
                    Vector3 rot = i < defaultSlotRotations.Length ? defaultSlotRotations[i] : Vector3.zero;
                    var slotStatus = (_currentSession != null && i < _currentSession.SlotStatuses.Count)
                        ? _currentSession.SlotStatuses[i]
                        : CardPackAcquisitionStatus.None;
                    var copiesGained = (_currentSession != null && i < _currentSession.SlotCopiesGained.Count)
                        ? _currentSession.SlotCopiesGained[i]
                        : 1;

                    cardSlots[i].Setup(_currentRolledCards[i], i, pos, rot, slotStatus, copiesGained);
                    cardSlots[i].AnimateDealIn(packOrigin, delay: i * 0.08f);
                }
            }

            yield return new WaitForSeconds(0.45f + count * 0.08f);

            if (statusPromptText != null)
            {
                statusPromptText.text = "LẬT TỪNG LÁ BÀI ĐỂ KHÁM PHÁ!";
            }

            if (revealAllButton != null) revealAllButton.gameObject.SetActive(true);
        }

        public void RevealAllCards()
        {
            if (revealAllButton != null) revealAllButton.gameObject.SetActive(false);
            StartCoroutine(RevealAllRoutine());
        }

        private IEnumerator RevealAllRoutine()
        {
            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null && !cardSlots[i].IsRevealed)
                {
                    cardSlots[i].FlipCard();
                    yield return new WaitForSeconds(0.12f);
                }
            }
        }

        private void HandleCardFlipped(PackOpeningCardUI card)
        {
            _revealedCount++;
            int total = Mathf.Min(cardSlots.Length, _currentRolledCards.Count);
            if (_revealedCount >= total)
            {
                CompleteOpening();
            }
        }

        private void CompleteOpening()
        {
            // Add all opened cards to the local player's run inventory (guarded against duplicates)
            if (!_hasAddedToInventory)
            {
                _hasAddedToInventory = true;
                if (PlayerRunInventory.Instance != null && _currentRolledCards != null && _currentRolledCards.Count > 0)
                {
                    PlayerRunInventory.Instance.EnsureInitializedWithStartingDeck();
                    if (_currentSession != null)
                    {
                        PlayerRunInventory.Instance.CommitPackOpeningSession(_currentSession, _currentRolledCards);
                    }
                    else
                    {
                        PlayerRunInventory.Instance.AddCards(_currentRolledCards);
                    }
                }
            }

            if (revealAllButton != null) revealAllButton.gameObject.SetActive(false);
            if (editDeckButton != null) editDeckButton.gameObject.SetActive(true);
            if (continueButton != null) continueButton.gameObject.SetActive(true);
            if (headerMapButton != null) headerMapButton.gameObject.SetActive(true);
            if (headerDeckButton != null) headerDeckButton.gameObject.SetActive(true);
            if (openAgainButton != null) openAgainButton.gameObject.SetActive(false);

            if (statusPromptText != null)
            {
                int newCardsCount = 0;
                int moreCopiesCount = 0;
                if (_currentSession != null)
                {
                    foreach (var st in _currentSession.SlotStatuses)
                    {
                        if (st == CardPackAcquisitionStatus.New) newCardsCount++;
                        else if (st == CardPackAcquisitionStatus.MoreCopies) moreCopiesCount++;
                    }
                }

                string summary;
                if (newCardsCount > 0 && moreCopiesCount > 0)
                {
                    summary = $"{newCardsCount} LÁ BÀI MỚI (NEW) & +{moreCopiesCount} BẢN SAO THÊM";
                }
                else if (newCardsCount > 0)
                {
                    summary = $"{newCardsCount} LÁ BÀI MỚI (NEW)";
                }
                else if (moreCopiesCount > 0)
                {
                    summary = $"+{moreCopiesCount} BẢN SAO THÊM";
                }
                else
                {
                    summary = $"{_currentRolledCards?.Count ?? 5} LÁ BÀI";
                }

                statusPromptText.text = $"<color=#55ff88><b>ĐÃ THÊM {summary} VÀO KHO ĐỒ! BẠN CÓ THỂ CHỈNH BỘ BÀI HOẶC TIẾP TỤC.</b></color>";
            }
        }

        protected override void OnBeforeHide()
        {
            base.OnBeforeHide();
            if (!_hasAddedToInventory && _currentRolledCards != null && _currentRolledCards.Count > 0)
            {
                CompleteOpening();
            }
            if (openAgainButton != null) openAgainButton.gameObject.SetActive(false);
            CloseInspector();
            var cg = GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                cg.interactable = false;
            }
            if (!_isTransitioningToDeckBuilder)
            {
                Game.Networking.Connection.NetworkActionDispatcher.Instance?.SubmitDeckEditingStatus(false);
            }
            _isTransitioningToDeckBuilder = false;
        }

        public void HandleEditDeckClicked()
        {
            if (!_hasAddedToInventory && _currentRolledCards != null && _currentRolledCards.Count > 0)
            {
                CompleteOpening();
            }

            Debug.Log("<color=#55ff88>[PackOpeningView] Navigating to DeckBuilderView...</color>");
            CombatViewSystemBootstrapper.Instance?.ResetRewardFlowFlag();
            Game.Core.Map.MapSelectionUI.Instance?.StartBackgroundTimerSessionIfNotActive(30f);
            _isTransitioningToDeckBuilder = true;

            Hide(() =>
            {
                var uiMgr = UIViewManager.Instance != null ? UIViewManager.Instance : FindFirstObjectByType<UIViewManager>();
                if (uiMgr != null)
                {
                    uiMgr.ShowView("DeckBuilderView");
                }
                else
                {
                    UIEventBus.ShowView("DeckBuilderView");
                }
            });
        }

        public void HandleContinueClicked()
        {
            if (!_hasAddedToInventory && _currentRolledCards != null && _currentRolledCards.Count > 0)
            {
                CompleteOpening();
            }

            Debug.Log("<color=#55ff88>[PackOpeningView] Navigating to MapSelectionView...</color>");
            CombatViewSystemBootstrapper.Instance?.ResetRewardFlowFlag();

            Hide(() =>
            {
                var uiMgr = UIViewManager.Instance != null ? UIViewManager.Instance : FindFirstObjectByType<UIViewManager>();
                if (uiMgr != null)
                {
                    uiMgr.ShowView("MapSelectionView");
                }
                else
                {
                    UIEventBus.ShowView("MapSelectionView");
                }
                var mapUi = Game.Core.Map.MapSelectionUI.Instance;
                if (mapUi != null)
                {
                    var netMgr = Game.Networking.Connection.NetworkConnectionManager.Instance;
                    if (netMgr != null && !netMgr.IsHost && mapUi.HasActiveTimerSession)
                    {
                        mapUi.ShowSyncedMapForClient();
                    }
                    else
                    {
                        mapUi.OpenMapWithTimer(30f);
                    }
                }
            });
        }

        private void HandleCardInspected(PackOpeningCardUI card)
        {
            if (card == null || card.CardData == null) return;
            if (inspectorModal != null && inspectorCardDisplay != null)
            {
                inspectorCardDisplay.SetCardData(card.CardData);
                inspectorModal.SetActive(true);
                inspectorCardDisplay.transform.DOKill();
                inspectorCardDisplay.transform.localScale = Vector3.one * 0.7f;
                inspectorCardDisplay.transform.DOScale(Vector3.one, 0.25f).SetEase(Ease.OutBack);
            }
        }

        public void CloseInspector()
        {
            if (inspectorModal != null) inspectorModal.SetActive(false);
        }

        private void EnsureViewSetup()
        {
            if (cardsContainer == null || boosterVisual == null)
            {
                BuildProceduralViewUI();
            }

            EnsureActionButtons();
            BindEvents();
        }

        private void EnsureActionButtons()
        {
            // 1. Bottom action buttons under ButtonContainer
            var btnContainer = transform.Find("BottomActionBar/ButtonContainer");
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

                if (editDeckButton == null)
                {
                    var existing = btnContainer.Find("Btn_EditDeck");
                    if (existing != null)
                    {
                        editDeckButton = existing.GetComponent<Button>();
                    }
                    else
                    {
                        editDeckButton = CreateActionButton(btnContainer, "Btn_EditDeck", "CHỈNH BỘ BÀI (DECK)", new Color(0.88f, 0.58f, 0.18f, 1f), new Vector2(230f, 54f));
                    }
                }

                if (continueButton == null)
                {
                    var existing = btnContainer.Find("Btn_ContinueMap");
                    if (existing != null)
                    {
                        continueButton = existing.GetComponent<Button>();
                    }
                    else
                    {
                        continueButton = CreateActionButton(btnContainer, "Btn_ContinueMap", "TIẾP TỤC (BẢN ĐỒ)", new Color(0.18f, 0.68f, 0.38f, 1f), new Vector2(230f, 54f));
                    }
                }

                // Adjust sibling order so layout is: [ TIẾP TỤC (BẢN ĐỒ) ]  [ OPEN PACK / REVEAL ALL ]  [ CHỈNH BỘ BÀI (DECK) ]
                if (continueButton != null) continueButton.transform.SetAsFirstSibling();
                if (editDeckButton != null) editDeckButton.transform.SetAsLastSibling();
            }

            // 2. Header quick navigation buttons
            var headerBar = transform.Find("HeaderBar");
            if (headerBar != null)
            {
                if (headerMapButton == null)
                {
                    var existing = headerBar.Find("Btn_HeaderMap");
                    if (existing != null)
                    {
                        headerMapButton = existing.GetComponent<Button>();
                    }
                    else
                    {
                        headerMapButton = CreateHeaderButton(headerBar, "Btn_HeaderMap", "◀ BẢN ĐỒ", new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Color(0.18f, 0.68f, 0.38f, 1f));
                    }
                }

                if (headerDeckButton == null)
                {
                    var existing = headerBar.Find("Btn_HeaderDeck");
                    if (existing != null)
                    {
                        headerDeckButton = existing.GetComponent<Button>();
                    }
                    else
                    {
                        headerDeckButton = CreateHeaderButton(headerBar, "Btn_HeaderDeck", "BỘ BÀI (DECK) ▶", new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Color(0.88f, 0.58f, 0.18f, 1f));
                    }
                }
            }

            if (openAgainButton != null) openAgainButton.gameObject.SetActive(false);

            if (!_hasAddedToInventory)
            {
                if (editDeckButton != null) editDeckButton.gameObject.SetActive(false);
                if (continueButton != null) continueButton.gameObject.SetActive(false);
                if (headerMapButton != null) headerMapButton.gameObject.SetActive(false);
                if (headerDeckButton != null) headerDeckButton.gameObject.SetActive(false);
            }
        }

        private Button CreateHeaderButton(Transform parent, string name, string label, Vector2 anchor, Vector2 anchoredPos, Color textColor)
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
            var sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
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

        private Button CreateActionButton(Transform parent, string name, string label, Color bgColor, Vector2 size)
        {
            var btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            var rt = btnObj.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            var img = btnObj.GetComponent<Image>();
            img.color = bgColor;
            var sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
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

        private void BindEvents()
        {
            UnbindEvents();

            if (boosterVisual != null) boosterVisual.OnPackClicked += HandleBoosterClicked;
            if (openPackButton != null) openPackButton.onClick.AddListener(HandleBoosterClicked);
            if (revealAllButton != null) revealAllButton.onClick.AddListener(RevealAllCards);
            if (editDeckButton != null) editDeckButton.onClick.AddListener(HandleEditDeckClicked);
            if (continueButton != null) continueButton.onClick.AddListener(HandleContinueClicked);
            if (headerMapButton != null) headerMapButton.onClick.AddListener(HandleContinueClicked);
            if (headerDeckButton != null) headerDeckButton.onClick.AddListener(HandleEditDeckClicked);
            if (openAgainButton != null) openAgainButton.onClick.AddListener(ResetToReadyState);
            if (inspectorCloseButton != null) inspectorCloseButton.onClick.AddListener(CloseInspector);

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null)
                {
                    cardSlots[i].OnCardFlipped += HandleCardFlipped;
                    cardSlots[i].OnCardInspected += HandleCardInspected;
                }
            }
        }

        private void UnbindEvents()
        {
            if (boosterVisual != null) boosterVisual.OnPackClicked -= HandleBoosterClicked;
            if (openPackButton != null) openPackButton.onClick.RemoveListener(HandleBoosterClicked);
            if (revealAllButton != null) revealAllButton.onClick.RemoveListener(RevealAllCards);
            if (editDeckButton != null) editDeckButton.onClick.RemoveListener(HandleEditDeckClicked);
            if (continueButton != null) continueButton.onClick.RemoveListener(HandleContinueClicked);
            if (headerMapButton != null) headerMapButton.onClick.RemoveListener(HandleContinueClicked);
            if (headerDeckButton != null) headerDeckButton.onClick.RemoveListener(HandleEditDeckClicked);
            if (openAgainButton != null) openAgainButton.onClick.RemoveListener(ResetToReadyState);
            if (inspectorCloseButton != null) inspectorCloseButton.onClick.RemoveListener(CloseInspector);

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null)
                {
                    cardSlots[i].OnCardFlipped -= HandleCardFlipped;
                    cardSlots[i].OnCardInspected -= HandleCardInspected;
                }
            }
        }

        private void BuildProceduralViewUI()
        {
            var rt = GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            var cg = GetComponent<CanvasGroup>();
            if (cg == null) cg = gameObject.AddComponent<CanvasGroup>();

            // Fullscreen dark background
            var bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(transform, false);
            var bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.sizeDelta = Vector2.zero;
            var bgImg = bgObj.GetComponent<Image>();
            bgImg.color = new Color(0.04f, 0.05f, 0.08f, 0.96f);

            // Header Bar
            var headerObj = new GameObject("HeaderBar", typeof(RectTransform));
            headerObj.transform.SetParent(transform, false);
            var headerRt = headerObj.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0.5f, 1f);
            headerRt.anchorMax = new Vector2(0.5f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = new Vector2(0f, -30f);
            headerRt.sizeDelta = new Vector2(1400f, 100f);

            var titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerObj.transform, false);
            var titleRt = titleObj.GetComponent<RectTransform>();
            titleRt.anchoredPosition = new Vector2(0f, -10f);
            titleRt.sizeDelta = new Vector2(1400f, 50f);
            headerTitleText = titleObj.GetComponent<TextMeshProUGUI>();
            headerTitleText.text = "PHẦN THƯỞNG CHIẾN THẮNG: MỞ GÓI BÀI";
            headerTitleText.fontSize = 36;
            headerTitleText.alignment = TextAlignmentOptions.Center;
            headerTitleText.color = new Color(0.96f, 0.82f, 0.38f, 1f);
            headerTitleText.fontStyle = FontStyles.Bold;

            var subObj = new GameObject("SubTitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(headerObj.transform, false);
            var subRt = subObj.GetComponent<RectTransform>();
            subRt.anchoredPosition = new Vector2(0f, -60f);
            subRt.sizeDelta = new Vector2(1400f, 30f);
            headerSubText = subObj.GetComponent<TextMeshProUGUI>();
            headerSubText.text = "5 LÁ BÀI MỖI GÓI  •  CÁC LÁ BÀI SẼ ĐƯỢC THÊM VÀO KHO ĐỒ RIÊNG CỦA BẠN";
            headerSubText.fontSize = 16;
            headerSubText.alignment = TextAlignmentOptions.Center;
            headerSubText.color = new Color(0.6f, 0.72f, 0.85f, 1f);

            // Booster Pack Stage
            var packStageObj = new GameObject("PackStage", typeof(RectTransform), typeof(CanvasGroup), typeof(PackBoosterVisualUI));
            packStageObj.transform.SetParent(transform, false);
            var packStageRt = packStageObj.GetComponent<RectTransform>();
            packStageRt.sizeDelta = new Vector2(250f, 360f);
            packStageRt.anchoredPosition = new Vector2(0f, 25f);
            boosterVisual = packStageObj.GetComponent<PackBoosterVisualUI>();

            var foilObj = new GameObject("PackFoil", typeof(RectTransform), typeof(Image));
            foilObj.transform.SetParent(packStageObj.transform, false);
            var foilRt = foilObj.GetComponent<RectTransform>();
            foilRt.anchorMin = Vector2.zero;
            foilRt.anchorMax = Vector2.one;
            foilRt.sizeDelta = Vector2.zero;
            var foilImg = foilObj.GetComponent<Image>();
            foilImg.color = new Color(0.14f, 0.18f, 0.28f, 1f);

            var borderObj = new GameObject("PackBorder", typeof(RectTransform), typeof(Image));
            borderObj.transform.SetParent(packStageObj.transform, false);
            var borderRt = borderObj.GetComponent<RectTransform>();
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = new Vector2(4, 4);
            borderRt.offsetMax = new Vector2(-4, -4);
            var borderImg = borderObj.GetComponent<Image>();
            borderImg.color = new Color(0.85f, 0.70f, 0.28f, 1f);

            var packTxtObj = new GameObject("PackTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            packTxtObj.transform.SetParent(packStageObj.transform, false);
            var packTxtRt = packTxtObj.GetComponent<RectTransform>();
            packTxtRt.anchoredPosition = new Vector2(0f, -40f);
            packTxtRt.sizeDelta = new Vector2(220f, 40f);
            var packTxt = packTxtObj.GetComponent<TextMeshProUGUI>();
            packTxt.text = "BOOSTER PACK";
            packTxt.fontSize = 20;
            packTxt.alignment = TextAlignmentOptions.Center;
            packTxt.fontStyle = FontStyles.Bold;
            packTxt.color = Color.white;

            var promptTxtObj = new GameObject("PromptText", typeof(RectTransform), typeof(TextMeshProUGUI));
            promptTxtObj.transform.SetParent(packStageObj.transform, false);
            var promptTxtRt = promptTxtObj.GetComponent<RectTransform>();
            promptTxtRt.anchoredPosition = new Vector2(0f, -110f);
            promptTxtRt.sizeDelta = new Vector2(220f, 36f);
            var promptTxt = promptTxtObj.GetComponent<TextMeshProUGUI>();
            promptTxt.text = "CHẠM ĐỂ MỞ";
            promptTxt.fontSize = 18;
            promptTxt.alignment = TextAlignmentOptions.Center;
            promptTxt.fontStyle = FontStyles.Bold;
            promptTxt.color = new Color(0.35f, 1f, 0.6f, 1f);

            // Wire boosterVisual fields via reflection / properties
            var bfFoil = typeof(PackBoosterVisualUI).GetField("packFoilImage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (bfFoil != null) bfFoil.SetValue(boosterVisual, foilImg);
            var bfBorder = typeof(PackBoosterVisualUI).GetField("packBorderImage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (bfBorder != null) bfBorder.SetValue(boosterVisual, borderImg);
            var bfTitle = typeof(PackBoosterVisualUI).GetField("packTitleText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (bfTitle != null) bfTitle.SetValue(boosterVisual, packTxt);
            var bfPrompt = typeof(PackBoosterVisualUI).GetField("promptText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (bfPrompt != null) bfPrompt.SetValue(boosterVisual, promptTxt);

            // Cards Stage Area
            var cardsStageObj = new GameObject("CardsStage", typeof(RectTransform));
            cardsStageObj.transform.SetParent(transform, false);
            cardsContainer = cardsStageObj.GetComponent<RectTransform>();
            cardsContainer.sizeDelta = new Vector2(1200f, 340f);
            cardsContainer.anchoredPosition = new Vector2(0f, 30f);

            // Create 5 card slots
            for (int i = 0; i < 5; i++)
            {
                var slotObj = new GameObject($"CardSlot_{i}", typeof(RectTransform), typeof(CanvasGroup), typeof(PackOpeningCardUI));
                slotObj.transform.SetParent(cardsContainer, false);
                var slotRt = slotObj.GetComponent<RectTransform>();
                slotRt.sizeDelta = new Vector2(180f, 260f);
                cardSlots[i] = slotObj.GetComponent<PackOpeningCardUI>();
                BuildSlotVisuals(slotObj, cardSlots[i]);
            }
            cardsContainer.gameObject.SetActive(false);

            // Bottom Prompt & Actions
            var bottomObj = new GameObject("BottomBar", typeof(RectTransform));
            bottomObj.transform.SetParent(transform, false);
            var bottomRt = bottomObj.GetComponent<RectTransform>();
            bottomRt.anchorMin = new Vector2(0.5f, 0f);
            bottomRt.anchorMax = new Vector2(0.5f, 0f);
            bottomRt.pivot = new Vector2(0.5f, 0f);
            bottomRt.anchoredPosition = new Vector2(0f, 40f);
            bottomRt.sizeDelta = new Vector2(1200f, 120f);

            var statusObj = new GameObject("StatusPrompt", typeof(RectTransform), typeof(TextMeshProUGUI));
            statusObj.transform.SetParent(bottomObj.transform, false);
            var statusRt = statusObj.GetComponent<RectTransform>();
            statusRt.anchoredPosition = new Vector2(0f, 35f);
            statusRt.sizeDelta = new Vector2(1100f, 40f);
            statusPromptText = statusObj.GetComponent<TextMeshProUGUI>();
            statusPromptText.text = "NHẤN VÀO GÓI BÀI ĐỂ XÉ GÓI!";
            statusPromptText.fontSize = 20;
            statusPromptText.alignment = TextAlignmentOptions.Center;
            statusPromptText.color = new Color(0.96f, 0.85f, 0.4f, 1f);

            var btnRow = new GameObject("ButtonRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            btnRow.transform.SetParent(bottomObj.transform, false);
            var btnRowRt = btnRow.GetComponent<RectTransform>();
            btnRowRt.anchoredPosition = new Vector2(0f, -25f);
            btnRowRt.sizeDelta = new Vector2(800f, 55f);
            var hlg = btnRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            revealAllButton = CreateActionButton(btnRow.transform, "Btn_RevealAll", "LẬT TẤT CẢ (REVEAL ALL)", new Color(0.2f, 0.55f, 0.85f), new Vector2(230f, 50f));
            editDeckButton = CreateActionButton(btnRow.transform, "Btn_EditDeck", "CHỈNH BỘ BÀI (DECK)", new Color(0.85f, 0.55f, 0.15f), new Vector2(230f, 50f));
            continueButton = CreateActionButton(btnRow.transform, "Btn_ContinueMap", "TIẾP TỤC (BẢN ĐỒ)", new Color(0.20f, 0.72f, 0.38f), new Vector2(230f, 50f));
            openAgainButton = CreateActionButton(btnRow.transform, "Btn_OpenAgain", "MỞ THÊM GÓI (SHOP)", new Color(0.6f, 0.3f, 0.8f), new Vector2(230f, 50f));
            if (openAgainButton != null) openAgainButton.gameObject.SetActive(false);
        }

        private void BuildSlotVisuals(GameObject slotObj, PackOpeningCardUI cardUI)
        {
            // Back face
            var backObj = new GameObject("CardBackFace", typeof(RectTransform), typeof(Image));
            backObj.transform.SetParent(slotObj.transform, false);
            var backRt = backObj.GetComponent<RectTransform>();
            backRt.anchorMin = Vector2.zero;
            backRt.anchorMax = Vector2.one;
            backRt.sizeDelta = Vector2.zero;
            var backImg = backObj.GetComponent<Image>();
            backImg.color = new Color(0.12f, 0.15f, 0.22f, 1f);

            // Front face
            var frontObj = new GameObject("CardFrontFace", typeof(RectTransform), typeof(Image));
            frontObj.transform.SetParent(slotObj.transform, false);
            var frontRt = frontObj.GetComponent<RectTransform>();
            frontRt.anchorMin = Vector2.zero;
            frontRt.anchorMax = Vector2.one;
            frontRt.sizeDelta = Vector2.zero;
            var frontImg = frontObj.GetComponent<Image>();
            frontImg.color = new Color(0.18f, 0.22f, 0.32f, 1f);

            var nameTxtObj = new GameObject("CardName", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameTxtObj.transform.SetParent(frontObj.transform, false);
            var nameTxtRt = nameTxtObj.GetComponent<RectTransform>();
            nameTxtRt.anchoredPosition = new Vector2(0f, -20f);
            nameTxtRt.sizeDelta = new Vector2(160f, 30f);
            var nameTxt = nameTxtObj.GetComponent<TextMeshProUGUI>();
            nameTxt.fontSize = 14;
            nameTxt.fontStyle = FontStyles.Bold;
            nameTxt.alignment = TextAlignmentOptions.Center;
            nameTxt.color = Color.white;

            var typeTxtObj = new GameObject("CardType", typeof(RectTransform), typeof(TextMeshProUGUI));
            typeTxtObj.transform.SetParent(frontObj.transform, false);
            var typeTxtRt = typeTxtObj.GetComponent<RectTransform>();
            typeTxtRt.anchoredPosition = new Vector2(0f, -50f);
            typeTxtRt.sizeDelta = new Vector2(160f, 24f);
            var typeTxt = typeTxtObj.GetComponent<TextMeshProUGUI>();
            typeTxt.fontSize = 12;
            typeTxt.alignment = TextAlignmentOptions.Center;
            typeTxt.color = new Color(0.7f, 0.8f, 0.95f, 1f);

            var rarityTxtObj = new GameObject("CardRarity", typeof(RectTransform), typeof(TextMeshProUGUI));
            rarityTxtObj.transform.SetParent(frontObj.transform, false);
            var rarityTxtRt = rarityTxtObj.GetComponent<RectTransform>();
            rarityTxtRt.anchoredPosition = new Vector2(0f, 20f);
            rarityTxtRt.sizeDelta = new Vector2(160f, 24f);
            var rarityTxt = rarityTxtObj.GetComponent<TextMeshProUGUI>();
            rarityTxt.fontSize = 11;
            rarityTxt.alignment = TextAlignmentOptions.Center;
            rarityTxt.color = new Color(0.96f, 0.8f, 0.3f, 1f);

            // Wire fields via reflection
            SetPrivateField(cardUI, "backFace", backObj);
            SetPrivateField(cardUI, "frontFace", frontObj);
            SetPrivateField(cardUI, "cardNameText", nameTxt);
            SetPrivateField(cardUI, "cardTypeText", typeTxt);
            SetPrivateField(cardUI, "rarityText", rarityTxt);
            SetPrivateField(cardUI, "borderImage", frontImg);
        }

        private void SetPrivateField(object target, string fieldName, object value)
        {
            var f = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null) f.SetValue(target, value);
        }
    }
}
