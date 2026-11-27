using UnityEditor;
using UnityEngine;

namespace UnityBiometrics.Editor
{
    [CreateAssetMenu(fileName = "BiometricsSettings", menuName = "UnityBiometrics/Biometrics Settings")]
    public sealed class BiometricsSettings : ScriptableObject
    {
        public const string DefaultFaceIdUsageDescription = "This app uses Face ID to confirm it is you.";

        [SerializeField] bool addFaceIdUsageDescription = true;
        [SerializeField] [TextArea] string faceIdUsageDescription = DefaultFaceIdUsageDescription;

        public bool AddFaceIdUsageDescription
        {
            get => addFaceIdUsageDescription;
            set => addFaceIdUsageDescription = value;
        }

        public string FaceIdUsageDescription
        {
            get => faceIdUsageDescription;
            set => faceIdUsageDescription = value;
        }

        public static BiometricsSettings Find()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(BiometricsSettings));
            foreach (var guid in guids)
            {
                var asset = AssetDatabase.LoadAssetAtPath<BiometricsSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
            return null;
        }
    }
}
