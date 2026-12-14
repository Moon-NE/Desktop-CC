using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        Texture2D pinIcon;
        string SendKeyName => pet.settings.EnterSends ? "Enter" : "Ctrl+Enter";
        string SendKeyHint => SendKeyName + T(" 发送"," で送信"," to send");

        internal static bool MatchesSendKey(Event e,bool enterSends)
        {
            if (e.type != EventType.KeyDown || (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter))
                return false;
            return !e.shift && !e.alt && !e.command && e.control != enterSends;
        }

        bool ConsumeSendKey(string editor)
        {
            var e = Event.current;
            bool composing = !string.IsNullOrEmpty(Input.compositionString);
            if (composing) imeCommitUntil = Time.realtimeSinceStartup + .12f;
            if (composing || Time.realtimeSinceStartup < imeCommitUntil || !GUI.enabled ||
                GUI.GetNameOfFocusedControl() != editor || !MatchesSendKey(e,pet.settings.EnterSends)) return false;
            e.Use();
            return true;
        }

        void DrawPositionPin()
        {
            bool pinned=pet.settings.LockPosition;
            string name=pinned ? T("解锁位置","位置固定を解除","Unpin position") : T("锁定位置","位置を固定","Pin position");
            var box=new Rect(Width-68,13,28,26);
            if (GUI.Button(box,new GUIContent("",name),pinned ? selected : button)) pet.SetPositionLock(!pinned);
            if (!pinIcon)
            {
                const int size=48;
                pinIcon=new Texture2D(size,size,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
                var pixels=new Color32[size*size];
                var outline=new[]{new Vector2(7,3),new Vector2(17,3),new Vector2(15,6),new Vector2(15,11),
                    new Vector2(18,14),new Vector2(18,15),new Vector2(6,15),new Vector2(6,14),new Vector2(9,11),
                    new Vector2(9,6),new Vector2(7,3)};
                for(int y=0;y<size;y++) for(int x=0;x<size;x++)
                {
                    var point=new Vector2((x+.5f)*24/size,24-(y+.5f)*24/size);
                    float d=Segment(point,new Vector2(12,15),new Vector2(12,22));
                    for(int i=1;i<outline.Length;i++) d=Mathf.Min(d,Segment(point,outline[i-1],outline[i]));
                    pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01((1.25f-d)*size/24));
                }
                pinIcon.SetPixels32(pixels);pinIcon.Apply(false,true);textures.Add(pinIcon);
            }
            var color=GUI.color;
            GUI.color=label.normal.textColor;
            GUI.DrawTexture(new Rect(box.x+5,box.y+3,18,20),pinIcon);
            GUI.color=color;
            if(box.Contains(Event.current.mousePosition))
                GUI.Label(new Rect(52,27,Width-132,17),name,small);
        }
    }
}
