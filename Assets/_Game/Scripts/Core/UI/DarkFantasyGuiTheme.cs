using UnityEngine;

namespace Game.Core.UI
{
    /// <summary>
    /// Shared dark-fantasy IMGUI theme and procedural 9-slice textures.
    /// Caches all textures and GUIStyles once to avoid per-frame GC allocations in OnGUI.
    /// </summary>
    public static class DarkFantasyGuiTheme
    {
        private static Texture2D _bgTex;
        private static bool _bgAttemptedLoad;
        private static Texture2D _vignetteTex;
        private static Texture2D _goldLineTex;

        private static Texture2D _panelTex;
        private static Texture2D _subPanelTex;
        private static Texture2D _selectedPanelTex;
        private static Texture2D _cardRowNormalTex;
        private static Texture2D _cardRowHoverTex;

        private static Texture2D _btnNormalTex;
        private static Texture2D _btnHoverTex;
        private static Texture2D _btnActiveTex;

        private static Texture2D _primaryNormalTex;
        private static Texture2D _primaryHoverTex;
        private static Texture2D _primaryActiveTex;

        private static Texture2D _insetTex;

        private static Font _titleFont;
        private static Font _uiFont;
        private static Font _bodyFont;
        private static bool _fontsAttemptedLoad;
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> _iconCache =
            new System.Collections.Generic.Dictionary<string, Texture2D>();

        private static GUIStyle _panelStyle;
        private static GUIStyle _subPanelStyle;
        private static GUIStyle _selectedPanelStyle;
        private static GUIStyle _cardRowStyle;
        private static GUIStyle _buttonStyle;
        private static GUIStyle _primaryButtonStyle;
        private static GUIStyle _titleLabelStyle;
        private static GUIStyle _sectionHeaderStyle;
        private static GUIStyle _bodyLabelStyle;
        private static GUIStyle _insetBoxStyle;

        public static Font TitleFont { get { EnsureInitialized(); return _titleFont; } }
        public static Font UiFont { get { EnsureInitialized(); return _uiFont; } }
        public static Font BodyFont { get { EnsureInitialized(); return _bodyFont; } }
        public static Texture2D GoldLineTex { get { EnsureInitialized(); return _goldLineTex; } }
        public static GUIStyle PanelStyle { get { EnsureInitialized(); return _panelStyle; } }
        public static GUIStyle SubPanelStyle { get { EnsureInitialized(); return _subPanelStyle; } }
        public static GUIStyle SelectedPanelStyle { get { EnsureInitialized(); return _selectedPanelStyle; } }
        public static GUIStyle CardRowStyle { get { EnsureInitialized(); return _cardRowStyle; } }
        public static GUIStyle ButtonStyle { get { EnsureInitialized(); return _buttonStyle; } }
        public static GUIStyle PrimaryButtonStyle { get { EnsureInitialized(); return _primaryButtonStyle; } }
        public static GUIStyle TitleLabelStyle { get { EnsureInitialized(); return _titleLabelStyle; } }
        public static GUIStyle SectionHeaderStyle { get { EnsureInitialized(); return _sectionHeaderStyle; } }
        public static GUIStyle BodyLabelStyle { get { EnsureInitialized(); return _bodyLabelStyle; } }
        public static GUIStyle InsetBoxStyle { get { EnsureInitialized(); return _insetBoxStyle; } }

        public static void EnsureInitialized()
        {
            if (!_fontsAttemptedLoad)
            {
                _fontsAttemptedLoad = true;
                _titleFont = Resources.Load<Font>("Fonts/Philosopher-Bold");
                _uiFont = Resources.Load<Font>("Fonts/Spectral-SemiBold");
                _bodyFont = Resources.Load<Font>("Fonts/Spectral-Regular");
            }

            if (!_bgAttemptedLoad)
            {
                _bgAttemptedLoad = true;
                _bgTex = Resources.Load<Texture2D>("UI/Lobby_Bg");
            }

            if (_vignetteTex == null)
            {
                _vignetteTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.DontSave
                };
                Color vCol = new Color(0.02f, 0.03f, 0.06f, 0.60f);
                _vignetteTex.SetPixels(new[] { vCol, vCol, vCol, vCol });
                _vignetteTex.Apply();
            }

            if (_goldLineTex == null)
            {
                _goldLineTex = new Texture2D(64, 1, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.DontSave
                };
                for (int i = 0; i < 64; i++)
                {
                    float dist = Mathf.Abs(i - 31.5f) / 31.5f;
                    float alpha = Mathf.Clamp01(1f - dist * dist);
                    _goldLineTex.SetPixel(i, 0, new Color(0.95f, 0.76f, 0.28f, alpha * 0.85f));
                }
                _goldLineTex.Apply();
            }

