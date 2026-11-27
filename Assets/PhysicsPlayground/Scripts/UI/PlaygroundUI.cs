using System;
using UnityEngine;
using UnityEngine.UI;
using PhysicsPlayground.UI;

namespace PhysicsPlayground
{
    /// <summary>中文控制台：模式页签、参数面板、遥测与能量曲线、底部操作提示。</summary>
    public class PlaygroundUI : MonoBehaviour
    {
        private PlaygroundApp _app;
        private Canvas _canvas;
        private RectTransform _content;
        private Text _hintText;
        private Text _modeText;
        private Text _fpsValue;
        private Text _nodeValue;
        private Text _particleValue;
        private Text _tensionValue;
        private Text _strainValue;
        private Text _cutValue;
        private Text _pauseLabel;
        private Text _timeLabel;
        private Button _pauseButton;
        private EnergyGraph _graph;
        private Slider _timeSlider;
        private readonly Button[] _tabs = new Button[3];
        private float _tick;
        private float _smoothFps;

        private static readonly string[] TabNames = { "绳索", "粒子", "耦合" };
        private static readonly string[] Hints =
        {
            "左键抓取绳索任意位置甩动　·　拖动发光锚点移动固定端　·　Shift + 左键划过绳索剪断　·　右键拖动旋转　·　滚轮缩放　·　空格暂停　·　R 重置",
            "按住左键在场景中拖动以产生吸引力场　·　右键拖动旋转视角　·　滚轮缩放　·　1 / 2 / 3 切换模式　·　空格暂停",
            "粒子喷流把绳索吹起，绳索扫过又会带动粒子　·　把时间倍率调到 0.2× 观察尾流　·　右键拖动旋转　·　滚轮缩放"
        };

        public static PlaygroundUI Create(PlaygroundApp app)
        {
            var go = new GameObject("游乐场界面");
            var ui = go.AddComponent<PlaygroundUI>();
            ui._app = app;
            ui._canvas = UI.UIKit.CreateCanvas(app.transform);
            ui.Build();
            return ui;
        }

        private void Build()
        {
            BuildLeftPanel();
            BuildRightPanel();
            BuildHintBar();
            RebuildContent();
            UpdateTabs();
            UpdateHint();
        }

        // ------------------------------------------------------------ 左侧面板

        private void BuildLeftPanel()
        {
            var panel = UI.UIKit.Panel(_canvas.transform, "控制台", UI.UIKit.PanelColor);
            panel.anchorMin = new Vector2(0f, 1f);
            panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(26f, -26f);
            panel.sizeDelta = new Vector2(412f, 950f);

            var title = UI.UIKit.Label(panel, "物理游乐场", 26, UI.UIKit.TextColor, TextAnchor.UpperLeft, FontStyle.Bold);
            UI.UIKit.TopLeft(title.rectTransform, 26f, -20f, 360f, 34f);

            var sub = UI.UIKit.Label(panel, "PHYSICS PLAYGROUND · 质点-弹簧实验室", 11, UI.UIKit.Dim);
            UI.UIKit.TopLeft(sub.rectTransform, 26f, -56f, 360f, 20f);

            // 模式页签
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                _tabs[i] = UI.UIKit.Button(panel, "页签", TabNames[i], UI.UIKit.PanelSoft, UI.UIKit.Dim,
                    () => _app.SetMode((PlaygroundMode)index), 15);
                var rt = (RectTransform)_tabs[i].transform;
                UI.UIKit.TopLeft(rt, 26f + i * 124f, -94f, 116f, 42f);
            }

            var divider = UI.UIKit.NewRect(panel, "分隔线");
            divider.anchorMin = new Vector2(0f, 1f);
            divider.anchorMax = new Vector2(1f, 1f);
            divider.pivot = new Vector2(0.5f, 1f);
            divider.anchoredPosition = new Vector2(0f, -150f);
            divider.sizeDelta = new Vector2(-52f, 1f);
            var di = divider.gameObject.AddComponent<Image>();
            di.color = UI.UIKit.Alpha(UI.UIKit.Line, 0.9f);
            di.raycastTarget = false;

