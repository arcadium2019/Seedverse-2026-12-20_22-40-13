using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seedverse.Inventory
{
    [Serializable]
    public class ItemStack
    {
        public ItemData item;
        public int count;
        public bool IsEmpty => item == null || count <= 0;
        public void Clear() { item = null; count = 0; }
    }

    [Serializable]
    public struct Ingredient
    {
        public ItemData item;
        [Min(1)] public int amount;
        public Ingredient(ItemData item, int amount) { this.item = item; this.amount = amount; }
    }

    /// <summary>Un ensemble de cases d'objets : inventaire du joueur, coffre...</summary>
    public class Container : MonoBehaviour
    {
        public string containerName = "Coffre";
        [Min(1)] public int slotCount = 16;

        ItemStack[] _slots;
        public ItemStack[] Slots { get { Init(); return _slots; } }

        public event Action OnChanged;
        public event Action<ItemData, int> OnItemAdded;

        void Init()
        {
            if (_slots != null) return;
            _slots = new ItemStack[slotCount];
            for (int i = 0; i < slotCount; i++) _slots[i] = new ItemStack();
        }

        public void NotifyChanged() => OnChanged?.Invoke();

        /// <summary>Ajoute des objets. Retourne ce qui n'a pas pu rentrer.</summary>
        public int Add(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return amount;
            int left = amount;
            foreach (var s in Slots)
            {
                if (left == 0) break;
                if (s.item != item || s.count >= item.maxStack) continue;
                int put = Mathf.Min(left, item.maxStack - s.count);
                s.count += put; left -= put;
            }
            foreach (var s in Slots)
            {
                if (left == 0) break;
                if (!s.IsEmpty) continue;
                int put = Mathf.Min(left, item.maxStack);
                s.item = item; s.count = put; left -= put;
            }
            if (left < amount)
            {
                OnItemAdded?.Invoke(item, amount - left);
                NotifyChanged();
            }
            return left;
        }

        public int Count(ItemData item)
        {
            int n = 0;
            foreach (var s in Slots) if (s.item == item) n += s.count;
            return n;
        }

        public bool Has(IEnumerable<Ingredient> ingredients)
        {
            foreach (var ing in ingredients) if (Count(ing.item) < ing.amount) return false;
            return true;
        }

        public bool TryRemove(ItemData item, int amount)
        {
            if (Count(item) < amount) return false;
            for (int i = Slots.Length - 1; i >= 0 && amount > 0; i--)
            {
                var s = Slots[i];
                if (s.item != item) continue;
                int take = Mathf.Min(amount, s.count);
                s.count -= take; amount -= take;
                if (s.count <= 0) s.Clear();
            }
            NotifyChanged();
            return true;
        }

        public bool TryRemoveAll(IList<Ingredient> ingredients)
        {
            if (!Has(ingredients)) return false;
            foreach (var ing in ingredients) TryRemove(ing.item, ing.amount);
            return true;
        }

        public bool IsEmpty
        {
            get { foreach (var s in Slots) if (!s.IsEmpty) return false; return true; }
        }

        /// <summary>Déplace une case vers une autre : fusionne si même objet, sinon échange.</summary>
        public static void MoveOrSwap(Container from, int fromIndex, Container to, int toIndex)
        {
            if (from == to && fromIndex == toIndex) return;
            var a = from.Slots[fromIndex];
            var b = to.Slots[toIndex];
            if (a.IsEmpty) return;

            if (b.item == a.item && !b.IsEmpty)
            {
                int put = Mathf.Min(a.count, a.item.maxStack - b.count);
                b.count += put; a.count -= put;
                if (a.count <= 0) a.Clear();
            }
            else
            {
                (a.item, b.item) = (b.item, a.item);
                (a.count, b.count) = (b.count, a.count);
            }
            from.NotifyChanged();
            if (to != from) to.NotifyChanged();
        }
    }
}
