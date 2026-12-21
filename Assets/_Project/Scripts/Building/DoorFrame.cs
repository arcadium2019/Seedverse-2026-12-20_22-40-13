using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Building
{
    /// <summary>Mur avec porte : permet de viser son ouverture (vide) pour y poser une porte.</summary>
    public class DoorFrame : MonoBehaviour
    {
        static readonly List<DoorFrame> All = new();
        static readonly Bounds Volume = new(new Vector3(0f, BuildPieceFactory.WallHeight / 2f, 0f),
            new Vector3(BuildPieceFactory.Grid, BuildPieceFactory.WallHeight, 0.4f));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Encadrement le plus proche traversé par le regard, à moins de maxDistance.</summary>
        public static DoorFrame Aimed(Ray ray, float maxDistance)
        {
            DoorFrame best = null;
            foreach (var frame in All)
            {
                var t = frame.transform;
                var local = new Ray(t.InverseTransformPoint(ray.origin), t.InverseTransformDirection(ray.direction));
                if (!Volume.IntersectRay(local, out float distance) || distance > maxDistance) continue;
                maxDistance = distance;
                best = frame;
            }
            return best;
        }

        /// <summary>Porte posée dans cet encadrement, s'il y en a une.</summary>
        public BuildPiece FindDoor()
        {
            foreach (var piece in FindObjectsByType<BuildPiece>(FindObjectsSortMode.None))
                if (piece.Shape == BuildShape.Door && Vector3.Distance(piece.transform.position, transform.position) < 0.2f)
                    return piece;
            return null;
        }
    }
}