            // 滚动内容
            var scrollGo = UI.UIKit.NewRect(panel, "滚动区");
            scrollGo.anchorMin = new Vector2(0f, 0f);
            scrollGo.anchorMax = new Vector2(1f, 1f);
            scrollGo.offsetMin = new Vector2(26f, 158f);
            scrollGo.offsetMax = new Vector2(-26f, -156f);

            var scroll = scrollGo.gameObject.AddComponent<ScrollRect>();
            var viewport = UI.UIKit.NewRect(scrollGo, "视口");
            UI.UIKit.Stretch(viewport);
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.001f);
            vpImg.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = UI.UIKit.NewRect(viewport, "内容");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, 0f);

            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(0, 0, 0, 12);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;
            scroll.inertia = true;
            _content = content;

            // 细滚动条，提示下面还有内容
            var barGo = UI.UIKit.NewRect(panel, "滚动条");
            barGo.anchorMin = new Vector2(1f, 0f);
            barGo.anchorMax = new Vector2(1f, 1f);
            barGo.pivot = new Vector2(1f, 0.5f);
            barGo.offsetMin = new Vector2(-11f, 158f);
            barGo.offsetMax = new Vector2(-3f, -156f);
            var barBg = barGo.gameObject.AddComponent<Image>();
            barBg.color = new Color(0.10f, 0.16f, 0.20f, 0.25f);
            barBg.raycastTarget = true;

            var sliding = UI.UIKit.NewRect(barGo, "滑动区");
            UI.UIKit.Stretch(sliding, 1f, 1f, 1f, 1f);
            var handle = UI.UIKit.NewRect(sliding, "手柄");
            UI.UIKit.Stretch(handle);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = UI.UIKit.PanelSprite;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = UI.UIKit.Alpha(UI.UIKit.Accent, 0.22f);
            handleImg.raycastTarget = true;

            var bar = barGo.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = handleImg;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            // 底部：暂停 / 单步 / 时间倍率
            var footer = UI.UIKit.NewRect(panel, "底部");
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.anchoredPosition = new Vector2(0f, 0f);
            footer.sizeDelta = new Vector2(0f, 150f);

            var line2 = UI.UIKit.NewRect(footer, "分隔线2");
            line2.anchorMin = new Vector2(0f, 1f);
            line2.anchorMax = new Vector2(1f, 1f);
            line2.pivot = new Vector2(0.5f, 1f);
            line2.anchoredPosition = new Vector2(0f, 0f);
            line2.sizeDelta = new Vector2(-52f, 1f);
            var l2 = line2.gameObject.AddComponent<Image>();
            l2.color = UI.UIKit.Alpha(UI.UIKit.Line, 0.9f);
            l2.raycastTarget = false;

            _pauseButton = UI.UIKit.Button(footer, "暂停", "暂停", UI.UIKit.Alpha(UI.UIKit.Accent, 0.16f), UI.UIKit.Accent, () =>
            {
                _app.TogglePause();
                RefreshImmediate();
            }, 15);
            var prt = (RectTransform)_pauseButton.transform;
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(0f, 0f);
            prt.pivot = new Vector2(0f, 0f);
            prt.anchoredPosition = new Vector2(26f, 16f);
            prt.sizeDelta = new Vector2(172f, 38f);
            _pauseLabel = _pauseButton.GetComponentInChildren<Text>();

            var step = UI.UIKit.Button(footer, "单步", "单步 ▸", UI.UIKit.PanelSoft, UI.UIKit.TextColor, () =>
            {
                _app.StepOnce();
                RefreshImmediate();
            }, 15);
            var srt = (RectTransform)step.transform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(0f, 0f);
            srt.pivot = new Vector2(0f, 0f);
            srt.anchoredPosition = new Vector2(206f, 16f);
            srt.sizeDelta = new Vector2(172f, 38f);

            _timeSlider = UI.UIKit.SliderRow(footer, "时间倍率", 0.05f, 1.5f, _app.TimeScale, "0.00×", v => _app.SetTimeScale(v));
            var trt = (RectTransform)_timeSlider.transform.parent;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(0f, 0f);
            trt.pivot = new Vector2(0f, 0f);
            trt.anchoredPosition = new Vector2(26f, 70f);
            trt.sizeDelta = new Vector2(360f, 50f);
        }

        // ------------------------------------------------------------ 右侧遥测

        private void BuildRightPanel()
        {
            var panel = UI.UIKit.Panel(_canvas.transform, "遥测", UI.UIKit.PanelColor);
            panel.anchorMin = new Vector2(1f, 1f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.pivot = new Vector2(1f, 1f);
            panel.anchoredPosition = new Vector2(-26f, -26f);
            panel.sizeDelta = new Vector2(340f, 528f);

            var title = UI.UIKit.Label(panel, "遥测 TELEMETRY", 15, UI.UIKit.TextColor, TextAnchor.UpperLeft, FontStyle.Bold);
            UI.UIKit.TopLeft(title.rectTransform, 22f, -18f, 290f, 24f);

            _modeText = UI.UIKit.Label(panel, "—", 12, UI.UIKit.Accent);
            UI.UIKit.TopLeft(_modeText.rectTransform, 22f, -44f, 290f, 20f);

            var line = UI.UIKit.NewRect(panel, "线");
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(1f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.anchoredPosition = new Vector2(0f, -72f);
            line.sizeDelta = new Vector2(-44f, 1f);
            var li = line.gameObject.AddComponent<Image>();
            li.color = UI.UIKit.Alpha(UI.UIKit.Line, 0.9f);
            li.raycastTarget = false;

            float y = -86f;
            _fpsValue = AddStatRow(panel, "帧率", ref y);
            _nodeValue = AddStatRow(panel, "质点数", ref y);
            _particleValue = AddStatRow(panel, "粒子数", ref y);
            _tensionValue = AddStatRow(panel, "最大张力", ref y);
            _strainValue = AddStatRow(panel, "最大应变", ref y);
            _cutValue = AddStatRow(panel, "剪断处", ref y);

            var graphTitle = UI.UIKit.Label(panel, "能量曲线（各自归一）", 13, UI.UIKit.Dim);
            UI.UIKit.TopLeft(graphTitle.rectTransform, 22f, -268f, 200f, 20f);

            var graphBg = UI.UIKit.NewRect(panel, "曲线底");
            graphBg.anchorMin = new Vector2(0f, 1f);
            graphBg.anchorMax = new Vector2(0f, 1f);
            graphBg.pivot = new Vector2(0f, 1f);
            graphBg.anchoredPosition = new Vector2(22f, -292f);
            graphBg.sizeDelta = new Vector2(296f, 122f);
            var gb = graphBg.gameObject.AddComponent<Image>();
            gb.sprite = UI.UIKit.PanelSprite;
            gb.type = Image.Type.Sliced;
            gb.color = UI.UIKit.PanelSoft;
            gb.raycastTarget = false;

            var graphGo = UI.UIKit.NewRect(graphBg, "曲线");
            UI.UIKit.Stretch(graphGo, 7f, 7f, 7f, 7f);
            _graph = graphGo.gameObject.AddComponent<EnergyGraph>();
            _graph.App = _app;
            _graph.raycastTarget = false;

            AddLegend(panel, 22f, -426f);
            var note = UI.UIKit.Label(panel,
                "张力着色：青 → 黄 → 红。颜色越红，说明该处弹簧被拉伸得越厉害。",
                11, UI.UIKit.Dim);
            note.lineSpacing = 1.3f;
            UI.UIKit.TopLeft(note.rectTransform, 22f, -452f, 296f, 46f);
        }

        private Text AddStatRow(Transform parent, string label, ref float y)
        {
            var lab = UI.UIKit.Label(parent, label, 13, UI.UIKit.Dim);
            UI.UIKit.TopLeft(lab.rectTransform, 22f, y, 150f, 24f);

            var val = UI.UIKit.Label(parent, "—", 14, UI.UIKit.TextColor, TextAnchor.UpperRight);
            UI.UIKit.TopLeft(val.rectTransform, 172f, y, 146f, 24f);
            y -= 29f;
            return val;
        }

        private void AddLegend(Transform parent, float x, float y)
        {
            AddLegendItem(parent, x, y, UI.UIKit.Accent, "动能");
            AddLegendItem(parent, x + 96f, y, UI.UIKit.Warn, "弹性势能");
            AddLegendItem(parent, x + 208f, y, UI.UIKit.Accent2, "重力势能");
        }

        private void AddLegendItem(Transform parent, float x, float y, Color color, string label)
        {
            var dot = UI.UIKit.NewRect(parent, "点");
            UI.UIKit.TopLeft(dot, x, y - 2f, 8f, 8f);
            var img = dot.gameObject.AddComponent<Image>();
            img.sprite = UI.UIKit.CircleSprite;
            img.color = color;
            img.raycastTarget = false;

            var text = UI.UIKit.Label(parent, label, 11, UI.UIKit.Dim);
            UI.UIKit.TopLeft(text.rectTransform, x + 12f, y - 6f, 84f, 18f);
        }

        // ------------------------------------------------------------ 提示条

        private void BuildHintBar()
        {
            var panel = UI.UIKit.Panel(_canvas.transform, "提示条", UI.UIKit.Alpha(UI.UIKit.PanelColor, 0.92f));
            panel.anchorMin = new Vector2(0.5f, 0f);
            panel.anchorMax = new Vector2(0.5f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, 24f);
            panel.sizeDelta = new Vector2(1080f, 44f);

            _hintText = UI.UIKit.Label(panel, "", 13, UI.UIKit.Dim, TextAnchor.MiddleCenter);
            UI.UIKit.Stretch(_hintText.rectTransform, 18f, 0f, 18f, 0f);
        }

        // ------------------------------------------------------------ 内容

        public void RebuildContent()
        {
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            _content.anchoredPosition = Vector2.zero;

            switch (_app.Mode)
            {
                case PlaygroundMode.Rope: BuildRopeContent(); break;
                case PlaygroundMode.Particles: BuildParticleContent(); break;
                default: BuildCoupledContent(); break;
            }
        }

        private void BuildRopeContent()
        {
            UI.UIKit.SectionTitle(_content, "绳索参数");

            AddNodeStepper();

            UI.UIKit.SliderRow(_content, "弹性系数 k", 1000f, 16000f, _app.Stiffness, "0",
                v => _app.SetStiffness(v));
            UI.UIKit.SliderRow(_content, "弹簧阻尼", 0.1f, 2f, _app.SpringDamping, "0.00",
                v => _app.SetSpringDamping(v));
            UI.UIKit.SliderRow(_content, "空气阻力", 0f, 0.5f, _app.AirDrag, "0.00",
                v => _app.SetAirDrag(v));
            UI.UIKit.SliderRow(_content, "重力加速度", 0f, 20f, _app.GravityStrength, "0.0",
                v => _app.SetGravity(v));

            UI.UIKit.ToggleRow(_content, "绳子自碰撞", _app.SelfCollision, v => _app.SetSelfCollision(v));

            UI.UIKit.SectionTitle(_content, "参数预设");
            AddChips(new[] { "课堂经典", "软绳", "钢丝" }, _app.RopePresetIndex, i => _app.ApplyRopePreset(i));

            UI.UIKit.SectionTitle(_content, "操作");
            AddActionRow("剪断中间", () => { _app.CutRope(); }, "重置绳索", () => { _app.ResetRope(); });

            UI.UIKit.Hint(_content,
                "抓取：左键按住绳索任意一点甩动。\n剪断：Shift + 左键快速划过绳身。\n张力热力图会随受力实时变化，可对比三种预设的松紧程度。",
                12);
        }

        private void BuildParticleContent()
        {
            UI.UIKit.SectionTitle(_content, "粒子预设");
            AddChips(new[] { "火焰", "喷泉", "星云", "烟花", "瀑布" }, (int)_app.CurrentPreset,
                i => _app.SetParticlePreset((ParticlePreset)i));

            UI.UIKit.SectionTitle(_content, "生成参数");
            UI.UIKit.SliderRow(_content, "每秒发射", 1000f, 25000f, _app.ParticleCfg.EmissionRate, "0",
                v => _app.SetEmissionRate(v));
            UI.UIKit.SliderRow(_content, "尺寸倍率", 0.4f, 2.4f, _app.ParticleSizeScale, "0.00",
                v => _app.SetParticleSizeScale(v));
            UI.UIKit.SliderRow(_content, "生命倍率", 0.4f, 2.5f, _app.ParticleLifeScale, "0.00",
                v => _app.SetParticleLifeScale(v));
            UI.UIKit.SliderRow(_content, "湍流强度", 0f, 3f, _app.ParticleCfg.Turbulence, "0.00",
                v => _app.SetTurbulence(v));

            UI.UIKit.SectionTitle(_content, "力场");
            AddChips(new[] { "关闭", "吸引", "排斥" }, _app.AttractMode, i => _app.SetAttractMode(i));
            UI.UIKit.ToggleRow(_content, "涡旋力场", _app.Vortex, v => _app.SetVortex(v));

            UI.UIKit.SectionTitle(_content, "计算后端");
            AddChips(new[] { "GPU 十万级", "CPU 两万级" }, _app.UseGpu ? 0 : 1, i => _app.SetBackend(i == 0));

            var row = UI.UIKit.NewRect(_content, "按钮行");
            UI.UIKit.LayoutHeight(row, 38f);
            var reset = UI.UIKit.Button(row, "重置", "重置粒子", UI.UIKit.Alpha(UI.UIKit.Accent, 0.16f), UI.UIKit.Accent,
                () => _app.ResetParticles(), 14);
            UI.UIKit.TopLeft((RectTransform)reset.transform, 0f, 0f, 172f, 36f);

            UI.UIKit.Hint(_content,
                "鼠标：按住左键在场景里拖动，按当前力场模式吸引或排斥粒子。\n后端：GPU 走 Compute Shader，CPU 为后备实现，可用来做性能对照。",
                12);
        }

        private void BuildCoupledContent()
        {
            UI.UIKit.SectionTitle(_content, "耦合剧场");
            var info = UI.UIKit.Label(_content,
                "粒子从地面向上喷射，持续吹动上方的绳索；绳索被甩动时又会把附近的粒子带出涡流。\n\n建议把时间倍率调到 0.2×，观察尾流的形成。",
                12, UI.UIKit.Dim);
            info.lineSpacing = 1.35f;
            UI.UIKit.LayoutHeight(info, 96f);

            UI.UIKit.SliderRow(_content, "粒子对绳的推力", 0f, 3f, _app.ParticleCfg.RopeFlowStrength, "0.00",
                v => _app.SetCouplingStrength(v));
            UI.UIKit.SliderRow(_content, "喷流强度", 5000f, 25000f, _app.ParticleCfg.EmissionRate, "0",
                v => _app.SetCoupledJet(v));

            var row = UI.UIKit.NewRect(_content, "按钮行");
            UI.UIKit.LayoutHeight(row, 38f);
            var reset = UI.UIKit.Button(row, "重置", "重置场景", UI.UIKit.PanelSoft, UI.UIKit.TextColor,
                () => { _app.ResetAll(); }, 14);
            UI.UIKit.TopLeft((RectTransform)reset.transform, 0f, 0f, 172f, 36f);
            var cut = UI.UIKit.Button(row, "剪断", "剪断绳索", UI.UIKit.PanelSoft, UI.UIKit.TextColor,
                () => _app.CutRope(), 14);
            UI.UIKit.TopLeft((RectTransform)cut.transform, 180f, 0f, 172f, 36f);

            UI.UIKit.Hint(_content,
                "耦合是双向的：粒子速度经 GPU 回读后作为风场作用于绳索；绳索各节点的速度又作为拖曳力推给粒子。",
                12);
        }

        private void AddNodeStepper()
        {
            var row = UI.UIKit.NewRect(_content, "质点数量");
            UI.UIKit.LayoutHeight(row, 48f);

            var label = UI.UIKit.Label(row, "质点数量", 15, UI.UIKit.TextColor);
            UI.UIKit.TopLeft(label.rectTransform, 0f, 2f, 180f, 24f);

            var minus = UI.UIKit.Button(row, "减", "−", UI.UIKit.PanelSoft, UI.UIKit.TextColor,
                () => { _app.SetNodeCount(_app.NodeCount - 10); RebuildContent(); }, 18);
            UI.UIKit.TopLeft((RectTransform)minus.transform, 214f, 0f, 36f, 34f);

            var value = UI.UIKit.Label(row, _app.NodeCount.ToString(), 15, UI.UIKit.Accent, TextAnchor.MiddleCenter);
            UI.UIKit.TopLeft(value.rectTransform, 254f, 0f, 74f, 34f);

            var plus = UI.UIKit.Button(row, "加", "+", UI.UIKit.PanelSoft, UI.UIKit.TextColor,
                () => { _app.SetNodeCount(_app.NodeCount + 10); RebuildContent(); }, 18);
            UI.UIKit.TopLeft((RectTransform)plus.transform, 332f, 0f, 36f, 34f);
        }

        private void AddChips(string[] labels, int active, Action<int> onClick)
        {
            int rows = Mathf.CeilToInt(labels.Length / 3f);
            for (int r = 0; r < rows; r++)
            {
                var row = UI.UIKit.NewRect(_content, "预设行");
                UI.UIKit.LayoutHeight(row, 38f);
                int start = r * 3;
                int count = Mathf.Min(3, labels.Length - start);
                for (int c = 0; c < count; c++)
                {
                    int index = start + c;
                    var chip = UI.UIKit.Chip(row, labels[index], index == active, () =>
                    {
                        onClick(index);
                        RebuildContent();
                    });
                    UI.UIKit.TopLeft((RectTransform)chip.transform, c * 120f, 0f, 112f, 36f);
                }
            }
        }

        private void AddActionRow(string leftLabel, Action leftAction, string rightLabel, Action rightAction)
        {
            var row = UI.UIKit.NewRect(_content, "按钮行");
            UI.UIKit.LayoutHeight(row, 38f);

            var left = UI.UIKit.Button(row, "左", leftLabel, UI.UIKit.Alpha(UI.UIKit.Accent, 0.16f), UI.UIKit.Accent,
                () => leftAction(), 14);
            UI.UIKit.TopLeft((RectTransform)left.transform, 0f, 0f, 172f, 36f);

            var right = UI.UIKit.Button(row, "右", rightLabel, UI.UIKit.PanelSoft, UI.UIKit.TextColor,
                () => rightAction(), 14);
            UI.UIKit.TopLeft((RectTransform)right.transform, 180f, 0f, 172f, 36f);
        }

        // ------------------------------------------------------------ 刷新

        public void OnModeChanged(PlaygroundMode mode)
        {
            UpdateTabs();
            UpdateHint();
            if (_modeText != null) _modeText.text = "模式 · " + _app.ModeName;
            RebuildContent();
        }

        private void UpdateTabs()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool active = (int)_app.Mode == i;
                UI.UIKit.SetButtonColor(_tabs[i],
                    active ? UI.UIKit.Alpha(UI.UIKit.Accent, 0.18f) : UI.UIKit.PanelSoft,
                    active ? UI.UIKit.Accent : UI.UIKit.Dim);
            }
        }

        private void UpdateHint()
        {
            if (_hintText == null) return;
            _hintText.text = Hints[(int)_app.Mode];
        }

        public void Tick(float dt)
        {
            _tick += dt;
            if (_tick < 0.12f) return;
            _tick = 0f;
            RefreshImmediate();
        }

        public void RefreshImmediate()
        {
            if (_app == null) return;

            _smoothFps = Mathf.Lerp(_smoothFps <= 0f ? _app.Fps : _smoothFps, _app.Fps, 0.35f);
            if (_fpsValue != null) _fpsValue.text = _smoothFps.ToString("0");
            if (_nodeValue != null) _nodeValue.text = _app.NodeTotal.ToString();
            if (_particleValue != null)
            {
                int n = _app.ParticleActive;
                _particleValue.text = n >= 10000 ? (n / 10000f).ToString("0.0") + " 万" : n.ToString();
            }
            if (_tensionValue != null) _tensionValue.text = _app.MaxTension.ToString("0") + " N";
            if (_strainValue != null) _strainValue.text = (_app.MaxStrain * 100f).ToString("0.0") + " %";
            if (_cutValue != null) _cutValue.text = _app.CutCount > 0 ? _app.CutCount + " 处" : "完整";
            if (_modeText != null) _modeText.text = "模式 · " + _app.ModeName;

            if (_pauseLabel != null) _pauseLabel.text = _app.SimPaused ? "继续" : "暂停";
            if (_graph != null) _graph.SetVerticesDirty();
        }
    }
}


