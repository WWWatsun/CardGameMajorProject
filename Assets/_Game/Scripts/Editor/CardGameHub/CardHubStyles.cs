using UnityEditor;
using UnityEngine;
using Game.Core.Cards;

namespace Game.Editor.CardGameHub
{
    public static class CardHubStyles
    {
        private static GUIStyle _headerStyle;
        private static GUIStyle _subHeaderStyle;
        private static GUIStyle _cardItemStyle;
        private static GUIStyle _cardItemSelectedStyle;
        private static GUIStyle _badgeStyle;
        private static GUIStyle _boxStyle;

        public static GUIStyle Header
        {
            get
            {
                if (_headerStyle == null)
                {
                    _headerStyle = new GUIStyle(UnityEditor.EditorStyles.boldLabel)
                    {
                        fontSize = 16,
                        normal = { textColor = new Color(0.9f, 0.9f, 0.95f) }
                    };
                }
                return _headerStyle;
            }
        }

        public static GUIStyle SubHeader
        {
            get
            {
                if (_subHeaderStyle == null)
                {
                    _subHeaderStyle = new GUIStyle(UnityEditor.EditorStyles.boldLabel)
                    {
                        fontSize = 13,
                        normal = { textColor = new Color(0.7f, 0.85f, 1f) }
                    };
                }
                return _subHeaderStyle;
            }
        }

        public static GUIStyle CardItem
        {
            get
            {
                if (_cardItemStyle == null)
                {
                    _cardItemStyle = new GUIStyle(GUI.skin.button)
                    {
                        alignment = TextAnchor.MiddleLeft,
                        fontSize = 12,
                        fixedHeight = 36,
                        margin = new RectOffset(2, 2, 2, 2),
                        padding = new RectOffset(8, 8, 4, 4)
                    };
                }
                return _cardItemStyle;
            }
        }

        public static GUIStyle CardItemSelected
        {
            get
            {
                if (_cardItemSelectedStyle == null)
                {
                    _cardItemSelectedStyle = new GUIStyle(CardItem);
                    _cardItemSelectedStyle.normal.textColor = Color.white;
                }
                return _cardItemSelectedStyle;
            }
        }

        public static GUIStyle Badge
        {
            get
            {
                if (_badgeStyle == null)
                {
                    _badgeStyle = new GUIStyle(UnityEditor.EditorStyles.miniLabel)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 10,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = Color.white }
                    };
                }
                return _badgeStyle;
            }
        }

        public static GUIStyle CardBox
        {
            get
            {
                if (_boxStyle == null)
                {
                    _boxStyle = new GUIStyle(GUI.skin.box)
                    {
                        padding = new RectOffset(10, 10, 8, 8),
                        margin = new RectOffset(4, 4, 4, 4)
                    };
                }
                return _boxStyle;
            }
        }

        public static Color GetRarityColor(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Common: return new Color(0.7f, 0.7f, 0.7f);
                case CardRarity.Uncommon: return new Color(0.3f, 0.8f, 0.4f);
                case CardRarity.Rare: return new Color(0.2f, 0.6f, 1.0f);
                case CardRarity.Epic: return new Color(0.7f, 0.3f, 0.9f);
                case CardRarity.Legendary: return new Color(1.0f, 0.7f, 0.1f);
                default: return Color.white;
            }
        }

        public static Color GetElementColor(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire: return new Color(0.9f, 0.3f, 0.2f);
                case ElementType.Water: return new Color(0.2f, 0.6f, 0.9f);
                case ElementType.Earth: return new Color(0.6f, 0.45f, 0.3f);
                case ElementType.Wind: return new Color(0.3f, 0.8f, 0.6f);
                case ElementType.Light: return new Color(1.0f, 0.9f, 0.4f);
                case ElementType.Dark: return new Color(0.4f, 0.2f, 0.5f);
                default: return new Color(0.6f, 0.6f, 0.6f);
            }
        }
    }
}
