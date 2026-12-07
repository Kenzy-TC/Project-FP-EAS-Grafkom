using System;
using UnityEngine;
using UnityEngine.UI;

namespace SkywardObservatory
{
    /// <summary>[Tambahan] Screen-space HUD: crosshair, interaction prompt (PromptContainer/PromptText from the guide),
    /// weather label, toast messages, info panel, help / pause panel, perf overlay, telescope scope mask,
    /// cinematic letterbox and a full-screen fade. Built once by the editor (Hud.Build) and saved in the scene.</summary>
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        public GameObject promptContainer; public Text promptText;
        public Image crosshair;
        public Text weatherLabel, toastText, perfText;
        public CanvasGroup toastGroup;
        public GameObject infoPanel; public Text infoTitle, infoBody;
        public GameObject helpPanel, pausePanel, scopeMask, perfPanel;
        public RectTransform letterTop, letterBottom;
        public Image fade;

        public bool InfoOpen => infoPanel && infoPanel.activeSelf;
        private Action _onInfoClose;
        private int _infoOpenFrame;
        private float _toastTimer, _letter, _letterTarget;

        private void Awake()
        {
            Instance = this;
            if (infoPanel) infoPanel.SetActive(false);
            if (helpPanel) helpPanel.SetActive(false);
            if (pausePanel) pausePanel.SetActive(false);
            if (scopeMask) scopeMask.SetActive(false);
            if (perfPanel) perfPanel.SetActive(false);
            if (toastGroup) toastGroup.alpha = 0f;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (toastGroup)
            {
                _toastTimer -= dt;
                toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, _toastTimer > 0f ? 1f : 0f, dt * 3f);
            }
            _letter = Mathf.MoveTowards(_letter, _letterTarget, dt * 1.5f);
            if (letterTop) letterTop.sizeDelta = new Vector2(0f, 110f * _letter);
            if (letterBottom) letterBottom.sizeDelta = new Vector2(0f, 110f * _letter);

