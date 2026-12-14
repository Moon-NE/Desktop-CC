using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        bool volumeChanged;
        readonly Texture2D[] speakerIcons = new Texture2D[4];

        void CommitVolume()
        {
            if (!volumeChanged) return;
            pet.Save();
            volumeChanged = false;
        }

        void DrawVoiceVolume()
        {
            GUI.Box(new Rect(10, 82, Width - 20, 49), GUIContent.none, card);
            int value = pet.settings.VoiceVolume;
            GUI.Label(new Rect(45, 84, 152, 19), T("语音音量", "ボイス音量", "Voice volume"), label);
            GUI.Label(new Rect(Width - 55, 84, 42, 19), value + "%", status);

            int icon = value == 0 ? 0 : value < 34 ? 1 : value < 67 ? 2 : 3;
            if (!speakerIcons[icon]) speakerIcons[icon] = SpeakerIcon(icon);
            if (GUI.Button(new Rect(11, 95, 30, 30), GUIContent.none, GUIStyle.none))
                pet.ToggleVoiceMute();
            var tint=GUI.color;
            GUI.color=pet.IsLacrimosa?Gray(236):new Color32(36,33,36,255);
            GUI.DrawTexture(new Rect(17, 97, 22, 22), speakerIcons[icon]);
            GUI.color=tint;

            var hit = new Rect(42, 102, Width - 63, 24);
            float left = hit.x + 7, right = hit.xMax - 7, center = hit.center.y;
            int control = GUIUtility.GetControlID("VoiceVolume".GetHashCode(), FocusType.Passive, hit);
            var e = Event.current;
            var kind = e.GetTypeForControl(control);
            bool begin = kind == EventType.MouseDown && e.button == 0 && hit.Contains(e.mousePosition);
            bool captured = GUIUtility.hotControl == control;
            if (begin || captured && (kind == EventType.MouseDrag || kind == EventType.MouseUp))
            {
                GUIUtility.hotControl = control;
                float pointerX = e.mousePosition.x;
                var bounds = desktop.MenuBounds;
                if (!pet.WindowPreview && bounds.Width > 0 && Native.GetCursorPos(out var pointer))
                    pointerX = (pointer.X - bounds.Left) * Width / bounds.Width;
                int next = Mathf.RoundToInt(Mathf.InverseLerp(left, right, pointerX) * 100);
                if (next != pet.settings.VoiceVolume)
                {
                    pet.SetVoiceVolume(next);
                    volumeChanged = true;
                }
                if (kind == EventType.MouseUp)
                {
                    GUIUtility.hotControl = 0;
                    CommitVolume();
                }
                e.Use();
            }
            if (e.type != EventType.Repaint) return;
            float x = Mathf.Lerp(left, right, pet.settings.VoiceVolume / 100f);
            var ink = label.normal.textColor;
            GUI.DrawTexture(new Rect(left, center - 2, right - left, 4), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0, pet.IsLacrimosa?Gray(69):Color.Lerp(ink, Color.white, .7f), 0, 2);
            if (x > left)
                GUI.DrawTexture(new Rect(left, center - 2, x - left, 4), Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, true, 0, ink, 0, 2);
            GUI.DrawTexture(new Rect(x - 6, center - 6, 12, 12), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0, ink, 0, 6);
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var direction = b - a;
            return Vector2.Distance(p, a + direction * Mathf.Clamp01(Vector2.Dot(p - a, direction) / direction.sqrMagnitude));
        }

        Texture2D SpeakerIcon(int level)
        {
            const int size = 64;
            var vertices = new[] { new Vector2(2,9), new Vector2(6,9), new Vector2(11,5),
                new Vector2(11,19), new Vector2(6,15), new Vector2(2,15), new Vector2(2,9) };
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + .5f) * 24 / size, 24 - (y + .5f) * 24 / size);
                float distance = 24;
                for (int i = 1; i < vertices.Length; i++)
                    distance = Mathf.Min(distance, Segment(p, vertices[i-1], vertices[i]));
                if (level == 0)
                {
                    distance = Mathf.Min(distance, Segment(p, new Vector2(15,9), new Vector2(21,15)));
                    distance = Mathf.Min(distance, Segment(p, new Vector2(15,15), new Vector2(21,9)));
                }
                else
                {
                    var offset = p - new Vector2(10,12);
                    if (offset.x > Mathf.Abs(offset.y))
                        for (int i = 0; i < level; i++)
                            distance = Mathf.Min(distance, Mathf.Abs(offset.magnitude - (5 + 3*i)));
                }
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01((1 - distance) * size / 24)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            textures.Add(texture);
            return texture;
        }
    }
}
