using Seedverse.Inventory;

namespace Seedverse.Building
{
    /// <summary>Coffre posé : un conteneur de 16 cases qu'on ouvre avec E.</summary>
    public class StorageChest : Container
    {
        void Awake()
        {
            containerName = "Coffre";
            slotCount = 16;
        }
    }
}