            if (InfoOpen && Time.frameCount > _infoOpenFrame + 1 &&
                (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(0)))
            {
                if (Input.GetKeyDown(KeyCode.Escape)) GameManager.EscConsumedFrame = Time.frameCount;
                CloseInfo();
            }
        }

        public void Toast(string msg, float seconds = 3.5f)
        {
            if (!toastText) return;
            toastText.text = msg; _toastTimer = seconds;
        }

        public void SetWeather(string label, Color c)
        {
            if (!weatherLabel) return;
            weatherLabel.text = label; weatherLabel.color = c;
        }

        public void ShowInfo(string title, string body, Action onClose)
        {
            if (!infoPanel) return;
            infoTitle.text = title; infoBody.text = body; _onInfoClose = onClose;
            infoPanel.SetActive(true); _infoOpenFrame = Time.frameCount;
            PlayerInteraction.Locked = true;
            var p = FindAnyObjectByType<FirstPersonController>(); if (p) p.inputLocked = true;
            if (crosshair) crosshair.enabled = false;
        }

        public void CloseInfo()
        {
            infoPanel.SetActive(false);
            PlayerInteraction.Locked = false;
            var p = FindAnyObjectByType<FirstPersonController>(); if (p) p.inputLocked = false;
            if (crosshair) crosshair.enabled = true;
            _onInfoClose?.Invoke(); _onInfoClose = null;
        }

        public void ShowScope(bool on)
        {
            if (scopeMask) scopeMask.SetActive(on);
            if (crosshair) crosshair.enabled = !on;
        }

        public void SetLetterbox(bool on) { _letterTarget = on ? 1f : 0f; if (crosshair) crosshair.enabled = !on; }
        public void SetFade(float a) { if (fade) { fade.color = new Color(0, 0, 0, a); fade.enabled = a > 0.001f; } }
        public void ToggleHelp() { if (helpPanel) helpPanel.SetActive(!helpPanel.activeSelf); }
        public void ShowPause(bool on) { if (pausePanel) pausePanel.SetActive(on); }
        public void TogglePerf() { if (perfPanel) perfPanel.SetActive(!perfPanel.activeSelf); }
        public bool PerfVisible => perfPanel && perfPanel.activeSelf;
        public void SetPerf(string s) { if (perfText) perfText.text = s; }
        public void SetVisible(bool on) { GetComponent<Canvas>().enabled = on; }

        // ------------------------------------------------------------------ builder (called from the editor)
        public const string HelpText =
            "<b>KONTROL</b>\n" +
            "W A S D  : berjalan        Shift : lari        Spasi : lompat\n" +
            "Mouse    : melihat         E / Klik kiri : interaksi\n" +
            "1 / 2 / 3 : pintasan cuaca (Cerah / Hujan / Angin)\n" +
            "C : kamera sinematik       H : bantuan ini\n" +
            "F3 : statistik performa    F4 : SRP Batcher on/off\n" +
            "F5 : preset grafis Ultra / Performance\n" +
            "F12 : screenshot           R : kembali ke dermaga\n" +
            "Esc : jeda / keluar dari teleskop & panel";

        public static Hud Build(Transform parent, Font font, Sprite round)
        {
            var go = new GameObject("Canvas_HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            var hud = go.AddComponent<Hud>();
            var rt = (RectTransform)go.transform;

            hud.scopeMask = Panel(rt, "ScopeMask", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0)).gameObject;
            var ring = Img(hud.scopeMask.transform, "ScopeRing", round, new Color(0.02f, 0.03f, 0.04f, 0.0f));
            Anchor(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(980, 980));
            var reticleH = Img(hud.scopeMask.transform, "ReticleH", null, new Color(0.6f, 0.95f, 1f, 0.5f));
            Anchor(reticleH.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260, 2));
            var reticleV = Img(hud.scopeMask.transform, "ReticleV", null, new Color(0.6f, 0.95f, 1f, 0.5f));
            Anchor(reticleV.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2, 260));

            hud.crosshair = Img(rt, "Crosshair", round, new Color(1f, 1f, 1f, 0.85f));
            Anchor(hud.crosshair.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8));

            // PromptContainer / PromptText (nama sesuai panduan Langkah 3)
            var pc = Panel(rt, "PromptContainer", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.03f, 0.06f, 0.08f, 0.62f));
            Anchor(pc, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(560, 52));
            hud.promptContainer = pc.gameObject;
            hud.promptText = Txt(pc, "PromptText", font, 26, TextAnchor.MiddleCenter, new Color(0.9f, 0.98f, 1f));
            Stretch(hud.promptText.rectTransform, 8);

            hud.weatherLabel = Txt(rt, "WeatherLabel", font, 26, TextAnchor.UpperLeft, Color.white);
            Anchor(hud.weatherLabel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(330, -40), new Vector2(600, 40));
            var hint = Txt(rt, "HintLabel", font, 18, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.6f));
            hint.text = "[H] Bantuan   [C] Sinematik   [Esc] Jeda";
            Anchor(hint.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(330, -74), new Vector2(600, 30));

            var toast = Panel(rt, "Toast", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Color(0.03f, 0.06f, 0.08f, 0.7f));
            Anchor(toast, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(900, 56));
            hud.toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            hud.toastText = Txt(toast, "ToastText", font, 24, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.78f));
            Stretch(hud.toastText.rectTransform, 8);

            var info = Panel(rt, "InfoPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.04f, 0.07f, 0.09f, 0.88f));
            Anchor(info, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980, 560));
            hud.infoPanel = info.gameObject;
            hud.infoTitle = Txt(info, "Title", font, 38, TextAnchor.UpperLeft, new Color(1f, 0.82f, 0.55f));
            Anchor(hud.infoTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -50), new Vector2(-80, 60));
            hud.infoBody = Txt(info, "Body", font, 24, TextAnchor.UpperLeft, new Color(0.9f, 0.95f, 0.97f));
            Anchor(hud.infoBody.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, -30), new Vector2(-80, -170));
            var close = Txt(info, "CloseHint", font, 20, TextAnchor.LowerRight, new Color(1, 1, 1, 0.55f));
            close.text = "[E] / [Esc] tutup";
            Anchor(close.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 30), new Vector2(-80, 40));

            var help = Panel(rt, "HelpPanel", new Vector2(1, 1), new Vector2(1, 1), new Color(0.03f, 0.06f, 0.08f, 0.78f));
            Anchor(help, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-400, -200), new Vector2(760, 330));
            hud.helpPanel = help.gameObject;
            var ht = Txt(help, "HelpText", font, 21, TextAnchor.UpperLeft, Color.white); ht.text = HelpText; Stretch(ht.rectTransform, 22);

            hud.perfPanel = Panel(rt, "PerfPanel", new Vector2(0, 0), new Vector2(0, 0), new Color(0, 0, 0, 0.6f)).gameObject;
            Anchor((RectTransform)hud.perfPanel.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(220, 170), new Vector2(400, 300));
            hud.perfText = Txt(hud.perfPanel.transform, "PerfText", font, 19, TextAnchor.UpperLeft, new Color(0.7f, 1f, 0.75f));
            Stretch(hud.perfText.rectTransform, 14);

            hud.letterTop = Panel(rt, "LetterboxTop", new Vector2(0, 1), new Vector2(1, 1), Color.black);
            hud.letterTop.pivot = new Vector2(0.5f, 1f); hud.letterTop.anchoredPosition = Vector2.zero; hud.letterTop.sizeDelta = Vector2.zero;
            hud.letterBottom = Panel(rt, "LetterboxBottom", new Vector2(0, 0), new Vector2(1, 0), Color.black);
            hud.letterBottom.pivot = new Vector2(0.5f, 0f); hud.letterBottom.anchoredPosition = Vector2.zero; hud.letterBottom.sizeDelta = Vector2.zero;

            var pause = Panel(rt, "PausePanel", Vector2.zero, Vector2.one, new Color(0.02f, 0.03f, 0.05f, 0.82f));
            hud.pausePanel = pause.gameObject;
            var pt = Txt(pause, "PauseTitle", font, 64, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.55f));
            pt.text = "Skyward Botanical Observatory";
            Anchor(pt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1400, 90));
            var pb = Txt(pause, "PauseBody", font, 26, TextAnchor.UpperCenter, Color.white);
            pb.text = HelpText + "\n\n<b>[Esc] lanjut      [Q] keluar</b>";
            Anchor(pb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1100, 480));

            hud.fade = Img(rt, "Fade", null, new Color(0, 0, 0, 0)); Stretch(hud.fade.rectTransform, 0);
            hud.fade.raycastTarget = false; hud.fade.enabled = false;
            return hud;
        }

        private static RectTransform Panel(Transform p, string name, Vector2 aMin, Vector2 aMax, Color c)
        {
            var img = Img(p, name, null, c);
            img.rectTransform.anchorMin = aMin; img.rectTransform.anchorMax = aMax;
            img.rectTransform.offsetMin = Vector2.zero; img.rectTransform.offsetMax = Vector2.zero;
            return img.rectTransform;
        }

        private static Image Img(Transform p, string name, Sprite s, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(p, false);
            var img = go.GetComponent<Image>(); img.sprite = s; img.color = c; img.raycastTarget = false;
            return img;
        }

        private static Text Txt(Transform p, string name, Font f, int size, TextAnchor a, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(p, false);
            var t = go.GetComponent<Text>(); t.font = f; t.fontSize = size; t.alignment = a; t.color = c;
            t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            go.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
            return t;
        }

        private static void Anchor(RectTransform r, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        { r.anchorMin = aMin; r.anchorMax = aMax; r.anchoredPosition = pos; r.sizeDelta = size; }

        private static void Stretch(RectTransform r, float pad)
        { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad); }
    }
}
