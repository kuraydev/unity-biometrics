using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using UnityBiometrics;
using UnityBiometrics.Demo;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

public sealed class BiometricsDemo : MonoBehaviour
{
    const string ResourceRoot = "BiometricsDemo/";
    const string ThemeKey = "UnityBiometrics.BiometricsDemo.Theme";
    const int FrameDelayMs = 32;
    const int HaloPeriodMs = 1400;

    static readonly string[] RingClasses = { "r-idle", "r-busy", "r-ok", "r-bad", "r-warn", "r-neutral" };
    static readonly string[] BadgeClasses = { "b-ok", "b-bad", "b-warn", "b-neutral" };
    static readonly string[] DotClasses = { "t-ok", "t-bad", "t-warn", "t-neutral" };

    static readonly CustomStyleProperty<Color> OkColor = new CustomStyleProperty<Color>("--b-success");
    static readonly CustomStyleProperty<Color> BadColor = new CustomStyleProperty<Color>("--b-danger");
    static readonly CustomStyleProperty<Color> WarnColor = new CustomStyleProperty<Color>("--b-warn");
    static readonly CustomStyleProperty<Color> NeutralColor = new CustomStyleProperty<Color>("--b-text-2");

    [SerializeField] string keyName = BiometricsDemoModel.DefaultKeyName;
    [SerializeField] AuthenticateOptions prompt = new AuthenticateOptions
    {
        Title = "Confirm it's you",
        Subtitle = "Biometrics demo",
        FallbackLabel = "Not now",
        TimeoutMs = 60000
    };

    readonly Dictionary<DemoTone, Color> toneColors = new Dictionary<DemoTone, Color>();

    BiometricsDemoModel model;
    GameObject host;
    PanelSettings panel;
    VisualElement root;
    VisualElement safe;
    VisualElement themeIcon;
    Label historyCount;
    Button status;
    VisualElement statusDot;
    VisualElement statusAlert;
    Label statusText;
    Label statusReason;
    VisualElement halo;
    Button ring;
    VisualElement glyph;
    Label heroTitle;
    Label heroSub;
    VisualElement opts;
    Button weak;
    Button passcode;
    Button cancel;
    VisualElement keyBadge;
    Label keyStatus;
    Button[] keyButtons;
    VisualElement keyAuthIcon;
    Button last;
    VisualElement lastDot;
    VisualElement lastGlyph;
    Label lastText;
    Label lastTime;
    VisualElement lastChev;
    VisualElement scrim;
    VisualElement sheet;
    VisualElement sheetPad;
    ScrollView list;
    IVisualElementScheduledItem haloLoop;
    DemoEntry popped;
    Rect appliedArea;
    Vector2 appliedSize;
    int logVersion;
    int listVersion = -1;
    bool dark;
    bool reduceMotion;
    bool historyOpen;
    Vector4? insetsOverride;

    public BiometricsDemoModel Model => model;
    public PanelSettings Panel => panel;
    public bool HistoryOpen => historyOpen;
    public Vector4? InsetsOverride
    {
        get => insetsOverride;
        set
        {
            insetsOverride = value;
            ApplyInsets();
        }
    }

    public bool ReduceMotion
    {
        get => reduceMotion;
        set
        {
            reduceMotion = value;
            ApplyMotion();
        }
    }

    public bool Dark
    {
        get => dark;
        set
        {
            dark = value;
            ApplyTheme();
        }
    }

