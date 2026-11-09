using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Vlliards.Desktop;
using UnityEngine.InputSystem;

namespace Vlliards.App
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LoungeDiscGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            mesh.AddVert(r.center, color, new Vector2(.5f, .5f));
            for (int i = 0; i <= 48; i++)
            {
                float a = i * Mathf.PI * 2 / 48;
                mesh.AddVert(r.center + new Vector2(Mathf.Cos(a) * r.width, Mathf.Sin(a) * r.height) * .5f, color, Vector2.zero);
                if (i > 0) mesh.AddTriangle(0, i, i + 1);
            }
        }
    }

    // A mesh gradient keeps the title readable without a large texture download.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LoungeMenuGradient : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            float[] stops = { 0, .38f, .68f, 1 };
            float[] opacity = { .96f, .88f, .16f, .08f };
            for (int i = 0; i < stops.Length; i++)
            {
                float x = Mathf.Lerp(r.xMin, r.xMax, stops[i]);
                Color tint = new Color(.014f, .035f, .036f, opacity[i]);
                mesh.AddVert(new Vector3(x, r.yMin), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x, r.yMax), tint, Vector2.up);
                if (i == 0) continue;
                int n = i * 2;
                mesh.AddTriangle(n - 2, n - 1, n); mesh.AddTriangle(n, n - 1, n + 1);
            }
        }
    }

    public sealed partial class GameShellUI : MonoBehaviour
    {
        private GameShell shell;
        private TMP_FontAsset font;
        private static TMP_FontAsset japaneseFont;
        private Camera cameraView;
        private RectTransform safe, menu, hud, radar;
        private Image shade, energy, energyBackground;
        private TMP_Text target, clock, cpu, status, controls, movementHint, spinHint, toast, countText, goText;
        private readonly Image[] radarDots = new Image[11];
        private readonly TMP_Text[] worldLabels = new TMP_Text[11];
        private float goUntil;
        private CanvasGroup menuFade;
        private float menuOpenedAt;
        private Image opponentEnergy;
        private RectTransform titleColumn, titleRecord, titleSignature;
        private RectTransform contactDot;

        private static RectTransform Disc(Transform parent, string label, Color color, Vector2 position, float diameter)
        {
            var rect = Node(parent, label);
            Place(rect, Vector2.one * .5f, Vector2.one * .5f, position, Vector2.one * diameter);
            var graphic = rect.gameObject.AddComponent<LoungeDiscGraphic>();
            graphic.color = color; graphic.raycastTarget = false;
            return rect;
        }

        private static void Trim(RectTransform panel, Color accent)
        {
            var top = Image(panel, "Brass inlay", accent);
            top.raycastTarget = false;
            top.rectTransform.anchorMin = new Vector2(0, 1);
            top.rectTransform.anchorMax = Vector2.one;
            top.rectTransform.pivot = new Vector2(.5f, 1);
            top.rectTransform.sizeDelta = new Vector2(0, 2);
            var edge = panel.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(accent.r, accent.g, accent.b, .14f);
            edge.effectDistance = new Vector2(1, -1);
            edge.useGraphicAlpha = true;
        }

        private void LayoutTitle()
        {
            if (titleColumn == null) return;
            float scale = Mathf.Min(1, (safe.rect.height - 64) / 748f, (safe.rect.width - 64) / 580f);
            titleColumn.localScale = Vector3.one * Mathf.Max(.25f, scale);
            titleColumn.anchoredPosition = new Vector2(safe.rect.width < 1050 ? 32 : 76, 0);
            bool wide = safe.rect.width > 1100;
            if (titleRecord != null) titleRecord.gameObject.SetActive(wide);
            if (titleSignature != null) titleSignature.gameObject.SetActive(wide);
        }
        private Button firstButton;
        private Rect lastSafe;
        private int lastWidth, lastHeight;
        private static readonly Color Ink = new Color(.025f, .045f, .06f, .96f);
        private static readonly Color Panel = new Color(.045f, .075f, .095f, .94f);
        private static readonly Color Muted = new Color(.60f, .71f, .75f);
        private static readonly Color Gold = new Color(.88f, .71f, .43f);
        private static readonly Color Mint = new Color(.35f, .85f, .72f);
        private static readonly Color Red = new Color(1, .40f, .38f);
        private static readonly string[] Numbers = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };

        public void Initialize(GameShell owner, TMP_FontAsset uiFont, Camera view)
        {
            shell = owner; font = ResolveFont(uiFont); cameraView = view;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Game UI input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform);
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            var canvasObject = new GameObject("Game interface", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.layer = 5;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            safe = Node(canvasObject.transform, "Safe area"); Stretch(safe);
            hud = Node(safe, "Match HUD"); Stretch(hud);
            BuildHud();
            menu = Node(safe, "Menus"); Stretch(menu);
            menuFade = menu.gameObject.AddComponent<CanvasGroup>();
            shade = menu.gameObject.AddComponent<Image>(); shade.color = new Color(.01f, .025f, .04f, .66f);
            UpdateSafeArea();
            Canvas.ForceUpdateCanvases();
        }

        private static RectTransform Node(Transform parent, string name)
        {
            var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            node.gameObject.layer = 5;
            node.SetParent(parent, false);
            return node;
        }
        private static void Stretch(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset; rect.offsetMax = Vector2.one * -inset;
        }
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot;
            rect.anchoredPosition = position; rect.sizeDelta = size;
        }
        private static Image Image(Transform parent, string name, Color color)
        {
            var rect = Node(parent, name);
            var image = rect.gameObject.AddComponent<Image>(); image.color = color;
            return image;
        }
        private static TMP_FontAsset ResolveFont(TMP_FontAsset preferred)
        {
            if (japaneseFont == null)
            {
                var source = Resources.Load<Font>("NotoSansCJKjp-Regular");
                if (source != null)
                {
                    japaneseFont = TMP_FontAsset.CreateFontAsset(source, 48, 5,
                        UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048,
                        AtlasPopulationMode.Dynamic, true);
                    japaneseFont.name = "Vlliards Japanese UI";
                }
                else Debug.LogError("Japanese UI font could not be loaded.");
            }
            var selected = preferred != null ? preferred : japaneseFont;
            if (selected == null) return TMP_Settings.defaultFontAsset;
            if (selected != japaneseFont && japaneseFont != null && !selected.fallbackFontAssetTable.Contains(japaneseFont))
                selected.fallbackFontAssetTable.Add(japaneseFont);
            return selected;
        }

        private TMP_Text Text(Transform parent, string value, float size = 24, Color? color = null, float height = 40)
        {
            var rect = Node(parent, value.Length > 20 ? value.Substring(0, 20) : value);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.fontSize = size; text.color = color ?? Color.white; text.text = value;
            text.enableAutoSizing = true; text.fontSizeMin = size * .65f; text.fontSizeMax = size;
            text.raycastTarget = false; text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            var layout = rect.gameObject.AddComponent<LayoutElement>(); layout.preferredHeight = height; layout.flexibleWidth = 1;
            return text;
        }
        private static void Height(Transform node, float height)
        {
            var layout = node.GetComponent<LayoutElement>() ?? node.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = height; layout.minHeight = 0; layout.flexibleHeight = 0;
        }
        private static RectTransform Stack(Transform parent, string name, int padding = 0, float gap = 12)
        {
            var rect = Node(parent, name);
            var group = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(padding, padding, padding, padding); group.spacing = gap;
            group.childForceExpandHeight = false; group.childControlHeight = true; group.childForceExpandWidth = true;
            return rect;
        }
        private static RectTransform Row(Transform parent, float height = 52)
        {
            var rect = Node(parent, "Row"); Height(rect, height);
            var group = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = 12; group.childForceExpandWidth = true; group.childControlWidth = true; group.childControlHeight = true;
            return rect;
        }
        private Button Button(Transform parent, string label, UnityEngine.Events.UnityAction action, bool primary = false, float height = 54)
        {
            var background = Image(parent, label, primary ? Gold : new Color(.10f, .17f, .21f)); Height(background.transform, height);
            var button = background.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f); colors.pressedColor = new Color(.8f, .8f, .8f);
            button.colors = colors;
            button.targetGraphic = background;
            colors.fadeDuration = .12f; button.colors = colors;
            Trim(background.rectTransform, primary ? new Color(1, .91f, .65f, .7f) : new Color(.5f, .73f, .7f, .25f));
            button.onClick.AddListener(() => { shell.Audio.Click(); action(); });
            var text = Text(background.transform, label, primary ? 25 : 23, primary ? Ink : Color.white);
            Stretch(text.rectTransform, 8); text.alignment = TextAlignmentOptions.Center;
            if (firstButton == null) firstButton = button;
            var layout = background.gameObject.GetComponent<LayoutElement>(); layout.flexibleWidth = 1;
            return button;
        }
        private RectTransform Card(string heading, string subheading, float width = 860, float height = 690)
        {
            var background = Image(menu, heading, Panel);
            Trim(background.rectTransform, Gold);
            Place(background.rectTransform, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero,
                new Vector2(Mathf.Min(width, safe.rect.width - 48), Mathf.Min(height, safe.rect.height - 48)));
            var content = Stack(background.transform, "Content", 32, 14); Stretch(content);
            var title = Text(content, heading, 38, Color.white, 58); title.fontStyle = FontStyles.Bold;
            if (!string.IsNullOrEmpty(subheading)) Text(content, subheading, 20, Muted, 52);
            return content;
        }

        public void Show(GameScreen screen)
        {
            // Language changes update labels without destroying the live HUD.
            controls.text = GameLanguage.Text("長押し → 離して発射");
            movementHint.text = GameLanguage.Text("WASD 移動   マウス 視点\nSpace 発射   Esc 一時停止");
            firstButton = null;
            menuOpenedAt = Time.unscaledTime;
            menuFade.alpha = shell.Preferences.reduceMotion ? 1 : 0;
            for (int i = menu.childCount - 1; i >= 0; i--) { var child = menu.GetChild(i).gameObject; child.SetActive(false); Destroy(child); }
            countText = null;
            menu.gameObject.SetActive(screen != GameScreen.Playing);
            hud.gameObject.SetActive(screen == GameScreen.Playing || screen == GameScreen.Countdown || screen == GameScreen.Paused);
            shade.color = new Color(.01f, .025f, .04f, screen == GameScreen.Title ? .22f : screen == GameScreen.Countdown ? .18f : .76f);
            switch (screen)
            {
                case GameScreen.Title: BuildTitle(); break;
                case GameScreen.MatchSetup: BuildSetup(); break;
                case GameScreen.Countdown: BuildCountdown(); break;
                case GameScreen.Paused: BuildPause(); break;
                case GameScreen.Results: BuildResults(); break;
                case GameScreen.Options: BuildOptions(); break;
                case GameScreen.Help: BuildHelp(); break;
                case GameScreen.Records: BuildRecords(); break;
                case GameScreen.Credits: BuildCredits(); break;
                case GameScreen.Confirm: BuildConfirm(); break;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(screen == GameScreen.Playing ? null : firstButton != null ? firstButton.gameObject : null);
        }

        private void BuildHud()
        {
            bool touch = Application.isMobilePlatform || Touchscreen.current != null;
            if (touch)
            {
                var lookPad = Image(hud, "Drag to aim", Color.clear);
                Stretch(lookPad.rectTransform);
                lookPad.gameObject.AddComponent<MobileControlPad>().kind = MobileControlPad.PadKind.Look;
            }
            var left = Image(hud, "Target panel", Panel);
            Trim(left.rectTransform, Gold);
            Place(left.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -26), new Vector2(260, 126));
            var stack = Stack(left.transform, "Target", 18, 2); Stretch(stack);
            Text(stack, "NEXT TARGET", 14, Muted, 20).characterSpacing = 3;
            target = Text(stack, "1", 42, Gold, 54);
            clock = Text(stack, "00:00", 18, Muted, 26);
            var right = Image(hud, "CPU state", Panel);
            Trim(right.rectTransform, Mint);
            Place(right.rectTransform, Vector2.one, Vector2.one, new Vector2(-26, -26), new Vector2(280, 104));
            stack = Stack(right.transform, "CPU", 18, 8); Stretch(stack);
            Text(stack, "OPPONENT", 14, Muted, 20).characterSpacing = 3;
            cpu = Text(stack, "READY", 23, Mint, 38);
            var opponentTrack = Image(right.transform, "Opponent preparation track", new Color(.1f, .2f, .22f));
            Place(opponentTrack.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(244, 3));
            opponentEnergy = Image(opponentTrack.transform, "Opponent preparation", Mint); Stretch(opponentEnergy.rectTransform);
            var bottom = Image(hud, "Player state", Panel);
            Trim(bottom.rectTransform, Mint);
            Place(bottom.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 26), new Vector2(420, 94));
            status = Text(bottom.transform, "READY", 23, Mint);
            Place(status.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(384, 34)); status.alignment = TextAlignmentOptions.Center;
            energyBackground = Image(bottom.transform, "Charge track", new Color(.12f, .22f, .26f));
            Place(energyBackground.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 32), new Vector2(372, 5));
            energy = Image(energyBackground.transform, "Charge", Mint); Stretch(energy.rectTransform);
            controls = Text(bottom.transform, Vlliards.App.GameLanguage.Text("長押し → 離して発射"), 15, Muted);
            Place(controls.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 5), new Vector2(390, 24)); controls.alignment = TextAlignmentOptions.Center;
            var reticle = Text(hud, "+", 26, Color.white); Place(reticle.rectTransform, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(30, 36)); reticle.alignment = TextAlignmentOptions.Center;
            reticle.name = "Crosshair";
            var toastBackground = Image(hud, "Notice", Panel);
            Trim(toastBackground.rectTransform, Gold);
            Place(toastBackground.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -26), new Vector2(620, 65));
            toast = Text(toastBackground.transform, "", 20, Gold); Stretch(toast.rectTransform, 10); toast.alignment = TextAlignmentOptions.Center;
            var pause = Button(hud, "Ⅱ", shell.Pause, false, 44);
            Place(pause.GetComponent<RectTransform>(), new Vector2(0, 0), Vector2.zero, new Vector2(26, 26), new Vector2(56, 48));
            movementHint = Text(hud, Vlliards.App.GameLanguage.Text("WASD 移動   マウス 視点\nSpace 発射   Esc 一時停止"), 15, Muted, 54);
            Place(movementHint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(96, 25), new Vector2(290, 48));
            movementHint.gameObject.SetActive(!touch);
            spinHint = Text(hud, "", 15, Gold, 48);
            Place(spinHint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(96, 84), new Vector2(330, 48));
            spinHint.gameObject.SetActive(!touch);
            if (touch)
            {
                var movePad = Image(hud, "Move pad", Panel);
                Place(movePad.rectTransform, Vector2.zero, Vector2.zero, new Vector2(28, 90), new Vector2(170, 170));
                movePad.gameObject.AddComponent<MobileControlPad>().kind = MobileControlPad.PadKind.Move;
                var moveLabel = Text(movePad.transform, "↔\n↕", 38, Gold); Stretch(moveLabel.rectTransform); moveLabel.alignment = TextAlignmentOptions.Center;
                var shootPad = Image(hud, "Hold and release shot", Gold);
                Place(shootPad.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 28), new Vector2(170, 150));
                shootPad.gameObject.AddComponent<MobileControlPad>().kind = MobileControlPad.PadKind.Shoot;
                var shootLabel = Text(shootPad.transform, "SHOT\nHOLD / RELEASE", 22, Ink); Stretch(shootLabel.rectTransform, 12); shootLabel.alignment = TextAlignmentOptions.Center;
                var spinPad = Image(hud, "Cue contact point", Panel);
                Place(spinPad.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 192), new Vector2(130, 110));
                spinPad.gameObject.AddComponent<MobileControlPad>().kind = MobileControlPad.PadKind.Spin;
                var spinLabel = Text(spinPad.transform, "SPIN\n+", 24, Gold); Stretch(spinLabel.rectTransform); spinLabel.alignment = TextAlignmentOptions.Center;
            }
            var radarImage = Image(hud, "Table radar", Panel); radar = radarImage.rectTransform;
            Trim(radar, Gold);
            Place(radar, Vector2.one, Vector2.one, new Vector2(-26, -146), new Vector2(140, 222));
            var cloth = Image(radar, "Radar cloth", new Color(.04f, .18f, .15f)); Stretch(cloth.rectTransform, 10);
            for (int side = -1; side <= 1; side += 2)
                for (int end = -1; end <= 1; end++)
                    Disc(radar, "Pocket", new Color(.01f, .02f, .02f), new Vector2(side * 58, end * 99), 10);
            if (!touch)
            {
                var spinFace = Disc(hud, "Cue contact display", new Color(.89f, .91f, .85f), Vector2.zero, 64);
                Place(spinFace, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-38, 38), Vector2.one * 64);
                Disc(spinFace, "Contact center", new Color(.32f, .40f, .38f), Vector2.zero, 4);
                contactDot = Disc(spinFace, "Selected contact", new Color(.72f, .25f, .12f), Vector2.zero, 10);
            }
            for (int i = 0; i < 11; i++)
            {
                radarDots[i] = Image(radar, "Ball marker", Color.white);
                Place(radarDots[i].rectTransform, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(7, 7));
                worldLabels[i] = Text(hud, "", 20, Color.white, 40);
                Place(worldLabels[i].rectTransform, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(130, 38));
                worldLabels[i].alignment = TextAlignmentOptions.Center;
                worldLabels[i].outlineWidth = .14f;
            }
            goText = Text(hud, "GO", 80, Gold, 120);
            Place(goText.rectTransform, new Vector2(.5f, .65f), Vector2.one * .5f, Vector2.zero, new Vector2(320, 120)); goText.alignment = TextAlignmentOptions.Center;
        }

        public void SetCountdown(string text) { if (countText != null) countText.text = text; }
        public void FlashGo() => goUntil = Time.unscaledTime + .7f;
        public void Tick(GameSnapshot state, GamePreferences settings)
        {
            UpdateSafeArea();
            menuFade.alpha = settings.reduceMotion ? 1 : Mathf.SmoothStep(0, 1, (Time.unscaledTime - menuOpenedAt) / .24f);
            LayoutTitle();
            if (!hud.gameObject.activeSelf) return;
            target.SetText("{0}", state.nextTarget);
            if (contactDot != null) contactDot.anchoredPosition = state.cueContactPoint * 32;
            spinHint.text = GameLanguage.English
                ? $"Contact X {state.cueContactPoint.x:0.00} / Y {state.cueContactPoint.y:0.00}\nArrow keys: spin / Backspace: center"
                : $"撞点 左右 {state.cueContactPoint.x:0.00} / 上下 {state.cueContactPoint.y:0.00}\n矢印キーで調整 / Backspaceで中央";
            clock.text = FormatTime(state.elapsed) + Vlliards.App.GameLanguage.Text("   入球 ") + state.pocketed;
            cpu.text = state.practice ? "PRACTICE" : state.cpuFreeze > 0 ? Vlliards.App.GameLanguage.Text("停止中 ") + state.cpuFreeze.ToString("0.0") + "s" : state.cpuAiming ? Vlliards.App.GameLanguage.Text("構え中 ") + Mathf.RoundToInt(state.cpuPreparation * 100) + "%" : state.cpuCooldown > 0 ? Vlliards.App.GameLanguage.Text("待機 ") + state.cpuCooldown.ToString("0.0") + "s" : "READY";
            cpu.color = state.cpuFreeze > 0 ? Red : state.cpuAiming ? Gold : Mint;
            opponentEnergy.color = cpu.color;
            opponentEnergy.rectTransform.anchorMax = new Vector2(state.practice ? 0 : state.cpuFreeze > 0 ? Mathf.Clamp01(1 - state.cpuFreeze / 5) : state.cpuAiming ? state.cpuPreparation : Mathf.Clamp01(1 - state.cpuCooldown / 3), 1);
            float fill = state.charging ? state.charge : state.playerFreeze > 0 ? 1 - state.playerFreeze / 5 : state.playerCooldown > 0 ? 1 - state.playerCooldown / 3 : 1;
            status.text = state.playerFreeze > 0 ? Vlliards.App.GameLanguage.Text("ファウル停止 ") + state.playerFreeze.ToString("0.0") + "s" : state.charging ? "CHARGE " + Mathf.RoundToInt(state.charge * 100) + "%" : state.playerCooldown > 0 ? "COOLDOWN " + state.playerCooldown.ToString("0.0") + "s" : Vlliards.App.GameLanguage.Text("READY / 発射できます");
            status.color = energy.color = state.playerFreeze > 0 ? Red : state.charging ? Gold : Mint;
            energy.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fill), 1);
            toast.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(state.notice)); toast.text = state.notice;
            radar.gameObject.SetActive(settings.showRadar);
            hud.Find("Crosshair").gameObject.SetActive(settings.showGuide);
            goText.gameObject.SetActive(shell.IsPlaying && Time.unscaledTime < goUntil);
            if (state.balls == null) return;
            for (int i = 0; i < radarDots.Length; i++)
            {
                bool visible = i < state.balls.Length && state.balls[i].visible;
                radarDots[i].gameObject.SetActive(visible);
                worldLabels[i].gameObject.SetActive(false);
                if (!visible) continue;
                var ball = state.balls[i];
                radarDots[i].rectTransform.anchoredPosition = new Vector2(ball.position.x / 8.6f * 120, (ball.position.z - .12f) / 14.8f * 202);
                radarDots[i].color = ball.number == 0 ? Color.white : ball.number < 0 ? state.cpuAiming ? Gold : Color.cyan : ball.number == state.nextTarget ? Gold : Muted;
                if (ball.number == 0) continue;
                Vector3 point = cameraView.WorldToViewportPoint(ball.position + Vector3.up * .38f);
                if (point.z <= cameraView.nearClipPlane || point.x < .03f || point.x > .97f || point.y < .05f || point.y > .95f) continue;
                var label = worldLabels[i]; label.gameObject.SetActive(true);
                label.rectTransform.anchoredPosition = new Vector2((point.x - .5f) * hud.rect.width, (point.y - .5f) * hud.rect.height);
                label.text = ball.number < 0 ? state.cpuAiming ? Vlliards.App.GameLanguage.Text("CPU 構え中") : "CPU" : Numbers[Mathf.Clamp(ball.number, 0, 9)];
                label.color = ball.number < 0 && state.cpuAiming ? Gold : Color.white;
            }
        }

        private void UpdateSafeArea()
        {
            if (safe == null || Screen.width == 0 || Screen.height == 0) return;
            Rect area = Screen.safeArea;
            if (area == lastSafe && lastWidth == Screen.width && lastHeight == Screen.height) return;
            lastSafe = area; lastWidth = Screen.width; lastHeight = Screen.height;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }
        public static string FormatTime(float seconds) => Mathf.FloorToInt(Mathf.Max(0, seconds) / 60).ToString("00") + ":" + (Mathf.FloorToInt(Mathf.Max(0, seconds)) % 60).ToString("00");
    }
}
