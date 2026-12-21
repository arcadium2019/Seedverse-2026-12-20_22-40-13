using Seedverse.Core;
using UnityEngine;

namespace Seedverse.Story
{
    /// <summary>Terminal de la simulation : E pour lire les tâches et le journal.</summary>
    public class Terminal : MonoBehaviour
    {
        Transform _floater;
        Renderer _screen;

        public static Terminal Spawn(Vector3 position, float yaw)
        {
            var root = new GameObject("Terminal");
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            var t = root.AddComponent<Terminal>();

            Part(root.transform, PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(0.9f, 1f, 0.6f), new Color(0.85f, 0.85f, 0.95f), true);
            Part(root.transform, PrimitiveType.Cube, new Vector3(0, 1.25f, 0.05f), new Vector3(1f, 0.7f, 0.12f), new Color(0.25f, 0.22f, 0.35f), true)
                .transform.localRotation = Quaternion.Euler(-15f, 0, 0);
            var screen = Part(root.transform, PrimitiveType.Cube, new Vector3(0, 1.26f, -0.02f), new Vector3(0.85f, 0.55f, 0.02f), GlitchFX.Magenta, false);
            screen.transform.localRotation = Quaternion.Euler(-15f, 0, 0);
            t._screen = screen.GetComponent<Renderer>();
            var floater = Part(root.transform, PrimitiveType.Cube, new Vector3(0, 2.1f, 0), Vector3.one * 0.25f, GlitchFX.Cyan, false);
            t._floater = floater.transform;
            return t;
        }

        void Update()
        {
            if (_floater != null)
            {
                _floater.localPosition = new Vector3(0, 2.1f + Mathf.Sin(Time.time * 1.5f) * 0.1f, 0);
                _floater.Rotate(20f * Time.deltaTime, 45f * Time.deltaTime, 0f);
            }
            if (_screen != null)
            {
                bool blink = StoryManager.Instance != null && StoryManager.Instance.Unread && Mathf.Repeat(Time.time, 1f) < 0.5f;
                _screen.sharedMaterial = MaterialLibrary.Get(blink ? GlitchFX.Cyan : GlitchFX.Magenta, 0.8f);
            }
        }

        static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            if (!keepCollider) Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color, 0.6f);
            return go;
        }
    }
}