            if (_panelTex == null)
            {
                _panelTex = CreateFramedPanelTexture(
                    32,
                    new Color(0.07f, 0.09f, 0.14f, 0.93f),
                    new Color(0.04f, 0.05f, 0.09f, 0.96f),
                    new Color(0.78f, 0.59f, 0.22f, 0.95f),
                    new Color(0.32f, 0.24f, 0.09f, 0.90f),
                    new Color(1.00f, 0.85f, 0.40f, 1.00f));
            }

            if (_subPanelTex == null)
            {
                _subPanelTex = CreateFramedPanelTexture(
                    24,
                    new Color(0.09f, 0.12f, 0.18f, 0.88f),
                    new Color(0.05f, 0.07f, 0.12f, 0.92f),
                    new Color(0.22f, 0.36f, 0.52f, 0.85f),
                    new Color(0.10f, 0.18f, 0.28f, 0.85f),
                    new Color(0.35f, 0.75f, 0.95f, 0.95f));
            }

            if (_selectedPanelTex == null)
            {
                _selectedPanelTex = CreateFramedPanelTexture(
                    24,
                    new Color(0.16f, 0.15f, 0.11f, 0.94f),
                    new Color(0.09f, 0.08f, 0.06f, 0.96f),
                    new Color(0.98f, 0.80f, 0.30f, 1.00f),
                    new Color(0.55f, 0.42f, 0.14f, 0.92f),
                    new Color(1.00f, 0.93f, 0.60f, 1.00f));
            }

            if (_cardRowNormalTex == null)
            {
                _cardRowNormalTex = CreateButtonTexture(
                    20,
                    new Color(0.11f, 0.14f, 0.20f, 0.90f),
                    new Color(0.08f, 0.10f, 0.15f, 0.94f),
                    new Color(0.20f, 0.27f, 0.38f, 0.80f),
                    new Color(0.30f, 0.38f, 0.50f, 0.35f));
                _cardRowHoverTex = CreateButtonTexture(
                    20,
                    new Color(0.16f, 0.21f, 0.30f, 0.95f),
                    new Color(0.10f, 0.14f, 0.21f, 0.96f),
                    new Color(0.75f, 0.62f, 0.28f, 0.92f),
                    new Color(0.95f, 0.82f, 0.45f, 0.50f));
            }

            if (_btnNormalTex == null)
            {
                _btnNormalTex = CreateButtonTexture(
                    24,
                    new Color(0.22f, 0.26f, 0.34f, 0.95f),
                    new Color(0.11f, 0.13f, 0.19f, 0.98f),
                    new Color(0.62f, 0.49f, 0.22f, 0.95f),
                    new Color(0.45f, 0.48f, 0.56f, 0.65f));
                _btnHoverTex = CreateButtonTexture(
                    24,
                    new Color(0.32f, 0.38f, 0.48f, 0.98f),
                    new Color(0.16f, 0.20f, 0.28f, 0.98f),
                    new Color(1.00f, 0.82f, 0.34f, 1.00f),
                    new Color(0.95f, 0.84f, 0.50f, 0.85f));
                _btnActiveTex = CreateButtonTexture(
                    24,
                    new Color(0.14f, 0.18f, 0.24f, 1.00f),
                    new Color(0.24f, 0.30f, 0.40f, 1.00f),
                    new Color(0.35f, 0.85f, 1.00f, 1.00f),
                    new Color(0.35f, 0.85f, 1.00f, 0.50f));
            }

            if (_primaryNormalTex == null)
            {
                _primaryNormalTex = CreateButtonTexture(
                    24,
                    new Color(0.16f, 0.46f, 0.28f, 0.98f),
                    new Color(0.09f, 0.28f, 0.17f, 0.98f),
                    new Color(0.75f, 0.88f, 0.45f, 0.95f),
                    new Color(0.50f, 0.95f, 0.65f, 0.65f));
                _primaryHoverTex = CreateButtonTexture(
                    24,
                    new Color(0.22f, 0.58f, 0.36f, 1.00f),
                    new Color(0.12f, 0.35f, 0.22f, 1.00f),
                    new Color(1.00f, 0.86f, 0.36f, 1.00f),
                    new Color(0.85f, 1.00f, 0.72f, 0.85f));
                _primaryActiveTex = CreateButtonTexture(
                    24,
                    new Color(0.11f, 0.32f, 0.20f, 1.00f),
                    new Color(0.18f, 0.48f, 0.30f, 1.00f),
                    new Color(0.40f, 0.95f, 0.65f, 1.00f),
                    new Color(0.40f, 0.95f, 0.65f, 0.50f));
            }

