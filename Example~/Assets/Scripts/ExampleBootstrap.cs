using UnityEngine;

public static class ExampleBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        Application.targetFrameRate = 60;
        new GameObject("BiometricsDemo").AddComponent<BiometricsDemo>();
    }
}
