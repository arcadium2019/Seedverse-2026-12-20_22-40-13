using UnityEngine;

namespace Seedverse.Building
{
    /// <summary>Lit posé : E pour dormir le soir. Devient le point de réapparition.</summary>
    public class Bed : MonoBehaviour
    {
        /// <summary>Où le joueur réapparaît : à côté du lit.</summary>
        public Vector3 SpawnPosition => transform.position + transform.right * 1.3f + Vector3.up * 0.2f;
    }
}
