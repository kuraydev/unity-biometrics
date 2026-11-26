using System;

namespace AOT
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MonoPInvokeCallbackAttribute : Attribute
    {
        public MonoPInvokeCallbackAttribute(Type type)
        {
        }
    }
}

namespace UnityEngine
{
    public enum RuntimeInitializeLoadType
    {
        AfterSceneLoad,
        BeforeSceneLoad,
        AfterAssembliesLoaded,
        BeforeSplashScreen,
        SubsystemRegistration
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TextAreaAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CreateAssetMenuAttribute : Attribute
    {
        public string fileName { get; set; }
        public string menuName { get; set; }
    }

    public class Object
    {
        public static implicit operator bool(Object value) => value != null;
    }

    public class ScriptableObject : Object
    {
    }

    public class Component : Object
    {
    }

    public class Behaviour : Component
    {
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public sealed class GameObject : Object
    {
        public GameObject(string name)
        {
        }

        public T AddComponent<T>() where T : Component, new() => new T();
    }

    public static class Debug
    {
        public static void Log(object message)
        {
        }
    }

    public struct Vector2
    {
        public float x;
        public float y;
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }
    }

    public struct Matrix4x4
    {
        public static Matrix4x4 Scale(Vector3 vector) => default(Matrix4x4);
    }

    public struct Rect
    {
        public Rect(float x, float y, float width, float height)
        {
        }
    }

    public static class Mathf
    {
        public static float Max(float a, float b) => Math.Max(a, b);
    }

    public static class Screen
    {
        public static float dpi => 0f;
        public static int width => 0;
        public static int height => 0;
    }

    public static class GUI
    {
        public static bool enabled { get; set; }
        public static Matrix4x4 matrix { get; set; }
    }

    public class GUILayoutOption
    {
    }

    public static class GUILayout
    {
        public static bool Button(string text, params GUILayoutOption[] options) => false;
        public static bool Toggle(bool value, string text, params GUILayoutOption[] options) => value;
        public static void Label(string text, params GUILayoutOption[] options)
        {
        }
        public static void Space(float pixels)
        {
        }
        public static void BeginArea(Rect screenRect)
        {
        }
        public static void EndArea()
        {
        }
        public static Vector2 BeginScrollView(Vector2 scrollPosition, params GUILayoutOption[] options) => scrollPosition;
        public static void EndScrollView()
        {
        }
    }

    public class AndroidJavaObject : IDisposable
    {
        public void Dispose()
        {
        }
    }

    public class AndroidJavaClass : AndroidJavaObject
    {
        public AndroidJavaClass(string className)
        {
        }

        public void CallStatic(string methodName, params object[] args)
        {
        }
    }

    public class AndroidJavaProxy
    {
        public AndroidJavaProxy(string javaInterface)
        {
        }
    }
}
