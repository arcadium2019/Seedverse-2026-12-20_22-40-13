using UnityEngine;

namespace Seedverse.Core
{
    /// <summary>Sait si un menu est ouvert, pour bloquer la caméra et libérer la souris.</summary>
    public static class UIState
    {
        public static bool InventoryOpen { get; private set; }
        public static bool BuildMenuOpen { get; private set; }
        public static bool TerminalOpen { get; private set; }
        public static bool AnyOpen => InventoryOpen || BuildMenuOpen || TerminalOpen;
        public static int LastCloseFrame { get; private set; } = -1;
        public static int LastLockFrame { get; private set; } = -1;

        /// <summary>
        /// Dans l'éditeur, Échap libère la souris tout seul, même si on vient de la recapturer.
        /// On la recapture donc pendant quelques frames après la fermeture d'un menu.
        /// </summary>
        public static int RelockUntilFrame { get; private set; } = -1;

        public static void KeepCursorLocked()
        {
            if (AnyOpen || Time.frameCount > RelockUntilFrame) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>Vrai pendant la frame où la souris vient d'être capturée ou un menu fermé : on ignore ce clic.</summary>
        public static bool ClickConsumed => Time.frameCount == LastLockFrame || Time.frameCount == LastCloseFrame;

        public static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            LastLockFrame = Time.frameCount;
        }

        public static void SetInventory(bool open) { InventoryOpen = open; Refresh(); }
        public static void SetBuildMenu(bool open) { BuildMenuOpen = open; Refresh(); }
        public static void SetTerminal(bool open) { TerminalOpen = open; Refresh(); }

        static void Refresh()
        {
            if (AnyOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                LastCloseFrame = Time.frameCount;
                RelockUntilFrame = Time.frameCount + 5;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { InventoryOpen = false; BuildMenuOpen = false; TerminalOpen = false; LastCloseFrame = -1; LastLockFrame = -1; RelockUntilFrame = -1; }
    }
}
