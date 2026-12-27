// Copied from FlightSheet 0.4.3 (KSPMods/FlightSheet/src/UI; there from Homestead 0.8.41, same author, GPL v3): the window kit of the
// Homestead windows, so this mod looks like them and does not need Homestead. A fix to the kit belongs in all copies
// (Homestead, NearbyTransfer, FlightSheet, ScanChecklist, LauncherRating, RelayFormation, ClipCheck).
using System.Collections.Generic;
using System.Linq;
using KSP.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LauncherRating.UI
{
    /// <summary>
    /// The canvas of the new Homestead windows: own Canvas under the game's UIMasterController, as KsmGui of Kerbalism
    /// (Unlicense) does it (todo/homestead-ui-design.md, «Чем рисовать»): the game's UI camera, layer 5, scale = the game's
    /// «UI scale» and follows its change. Lives as long as the UIMasterController (the whole game).
    /// </summary>
    public class HsCanvas : MonoBehaviour
    {
        static HsCanvas instance;

        /// <summary>The place of the canvas among the game's: over its applications and part windows, under its dialogs and tooltips
        /// (layers of their own). Kerbalism's canvas has the same two values, and so has every mod with this window kit.</summary>
        const string Layer = "ScreenMessages";
        const float Plane = 475f;

        public RectTransform Root { get; private set; }
        public Canvas Canvas { get; private set; }
        CanvasScaler scaler;
        GraphicRaycaster raycaster;

        /// <summary>The canvas; created on first use. Null before the game's UI exists (main menu loading).</summary>
        public static HsCanvas Get()
        {
            if (instance != null) return instance;
            if (UIMasterController.Instance == null) return null;
            instance = UIMasterController.Instance.gameObject.GetComponent<HsCanvas>()
                       ?? UIMasterController.Instance.gameObject.AddComponent<HsCanvas>();
            return instance;
        }

        public float Scale => scaler != null ? scaler.scaleFactor : 1;

        void Awake()
        {
            var go = new GameObject("LauncherRatingCanvas");
            Root = go.AddComponent<RectTransform>();
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.pixelPerfect = false;
            Canvas.worldCamera = UIMasterController.Instance.uiCamera;
            Canvas.sortingLayerName = Layer;
            Canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal
                                              | AdditionalCanvasShaderChannels.Tangent;
            Canvas.planeDistance = Plane;
            scaler = go.AddComponent<CanvasScaler>();
            scaler.scaleFactor = GameSettings.UI_SCALE;
            raycaster = go.AddComponent<GraphicRaycaster>();
            var group = go.AddComponent<CanvasGroup>();
            group.alpha = 1;
            group.blocksRaycasts = true;
            group.interactable = true;
            Root.SetParent(UIMasterController.Instance.transform, false);
            go.SetLayerRecursive(5, 0);
            Canvas.ForceUpdateCanvases();
            GameEvents.onUIScaleChange.Add(OnScaleChange);
            GameEvents.onHideUI.Add(OnHideUI);
            GameEvents.onShowUI.Add(OnShowUI);
            GameEvents.onGameSceneLoadRequested.Add(OnSceneChange);

            HsTooltip.Create(UIMasterController.Instance.tooltipCanvas.transform);
        }

        void OnDestroy()
        {
            GameEvents.onUIScaleChange.Remove(OnScaleChange);
            GameEvents.onHideUI.Remove(OnHideUI);
            GameEvents.onShowUI.Remove(OnShowUI);
            GameEvents.onGameSceneLoadRequested.Remove(OnSceneChange);
            if (instance == this) instance = null;
        }

        void OnScaleChange()
        {
            // the game says so at every «Apply» of its settings, the scale the same or not
            if (scaler == null || Mathf.Approximately(scaler.scaleFactor, GameSettings.UI_SCALE)) return;
            scaler.scaleFactor = GameSettings.UI_SCALE;
            // places are kept in units of the canvas: with a bigger scale an open window went past the edge
            foreach (var r in Root.GetComponentsInChildren<HsRefit>()) r.Window?.Rescaled();
        }

        /// <summary>F2: the game switches off its UI camera and its own canvases, not ours, and a window not drawn still took the
        /// clicks and the wheel. Nothing of ours is held while it is hidden: no lock of the controls, no hint, no field being typed into.</summary>
        void OnHideUI()
        {
            Switch(false);
            foreach (var l in Root.GetComponentsInChildren<HsWindowLock>()) l.Unlock();
            HsTooltip.Instance?.Hide();
            var events = EventSystem.current;
            var chosen = events != null ? events.currentSelectedGameObject : null;
            if (chosen != null && chosen.transform.IsChildOf(Root)) events.SetSelectedGameObject(null);
        }

        void OnShowUI() => Switch(true);

        /// <summary>A change of scene shows the game's interface again without onShowUI (UIMasterController.OnSceneChange).</summary>
        void OnSceneChange(GameScenes scene) => Switch(true);

        void Switch(bool on)
        {
            if (Canvas != null) Canvas.enabled = on;
            if (raycaster != null) raycaster.enabled = on;
        }

        /// <summary>Over the windows of the other mods with this kit: a window was shown or pressed. Without an order of their own the canvases are
        /// drawn one way and take the clicks another. They are found by their layer and plane, not by type: each mod has a
        /// copy of the kit. The top one gets 0, the order all had before, the rest go below it: the game's messages keep their place.</summary>
        public void Raise()
        {
            var all = new List<Canvas>();
            foreach (Transform t in UIMasterController.Instance.transform)
            {
                var c = t.GetComponent<Canvas>();
                if (c != null && c != UIMasterController.Instance.screenMessageCanvas && c.sortingLayerName == Layer && Mathf.Approximately(c.planeDistance, Plane)) all.Add(c);
            }
            if (all.All(c => c == Canvas || c.sortingOrder < Canvas.sortingOrder)) return;
            all = all.Where(c => c != Canvas).OrderBy(c => c.sortingOrder).ToList();
            for (int i = 0; i < all.Count; i++) all[i].sortingOrder = i - all.Count;
            Canvas.sortingOrder = 0;
        }
    }

    /// <summary>The one tooltip of the new windows: Spruce background, 12 Birch text, 300 wide (wrapped), follows the pointer.</summary>
    public class HsTooltip : MonoBehaviour
    {
        public static HsTooltip Instance { get; private set; }
        RectTransform top;
        TextMeshProUGUI text;
        bool visible;

        public static void Create(Transform parent)
        {
            if (Instance != null) return;
            var go = new GameObject("LauncherRatingTooltip");
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.pivot = new Vector2(0, 0);
            rt.sizeDelta = new Vector2(HsStyle.TooltipWidth, 0);
            go.AddComponent<CanvasRenderer>();
            var bg = go.AddComponent<Image>();
            bg.color = HsStyle.Spruce;
            bg.raycastTarget = false;
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(HsStyle.Step * 2, HsStyle.Step * 2, HsStyle.Step, HsStyle.Step);
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = v.childForceExpandHeight = false;
            var fit = go.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var tgo = new GameObject("text");
            tgo.AddComponent<RectTransform>().SetParent(rt, false);
            tgo.AddComponent<CanvasRenderer>();
            var t = tgo.AddComponent<TextMeshProUGUI>();
            t.font = HsStyle.Font;
            t.fontSize = HsStyle.SizeLabel;
            t.color = HsStyle.Birch;
            t.raycastTarget = false;
            t.enableWordWrapping = true;
            t.alignment = TextAlignmentOptions.TopLeft;

            go.SetLayerRecursive(5, 0);
            var tip = go.AddComponent<HsTooltip>();
            tip.top = rt;
            tip.text = t;
            Instance = tip;
            go.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Show(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            gameObject.SetActive(true);
            text.text = s;
            LayoutRebuilder.ForceRebuildLayoutImmediate(top);
            visible = true;
            Follow();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            visible = false;
        }

        void Update()
        {
            if (visible) Follow();
        }

        /// <summary>Over the pointer; no room there — under it; none there either (a long hint, a big scale) — as high as it fits: a text is never cut by the edge of the screen.</summary>
        void Follow()
        {
            var screen = ((RectTransform)top.parent).rect;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)top.parent, Input.mousePosition, UIMasterController.Instance.uiCamera, out Vector2 at);
            float w = top.rect.width, h = top.rect.height, x = Mathf.Max(screen.xMin, Mathf.Min(at.x - w / 2, screen.xMax - w)), y = at.y + 15;
            if (y + h > screen.yMax) y = at.y - 25 - h >= screen.yMin ? at.y - 25 - h : screen.yMax - h;
            top.localPosition = new Vector3(x, y, 0);
        }
    }

    /// <summary>Shows a tooltip while the pointer is over this object; the text may change while shown.</summary>
    public class HsTooltipArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        string text;
        bool over;

        public string Text
        {
            get => text;
            set
            {
                if (text == value) return;
                text = value;
                if (over)
                {
                    if (string.IsNullOrEmpty(text)) HsTooltip.Instance?.Hide();
                    else HsTooltip.Instance?.Show(text);
                }
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            over = true;
            if (!string.IsNullOrEmpty(text)) HsTooltip.Instance?.Show(text);
        }

        public void OnPointerExit(PointerEventData e)
        {
            over = false;
            HsTooltip.Instance?.Hide();
        }

        void OnDisable()
        {
            if (over) HsTooltip.Instance?.Hide();
            over = false;
        }
    }
}
