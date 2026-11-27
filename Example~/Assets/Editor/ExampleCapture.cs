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

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                Begin();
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
        target = new RenderTexture(Width, Height, 24);
        demo.Panel.targetTexture = target;
        demo.Panel.clearColor = true;
        demo.InsetsOverride = new Vector4(0, 54, 0, 34);
    }

    static void Save(string name)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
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
