using System.Collections;
using UnityEngine;

namespace Seedverse.Building
{
    /// <summary>Portillon de clôture : E pour ouvrir ou fermer.</summary>
    public class FenceGate : MonoBehaviour
    {
        public Transform leaf;
        public bool IsOpen { get; private set; }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            StopAllCoroutines();
            StartCoroutine(Swing(IsOpen ? -100f : 0f));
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