            if (_insetTex == null)
            {
                _insetTex = CreateButtonTexture(
                    16,
                    new Color(0.04f, 0.05f, 0.09f, 0.92f),
                    new Color(0.06f, 0.08f, 0.13f, 0.92f),
                    new Color(0.18f, 0.24f, 0.34f, 0.80f),
                    new Color(0.03f, 0.04f, 0.07f, 0.60f));
            }

            if (_panelStyle == null)
            {
                _panelStyle = new GUIStyle(GUI.skin.box)
                {
                    border = new RectOffset(6, 6, 6, 6),
                    padding = new RectOffset(14, 14, 12, 12)
                };
                _panelStyle.normal.background = _panelTex;
            }

            if (_subPanelStyle == null)
            {
                _subPanelStyle = new GUIStyle(GUI.skin.box)
                {
                    border = new RectOffset(5, 5, 5, 5),
                    padding = new RectOffset(12, 12, 10, 10)
                };
                _subPanelStyle.normal.background = _subPanelTex;
            }

            if (_selectedPanelStyle == null)
            {
                _selectedPanelStyle = new GUIStyle(GUI.skin.box)
                {
                    border = new RectOffset(5, 5, 5, 5),
                    padding = new RectOffset(12, 12, 10, 10)
                };
                _selectedPanelStyle.normal.background = _selectedPanelTex;
            }

            if (_cardRowStyle == null)
            {
                _cardRowStyle = new GUIStyle(GUI.skin.box)
                {
                    border = new RectOffset(4, 4, 4, 4),
                    padding = new RectOffset(10, 10, 6, 6)
                };
                _cardRowStyle.normal.background = _cardRowNormalTex;
                _cardRowStyle.hover.background = _cardRowHoverTex;
            }

            if (_buttonStyle == null)
            {
                _buttonStyle = new GUIStyle(GUI.skin.button)
                {
                    font = _uiFont,
                    fontSize = 14,
                    fontStyle = _uiFont != null ? FontStyle.Normal : FontStyle.Bold,
                    richText = true,
                    border = new RectOffset(4, 4, 4, 4),
                    padding = new RectOffset(14, 14, 8, 8)
                };
                _buttonStyle.normal.textColor = new Color(0.92f, 0.94f, 0.98f);
                _buttonStyle.hover.textColor = new Color(1.0f, 0.92f, 0.65f);
            }
            if (_buttonStyle.normal.background == null) _buttonStyle.normal.background = _btnNormalTex;
            if (_buttonStyle.hover.background == null) _buttonStyle.hover.background = _btnHoverTex;
            if (_buttonStyle.active.background == null) _buttonStyle.active.background = _btnActiveTex;

            if (_primaryButtonStyle == null)
            {
                _primaryButtonStyle = new GUIStyle(GUI.skin.button)
                {
                    font = _uiFont,
                    fontSize = 16,
                    fontStyle = _uiFont != null ? FontStyle.Normal : FontStyle.Bold,
                    richText = true,
                    border = new RectOffset(4, 4, 4, 4),
                    padding = new RectOffset(18, 18, 10, 10)
                };
                _primaryButtonStyle.normal.textColor = new Color(0.96f, 1.0f, 0.96f);
                _primaryButtonStyle.hover.textColor = new Color(1.0f, 0.96f, 0.72f);
                _primaryButtonStyle.active.textColor = new Color(1.0f, 0.98f, 0.85f);
            }
            if (_primaryButtonStyle.normal.background == null) _primaryButtonStyle.normal.background = _primaryNormalTex;
            if (_primaryButtonStyle.hover.background == null) _primaryButtonStyle.hover.background = _primaryHoverTex;
            if (_primaryButtonStyle.active.background == null) _primaryButtonStyle.active.background = _primaryActiveTex;

            if (_titleLabelStyle == null)
            {
                _titleLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    font = _titleFont,
                    fontSize = 20,
                    fontStyle = _titleFont != null ? FontStyle.Normal : FontStyle.Bold,
                    richText = true,
                    alignment = TextAnchor.MiddleLeft
                };
            }

            if (_sectionHeaderStyle == null)
            {
                _sectionHeaderStyle = new GUIStyle(GUI.skin.label)
                {
                    font = _titleFont,
                    fontSize = 15,
                    fontStyle = _titleFont != null ? FontStyle.Normal : FontStyle.Bold,
                    richText = true,
                    alignment = TextAnchor.MiddleLeft
                };
            }