    void Awake()
    {
        model = new BiometricsDemoModel(keyName, Application.platform == RuntimePlatform.Android);
        panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.name = "BiometricsDemoPanel";
        panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>(ResourceRoot + "BiometricsDemoTheme");
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.screenMatchMode = PanelScreenMatchMode.Expand;
        panel.referenceResolution = new Vector2Int(390, 844);
        host = new GameObject("BiometricsDemoUI");
        host.transform.SetParent(transform, false);
        host.SetActive(false);
        var document = host.AddComponent<UIDocument>();
        document.panelSettings = panel;
        document.visualTreeAsset = Resources.Load<VisualTreeAsset>(ResourceRoot + "BiometricsDemo");
        host.SetActive(true);
        Bind(document.rootVisualElement);
        dark = PlayerPrefs.HasKey(ThemeKey) ? PlayerPrefs.GetInt(ThemeKey) == 1 : SystemPrefersDark();
        reduceMotion = SystemReducesMotion();
        ApplyTheme();
        ApplyMotion();
        Render();
    }

    void Start()
    {
        RefreshStatus();
    }

    void OnDestroy()
    {
        if (host != null) Destroy(host);
        if (panel != null) Destroy(panel);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused || root == null) return;
        var motion = SystemReducesMotion();
        if (motion != reduceMotion) ReduceMotion = motion;
        if (PlayerPrefs.HasKey(ThemeKey)) return;
        var system = SystemPrefersDark();
        if (system != dark) Dark = system;
    }

    void Update()
    {
        if (root == null || root.panel == null) return;
        var size = root.panel.visualTree.layout.size;
        var area = Screen.safeArea;
        if (size == appliedSize && area == appliedArea) return;
        appliedSize = size;
        appliedArea = area;
        ApplyInsets();
    }

    public async void RefreshStatus()
    {
        var availability = await Biometrics.GetAvailabilityAsync(model.Strength);
        model.Availability = availability;
        model.Key = await Biometrics.GetEnrollmentKeyStatusAsync(model.KeyName);
        Render();
    }

    public void CheckAvailability()
    {
        Run(BiometricsDemoModel.CheckAvailability, async () =>
        {
            var availability = await Biometrics.GetAvailabilityAsync(model.Strength);
            model.Availability = availability;
            Write(BiometricsDemoModel.AvailabilityEntry(Now(), availability), availability.ToString());
        });
    }

    public void Authenticate()
    {
        Run(BiometricsDemoModel.Authenticate, () => RunPrompt(false));
    }

    public void AuthenticateWithKey()
    {
        Run(BiometricsDemoModel.AuthenticateWithKey, () => RunPrompt(true));
    }

    public void CreateKey()
    {
        Run(BiometricsDemoModel.CreateKey, async () =>
        {
            var watch = Stopwatch.StartNew();
            var result = await Biometrics.CreateEnrollmentKeyAsync(model.KeyName, model.KeyOptions(prompt));
            Write(DemoEntry.FromResult(BiometricsDemoModel.CreateKey, Now(), result, watch.Elapsed.TotalSeconds), result.ToString());
            model.Key = await Biometrics.GetEnrollmentKeyStatusAsync(model.KeyName);
        });
    }

    public void CheckKey()
    {
        Run(BiometricsDemoModel.KeyStatus, async () =>
        {
            var key = await Biometrics.GetEnrollmentKeyStatusAsync(model.KeyName);
            model.Key = key;
            Write(BiometricsDemoModel.KeyStatusEntry(Now(), key), key.ToString());
        });
    }

    public void DeleteKey()
    {
        Run(BiometricsDemoModel.DeleteKey, async () =>
        {
            await Biometrics.DeleteEnrollmentKeyAsync(model.KeyName);
            Write(BiometricsDemoModel.DeletedEntry(Now()), "Deleted");
            model.Key = await Biometrics.GetEnrollmentKeyStatusAsync(model.KeyName);
        });
    }

    public void CancelPrompt()
    {
        if (model.IsBusy) Biometrics.Cancel();
    }

    public void ToggleWeak()
    {
        if (model.IsBusy) return;
        model.Weak = !model.Weak;
        Render();
        RefreshStatus();
    }

    public void TogglePasscode()
    {
        if (model.IsBusy) return;
        model.Passcode = !model.Passcode;
        Render();
    }

    public void ClearHistory()
    {
        model.Clear();
        logVersion++;
        Render();
    }

    public void SetHistoryOpen(bool open)
    {
        historyOpen = open;
        scrim.EnableInClassList("open", open);
        sheet.EnableInClassList("open", open);
        scrim.pickingMode = open ? PickingMode.Position : PickingMode.Ignore;
        Render();
    }

    public void ToggleTheme()
    {
        PlayerPrefs.SetInt(ThemeKey, dark ? 0 : 1);
        PlayerPrefs.Save();
        Dark = !dark;
    }

    async Task RunPrompt(bool withKey)
    {
        var operation = withKey ? BiometricsDemoModel.AuthenticateWithKey : BiometricsDemoModel.Authenticate;
        var watch = Stopwatch.StartNew();
        var result = await Biometrics.AuthenticateAsync(model.PromptOptions(prompt, withKey));
        Write(DemoEntry.FromResult(operation, Now(), result, watch.Elapsed.TotalSeconds), result.ToString());
        if (withKey) model.Key = await Biometrics.GetEnrollmentKeyStatusAsync(model.KeyName);
    }

    async void Run(string operation, Func<Task> work)
    {
        if (model.IsBusy) return;
        model.Busy = operation;
        Render();
        try
        {
            await work();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            model.Busy = null;
            Render();
        }
    }

    void Write(DemoEntry entry, string detail)
    {
        model.Add(entry);
        logVersion++;
        Debug.Log("[BiometricsDemo] " + entry.Operation + ": " + detail);
    }

    static string Now()
    {
        return DateTime.Now.ToString("HH:mm:ss");
    }

    void Bind(VisualElement document)
    {
        root = document.Q("root");
        root.Query<VisualElement>().ForEach(element =>
        {
            element.RemoveFromClassList(Button.ussClassName);
            element.RemoveFromClassList(Label.ussClassName);
        });
        safe = root.Q("safe");
        themeIcon = root.Q("theme-icon");
        historyCount = root.Q<Label>("history-count");
        status = root.Q<Button>("status");
        statusDot = root.Q("status-dot");
        statusAlert = root.Q("status-alert");
        statusText = root.Q<Label>("status-text");
        statusReason = root.Q<Label>("status-reason");
        halo = root.Q("halo");
        ring = root.Q<Button>("ring");
        glyph = root.Q("glyph");
        heroTitle = root.Q<Label>("hero-title");
        heroSub = root.Q<Label>("hero-sub");
        opts = root.Q("opts");
        weak = root.Q<Button>("weak");
        passcode = root.Q<Button>("passcode");
        cancel = root.Q<Button>("cancel");
        keyBadge = root.Q("key-badge");
        keyStatus = root.Q<Label>("key-status");
        keyAuthIcon = root.Q("key-auth-icon");
        keyButtons = new[] { root.Q<Button>("key-create"), root.Q<Button>("key-check"), root.Q<Button>("key-auth"), root.Q<Button>("key-delete") };
        last = root.Q<Button>("last");
        lastDot = root.Q("last-dot");
        lastGlyph = root.Q("last-glyph");
        lastText = root.Q<Label>("last-text");
        lastTime = root.Q<Label>("last-time");
        lastChev = root.Q("last-chev");
        scrim = root.Q("scrim");
        sheet = root.Q("sheet");
        sheetPad = root.Q("sheet-pad");
        list = root.Q<ScrollView>("list");
        list.mode = ScrollViewMode.Vertical;
        list.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        scrim.pickingMode = PickingMode.Ignore;
        root.Q<Label>("key-name").text = model.KeyName;
        lastText.enableRichText = true;
        SetIcon(glyph, "faceid-thin");
        SetIcon(lastGlyph, "list");
        SetIcon(keyAuthIcon, "faceid");
        SetIcon(themeIcon, "moon");

        root.Q<Button>("theme").clicked += ToggleTheme;
        root.Q<Button>("history").clicked += () => SetHistoryOpen(true);
        root.Q<Button>("close").clicked += () => SetHistoryOpen(false);
        root.Q<Button>("clear").clicked += ClearHistory;
        scrim.RegisterCallback<ClickEvent>(_ => SetHistoryOpen(false));
        status.clicked += CheckAvailability;
        ring.clicked += Authenticate;
        weak.clicked += ToggleWeak;
        passcode.clicked += TogglePasscode;
        cancel.clicked += CancelPrompt;
        keyButtons[0].clicked += CreateKey;
        keyButtons[1].clicked += CheckKey;
        keyButtons[2].clicked += AuthenticateWithKey;
        keyButtons[3].clicked += DeleteKey;
        last.clicked += () =>
        {
            if (model.Latest != null) SetHistoryOpen(true);
        };
        root.RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
        root.RegisterCallback<GeometryChangedEvent>(_ => ApplyInsets());
    }

    void OnCustomStyle(CustomStyleResolvedEvent evt)
    {
        ReadTone(evt.customStyle, OkColor, DemoTone.Ok);
        ReadTone(evt.customStyle, BadColor, DemoTone.Bad);
        ReadTone(evt.customStyle, WarnColor, DemoTone.Warn);
        ReadTone(evt.customStyle, NeutralColor, DemoTone.Neutral);
        listVersion = -1;
        Render();
    }

    void ReadTone(ICustomStyle style, CustomStyleProperty<Color> property, DemoTone tone)
    {
        if (style.TryGetValue(property, out var color)) toneColors[tone] = color;
    }

    void ApplyTheme()
    {
        if (root == null) return;
        root.EnableInClassList("bio-dark", dark);
        root.EnableInClassList("bio-light", !dark);
        SetIcon(themeIcon, dark ? "sun" : "moon");
    }

    void ApplyMotion()
    {
        if (root == null) return;
        root.EnableInClassList("reduce-motion", reduceMotion);
        if (haloLoop != null || halo.ClassListContains("halo-still"))
        {
            SetHalo(false);
            SetHalo(true);
        }
    }

    void ApplyInsets()
    {
        if (root == null || root.panel == null) return;
        Vector4 insets;
        if (insetsOverride.HasValue)
        {
            insets = insetsOverride.Value;
        }
        else
        {
            var width = root.panel.visualTree.layout.width;
            if (Screen.width <= 0 || float.IsNaN(width) || width <= 0) return;
            var scale = width / Screen.width;
            var area = Screen.safeArea;
            insets = new Vector4(area.xMin, Screen.height - area.yMax, Screen.width - area.xMax, area.yMin) * scale;
        }
        safe.style.paddingLeft = insets.x;
        safe.style.paddingTop = insets.y;
        safe.style.paddingRight = insets.z;
        safe.style.paddingBottom = insets.w;
        sheetPad.style.height = insets.w;
    }

    void Render()
    {
        if (root == null) return;
        var busy = model.IsBusy;
        historyCount.text = model.Log.Count.ToString();
        RenderStatus(busy);
        RenderHero();
        opts.style.display = model.PromptOnScreen ? DisplayStyle.None : DisplayStyle.Flex;
        cancel.style.display = model.PromptOnScreen ? DisplayStyle.Flex : DisplayStyle.None;
        weak.EnableInClassList("on", model.Weak);
        passcode.EnableInClassList("on", model.Passcode);
        weak.EnableInClassList("is-disabled", busy);
        passcode.EnableInClassList("is-disabled", busy);
        RenderKey(busy);
        RenderLast();
        if (historyOpen && listVersion != logVersion) RenderList();
    }

    void RenderStatus(bool busy)
    {
        status.EnableInClassList("is-disabled", busy);
        var availability = model.Availability;
        DemoTone tone;
        if (availability == null)
        {
            tone = DemoTone.Neutral;
            statusText.text = "Checking…";
            statusReason.text = "";
        }
        else if (availability.Available)
        {
            tone = DemoTone.Ok;
            statusText.text = model.TypeName + " available";
            statusReason.text = "";
        }
        else
        {
            tone = DemoTone.Warn;
            statusText.text = model.TypeName + " ·";
            statusReason.text = (availability.Reason ?? AvailabilityReason.Unknown).ToString();
        }
        SetOne(status, BadgeClasses, BadgeClass(tone));
        statusDot.style.display = tone == DemoTone.Warn ? DisplayStyle.None : DisplayStyle.Flex;
        statusAlert.style.display = tone == DemoTone.Warn ? DisplayStyle.Flex : DisplayStyle.None;
        statusReason.style.display = statusReason.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void RenderHero()
    {
        var hero = model.Hero();
        SetOne(ring, RingClasses, RingClasses[(int)hero.Ring]);
        SetIcon(glyph, hero.Glyph);
        glyph.EnableInClassList("glyph-result", !hero.Glyph.EndsWith("-thin", StringComparison.Ordinal));
        heroTitle.text = hero.Title;
        heroSub.text = hero.Subtitle;
        SetHalo(hero.Ring == DemoRing.Busy);
        var auth = model.LatestAuthentication();
        if (auth != null && auth != popped && !model.PromptOnScreen)
        {
            popped = auth;
            if (reduceMotion) return;
            glyph.AddToClassList("pop-start");
            glyph.schedule.Execute(() => glyph.RemoveFromClassList("pop-start")).StartingIn(FrameDelayMs);
        }
    }

    void RenderKey(bool busy)
    {
        var key = model.Key;
        SetOne(keyBadge, BadgeClasses, BadgeClass(key.HasValue ? DemoText.KeyTone(key.Value) : DemoTone.Neutral));
        keyStatus.text = key.HasValue ? key.Value.ToString() : "Checking";
        foreach (var button in keyButtons) button.EnableInClassList("is-disabled", busy);
        SetIcon(keyAuthIcon, model.BioGlyph);
    }

    void RenderLast()
    {
        var entry = model.Latest;
        last.EnableInClassList("empty", entry == null);
        if (entry == null)
        {
            SetOne(lastDot, DotClasses, "t-neutral");
            SetIcon(lastGlyph, "list");
            lastText.text = "No results yet";
            lastTime.style.display = DisplayStyle.None;
            lastChev.style.display = DisplayStyle.None;
            return;
        }
        SetOne(lastDot, DotClasses, DotClass(entry.Tone));
        SetIcon(lastGlyph, entry.Glyph);
        lastText.text = Escape(entry.Operation) + " · " + Spans(entry);
        lastTime.text = entry.Time;
        lastTime.style.display = DisplayStyle.Flex;
        lastChev.style.display = DisplayStyle.Flex;
    }

    void RenderList()
    {
        listVersion = logVersion;
        list.Clear();
        if (model.Log.Count == 0)
        {
            list.Add(NewLabel("No results yet", "sh-empty", false));
            return;
        }
        for (var i = 0; i < model.Log.Count; i++) list.Add(Row(model.Log[i], i > 0));
    }

    VisualElement Row(DemoEntry entry, bool separated)
    {
        var row = new VisualElement();
        row.AddToClassList("lrow");
        row.EnableInClassList("sep", separated);
        var dot = new VisualElement();
        dot.AddToClassList("dot");
        dot.AddToClassList(DotClass(entry.Tone));
        var icon = new VisualElement();
        icon.AddToClassList("icon");
        icon.AddToClassList("icon-16");
        SetIcon(icon, entry.Glyph);
        dot.Add(icon);
        row.Add(dot);
        var body = new VisualElement();
        body.AddToClassList("lbody");
        var head = new VisualElement();
        head.AddToClassList("lop");
        head.Add(NewLabel(entry.Operation, "lop-name", false));
        head.Add(NewLabel(entry.Time, "lop-time mono", false));
        body.Add(head);
        body.Add(NewLabel(Spans(entry), "lres", true));
        row.Add(body);
        return row;
    }

    static Label NewLabel(string text, string classes, bool rich)
    {
        var label = new Label(text) { enableRichText = rich };
        label.RemoveFromClassList(Label.ussClassName);
        foreach (var name in classes.Split(' ')) label.AddToClassList(name);
        return label;
    }

    string Spans(DemoEntry entry)
    {
        var builder = new StringBuilder();
        foreach (var span in entry.ResultSpans())
        {
            if (span.Tone.HasValue && toneColors.TryGetValue(span.Tone.Value, out var color))
            {
                builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(color)).Append('>').Append(Escape(span.Text)).Append("</color>");
            }
            else
            {
                builder.Append(Escape(span.Text));
            }
        }
        return builder.ToString();
    }

    static string Escape(string text)
    {
        return "<noparse>" + text + "</noparse>";
    }

    void SetHalo(bool on)
    {
        if (reduceMotion || !on) halo.EnableInClassList("halo-still", on && reduceMotion);
        if (reduceMotion) on = false;
        if (on && haloLoop == null)
        {
            haloLoop = halo.schedule.Execute(PulseHalo).Every(HaloPeriodMs);
        }
        else if (!on && haloLoop != null)
        {
            haloLoop.Pause();
            haloLoop = null;
            halo.RemoveFromClassList("halo-run");
            halo.RemoveFromClassList("halo-start");
        }
    }

    void PulseHalo()
    {
        halo.RemoveFromClassList("halo-run");
        halo.AddToClassList("halo-start");
        halo.schedule.Execute(() =>
        {
            if (haloLoop == null) return;
            halo.RemoveFromClassList("halo-start");
            halo.AddToClassList("halo-run");
        }).StartingIn(FrameDelayMs);
    }

    static void SetIcon(VisualElement element, string icon)
    {
        var current = element.userData as string;
        if (current == icon) return;
        if (current != null) element.RemoveFromClassList("icon-" + current);
        element.AddToClassList("icon-" + icon);
        element.userData = icon;
    }

    static void SetOne(VisualElement element, string[] group, string selected)
    {
        foreach (var name in group) element.EnableInClassList(name, name == selected);
    }

    static string BadgeClass(DemoTone tone)
    {
        return BadgeClasses[(int)tone];
    }

    static string DotClass(DemoTone tone)
    {
        return DotClasses[(int)tone];
    }

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    static extern int BiometricsDemo_PrefersDark();

    [DllImport("__Internal")]
    static extern int BiometricsDemo_ReduceMotion();
#endif

    static bool SystemReducesMotion()
    {
#if UNITY_IOS && !UNITY_EDITOR
        try
        {
            return BiometricsDemo_ReduceMotion() != 0;
        }
        catch (Exception)
        {
            return false;
        }
#elif UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            using (var global = new AndroidJavaClass("android.provider.Settings$Global"))
            {
                return global.CallStatic<float>("getFloat", resolver, "animator_duration_scale", 1f) == 0f;
            }
        }
        catch (Exception)
        {
            return false;
        }
#else
        return false;
#endif
    }

    static bool SystemPrefersDark()
    {
#if UNITY_IOS && !UNITY_EDITOR
        try
        {
            return BiometricsDemo_PrefersDark() != 0;
        }
        catch (Exception)
        {
            return false;
        }
#elif UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var resources = activity.Call<AndroidJavaObject>("getResources"))
            using (var configuration = resources.Call<AndroidJavaObject>("getConfiguration"))
            {
                return (configuration.Get<int>("uiMode") & 0x30) == 0x20;
            }
        }
        catch (Exception)
        {
            return false;
        }
#else
        return false;
#endif
    }
}
