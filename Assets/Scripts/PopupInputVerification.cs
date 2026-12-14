using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MintUnityFull
{
    public sealed partial class PetMenu
    {
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr window, IntPtr region);
        [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr region, int x, int y);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

        internal IEnumerator VerifyMovingPopup(string folder, Action<bool,string> check)
        {
            yield return new WaitForSecondsRealtime(1);
            pet.VerificationOwnsMotion = true;
            pet.SetMouseTracking(false);
            characterChatDirectory = Path.Combine(folder, "popup-visual-chats");
            var work = Native.MonitorAt(desktop.PetBounds.Left,desktop.PetBounds.Top).Work;
            desktop.Resize(290);
            desktop.MoveSeat(work.Left + work.Width * .35, work.Top + work.Height * .64);
            pet.manualMotion = "B5";
            yield return new WaitForSecondsRealtime(1);
            var end = new WaitForEndOfFrame();
            var background = new Color32(230,240,245,255);
            foreach (bool keqing in new[] {false,true})
            {
                pet.SelectCharacter(keqing?"keqing":"mint");
                foreach (string clip in new[] {"B5","M_27"})
                {
                    pet.manualMotion = clip;
                    pet.manualFrame = 0;
                    yield return new WaitForSecondsRealtime(.4f);
                    var area = desktop.PetBounds;
                    string label = (keqing ? "keqing-" : "mint-") + clip;
                    using (var fixture = new TransparencyProof(area,background))
                    {
                        fixture.Raise(desktop.Handle);
                        const int count = 10;
                        pet.manualFrame = (count-1)*6;
                        yield return new WaitForSecondsRealtime(.35f);
                        var expected = fixture.Capture(Path.Combine(folder,label+"-closed.png"));
                        pet.manualFrame = 0;
                        yield return new WaitForSecondsRealtime(.3f);
                        OpenCharacterChat();
                        yield return new WaitForSecondsRealtime(.3f);
                        int lost = 0, tested = 0;
                        var region = CreateRectRgn(0,0,0,0);
                        var exact = new Texture2D(area.Width,area.Height,TextureFormat.RGBA32,false,true);
                        var rendered = RenderTexture.GetTemporary(area.Width,area.Height,0,RenderTextureFormat.ARGB32);
                        try
                        {
                            for (int i=0; i<count; i++)
                            {
                                pet.manualFrame = i*6;
                                yield return null;
                                yield return end;
                                check(area.Equals(desktop.PetBounds),"Character render bounds stayed in place");
                                int kind = GetWindowRgn(desktop.Handle,region);
                                var surface = desktop.WindowBounds;
                                // Compare the native clip to the very same rendered frame.
                                // A separate playback can have a different cloth/rig settling history.
                                var previous = RenderTexture.active;
                                try
                                {
                                    Graphics.Blit(pet.Picture,rendered);
                                    RenderTexture.active = rendered;
                                    exact.ReadPixels(new Rect(0,0,area.Width,area.Height),0,0,false);
                                }
                                finally { RenderTexture.active = previous; }
                                var pixels = exact.GetRawTextureData<Color32>();
                                for (int y=0; y<area.Height; y+=2)
                                for (int x=0; x<area.Width; x+=2)
                                {
                                    if (pixels[(area.Height-1-y)*area.Width+x].a < 8) continue;
                                    tested++;
                                    if (kind != 0 && !PtInRegion(region,area.Left+x-surface.Left,area.Top+y-surface.Top)) lost++;
                                }
                            }
                        }
                        finally { DeleteObject(region); RenderTexture.ReleaseTemporary(rendered); Destroy(exact); }
                        yield return new WaitForSecondsRealtime(.35f);
                        var actual = fixture.Capture(Path.Combine(folder,label+"-open.png"));
                        int visible = 0, missing = 0;
                        for (int i=0; i<expected.Length; i++)
                        {
                            int x = area.Left + i%area.Width, y = area.Top + i/area.Width;
                            if (desktop.MenuBounds.Contains(x,y) || !FigurePixel(expected[i],background)) continue;
                            visible++;
                            if (!FigurePixel(actual[i],background)) missing++;
                        }
                        Debug.Log("MINT_POPUP_PIXELS "+label+" clipped="+lost+"/"+tested+" desktopMissing="+missing+"/"+visible);
                        check(tested>1000 && visible>300 && lost==0 && missing<=visible*.001,
                            "Full moving silhouette "+label+" clipped="+lost+"/"+tested+" desktopMissing="+missing+"/"+visible);
                        desktop.CloseMenu();
                    }
                }
            }
        }

        static bool FigurePixel(Color32 color, Color32 background)
        {
            return Math.Max(Math.Abs(color.r-background.r),Math.Max(Math.Abs(color.g-background.g),Math.Abs(color.b-background.b)))>28;
        }

        internal IEnumerator VerifyPopupInput(Action<bool,string> check)
        {
            string folder = Environment.GetEnvironmentVariable("MINT_POPUP_INPUT_PROBE");
            if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Missing popup input probe directory.");
            yield return new WaitForSecondsRealtime(1);
            pet.VerificationOwnsMotion = true;
            pet.SetRelocation(false, 5);
            desktop.Dock(true);
            pet.manualMotion = "B1";
            pet.manualFrame = 60;
            yield return new WaitForSecondsRealtime(.7f);
            for (int stage = 0; stage < 2; stage++)
            {
                if (stage == 0) { ConfigureChat(true, 15); CheckChat(pet.Now + 25); }
                else AddNotice(new CodexActivity.Alert { Key = "input-check", Title = "Input check", State = CodexDesk.State.Ready });
                var deadline = pet.Now + 8;
                while (!(stage == 0 ? Invitation : IsCodexNotice) && pet.Now < deadline) yield return null;
                check(stage == 0 ? Invitation : IsCodexNotice, "Passive popup appeared, stage " + stage);
                yield return new WaitForSecondsRealtime(.3f);
                var region = desktop.WindowBounds;
                var panel = desktop.MenuBounds;
                var body = desktop.PetBounds;
                var work = Native.MonitorAt(panel.Left,panel.Top).Work;
                var margin = new Native.Point(); var padding = new Native.Point();
                bool gotMargin = false, gotPadding = false;
                for (int y = Math.Max(region.Top,work.Top) + 8; y < Math.Min(region.Bottom,work.Bottom) - 8; y += 8)
                for (int x = Math.Max(region.Left,work.Left) + 8; x < Math.Min(region.Right,work.Right) - 8; x += 8)
                {
                    if (panel.Contains(x,y) || desktop.HitScreen(x,y)) continue;
                    if (!body.Contains(x,y) && !gotMargin) { margin = new Native.Point(x,y); gotMargin = true; }
                    if (body.Contains(x,y) && !gotPadding) { padding = new Native.Point(x,y); gotPadding = true; }
                }
                check(gotMargin && gotPadding, "Both kinds of transparent space are present");
                double scale = panel.Width / (double)Width;
                int buttonX = panel.Left + (int)(38 * scale);
                int buttonY = panel.Bottom - (int)((stage == 0 && AlternateReply != null ? 40 : 16) * scale);
                var path = Path.Combine(folder,"stage-" + stage);
                var points = new long[] { desktop.Handle.ToInt64(), Math.Max(region.Left,work.Left), Math.Max(region.Top,work.Top),
                    Math.Min(region.Right,work.Right), Math.Min(region.Bottom,work.Bottom), margin.X, margin.Y, padding.X, padding.Y, buttonX, buttonY };
                File.WriteAllText(path + ".tmp", string.Join(",", Array.ConvertAll(points, n => n.ToString(CultureInfo.InvariantCulture))));
                File.Move(path + ".tmp",path + ".ready");
                deadline = pet.Now + 30;
                while (!File.Exists(path + ".clicked") && pet.Now < deadline) yield return null;
                check(File.Exists(path + ".clicked"), "Independent window received outside clicks, stage " + stage);
                yield return new WaitForSecondsRealtime(.3f);
                check(stage == 0 ? Talking && !Invitation : IsCodexPanel, "Popup button handled its first click, stage " + stage);
                desktop.CloseMenu();
            }
        }
    }
}
