using System;
using System.Collections.Generic;
using System.IO;
using Kuraydev.Biometrics;
using Kuraydev.Biometrics.Demo;
using UnityEditor;
using UnityEngine;

public static class ExampleCapture
{
    const string PendingKey = "ExampleCapture.Pending";
    const string QuitKey = "ExampleCapture.Quit";
    const string MotionKey = "ExampleCapture.Motion";
    const int MotionWidth = 585;
    const int MotionHeight = 1266;
    const double MotionFps = 30;
    const string MotionOutput = "Build/Motion";
    const int Width = 1170;
    const int Height = 2532;
    const string Output = "Build/Capture";

    struct Step
    {
        public Action Run;
        public double Wait;
    }

    static readonly Queue<Step> steps = new Queue<Step>();
    static double nextTime;
    static BiometricsDemo demo;
    static StubBiometricsNative stub;
    static RenderTexture target;
    static bool recording;
    static double nextFrame;
    static double recordStart;
    static string recordName;
    static readonly List<byte[]> frames = new List<byte[]>();
    static readonly List<double> stamps = new List<double>();
    static int captureWidth = Width;
    static int captureHeight = Height;

    static double PromptDelay
    {
        get
        {
            var text = Environment.GetEnvironmentVariable("CAPTURE_PROMPT_DELAY");
            return double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : 1.3;
        }
    }

    [MenuItem("Biometrics Example/Capture Screens")]
    public static void Capture()
    {
        SessionState.SetBool(PendingKey, true);
        EditorApplication.EnterPlaymode();
    }

    public static void CaptureAndQuit()
    {
        SessionState.SetBool(QuitKey, true);
        Capture();
    }

    [MenuItem("Biometrics Example/Capture Motion")]
    public static void CaptureMotion()
    {
        SessionState.SetBool(MotionKey, true);
        Capture();
    }

