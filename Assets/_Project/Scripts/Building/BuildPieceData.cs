using System.Collections.Generic;
using Seedverse.Inventory;
using UnityEngine;

namespace Seedverse.Building
{
    public enum BuildShape { Foundation, Wall, Doorway, Ceiling, Chest, Bed, FarmPlot, Fence, FenceGate, Door }

    /// <summary>Une pièce de construction et son coût. Éditable sans code.</summary>
    [CreateAssetMenu(menuName = "Seedverse/Build Piece", fileName = "NewBuildPiece")]
    public class BuildPieceData : ScriptableObject
    {
        public string id = "piece";
        public string displayName = "Pièce";
        public BuildShape shape = BuildShape.Foundation;
        public Color color = new(0.85f, 0.65f, 0.48f);
        public List<Ingredient> cost = new();
    }
}
