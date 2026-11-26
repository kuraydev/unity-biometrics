using System.Collections.Generic;
using System.Threading.Tasks;
using Kuraydev.Biometrics;
using UnityEngine;

public sealed class BiometricsDemo : MonoBehaviour
{
    [SerializeField] string keyName = "com.example.biometricsdemo";
    [SerializeField] AuthenticateOptions prompt = new AuthenticateOptions
    {
        Title = "Confirm it's you",
        Subtitle = "Biometrics demo",
        FallbackLabel = "Not now",
        TimeoutMs = 60000
    };

    readonly List<string> log = new List<string>();
    bool busy;
    Vector2 scroll;

    void OnGUI()
    {
        var shortSide = Screen.width < Screen.height ? Screen.width : Screen.height;
        var scale = Mathf.Max(1f, shortSide / 400f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUILayout.BeginArea(new Rect(16, 40, Screen.width / scale - 32, Screen.height / scale - 56));
        GUI.enabled = !busy;
        if (GUILayout.Button("Check availability")) Run(CheckAvailability());
        prompt.Strength = GUILayout.Toggle(prompt.Strength == BiometricStrength.Weak, "Allow weak biometrics (Android)")
            ? BiometricStrength.Weak
            : BiometricStrength.Strong;
        prompt.AllowDeviceCredential = GUILayout.Toggle(prompt.AllowDeviceCredential, "Allow device passcode / PIN");
        if (GUILayout.Button("Authenticate")) Run(Authenticate(""));
        GUILayout.Space(12);
        GUILayout.Label("Enrollment-bound key: " + keyName);
        if (GUILayout.Button("Create key")) Run(CreateKey());
        if (GUILayout.Button("Check key")) Run(CheckKey());
        if (GUILayout.Button("Authenticate with key")) Run(Authenticate(keyName));
        if (GUILayout.Button("Delete key")) Run(DeleteKey());
        GUI.enabled = busy;
        if (GUILayout.Button("Cancel prompt")) Biometrics.Cancel();
        GUI.enabled = true;
        scroll = GUILayout.BeginScrollView(scroll);
        for (var i = log.Count - 1; i >= 0; i--) GUILayout.Label(log[i]);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    async void Run(Task work)
    {
        busy = true;
        try
        {
            await work;
        }
        finally
        {
            busy = false;
        }
    }

    async Task CheckAvailability()
    {
        var availability = await Biometrics.GetAvailabilityAsync(prompt.Strength);
        Write(availability.ToString());
    }

    async Task Authenticate(string enrollmentKey)
    {
        var options = new AuthenticateOptions
        {
            Title = prompt.Title,
            Subtitle = prompt.Subtitle,
            FallbackLabel = prompt.FallbackLabel,
            CancelLabel = prompt.CancelLabel,
            TimeoutMs = prompt.TimeoutMs,
            Strength = enrollmentKey.Length > 0 ? BiometricStrength.Strong : prompt.Strength,
            AllowDeviceCredential = enrollmentKey.Length == 0 && prompt.AllowDeviceCredential,
            EnrollmentKey = enrollmentKey
        };
        var result = await Biometrics.AuthenticateAsync(options);
        Write("Authenticate: " + result);
    }

    async Task CreateKey()
    {
        var options = new AuthenticateOptions
        {
            Title = prompt.Title,
            Subtitle = prompt.Subtitle,
            FallbackLabel = prompt.FallbackLabel,
            CancelLabel = prompt.CancelLabel,
            TimeoutMs = prompt.TimeoutMs
        };
        var result = await Biometrics.CreateEnrollmentKeyAsync(keyName, options);
        Write("Create key: " + result);
    }

    async Task CheckKey()
    {
        var status = await Biometrics.GetEnrollmentKeyStatusAsync(keyName);
        Write("Key status: " + status);
    }

    async Task DeleteKey()
    {
        await Biometrics.DeleteEnrollmentKeyAsync(keyName);
        Write("Key deleted");
    }

    void Write(string line)
    {
        log.Add(line);
        Debug.Log("[BiometricsDemo] " + line);
    }
}
