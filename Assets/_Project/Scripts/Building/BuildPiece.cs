using System.Collections.Generic;
using Seedverse.Inventory;
using UnityEngine;

namespace Seedverse.Building
{
    /// <summary>Pièce posée dans le monde. Démolie dans la minute : 100 % remboursé, ensuite 50 %.</summary>
    public class BuildPiece : MonoBehaviour
    {
        public const float FullRefundSeconds = 60f;

        public BuildPieceData data;
        public float placedTime;

        public BuildShape Shape => data != null ? data.shape : BuildShape.Foundation;
        public bool FullRefund => Time.time - placedTime <= FullRefundSeconds;

        public List<Ingredient> Refund()
        {
            var list = new List<Ingredient>();
            if (data == null) return list;
            foreach (var c in data.cost)
            {
                int n = FullRefund ? c.amount : c.amount / 2;
                if (n > 0) list.Add(new Ingredient(c.item, n));
            }
            return list;
        }
    }
}
