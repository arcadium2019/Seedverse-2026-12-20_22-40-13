using Seedverse.Core;
using Seedverse.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seedverse.UI
{
    /// <summary>Écran du terminal : tâches de calibration et journal de la simulation (police à chasse fixe).</summary>
    public class TerminalScreen : MonoBehaviour
    {
        public static TerminalScreen Instance { get; private set; }

        int _openedFrame = -1;
        Vector2 _scroll;
        float _openTime;
        Font _mono;
        GUIStyle _text, _title, _dim;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake() => Instance = this;

        public void Open()
        {
            _openedFrame = Time.frameCount;
            _openTime = Time.time;
            _scroll = new Vector2(0, float.MaxValue);
            UIState.SetTerminal(true);
            GlitchFX.Trigger(0.25f);
            if (StoryManager.Instance != null) StoryManager.Instance.Unread = false;
        }

        public void Close() => UIState.SetTerminal(false);

        void Update()
        {
            if (!UIState.TerminalOpen || Time.frameCount == _openedFrame) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) Close();
        }

        void Styles()
        {
            if (_text != null) return;
            _mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Cascadia Mono", "Courier New", "Menlo", "Monospace" }, 16);
            var green = new Color(0.75f, 1f, 0.9f);
            _text = new GUIStyle(GUI.skin.label) { font = _mono, fontSize = 16, wordWrap = true, richText = true, normal = { textColor = green } };
            _title = new GUIStyle(_text) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = GlitchFX.Magenta } };
            _dim = new GUIStyle(_text) { fontSize = 14, normal = { textColor = new Color(0.6f, 0.7f, 0.8f) } };
        }

        void OnGUI()
        {
            if (!UIState.TerminalOpen) return;
            var story = StoryManager.Instance;
            if (story == null) return;
            GUI.depth = 0;
            Styles();

            float w = Mathf.Min(900f, Screen.width - 80f), h = Mathf.Min(620f, Screen.height - 80f);
            var panel = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GuiUtil.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.5f));
            GuiUtil.Fill(panel, new Color(0.06f, 0.06f, 0.12f, 0.97f));
            GuiUtil.Fill(new Rect(panel.x, panel.y, panel.width, 3), GlitchFX.Magenta);

            float x = panel.x + 24, y = panel.y + 16, inner = panel.width - 48;
            GUI.Label(new Rect(x, y, inner, 28), $"SIM://INSTANCE-{story.InstanceText}", _title);
            y += 34;

            var act = story.CurrentAct;
            if (act != null)
            {
                GUI.Label(new Rect(x, y, inner, 24), $"TÂCHES DE CALIBRATION · {act.title}", _text);
                y += 28;
                foreach (var o in act.objectives)
                {
                    bool done = story.IsDone(o);
                    string box = done ? "<color=#9BF5A6>[x]</color>" : "[ ]";
                    string count = o.target > 1 ? $"  {story.Progress(o)}/{o.target}" : "";
                    GUI.Label(new Rect(x + 8, y, inner, 22), $"{box} {o.text}{count}", _text);
                    y += 22;
                }
            }
            else
            {
                GUI.Label(new Rect(x, y, inner, 44), "TÂCHES DE CALIBRATION : aucune. Chargement de la prochaine série...\n(la suite arrive à la prochaine mise à jour)", _text);
                y += 44;
            }

            y += 14;
            GuiUtil.Fill(new Rect(x, y, inner, 1), new Color(1, 1, 1, 0.15f));
            y += 8;
            GUI.Label(new Rect(x, y, inner, 24), "JOURNAL", _text);
            y += 26;

            // Journal (le plus récent en bas), avec effet machine à écrire sur le dernier message.
            var view = new Rect(x, y, inner, panel.yMax - y - 36);
            float contentH = 0;
            var heights = new float[story.Logs.Count];
            for (int i = 0; i < story.Logs.Count; i++)
            {
                heights[i] = _text.CalcHeight(new GUIContent(story.Logs[i]), inner - 20) + 12;
                contentH += heights[i];
            }
            _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0, 0, inner - 20, contentH));
            float ly = 0;
            for (int i = 0; i < story.Logs.Count; i++)
            {
                string log = story.Logs[i];
                if (i == story.Logs.Count - 1)
                {
                    int chars = Mathf.Clamp((int)((Time.time - _openTime) * 60f), 0, log.Length);
                    log = log.Substring(0, chars) + (chars < log.Length || Mathf.Repeat(Time.time, 1f) < 0.5f ? "_" : "");
                }
                GUI.Label(new Rect(0, ly, inner - 20, heights[i]), log, _text);
                ly += heights[i];
            }
            GUI.EndScrollView();

            GUI.Label(new Rect(x, panel.yMax - 30, inner, 24), "E, Tab ou Échap pour fermer", _dim);
            GlitchFX.Draw();
        }
    }
}