    public static void CaptureMotionAndQuit()
    {
        SessionState.SetBool(QuitKey, true);
        CaptureMotion();
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                if (SessionState.GetBool(MotionKey, false))
                {
                    SessionState.SetBool(MotionKey, false);
                    BeginMotion();
                }
                else
                {
                    Begin();
                }
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(QuitKey, false))
            {
                SessionState.SetBool(QuitKey, false);
                EditorApplication.Exit(0);
            }
        };
    }

    static void Begin()
    {
        steps.Clear();
        captureWidth = Width;
        captureHeight = Height;
        Directory.CreateDirectory(Output);
        Add(0.5, Setup);
        foreach (var dark in new[] { false, true })
        {
            var theme = dark ? "dark" : "light";
            State(dark, theme + "-resting", 0.6);
            State(dark, theme + "-inflight", 0.9, () =>
            {
                stub.NeverAnswers = true;
                demo.Authenticate();
            });
            Add(0.2, () =>
            {
                stub.NeverAnswers = false;
                stub.CompletePending(new NativeResult(false, "cancelled", null));
            });
            State(dark, theme + "-success", 0.7, () => demo.Authenticate());
            State(dark, theme + "-failure", 0.7,
                () => demo.Authenticate(),
                () => Result("lockout", "Biometry is locked out. Enter the device passcode to unlock Face ID."));
            State(dark, theme + "-history", 0.8,
                () => demo.TogglePasscode(),
                () => demo.CheckAvailability(),
                () => demo.Authenticate(),
                () => Result("timeout", null),
                () => Result("cancelled", null),
                () => Result("fallback", null),
                () =>
                {
                    stub.NextResult = new NativeResult(true, null, null);
                    demo.CreateKey();
                },
                () => demo.CheckKey(),
                () => demo.AuthenticateWithKey(),
                () => demo.SetHistoryOpen(true));
            State(dark, theme + "-unavailable", 0.7,
                () =>
                {
                    stub.Availability = new NativeAvailability(false, "faceID", "notEnrolled");
                    stub.SetKeyStatus(BiometricsDemoModel.DefaultKeyName, EnrollmentKeyStatus.Unavailable);
                    demo.RefreshStatus();
                },
                () => demo.CheckAvailability(),
                () => Result("unavailable", null));
            State(dark, theme + "-fingerprint", 0.6, () =>
            {
                stub.Availability = new NativeAvailability(true, "fingerprint", null);
                demo.RefreshStatus();
            });
        }
        Add(0.2, Finish);
        nextTime = EditorApplication.timeSinceStartup + 1.0;
        EditorApplication.update += Tick;
    }

    static void BeginMotion()
    {
        steps.Clear();
        captureWidth = MotionWidth;
        captureHeight = MotionHeight;
        Directory.CreateDirectory(MotionOutput);
        Add(0.5, Setup);

        Flow("tap-success", false, new Action[0], () =>
        {
            Hold(0.7);
            Prompt(() => demo.Authenticate(), new NativeResult(true, null, null), 1.6);
            Add(0.5, () => demo.ClearHistory());
        });
        Flow("failure", false, new Action[0], () =>
        {
            Hold(0.6);
            Prompt(() => demo.Authenticate(), new NativeResult(false, "lockout", "Biometry is locked out. Enter the device passcode to unlock Face ID."), 1.8);
            Add(0.5, () => demo.ClearHistory());
        });
        Flow("history", false, HistorySetup(), () =>
        {
            Hold(0.7);
            Add(1.8, () => demo.SetHistoryOpen(true));
            Add(0.8, () => demo.SetHistoryOpen(false));
        });
        Flow("key", false, new Action[0], () =>
        {
            Hold(0.7);
            Prompt(() => demo.CreateKey(), new NativeResult(true, null, null), 1.1);
            Add(1.1, () => demo.CheckKey());
            Prompt(() => demo.AuthenticateWithKey(), new NativeResult(true, null, null), 1.4);
            Add(0.5, () => demo.DeleteKey());
        });
        Flow("theme", false, new Action[] { () => demo.Authenticate() }, () =>
        {
            Hold(0.8);
            Add(1.2, () => demo.Dark = true);
            Add(1.0, () => demo.Dark = false);
            Hold(0.4);
        });
        Add(0.2, Finish);
        nextTime = EditorApplication.timeSinceStartup + 1.0;
        EditorApplication.update += Tick;
    }

    static Action[] HistorySetup()
    {
        return new Action[]
        {
            () => demo.CheckAvailability(),
            () => demo.Authenticate(),
            () => Result("timeout", null),
            () => Result("cancelled", null),
            () => Result("fallback", null),
            () =>
            {
                stub.NextResult = new NativeResult(true, null, null);
                demo.CreateKey();
            },
            () => demo.CheckKey(),
            () => demo.AuthenticateWithKey()
        };
    }

    static void Flow(string name, bool dark, Action[] setup, Action body)
    {
        Add(0.4, () =>
        {
            stub.NeverAnswers = false;
            stub.Availability = new NativeAvailability(true, "faceID", null);
            stub.NextResult = new NativeResult(true, null, null);
            stub.SetKeyStatus(BiometricsDemoModel.DefaultKeyName, EnrollmentKeyStatus.Missing);
            demo.SetHistoryOpen(false);
            demo.ClearHistory();
            if (demo.Model.Weak) demo.ToggleWeak();
            if (demo.Model.Passcode) demo.TogglePasscode();
            demo.Dark = dark;
            demo.RefreshStatus();
        });
        foreach (var action in setup) Add(0.25, action);
        Add(0.9, () => { });
        Add(0.0, () => StartRecording(name));
        body();
        Add(0.0, StopRecording);
    }

    static void Hold(double seconds)
    {
        Add(seconds, () => { });
    }

    static void Prompt(Action start, NativeResult result, double hold)
    {
        Add(PromptDelay, () =>
        {
            stub.NeverAnswers = true;
            start();
        });
        Add(hold, () =>
        {
            stub.NeverAnswers = false;
            stub.CompletePending(result);
        });
    }

    static void StartRecording(string name)
    {
        frames.Clear();
        stamps.Clear();
        recordName = name;
        recordStart = EditorApplication.timeSinceStartup;
        nextFrame = 0;
        recording = true;
    }

    static void GrabFrame()
    {
        var now = EditorApplication.timeSinceStartup - recordStart;
        if (now < nextFrame) return;
        nextFrame = now + 1.0 / MotionFps;
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var texture = new Texture2D(captureWidth, captureHeight, TextureFormat.RGBA32, false);
        texture.ReadPixels(new Rect(0, 0, captureWidth, captureHeight), 0, 0);
        RenderTexture.active = previous;
        frames.Add(texture.GetRawTextureData());
        stamps.Add(now);
        UnityEngine.Object.DestroyImmediate(texture);
    }

    static void StopRecording()
    {
        recording = false;
        var folder = Path.Combine(MotionOutput, recordName);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        var list = new System.Text.StringBuilder("ffconcat version 1.0\n");
        var texture = new Texture2D(captureWidth, captureHeight, TextureFormat.RGBA32, false);
        for (var i = 0; i < frames.Count; i++)
        {
            var file = "frame-" + i.ToString("D4") + ".png";
            texture.LoadRawTextureData(frames[i]);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(folder, file), texture.EncodeToPNG());
            var duration = i + 1 < stamps.Count ? stamps[i + 1] - stamps[i] : 1.0 / MotionFps;
            list.Append("file ").Append(file).Append("\nduration ").Append(duration.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
        }
        UnityEngine.Object.DestroyImmediate(texture);
        File.WriteAllText(Path.Combine(folder, "list.txt"), list.ToString());
        Debug.Log("[ExampleCapture] recorded " + recordName + " " + frames.Count + " frames over " + (stamps.Count > 0 ? stamps[stamps.Count - 1] : 0).ToString("F2") + "s");
        frames.Clear();
        stamps.Clear();
    }

    static void State(bool dark, string name, double settle, params Action[] actions)
    {
        Add(0.4, () =>
        {
            stub.NeverAnswers = false;
            stub.Availability = new NativeAvailability(true, "faceID", null);
            stub.NextResult = new NativeResult(true, null, null);
            stub.SetKeyStatus(BiometricsDemoModel.DefaultKeyName, EnrollmentKeyStatus.Missing);
            demo.SetHistoryOpen(false);
            demo.ClearHistory();
            if (demo.Model.Weak) demo.ToggleWeak();
            if (demo.Model.Passcode) demo.TogglePasscode();
            demo.Dark = dark;
            demo.RefreshStatus();
        });
        foreach (var action in actions) Add(0.25, action);
        Add(settle, () => { });
        Add(0.1, () => Save(name));
    }

    static void Result(string reason, string message)
    {
        stub.NextResult = new NativeResult(false, reason, message);
        demo.Authenticate();
    }

    static void Add(double wait, Action action)
    {
        steps.Enqueue(new Step { Run = action, Wait = wait });
    }

    static void Setup()
    {
        demo = UnityEngine.Object.FindFirstObjectByType<BiometricsDemo>();
        stub = new StubBiometricsNative();
        Biometrics.SetNative(stub);
        target = new RenderTexture(captureWidth, captureHeight, 24);
        demo.Panel.targetTexture = target;
        demo.Panel.clearColor = true;
        demo.InsetsOverride = new Vector4(0, 54, 0, 34);
    }

    static void Save(string name)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var texture = new Texture2D(captureWidth, captureHeight, TextureFormat.RGBA32, false);
        texture.ReadPixels(new Rect(0, 0, captureWidth, captureHeight), 0, 0);
        texture.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        Debug.Log("[ExampleCapture] saved " + name);
    }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        if (demo != null) demo.Panel.targetTexture = null;
        if (target != null) target.Release();
        EditorApplication.ExitPlaymode();
    }

    static void Tick()
    {
        if (recording) GrabFrame();
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < nextTime || steps.Count == 0) return;
        var step = steps.Dequeue();
        try
        {
            step.Run();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        nextTime = EditorApplication.timeSinceStartup + step.Wait;
    }
}
