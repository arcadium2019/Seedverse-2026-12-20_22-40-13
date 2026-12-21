using UnityEngine;

namespace Seedverse.Harvesting
{
    /// <summary>Le joueur traverse cet objet (ex : hautes herbes), qui reste visable pour la récolte.</summary>
    public class PlayerPassThrough : MonoBehaviour
    {
        static CharacterController _player;

        void Start() => Apply();

        public void Apply()
        {
            if (_player == null) _player = FindAnyObjectByType<CharacterController>();
            if (_player == null) return;
            foreach (var c in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(_player, c);
        }
    }
}
