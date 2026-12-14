using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace MintUnityFull
{
    internal static partial class Native
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X, Y; public Point(double x, double y) { X = (int)Math.Round(x); Y = (int)Math.Round(y); } }
        [StructLayout(LayoutKind.Sequential)] internal struct Rect
        {
            public int Left, Top, Right, Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
            public bool Contains(double x, double y) { return x >= Left && x < Right && y >= Top && y < Bottom; }
        }
        [StructLayout(LayoutKind.Sequential)] internal struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }
        internal sealed class Surface { public IntPtr Handle; public Rect Bounds; }
        private delegate bool EnumProc(IntPtr window, IntPtr arg);
        internal delegate IntPtr MouseProc(int code, IntPtr message, IntPtr data);
        internal delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint thread, uint time);
        [DllImport("user32.dll")] internal static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [StructLayout(LayoutKind.Sequential)] internal struct MouseInfo { public Point Position; public uint Data, Flags, Time; public UIntPtr Extra; }
        [DllImport("user32.dll")] internal static extern IntPtr SetWindowsHookEx(int kind, MouseProc callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string module);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr arg);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] internal static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] internal static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint x, out uint y);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int DwmRect(IntPtr window, int attribute, out Rect rect, int size);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int DwmInt(IntPtr window, int attribute, out int value, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int max);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);

        internal static MonitorInfo MonitorAt(double x, double y)
        {
            MonitorInfo info = new MonitorInfo(); info.Size = Marshal.SizeOf(typeof(MonitorInfo));
            GetMonitorInfo(MonitorFromPoint(new Point(x, y), 2), ref info);
            return info;
        }
        internal static bool IsAbove(IntPtr upper, IntPtr lower)
        {
            for (IntPtr current = GetWindow(lower, 3); current != IntPtr.Zero; current = GetWindow(current, 3))
                if (current == upper) return true;
            return false;
        }
        internal static void MaintainWindowOrder(IntPtr window)
        {
            if (IsWindowVisible(window) && NeedsRaise(window))
            {
                // NOSENDCHANGING lets Windows reorder before waiting for a rendering
                // thread's WM_WINDOWPOSCHANGING. The pet never activates or moves here.
                SetWindowPos(window, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200 | 0x400);
            }
        }
        internal static bool NeedsRaise(IntPtr window)
        {
            if ((GetWindowLong(window, -20) & 0x00000008) == 0) return true;
            Rect pet; if (!GetWindowRect(window, out pet)) return false;
            // Z-order is independent of geometry. Taskbar activation can change only the former.
            for (IntPtr above = GetWindow(window, 3); above != IntPtr.Zero; above = GetWindow(above, 3))
            {
                if (!IsWindowVisible(above) || IsIconic(above)) continue;
                if (GetWindow(above, 4) == window) continue; // Preserve our owned popup menus.
                Rect other;
                if (!GetWindowRect(above, out other) || !SeatPlanner.Overlaps(other, pet)) continue;
                int cloaked; if (DwmInt(above, 14, out cloaked, 4) == 0 && cloaked != 0) continue;
                return true;
            }
            return false;
        }
        delegate bool MonitorVisitor(IntPtr monitor,IntPtr dc,ref Rect rect,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorVisitor visit, IntPtr data);
        internal static double MaximumMonitorScale()
        {
            double largest=1;
            EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr monitor,IntPtr dc,ref Rect rect,IntPtr data){
                largest=Math.Max(largest,MonitorScale(monitor));return true;
            },IntPtr.Zero);
            return largest;
        }
        internal static double ScaleAt(double x,double y){return MonitorScale(MonitorFromPoint(new Point(x,y),2));}
        static double MonitorScale(IntPtr monitor)
        {
            uint dx, dy;
            try { if (GetDpiForMonitor(monitor, 0, out dx, out dy) == 0) return dx / 96.0; }
            catch (EntryPointNotFoundException) { }
            return 1;
        }
        internal static bool Bounds(IntPtr window, out Rect rect)
        {
            if (DwmRect(window, 9, out rect, Marshal.SizeOf(typeof(Rect))) == 0 && rect.Width > 0) return true;
            return GetWindowRect(window, out rect);
        }
        internal static bool Usable(IntPtr window, IntPtr excluded, out Rect rect)
        {
            rect = new Rect();
            if (window == excluded || !IsWindow(window) || !IsWindowVisible(window) || IsIconic(window)) return false;
            int cloaked; if (DwmInt(window, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
            int style = GetWindowLong(window, -16), extended = GetWindowLong(window, -20);
            if ((extended & (0x80|0x20)) != 0 || (style & 0x40000000) != 0) return false;
            // Custom-chrome application windows need not have WS_CAPTION or
            // WS_THICKFRAME. Accept unowned opaque popups, excluding overlays.
            if ((style & 0x00C40000) == 0 && ((style & unchecked((int)0x80000000)) == 0 || (extended & (0x80000|0x08000000)) != 0 || GetWindow(window,4) != IntPtr.Zero)) return false;
            StringBuilder cls = new StringBuilder(256); GetClassName(window, cls, cls.Capacity);
            string name = cls.ToString();
            if (name == "Shell_TrayWnd" || name == "Shell_SecondaryTrayWnd" || name == "Progman" || name == "WorkerW" || name == "#32768" || name == "tooltips_class32" || name == "XamlExplorerHostIslandWindow") return false;
            return Bounds(window, out rect) && rect.Width >= 100 && rect.Height >= 60;
        }
        internal static List<Surface> Windows(IntPtr excluded)
        {
            List<Surface> result = new List<Surface>();
            EnumWindows(delegate(IntPtr window, IntPtr unused) {
                Rect rect; if (Usable(window, excluded, out rect)) result.Add(new Surface { Handle = window, Bounds = rect });
                return true;
            }, IntPtr.Zero);
            return result;
        }
        internal static Surface FindSeat(List<Surface> windows, double x, double y, double radius, double headroom, double visibleFootY=double.NaN)
        {
            Surface best = null; double distance = radius + 1;
            for (int i = 0; i < windows.Count; i++)
            {
                Surface candidate = windows[i]; Rect r = candidate.Bounds;
                double delta = Math.Abs(y - r.Top);
                if (!double.IsNaN(visibleFootY) && !double.IsInfinity(visibleFootY)) delta = Math.Min(delta,Math.Abs(visibleFootY-r.Top));
                if (x < r.Left + 16 || x > r.Right - 16 || delta > radius || delta >= distance) continue;
                if (r.Top - MonitorAt(x, r.Top).Monitor.Top < headroom) continue;
                bool covered = false;
                for (int j = 0; j < i; j++) if (windows[j].Bounds.Contains(x, r.Top + 3)) { covered = true; break; }
                if (!covered) { best = candidate; distance = delta; }
            }
            return best;
        }
    }
}

