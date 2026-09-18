using UnityEditor;
using UnityEngine;
using Game.Core.Cards;

namespace Game.Editor.BossHub
{
    /// <summary>
    /// Shared GUIStyle cache and color helpers for the Boss Database window.
    /// Mirrors CardHubStyles so both hubs have a consistent look.
    /// </summary>
    public static class BossHubStyles
    {
        private static GUIStyle _header;
        private static GUIStyle _subHeader;
        private static GUIStyle _item;
        private static GUIStyle _itemSelected;
        private static GUIStyle _box;

        public static GUIStyle Header
        {
            get
            {
                if (_header == null)
                {
                    _header = new GUIStyle(EditorStyles.boldLabel)
                    {
                        fontSize = 16,
                        normal   = { textColor = new Color(1.0f, 0.85f, 0.5f) }  // warm gold – boss theme
                    };
                }
                return _header;
            }
        }

        public static GUIStyle SubHeader
        {
            get
            {
                if (_subHeader == null)
                {
                    _subHeader = new GUIStyle(EditorStyles.boldLabel)
                    {
                        fontSize = 13,
                        normal   = { textColor = new Color(1.0f, 0.65f, 0.35f) } // warm orange
                    };
                }
                return _subHeader;
            }
        }

        public static GUIStyle Item
        {
            get
            {
                if (_item == null)
                {
                    _item = new GUIStyle(GUI.skin.button)
                    {
                        alignment  = TextAnchor.MiddleLeft,
                        fontSize   = 12,
                        fixedHeight = 36,
                        margin     = new RectOffset(2, 2, 2, 2),
                        padding    = new RectOffset(8, 8, 4, 4)
                    };
                }
                return _item;
            }
        }

        public static GUIStyle ItemSelected
        {
            get
            {
                if (_itemSelected == null)
                {
                    _itemSelected = new GUIStyle(Item);
                    _itemSelected.normal.textColor = Color.white;
                }
                return _itemSelected;
            }
        }

        public static GUIStyle Box
        {
            get
            {
                if (_box == null)
                {
                    _box = new GUIStyle(GUI.skin.box)
                    {
                        padding = new RectOffset(10, 10, 8, 8),
                        margin  = new RectOffset(4, 4, 4, 4)
                    };
                }
                return _box;
            }
        }

        /// <summary>Returns the editor color associated with the given element type.</summary>
        public static Color GetElementColor(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire:    return new Color(0.9f, 0.3f, 0.2f);
                case ElementType.Water:   return new Color(0.2f, 0.6f, 0.9f);
                case ElementType.Earth:   return new Color(0.6f, 0.45f, 0.3f);
                case ElementType.Wind:    return new Color(0.3f, 0.8f, 0.6f);
                case ElementType.Light:   return new Color(1.0f, 0.9f, 0.4f);
                case ElementType.Dark:    return new Color(0.4f, 0.2f, 0.5f);
                default:                  return new Color(0.6f, 0.6f, 0.6f);
            }
        }
    }
}

