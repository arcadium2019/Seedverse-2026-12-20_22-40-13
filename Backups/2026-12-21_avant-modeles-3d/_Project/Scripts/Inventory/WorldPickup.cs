using System.Collections.Generic;
using Seedverse.Core;
using UnityEngine;

namespace Seedverse.Inventory
{
    /// <summary>Objet posé au sol (ex : un œuf). E ou clic gauche pour le ramasser.</summary>
    public class WorldPickup : MonoBehaviour
    {
        public static readonly List<WorldPickup> All = new();

        public ItemData item;
        public int count = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void PickUp(PlayerInventory inventory)
        {
            int left = inventory.Add(item, count);
            if (left > 0) { count = left; Notifications.Push("Inventaire plein"); return; }
            Destroy(gameObject);
        }

        static Transform _root;

        public static WorldPickup Spawn(ItemData item, Vector3 position, int count = 1)
        {
            if (_root == null) _root = new GameObject("Objets au sol").transform;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = item.displayName;
            go.transform.SetParent(_root, false);
            go.transform.position = position + Vector3.up * 0.16f;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), Random.Range(-15f, 15f));
            go.transform.localScale = new Vector3(0.25f, 0.32f, 0.25f);
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(item.color, 0.3f);
            var p = go.AddComponent<WorldPickup>();
            p.item = item;
            p.count = count;
            return p;
        }
    }
}
