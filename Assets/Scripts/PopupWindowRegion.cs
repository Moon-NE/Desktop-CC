using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MintUnityFull
{
    internal sealed class PopupWindowRegion : IDisposable
    {
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] static extern IntPtr ExtCreateRegion(IntPtr transform, uint bytes, [In] int[] data);
        [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr result, IntPtr first, IntPtr second, int mode);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);

        const int Columns = 128, Rows = 64;
        sealed class PresentedFrame
        {
            internal readonly bool[] Cells = new bool[Columns*Rows];
            internal Native.Rect Bounds, Panel, Portraits;
            internal IntPtr Region;
        }
        readonly PresentedFrame[] history = {new PresentedFrame(),new PresentedFrame(),new PresentedFrame()};
        int nextFrame;
        readonly bool[] shape = new bool[Columns*Rows];
        readonly int[] rectangles = new int[8 + 4*Rows*((Columns+1)/2)];
        RenderTexture coverage;
        Texture2D readback;
        Material reduce;
        Native.Rect lastPet, lastPanel, lastPortraits;
        bool hasFrame, dirty;
        internal bool Applied { get; private set; }

        internal Rect ReadShape(RenderTexture frame)
        {
            if (coverage == null)
            {
                reduce = new Material(Resources.Load<Shader>("PopupCoverage"));
                reduce.SetVector("_CoverageGrid",new Vector4(Columns,Rows,0,0));
                coverage = new RenderTexture(Columns,Rows,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                coverage.Create();
                readback = new Texture2D(Columns,Rows,TextureFormat.RGBA32,false,true);
            }
            // The native region clips both drawing and input. Read this camera frame
            // before IMGUI presents it. A delayed pointer mask can cut a moving leg.
            var original = RenderTexture.active;
            try
            {
                if (reduce.shader.isSupported) Graphics.Blit(frame,coverage,reduce);
                else Graphics.Blit(frame,coverage);
                RenderTexture.active = coverage;
                readback.ReadPixels(new Rect(0,0,Columns,Rows),0,0,false);
            }
            finally { RenderTexture.active = original; }
            var cells = readback.GetRawTextureData<Color32>();
            Array.Clear(shape,0,shape.Length);
            int left=Columns,top=Rows,right=0,bottom=0;
            for (int y=0; y<Rows; y++)
            for (int x=0; x<Columns; x++)
            {
                if (cells[(Rows-1-y)*Columns+x].a == 0) continue;
                left=Math.Min(left,x); top=Math.Min(top,y);
                right=Math.Max(right,x+1); bottom=Math.Max(bottom,y+1);
                // Include bilinear edges outside the source footprint.
                for (int yy=Math.Max(0,y-1); yy<=Math.Min(Rows-1,y+1); yy++)
                for (int xx=Math.Max(0,x-1); xx<=Math.Min(Columns-1,x+1); xx++)
                    shape[yy*Columns+xx] = true;
            }
            return right>left?Rect.MinMaxRect((float)left/Columns,(float)top/Rows,(float)right/Columns,(float)bottom/Rows):default(Rect);
        }

        internal void RememberFrame(Native.Rect localBounds,Native.Rect presentedPanel,Native.Rect portraits=default(Native.Rect))
        {
            // A change of pose can move and resize the camera's drawing rectangle.
            // Keep each in-flight frame in the window coordinates in which it was drawn.
            var slot=history[nextFrame];
            bool changed=slot.Region==IntPtr.Zero || !slot.Bounds.Equals(localBounds) || !slot.Panel.Equals(presentedPanel) || !slot.Portraits.Equals(portraits);
            for(int i=0; !changed && i<shape.Length; i++) changed=slot.Cells[i]!=shape[i];
            if(changed)
            {
                var region=BodyRegion(localBounds);
                if(region==IntPtr.Zero) return;
                // Leave each former panel location drawable while its transparent
                // replacement frames present. Otherwise a later region expansion
                // can uncover the old panel edges still held by the compositor.
                if(!IncludeRect(region,presentedPanel)||!IncludeRect(region,portraits)){DeleteObject(region);return;}
                if(slot.Region!=IntPtr.Zero) DeleteObject(slot.Region);
                slot.Region=region;
                slot.Bounds=localBounds;
                slot.Panel=presentedPanel;
                slot.Portraits=portraits;
                Array.Copy(shape,slot.Cells,shape.Length);
                dirty=true;
            }
            nextFrame=(nextFrame+1)%history.Length;
            hasFrame = true;
        }

        static bool IncludeRect(IntPtr region,Native.Rect box)
        {
            if(box.Width<=0||box.Height<=0)return true;
            var extra=CreateRectRgn(box.Left,box.Top,box.Right,box.Bottom);
            if(extra==IntPtr.Zero)return false;
            try{return CombineRgn(region,region,extra,2)!=0;}
            finally{DeleteObject(extra);}
        }

        internal void Update(IntPtr window, Native.Rect surface, Native.Rect pet, Native.Rect panel, bool open, Native.Rect portraits=default(Native.Rect))
        {
            if (!open)
            {
                if (Applied && SetWindowRgn(window, IntPtr.Zero, true) != 0) Applied = false;
                if (hasFrame) ClearHistory();
                return;
            }
            pet = Local(pet, surface);
            panel = Local(panel, surface);
            portraits=Local(portraits,surface);
            if (Applied && !dirty && pet.Equals(lastPet) && panel.Equals(lastPanel) && portraits.Equals(lastPortraits)) return;

            IntPtr region = CreateRectRgn(panel.Left, panel.Top, panel.Right, panel.Bottom);
            try
            {
                const int union = 2;
                if(region==IntPtr.Zero || !hasFrame || !IncludeRect(region,portraits)) return;
                foreach(var frame in history)
                    if(frame.Region!=IntPtr.Zero && CombineRgn(region,region,frame.Region,union)==0) return;
                if (SetWindowRgn(window, region, true) == 0) return;
                region = IntPtr.Zero; // Windows now owns the combined region.
                lastPet = pet;
                lastPanel = panel;
                lastPortraits=portraits;
                Applied = true;
                dirty = false;
            }
            finally
            {
                if (region != IntPtr.Zero) DeleteObject(region);
            }
        }

        IntPtr BodyRegion(Native.Rect pet)
        {
            // RGNDATAHEADER followed by non-overlapping scanline rectangles.
            int end = 8;
            for (int y=0; y<Rows; y++)
            {
                int top=pet.Top+y*pet.Height/Rows, bottom=pet.Top+(y+1)*pet.Height/Rows;
                if (bottom==top) continue;
                for (int x=0; x<Columns;)
                {
                    if (!shape[y*Columns+x]) { x++; continue; }
                    int start=x++;
                    while (x<Columns && shape[y*Columns+x]) x++;
                    int left=pet.Left+start*pet.Width/Columns, right=pet.Left+x*pet.Width/Columns;
                    if (right==left) continue;
                    rectangles[end++]=left; rectangles[end++]=top;
                    rectangles[end++]=right; rectangles[end++]=bottom;
                }
            }
            if (end==8) return CreateRectRgn(0,0,0,0);
            rectangles[0]=32; rectangles[1]=1; rectangles[2]=(end-8)/4; rectangles[3]=(end-8)*sizeof(int);
            rectangles[4]=pet.Left; rectangles[5]=pet.Top; rectangles[6]=pet.Right; rectangles[7]=pet.Bottom;
            return ExtCreateRegion(IntPtr.Zero,(uint)(end*sizeof(int)),rectangles);
        }

        void ClearHistory()
        {
            foreach(var frame in history)
            {
                if(frame.Region!=IntPtr.Zero) DeleteObject(frame.Region);
                frame.Region=IntPtr.Zero;
            }
            hasFrame=false;
            nextFrame=0;
        }

        public void Dispose()
        {
            ClearHistory();
            if (coverage != null) { coverage.Release(); UnityEngine.Object.Destroy(coverage); }
            if (readback != null) UnityEngine.Object.Destroy(readback);
            if (reduce != null) UnityEngine.Object.Destroy(reduce);
        }

        internal static Native.Rect Local(Native.Rect rect, Native.Rect surface)
        {
            if(rect.Width<=0||rect.Height<=0)return default(Native.Rect);
            return new Native.Rect { Left = rect.Left - surface.Left, Top = rect.Top - surface.Top,
                Right = rect.Right - surface.Left, Bottom = rect.Bottom - surface.Top };
        }
    }
}
