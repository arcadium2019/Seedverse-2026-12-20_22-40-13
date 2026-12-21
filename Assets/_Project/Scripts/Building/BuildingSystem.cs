using Seedverse.Core;
using Seedverse.Data;
using Seedverse.Harvesting;
using Seedverse.Inventory;
using Seedverse.Sound;
using Seedverse.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seedverse.Building
{
    /// <summary>
    /// Mode construction, actif quand le marteau est dans la main.
    /// Clic gauche : poser · R : tourner · Clic droit : choisir la pièce · X : démolir.
    /// </summary>
    public class BuildingSystem : MonoBehaviour
    {
        public GameDatabase database;
        public PlayerInventory inventory;
        public Camera viewCamera;
        public float reach = 9f;

        public BuildPieceData Selected { get; private set; }
        public bool IsActive => inventory != null && inventory.SelectedTool == ToolKind.Hammer;
        public bool CurrentValid { get; private set; }
        public BuildPiece DemolishTarget { get; private set; }

        GameObject _ghost;
        BuildPieceData _ghostData;
        bool _ghostValid;
        int _rotationSteps;
        int _fenceTurn; // 0 = tout droit, 1 = angle d'un côté, -1 = angle de l'autre

        // Une porte partage la position de son encadrement : la viser revient à viser le mur.
        static bool IsWallLike(BuildShape shape) => shape == BuildShape.Wall || shape == BuildShape.Doorway || shape == BuildShape.Door;
        static bool IsFenceLike(BuildShape shape) => shape == BuildShape.Fence || shape == BuildShape.FenceGate;
        public bool SelectedIsFence => Selected != null && IsFenceLike(Selected.shape);
        public string FenceTurnText => _fenceTurn == 0 ? "tout droit" : _fenceTurn == 1 ? "angle à droite" : "angle à gauche";
        float _heightOffset;

        public const float HeightStep = 0.25f;
        public const float MinHeight = -1.5f;
        public const float MaxHeight = 3f;
        public float HeightOffset => _heightOffset;

        static readonly Color GhostOk = new(0.4f, 1f, 0.6f, 0.45f);
        static readonly Color GhostBad = new(1f, 0.35f, 0.4f, 0.45f);

        void Awake()
        {
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (viewCamera == null) viewCamera = Camera.main;
            if (database != null && database.buildPieces.Count > 0) Selected = database.buildPieces[0];
        }

        public void Select(BuildPieceData data)
        {
            Selected = data;
            _rotationSteps = 0;
            _fenceTurn = 0;
            _heightOffset = 0f;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (!IsActive)
            {
                if (UIState.BuildMenuOpen) UIState.SetBuildMenu(false);
                HideGhost();
                DemolishTarget = null;
                return;
            }

            // Clic droit : ouvrir / fermer le menu des pièces.
            if (mouse.rightButton.wasPressedThisFrame && !UIState.InventoryOpen)
                UIState.SetBuildMenu(!UIState.BuildMenuOpen);
            else if (UIState.BuildMenuOpen && kb.escapeKey.wasPressedThisFrame)
                UIState.SetBuildMenu(false);

            if (UIState.AnyOpen || Cursor.lockState != CursorLockMode.Locked || Selected == null)
            {
                HideGhost();
                return;
            }

            if (kb.rKey.wasPressedThisFrame)
            {
                _rotationSteps = (_rotationSteps + 1) % 4;
                _fenceTurn = _fenceTurn == 0 ? 1 : _fenceTurn == 1 ? -1 : 0;
            }

            // Hauteur des fondations : flèches haut / bas, ou Ctrl + molette.
            if (Selected.shape == BuildShape.Foundation)
            {
                float delta = 0f;
                if (kb.upArrowKey.wasPressedThisFrame) delta += HeightStep;
                if (kb.downArrowKey.wasPressedThisFrame) delta -= HeightStep;
                if (kb.ctrlKey.isPressed)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (scroll > 0.1f) delta += HeightStep;
                    else if (scroll < -0.1f) delta -= HeightStep;
                }
                _heightOffset = Mathf.Clamp(_heightOffset + delta, MinHeight, MaxHeight);
            }

            var ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
            bool hasHit = Physics.Raycast(ray, out var hit, reach, ~0, QueryTriggerInteraction.Ignore);
            DemolishTarget = hasHit ? hit.collider.GetComponentInParent<BuildPiece>() : null;

            bool isDoor = Selected.shape == BuildShape.Door;
            bool placeable = isDoor
                ? TryPlaceDoor(ray, hasHit ? hit.distance + 0.3f : reach, out var pos, out var rot)
                : TryComputePlacement(hasHit, hit, out pos, out rot);
            if (!placeable) pos = ray.GetPoint(5f);
            if (!placeable) rot = Quaternion.Euler(0, viewCamera.transform.eulerAngles.y, 0);

            ShowGhost(pos, rot);
            bool affordable = inventory.Has(Selected.cost);
            CurrentValid = placeable && affordable && !Overlaps();
            if (!placeable) BlockReason = isDoor ? "Vise un mur avec porte" : "Vise une fondation, un mur ou le sol";
            else if (!affordable) BlockReason = "Ressources insuffisantes";
            SetGhostColor(CurrentValid);

            if (mouse.leftButton.wasPressedThisFrame && !UIState.ClickConsumed)
            {
                if (CurrentValid) Place(pos, rot);
                else if (!affordable) Notifications.Push("Ressources insuffisantes");
            }

            if (kb.xKey.wasPressedThisFrame && DemolishTarget != null) Demolish(DemolishTarget);
        }

        // ---------- Calcul de la position (accroche) ----------

        /// <summary>La porte se pose dans l'encadrement visé, même en regardant à travers l'ouverture.</summary>
        static bool TryPlaceDoor(Ray ray, float maxDistance, out Vector3 pos, out Quaternion rot)
        {
            var frame = DoorFrame.Aimed(ray, maxDistance);
            pos = frame != null ? frame.transform.position : default;
            rot = frame != null ? frame.transform.rotation : Quaternion.identity;
            return frame != null;
        }

        bool TryComputePlacement(bool hasHit, RaycastHit hit, out Vector3 pos, out Quaternion rot)
        {
            pos = default;
            rot = Quaternion.identity;
            if (!hasHit) return false;

            var piece = hit.collider.GetComponentInParent<BuildPiece>();
            bool onTerrain = piece == null && hit.collider.GetComponentInParent<Harvestable>() == null;
            float yaw = Mathf.Round(viewCamera.transform.eulerAngles.y / 90f) * 90f + _rotationSteps * 90f;
            var freeRot = Quaternion.Euler(0, yaw, 0);

            switch (Selected.shape)
            {
                case BuildShape.Foundation:
                    if (piece != null && piece.Shape == BuildShape.Foundation)
                        return Neighbor(piece.transform, hit.point, out pos, out rot);
                    if (onTerrain && hit.normal.y > 0.5f)
                    {
                        pos = hit.point + Vector3.up * (0.3f + _heightOffset);
                        rot = freeRot;
                        return true;
                    }
                    return false;

                case BuildShape.Wall:
                case BuildShape.Doorway:
                    if (piece != null && (piece.Shape == BuildShape.Foundation || piece.Shape == BuildShape.Ceiling))
                    {
                        float top = piece.Shape == BuildShape.Ceiling ? BuildPieceFactory.CeilingThickness : 0f;
                        return Edge(piece.transform, hit.point, top, out pos, out rot);
                    }
                    if (piece != null && IsWallLike(piece.Shape))
                    {
                        var t = piece.transform;
                        Vector3 local = Quaternion.Inverse(t.rotation) * (hit.point - t.position);
                        if (local.y > BuildPieceFactory.WallHeight * 0.8f)
                        {
                            // Haut du mur visé : on empile un étage.
                            pos = t.position + Vector3.up * BuildPieceFactory.WallHeight;
                        }
                        else
                        {
                            // Côté du mur visé : on pose un mur à côté, dans le prolongement.
                            float side = local.x >= 0 ? 1f : -1f;
                            pos = t.position + t.right * side * BuildPieceFactory.Grid;
                        }
                        rot = t.rotation;
                        return true;
                    }
                    if (onTerrain && hit.normal.y > 0.5f)
                    {
                        pos = hit.point;
                        rot = freeRot;
                        return true;
                    }
                    return false;

                case BuildShape.Ceiling:
                    if (piece != null && IsWallLike(piece.Shape))
                    {
                        var t = piece.transform;
                        float side = Mathf.Sign(Vector3.Dot(viewCamera.transform.position - t.position, t.forward));
                        if (side == 0) side = 1;
                        pos = t.position + Vector3.up * BuildPieceFactory.WallHeight + t.forward * side * (BuildPieceFactory.Grid / 2f);
                        rot = t.rotation;
                        return true;
                    }
                    if (piece != null && piece.Shape == BuildShape.Ceiling)
                        return Neighbor(piece.transform, hit.point, out pos, out rot);
                    return false;

                case BuildShape.Fence:
                case BuildShape.FenceGate:
                    if (piece != null && IsFenceLike(piece.Shape))
                    {
                        // Accroche au poteau du bout visé : tout droit, ou en angle (touche R).
                        var t = piece.transform;
                        Vector3 local = Quaternion.Inverse(t.rotation) * (hit.point - t.position);
                        float side = local.x >= 0 ? 1f : -1f;
                        float half = BuildPieceFactory.Grid / 2f;
                        Vector3 end = t.position + t.right * side * half;
                        rot = t.rotation * Quaternion.Euler(0f, _fenceTurn * 90f, 0f);
                        pos = end + (rot * Vector3.right) * side * half;
                        pos.y = end.y;
                        if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out var ground, 8f, ~0, QueryTriggerInteraction.Ignore)
                            && ground.collider.GetComponentInParent<BuildPiece>() == null)
                            pos.y = ground.point.y;
                        return true;
                    }
                    if (piece != null && (piece.Shape == BuildShape.Foundation || piece.Shape == BuildShape.Ceiling))
                    {
                        float top = piece.Shape == BuildShape.Ceiling ? BuildPieceFactory.CeilingThickness : 0f;
                        return Edge(piece.transform, hit.point, top, out pos, out rot);
                    }
                    if (onTerrain && hit.normal.y > 0.5f)
                    {
                        pos = hit.point;
                        rot = freeRot;
                        return true;
                    }
                    return false;

                case BuildShape.Chest:
                case BuildShape.Bed:
                case BuildShape.FarmPlot:
                    if (hit.normal.y > 0.7f && hit.collider.GetComponentInParent<Harvestable>() == null)
                    {
                        pos = hit.point;
                        rot = Quaternion.Euler(0, yaw + 180f, 0);
                        return true;
                    }
                    return false;
            }
            return false;
        }

        /// <summary>Case voisine (fondation ou plafond) du côté visé.</summary>
        static bool Neighbor(Transform target, Vector3 point, out Vector3 pos, out Quaternion rot)
        {
            Vector3 o = Quaternion.Inverse(target.rotation) * (point - target.position);
            Vector3 dir = Mathf.Abs(o.x) > Mathf.Abs(o.z) ? new Vector3(Mathf.Sign(o.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(o.z));
            pos = target.position + target.rotation * (dir * BuildPieceFactory.Grid);
            rot = target.rotation;
            return true;
        }

        /// <summary>Bord le plus proche du point visé, pour poser un mur.</summary>
        static bool Edge(Transform target, Vector3 point, float topOffset, out Vector3 pos, out Quaternion rot)
        {
            Vector3 o = Quaternion.Inverse(target.rotation) * (point - target.position);
            Vector3 basePos = target.position + Vector3.up * topOffset;
            float half = BuildPieceFactory.Grid / 2f;
            if (Mathf.Abs(o.x) > Mathf.Abs(o.z))
            {
                pos = basePos + target.rotation * new Vector3(Mathf.Sign(o.x) * half, 0, 0);
                rot = target.rotation * Quaternion.Euler(0, 90f, 0);
            }
            else
            {
                pos = basePos + target.rotation * new Vector3(0, 0, Mathf.Sign(o.z) * half);
                rot = target.rotation;
            }
            return true;
        }

        // ---------- Fantôme ----------

        void ShowGhost(Vector3 pos, Quaternion rot)
        {
            if (_ghost == null || _ghostData != Selected)
            {
                HideGhost();
                _ghost = BuildPieceFactory.Create(Selected, true);
                _ghostData = Selected;
                _ghostValid = !CurrentValid;
                SetGhostColor(CurrentValid, true);
            }
            _ghost.transform.SetPositionAndRotation(pos, rot);
        }

        void HideGhost()
        {
            if (_ghost != null) Destroy(_ghost);
            _ghost = null;
            _ghostData = null;
        }

        void SetGhostColor(bool valid, bool force = false)
        {
            if (_ghost == null || (!force && valid == _ghostValid)) return;
            _ghostValid = valid;
            var mat = MaterialLibrary.GetTransparent(valid ? GhostOk : GhostBad);
            foreach (var r in _ghost.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials; // un modèle a plusieurs matériaux
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Raison pour laquelle la pièce est rouge (affichée sous le viseur).</summary>
        public string BlockReason { get; private set; }

        /// <summary>Le fantôme touche-t-il une autre pièce, une ressource ou le joueur ?</summary>
        bool Overlaps()
        {
            BlockReason = null;
            // Un mur, une porte ou un plafond peut mordre sur une fondation (fondations à des hauteurs différentes).
            bool ignoreFoundations = Selected.shape != BuildShape.Foundation;
            bool isFence = IsFenceLike(Selected.shape);
            foreach (var box in _ghost.GetComponentsInChildren<BoxCollider>(true))
            {
                var t = box.transform;
                Vector3 center = t.TransformPoint(box.center);
                Vector3 half = Vector3.Scale(t.lossyScale, box.size) * 0.5f;
                // Marge de 20 cm à l'horizontale : deux murs qui se rejoignent dans un coin se chevauchent
                // de l'épaisseur d'un demi-mur, ce qui est voulu.
                half = new Vector3(Mathf.Max(0.01f, half.x - 0.2f), Mathf.Max(0.01f, half.y - 0.1f), Mathf.Max(0.01f, half.z - 0.2f));
                foreach (var col in Physics.OverlapBox(center, half, t.rotation, ~0, QueryTriggerInteraction.Ignore))
                {
                    var other = col.GetComponentInParent<BuildPiece>();
                    if (other != null)
                    {
                        if (ignoreFoundations && other.Shape == BuildShape.Foundation) continue;
                        // Une porte se pose dans son encadrement.
                        if (Selected.shape == BuildShape.Door && other.Shape == BuildShape.Doorway) continue;
                        // Deux clôtures se rejoignent par leurs poteaux.
                        if (isFence && IsFenceLike(other.Shape) && Vector3.Distance(other.transform.position, _ghost.transform.position) > 0.5f) continue;
                        BlockReason = $"Touche : {other.data.displayName}";
                        return true;
                    }
                    var res = col.GetComponentInParent<Harvestable>();
                    if (res != null) { BlockReason = $"Touche : {res.label}"; return true; }
                    if (col.GetComponentInParent<FirstPersonController>() != null) { BlockReason = "Tu es dans le chemin, recule"; return true; }
                }
            }
            return false;
        }

        // ---------- Poser / démolir ----------

        void Place(Vector3 pos, Quaternion rot)
        {
            if (!inventory.TryRemoveAll(Selected.cost)) return;
            Spawn(Selected, pos, rot, Time.time);
            Sfx.PlayAt("build", pos, 0.8f);
        }

        static Transform _sharedRoot;

        /// <summary>Crée une pièce dans le monde (utilisé aussi par le chargement de sauvegarde).</summary>
        public static BuildPiece Spawn(BuildPieceData data, Vector3 pos, Quaternion rot, float placedTime)
        {
            if (_sharedRoot == null) _sharedRoot = new GameObject("Constructions").transform;
            var go = BuildPieceFactory.Create(data, false);
            go.transform.SetParent(_sharedRoot, true);
            go.transform.SetPositionAndRotation(pos, rot);
            var piece = go.GetComponent<BuildPiece>();
            piece.placedTime = placedTime;
            return piece;
        }

        void Demolish(BuildPiece piece)
        {
            var chest = piece.GetComponent<StorageChest>();
            if (chest != null && !chest.IsEmpty)
            {
                Notifications.Push("Vide le coffre avant de le démolir");
                return;
            }
            // La porte part avec son encadrement (elle est remboursée aussi).
            var frame = piece.GetComponent<DoorFrame>();
            var door = frame != null ? frame.FindDoor() : null;
            if (door != null) Demolish(door);

            bool full = piece.FullRefund;
            foreach (var ing in piece.Refund())
            {
                int left = inventory.Add(ing.item, ing.amount);
                if (left > 0) Notifications.Push("Inventaire plein : ressources perdues");
            }
            Notifications.Push(full ? "Démoli (100 % rendu)" : "Démoli (50 % rendu)");
            Sfx.PlayAt("demolish", piece.transform.position, 0.8f);
            Destroy(piece.gameObject);
        }

        void OnDisable() => HideGhost();
    }
}