            if (_bodyLabelStyle == null)
            {
                _bodyLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    font = _bodyFont != null ? _bodyFont : _uiFont,
                    fontSize = 14,
                    richText = true,
                    wordWrap = true
                };
            }

            if (_insetBoxStyle == null)
            {
                _insetBoxStyle = new GUIStyle(GUI.skin.box)
                {
                    font = _bodyFont != null ? _bodyFont : _uiFont,
                    fontSize = 14,
                    richText = true,
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft,
                    border = new RectOffset(4, 4, 4, 4),
                    padding = new RectOffset(12, 12, 10, 10)
                };
                _insetBoxStyle.normal.background = _insetTex;
                _insetBoxStyle.normal.textColor = new Color(0.88f, 0.91f, 0.96f);
            }
        }

        public static Texture2D GetIcon(string iconName)
        {
            if (string.IsNullOrEmpty(iconName)) return null;
            if (_iconCache.TryGetValue(iconName, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>("UI/Icons/" + iconName);
            _iconCache[iconName] = tex;
            return tex;
        }

        public static void DrawIcon(Rect rect, string iconName, Color tint)
        {
            Texture2D icon = GetIcon(iconName);
            if (icon == null || Event.current.type != EventType.Repaint) return;
            Color prev = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }

        public static bool IconButton(string iconName, string text, GUIStyle style, Color iconTint, float iconSize = 18f, params GUILayoutOption[] options)
        {
            bool clicked = GUILayout.Button("   " + text, style, options);
            if (Event.current.type == EventType.Repaint)
            {
                Rect r = GUILayoutUtility.GetLastRect();
                float sz = r.width < 140f ? Mathf.Min(iconSize, 15f) : iconSize;
                float leftPad = r.width < 140f ? 8f : 14f;
                DrawIcon(new Rect(r.x + leftPad, r.y + (r.height - sz) * 0.5f, sz, sz), iconName, iconTint);
            }
            return clicked;
        }

        public static void IconLabel(string iconName, string text, GUIStyle style, Color iconTint, float iconSize = 18f, params GUILayoutOption[] options)
        {
            GUILayout.BeginHorizontal(options);
            Rect iconRect = GUILayoutUtility.GetRect(iconSize, iconSize, GUILayout.Width(iconSize), GUILayout.Height(iconSize));
            DrawIcon(iconRect, iconName, iconTint);
            GUILayout.Space(6);
            GUILayout.Label(text, style);
            GUILayout.EndHorizontal();
        }

        public static void DrawBackdrop(float width, float height)
        {
            EnsureInitialized();
            if (_bgTex != null)
            {
                GUI.DrawTexture(new Rect(0, 0, width, height), _bgTex, ScaleMode.ScaleAndCrop);
                GUI.DrawTexture(new Rect(0, 0, width, height), _vignetteTex, ScaleMode.StretchToFill);
            }
        }

        public static void DrawGoldDivider(float height = 2f)
        {
            EnsureInitialized();
            Rect r = GUILayoutUtility.GetRect(1f, height, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(r, _goldLineTex, ScaleMode.StretchToFill);
        }

        public static Texture2D CreateFramedPanelTexture(int size, Color bgTop, Color bgBottom, Color outerBorder, Color innerBorder, Color cornerAccent)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            for (int y = 0; y < size; y++)
            {
                float t = (float)y / (size - 1);
                Color fill = Color.Lerp(bgBottom, bgTop, t);
                for (int x = 0; x < size; x++)
                {
                    bool isOuter = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    bool isInner = x == 1 || y == 1 || x == size - 2 || y == size - 2;
                    bool isBevel = x == 2 || y == 2 || x == size - 3 || y == size - 3;
                    bool isCorner = (x < 5 || x >= size - 5) && (y < 5 || y >= size - 5) && (isOuter || isInner || isBevel);

                    if (isCorner && (isOuter || isInner)) tex.SetPixel(x, y, cornerAccent);
                    else if (isOuter) tex.SetPixel(x, y, outerBorder);
                    else if (isInner) tex.SetPixel(x, y, innerBorder);
                    else if (isBevel) tex.SetPixel(x, y, new Color(innerBorder.r, innerBorder.g, innerBorder.b, innerBorder.a * 0.45f));
                    else tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateButtonTexture(int size, Color top, Color bottom, Color border, Color topHighlight)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            for (int y = 0; y < size; y++)
            {
                float t = (float)y / (size - 1);
                Color fill = Color.Lerp(bottom, top, t);
                for (int x = 0; x < size; x++)
                {
                    if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                        tex.SetPixel(x, y, border);
                    else if (y == size - 2)
                        tex.SetPixel(x, y, topHighlight);
                    else
                        tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
