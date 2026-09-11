using UnityEngine;
using Game.Core.Cards;

namespace Game.Gameplay.Combat
{
    /// <summary>
    /// Interactive OnGUI tester for playing with Deck & Hand logic in PlayMode.
    /// Attach this to any GameObject in the scene (along with PlayerDeckController) and hit Play!
    /// </summary>
    [RequireComponent(typeof(PlayerDeckController))]
    public class DeckDebugTester : MonoBehaviour
    {
        private PlayerDeckController _controller;
        private string _lastEventLog = "Match started: 5 cards drawn.";
        private Vector2 _combatLogScroll;
        [SerializeField] private bool showDebugGUI = false;

        private void Awake()
        {
            _controller = GetComponent<PlayerDeckController>();

            _controller.OnCardDrawn += card => Log($"Drawn card: {card?.Data?.CardName} (ICD: {card?.TotalInitialCooldown:F1}s)");
            _controller.OnCardPlayed += (card, ctx) => Log($"Played card: {card?.Data?.CardName} -> Moved to Discard Pile.");
            _controller.OnCardReady += card => Log($"Card ready: {card?.Data?.CardName} is now PLAYABLE!");
            _controller.OnDeckReshuffled += count => Log($"<color=yellow>Draw Pile depleted! Reshuffled {count} cards from Discard Pile into Draw Pile!</color>");
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.tabKey.wasPressedThisFrame)
            {
                showDebugGUI = !showDebugGUI;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                showDebugGUI = !showDebugGUI;
            }
#endif
        }

        private void Log(string msg)
        {
            _lastEventLog = msg;
            Debug.Log($"[DeckTester] {msg}");
        }

        private void OnGUI()
        {
            if (_controller == null || _controller.DeckSystem == null) return;

            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(1.25f, 1.25f, 1f));

            if (!showDebugGUI)
            {
                if (GUI.Button(new Rect(15, 15, 140, 30), "Show Debug Panel (Tab)"))
                {
                    showDebugGUI = true;
                }
                return;
            }

            GUILayout.BeginArea(new Rect(15, 15, 450, 600));

            // Title
            GUI.color = Color.cyan;
            GUILayout.BeginHorizontal();
            GUILayout.Label("=== REAL-TIME DECK & HAND COMBAT TESTER ===", EditorStyles(14, true));
            if (GUILayout.Button("Hide", GUILayout.Width(60)))
            {
                showDebugGUI = false;
            }
            GUILayout.EndHorizontal();
            GUI.color = Color.white;

            // Pile Counts
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Draw Pile:</b> <color=#55ff55>{_controller.DrawPileCount}</color>", RichLabel());
            GUILayout.Label($"<b>Hand:</b> <color=#55ffff>{_controller.HandCount} / 5</color>", RichLabel());
            GUILayout.Label($"<b>Discard:</b> <color=#ffaa55>{_controller.DiscardPileCount}</color>", RichLabel());
            GUILayout.EndHorizontal();

            if (_controller.IsGlobalCooldownActive)
            {
                GUILayout.Label($"<color=#ff6666>Global Cooldown (GCD): {_controller.CurrentGlobalCooldown:F2}s</color>", RichLabel());
            }
            else
            {
                GUILayout.Label("<color=#88ff88>Simultaneous Card Casts: <b>ENABLED</b> (No Delay / No GCD)</color>", RichLabel());
            }

            GUILayout.Label($"<b>Last Action:</b> {_lastEventLog}", RichLabel());
            GUILayout.EndVertical();

            GUILayout.Space(10);

            // Hand Cards
            GUILayout.Label("<b>HAND CARDS (Click Green to Play):</b>", RichLabel());

