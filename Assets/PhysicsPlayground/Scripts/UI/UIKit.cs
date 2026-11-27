using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PhysicsPlayground.UI
{
    /// <summary>暗色实验室风格的运行时 UI 工具：圆角面板、滑杆、开关、预设按钮。</summary>
    public static class UIKit
    {
        public static readonly Color Bg = Hex("#05080C");
        public static readonly Color PanelColor = Hex("#0C131A");
        public static readonly Color PanelSoft = Hex("#101B24");
        public static readonly Color Track = Hex("#1A2A34");
        public static readonly Color Line = Hex("#1E313C");
        public static readonly Color TextColor = Hex("#D9E6EE");
        public static readonly Color Dim = Hex("#7E94A3");
        public static readonly Color Accent = Hex("#3FE0D0");
        public static readonly Color Accent2 = Hex("#FF5C8A");
        public static readonly Color Warn = Hex("#FFB454");

        private static Font _font;
        private static Sprite _panelSprite;
        private static Sprite _circleSprite;

        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    string[] candidates =
                    {
                        "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑",
                        "SimHei", "黑体", "PingFang SC", "Hiragino Sans GB",
                        "Noto Sans CJK SC", "Source Han Sans CN", "Arial"
                    };
                    _font = UnityEngine.Font.CreateDynamicFontFromOSFont(candidates, 32);
                    if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return _font;
            }
        }

        public static Sprite PanelSprite
        {
            get
            {
                if (_panelSprite == null) _panelSprite = BuildRoundedSprite(96, 24);
                return _panelSprite;
            }
        }

        public static Sprite CircleSprite
        {
            get
            {
                if (_circleSprite == null) _circleSprite = BuildCircleSprite(96);
                return _circleSprite;
            }
        }

        public static Color Hex(string hex)
        {
            Color c;
            if (ColorUtility.TryParseHtmlString(hex, out c)) return c;
            return Color.white;
        }

        public static Color Alpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        public static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void LayoutHeight(Component c, float height)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
        }

        public static Canvas CreateCanvas(Transform parent)
        {
            var go = new GameObject("界面", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = 100f;
            return canvas;
        }

        public static RectTransform Panel(Transform parent, string name, Color fill, bool border = true)
        {
            var root = NewRect(parent, name);
            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = PanelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = fill;
            bg.raycastTarget = true;

            if (border)
            {
                var edge = NewRect(root, "描边");
                Stretch(edge);
                var e = edge.gameObject.AddComponent<Image>();
                e.sprite = PanelSprite;
                e.type = Image.Type.Sliced;
                e.color = Alpha(Line, 0.9f);
                e.raycastTarget = false;
                edge.SetAsFirstSibling();

                var inner = NewRect(root, "内层");
                Stretch(inner, 1.2f, 1.2f, 1.2f, 1.2f);
                var im = inner.gameObject.AddComponent<Image>();
                im.sprite = PanelSprite;
                im.type = Image.Type.Sliced;
                im.color = fill;
                im.raycastTarget = false;
            }
            else
            {
                bg.color = fill;
            }
            return root;
        }

        public static Text Label(Transform parent, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = NewRect(parent, "文本");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.color = color;
            t.text = text;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.2f;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        public static Button Button(Transform parent, string name, string caption, Color bg, Color fg,
            UnityAction onClick, int fontSize = 15, float radius = 10f)
        {
            var rt = NewRect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = PanelSprite;
            img.type = Image.Type.Sliced;
            img.color = bg;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);

            var label = Label(rt, caption, fontSize, fg, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform, 6f, 2f, 6f, 2f);
            return btn;
        }

        public static void SetButtonColor(Button b, Color bg, Color fg)
        {
            if (b == null) return;
            var img = b.targetGraphic as Image;
            if (img != null) img.color = bg;
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = fg;
        }

        public static Slider SliderRow(Transform parent, string label, float min, float max, float value,
            string format, UnityAction<float> onChange, int decimals = 2)
        {
            var row = NewRect(parent, "滑杆行");
            LayoutHeight(row, 50f);

            var lab = Label(row, label, 15, TextColor);
            TopLeft(lab.rectTransform, 0f, 0f, 250f, 24f);

            var val = Label(row, value.ToString(format), 14, Accent, TextAnchor.UpperRight);
            TopLeft(val.rectTransform, 192f, 0f, 164f, 24f);

            var sliderGo = NewRect(row, "滑杆");
            sliderGo.anchorMin = new Vector2(0f, 0f);
            sliderGo.anchorMax = new Vector2(1f, 0f);
            sliderGo.pivot = new Vector2(0.5f, 0f);
            sliderGo.anchoredPosition = new Vector2(0f, 0f);
            sliderGo.sizeDelta = new Vector2(0f, 20f);

            var bg = NewRect(sliderGo, "轨道");
            bg.anchorMin = new Vector2(0f, 0.5f);
            bg.anchorMax = new Vector2(1f, 0.5f);
            bg.sizeDelta = new Vector2(0f, 4f);
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.sprite = PanelSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = Track;
            bgImg.raycastTarget = false;

            var fillArea = NewRect(sliderGo, "填充区");
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(-16f, 4f);

            var fill = NewRect(fillArea, "填充");
            Stretch(fill);
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = PanelSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = Accent;
            fillImg.raycastTarget = false;

            var handleArea = NewRect(sliderGo, "手柄区");
            Stretch(handleArea);
            var handle = NewRect(handleArea, "手柄");
            handle.sizeDelta = new Vector2(16f, 16f);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = CircleSprite;
            handleImg.color = TextColor;
            handleImg.raycastTarget = true;

            var slider = sliderGo.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = false;
            slider.value = value;

            val.text = value.ToString(format);
            slider.onValueChanged.AddListener(v =>
            {
                val.text = v.ToString(format);
                if (onChange != null) onChange(v);
            });
            return slider;
        }

        /// <summary>开关行，返回可更新状态的按钮。</summary>
        public static Button ToggleRow(Transform parent, string label, bool value, UnityAction<bool> onChange)
        {
            var row = NewRect(parent, "开关行");
            LayoutHeight(row, 42f);

            var img = row.gameObject.AddComponent<Image>();
            img.sprite = PanelSprite;
            img.type = Image.Type.Sliced;
            img.color = PanelSoft;

            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var block = btn.colors;
            block.normalColor = Color.white;
            block.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            block.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = block;

            var text = Label(row, label, 15, TextColor);
            TopLeft(text.rectTransform, 14f, 2f, 220f, 24f);

            var track = NewRect(row, "开关");
            track.anchorMin = new Vector2(1f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.pivot = new Vector2(1f, 0.5f);
            track.anchoredPosition = new Vector2(-14f, 0f);
            track.sizeDelta = new Vector2(44f, 22f);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = PanelSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = value ? Alpha(Accent, 0.32f) : Track;
            trackImg.raycastTarget = false;

            var knob = NewRect(track, "圆点");
            knob.anchorMin = new Vector2(0f, 0.5f);
            knob.anchorMax = new Vector2(0f, 0.5f);
            knob.pivot = new Vector2(0f, 0.5f);
            knob.sizeDelta = new Vector2(16f, 16f);
            knob.anchoredPosition = new Vector2(3f, 0f);
            var knobImg = knob.gameObject.AddComponent<Image>();
            knobImg.sprite = CircleSprite;
            knobImg.color = value ? Accent : Dim;
            knobImg.raycastTarget = false;

            bool state = value;
            Action apply = () =>
            {
                knobImg.color = state ? Accent : Dim;
                trackImg.color = state ? Alpha(Accent, 0.32f) : Track;
                knob.anchoredPosition = new Vector2(state ? 25f : 3f, 0f);
            };
            apply();

            btn.onClick.AddListener(() =>
            {
                state = !state;
                apply();
                if (onChange != null) onChange(state);
            });
            return btn;
        }

        public static Button Chip(Transform parent, string caption, bool active, UnityAction onClick)
        {
            var btn = Button(parent, "预设", caption,
                active ? Alpha(Accent, 0.18f) : PanelSoft,
                active ? Accent : Dim,
                onClick, 14);
            return btn;
        }

        public static void SectionTitle(Transform parent, string text)
        {
            var row = NewRect(parent, "小标题");
            LayoutHeight(row, 26f);
            var bar = NewRect(row, "色条");
            bar.anchorMin = new Vector2(0f, 0.5f);
            bar.anchorMax = new Vector2(0f, 0.5f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.sizeDelta = new Vector2(3f, 14f);
            bar.anchoredPosition = new Vector2(0f, 0f);
            var bi = bar.gameObject.AddComponent<Image>();
            bi.sprite = PanelSprite;
            bi.type = Image.Type.Sliced;
            bi.color = Accent;
            bi.raycastTarget = false;

            var label = Label(row, text, 15, TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            Stretch(label.rectTransform, 12f, 0f, 0f, 0f);
        }

        public static void Divider(Transform parent)
        {
            var row = NewRect(parent, "分隔线");
            LayoutHeight(row, 9f);
            var line = NewRect(row, "线");
            line.anchorMin = new Vector2(0f, 0.5f);
            line.anchorMax = new Vector2(1f, 0.5f);
            line.sizeDelta = new Vector2(0f, 1f);
            var img = line.gameObject.AddComponent<Image>();
            img.color = Alpha(Line, 0.85f);
            img.raycastTarget = false;
        }

        public static Text Hint(Transform parent, string text, int size = 13)
        {
            var t = Label(parent, text, size, Dim, TextAnchor.UpperLeft);
            t.lineSpacing = 1.28f;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 56f;
            return t;
        }

        private static Sprite BuildRoundedSprite(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float dy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float ax = Mathf.Max(dx, 0f);
                    float ay = Mathf.Max(dy, 0f);
                    float dist = Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                    float a = Mathf.Clamp01(0.5f - dist);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            var border = new Vector4(radius + 2, radius + 2, radius + 2, radius + 2);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite BuildCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            float r = size * 0.5f - 1f;
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}


