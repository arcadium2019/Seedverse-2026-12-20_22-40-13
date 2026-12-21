using System.Collections;
using Seedverse.Sound;
using UnityEngine;

namespace Seedverse.Building
{
    /// <summary>Portillon de clôture ou porte de maison : E pour ouvrir ou fermer.</summary>
    public class FenceGate : MonoBehaviour
    {
        const float OpenAngle = 100f;

        public Transform leaf;
        public string label = "Portillon";
        [Tooltip("S'ouvre toujours du côté opposé au joueur (portes).")]
        public bool swingAway;
        public bool IsOpen { get; private set; }

        public void Toggle(Vector3 userPosition)
        {
            IsOpen = !IsOpen;
            Sfx.PlayAt(IsOpen ? "door_open" : "door_close", transform.position + Vector3.up, 0.8f);
            float side = swingAway && transform.InverseTransformPoint(userPosition).z > 0f ? 1f : -1f;
            StopAllCoroutines();
            StartCoroutine(Swing(IsOpen ? side * OpenAngle : 0f));
        }

        IEnumerator Swing(float targetAngle)
        {
            if (leaf == null) yield break;
            var from = leaf.localRotation;
            var to = Quaternion.Euler(0f, targetAngle, 0f);
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.35f)
            {
                leaf.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            leaf.localRotation = to;
        }
    }
}