            var hand = _controller.Hand;
            if (hand != null && hand.Count > 0)
            {
                for (int i = 0; i < hand.Count; i++)
                {
                    var card = hand[i];
                    if (card == null) continue;

                    GUILayout.BeginVertical(GUI.skin.box);

                    bool isPlayable = _controller.CanPlayCard(card);

                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"#{i + 1} <b>{card.Data?.CardName}</b> [{card.Data?.Type}]", RichLabel(), GUILayout.Width(220));

                    if (card.IsReady)
                    {
                        GUILayout.Label("<color=#55ff55><b>READY</b></color>", RichLabel());
                    }
                    else
                    {
                        GUILayout.Label($"<color=#ff7777>Lockout: {card.CurrentInitialCooldown:F1}s</color>", RichLabel());
                    }
                    GUILayout.EndHorizontal();

                    // Progress Bar
                    Rect barRect = GUILayoutUtility.GetRect(380, 10);
                    float progress = card.CooldownProgress;
                    Color barColor = card.IsReady ? new Color(0.2f, 0.8f, 0.3f) : new Color(0.9f, 0.5f, 0.1f);
                    DrawProgressBar(barRect, progress, barColor);

                    // Play Button
                    GUI.backgroundColor = isPlayable ? new Color(0.3f, 0.9f, 0.4f) : new Color(0.5f, 0.5f, 0.5f, 0.4f);
                    string btnLabel = isPlayable
                        ? $"Play #{i + 1} [{card.Data?.CardName}]"
                        : $"(Cooling down: {card.CurrentInitialCooldown:F1}s)";

                    GUI.enabled = isPlayable;
                    if (GUILayout.Button(btnLabel, GUILayout.Height(28)))
                    {
                        _controller.TryPlayCard(card);
                    }
                    GUI.enabled = true;
                    GUI.backgroundColor = Color.white;

                    GUILayout.EndVertical();
                    GUILayout.Space(4);
                }
            }
            else
            {
                GUILayout.Label("Hand is empty.");
            }

            GUILayout.Space(10);

            // Quick Debug Actions
            GUILayout.Label("<b>DEBUG ACTIONS:</b>", RichLabel());
            GUILayout.BeginHorizontal();

            if (GUILayout.Button("Skip Hand Cooldowns", GUILayout.Height(30)))
            {
                _controller.DeckSystem.CompleteHandCooldowns();
                Log("Instantly completed all hand cooldowns.");
            }

            if (GUILayout.Button("Play ALL Ready Cards", GUILayout.Height(30)))
            {
                PlayAllReadyCardsSimultaneously();
            }

            if (GUILayout.Button("Reduce Cooldowns (1.0s)", GUILayout.Height(30)))
            {
                _controller.DeckSystem.ReduceHandCooldowns(1.0f);
                Log("Reduced all hand cooldowns by 1.0s.");
            }

            if (GUILayout.Button("Reset Combat", GUILayout.Height(30)))
            {
                _controller.InitializeCombatDeck();
            }

            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawProgressBar(Rect rect, float progress, Color color)
        {
            GUI.Box(rect, GUIContent.none);
            Rect fillRect = new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(progress), rect.height);
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(fillRect, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private void PlayAllReadyCardsSimultaneously()
        {
            if (_controller == null || _controller.Hand == null) return;

            // Collect currently ready cards
            var readyCards = new System.Collections.Generic.List<RuntimeCard>();
            for (int i = 0; i < _controller.Hand.Count; i++)
            {
                var card = _controller.Hand[i];
                if (card != null && _controller.CanPlayCard(card))
                {
                    readyCards.Add(card);
                }
            }

            if (readyCards.Count == 0)
            {
                Log("No cards are currently ready to play.");
                return;
            }

            int playedCount = 0;
            for (int i = 0; i < readyCards.Count; i++)
            {
                if (_controller.TryPlayCard(readyCards[i]))
                {
                    playedCount++;
                }
            }

            Log($"Simultaneously played {playedCount} cards in the exact same frame!");
        }

        private GUIStyle RichLabel()
        {
            return new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12 };
        }

        private GUIStyle EditorStyles(int fontSize, bool bold)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                richText = true
            };
        }
    }
}
