using UnityEngine;
using UnityEngine.Serialization;
using NaughtyAttributes;

namespace Game.Core.Settings
{
    [CreateAssetMenu(fileName = "GameCoreSettings", menuName = "Game/Settings/Game Core Settings", order = 0)]
    public class GameCoreSettingsSO : ScriptableObject
    {
        [BoxGroup("1. Deck & Hand Rules (MVP)")]
        [Tooltip("Number of standard play cards in a player deck (default: 20 cards)")]
        [SerializeField] private int deckSize = 20;

        [BoxGroup("1. Deck & Hand Rules (MVP)")]
        [Tooltip("Maximum cards in hand (default: 5 cards, auto-draw upon playing)")]
        [SerializeField] private int handSize = 5;

        [BoxGroup("1. Deck & Hand Rules (MVP)")]
        [Tooltip("Default initial cooldown duration immediately after drawing a card")]
        [FormerlySerializedAs("defaultInitialDrawCooldown")]
        [SerializeField] private float defaultInitialCooldown = 1.0f;

        [BoxGroup("2. Co-op & Multiplayer Rules")]
        [Tooltip("Minimum player count")]
        [SerializeField] private int minPlayers = 1;

        [BoxGroup("2. Co-op & Multiplayer Rules")]
        [Tooltip("Maximum player count in a party (2-4 players)")]
        [SerializeField] private int maxPlayers = 4;

        [BoxGroup("2. Co-op & Multiplayer Rules")]
        [Tooltip("If fewer than 4 players, increase drop rates for rarer, stronger cards")]
        [SerializeField] private bool boostRareRatesIfUnderstaffed = true;

        [BoxGroup("2. Co-op & Multiplayer Rules")]
        [ShowIf("boostRareRatesIfUnderstaffed")]
        [Tooltip("Bonus percentage (%) added to rare card drop rates when understaffed")]
        [SerializeField, Range(0f, 100f)] private float understaffedBonusRate = 25f;

        [BoxGroup("3. Real-Time Combat Timers")]
        [Tooltip("Global Cooldown (GCD) minimum delay between card activations")]
        [SerializeField] private float globalCooldown = 0.5f;

        [BoxGroup("3. Real-Time Combat Timers")]
        [Tooltip("Server authoritative network simulation tick rate (Ticks/second)")]
        [SerializeField] private int serverTickRate = 30;

        // Getters
        public int DeckSize => deckSize;
        public int HandSize => handSize;
        public float DefaultInitialCooldown => defaultInitialCooldown;
        public float DefaultInitialDrawCooldown => defaultInitialCooldown; // Backwards compatibility alias
        public int MinPlayers => minPlayers;
        public int MaxPlayers => maxPlayers;
        public bool BoostRareRatesIfUnderstaffed => boostRareRatesIfUnderstaffed;
        public float UnderstaffedBonusRate => understaffedBonusRate;
        public float GlobalCooldown => globalCooldown;
        public int ServerTickRate => serverTickRate;
    }
}
