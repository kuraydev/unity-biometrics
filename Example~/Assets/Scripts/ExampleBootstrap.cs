using UnityEngine;

public static class ExampleBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        new GameObject("BiometricsDemo").AddComponent<BiometricsDemo>();
    }
}
