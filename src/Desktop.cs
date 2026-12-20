using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;

namespace Entfrierer
{
    // Only IDs, process names and window attributes. Titles are compared, never stored.
    public sealed class Target
    {
        public long Handle;
        public int Pid, Thread;
        public string Name;
        public bool Hung;
        internal IntPtr H { get { return new IntPtr(Handle); } }
    }

    public sealed class Window
    {
        public Target Id;
        public string Class;
        public bool Visible, Minimized, Maximized, Enabled, Topmost, Layered, Transparent;
        public bool NoActivate, Tool, Framed, Owned, HasOwnedWindows, Large, UnderMouse, SessionWindow, Backdrop;
        public int? Alpha, Cloaked;
        public int X, Y, Width, Height, BarHits, Z;
        internal long Started;

        internal bool OnScreen {
            get { return SessionWindow && Visible && !Minimized && Cloaked == 0 &&
                         Width > 0 && Height > 0 && Class != "" && Class != "#32768" &&
                         Class != "tooltips_class32"; }
        }

        // The invisible session background lies over the local desktop and takes its clicks.
        internal bool Blocking { get { return Backdrop && OnScreen && !Transparent; } }
    }

    public sealed class Snapshot
    {
        public string Cursor;
        public Target Foreground, Pointer, Taskbar;
        public bool MouseDown;
        public List<Target> BarSamples = new List<Target>();
        public List<Target> Captures = new List<Target>();
        public List<Window> Windows = new List<Window>();
        public List<string> Clients = new List<string>();
        public int UnknownThreads, UnverifiedClients, Displays;
        internal bool Busy { get { return Cursor == "wait" || Cursor == "working"; } }
        internal Dictionary<int, Client> Known = new Dictionary<int, Client>();
    }

    internal sealed class Client
    {
        internal string Name;
        internal long Started;
        internal bool CanRelease { get { return Name == "TSClient" || Name == "APPServerClient"; } }

        internal static Client Identify(Process p) {
            if (p.SessionId != Desktop.Session) return null;
            string name;
            switch (p.ProcessName.ToLowerInvariant()) {
                case "tsclient": name="TSClient"; break;
                case "appserverclient": name="APPServerClient"; break;
                case "2xkoff": name="2xKOff"; break;
                default: return null;
            }
            string exe = p.MainModule.FileName;
            foreach (var root in new [] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    Environment.GetEnvironmentVariable("ProgramW6432") }) {
                if (String.IsNullOrEmpty(root)) continue;
                if (String.Equals(exe, Path.Combine(root, "Parallels", "Client", name + ".exe"),
                                  StringComparison.OrdinalIgnoreCase))
                    return new Client { Name = name, Started = p.StartTime.ToUniversalTime().Ticks };
            }
            return null;
        }
    }

    internal static class Desktop
    {
        internal static readonly int Session = Process.GetCurrentProcess().SessionId;
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct Gui {
            public int Size, Flags;
            public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            public Rect CaretRect;
        }
        [StructLayout(LayoutKind.Sequential)] struct CursorInfo {
            public int Size, Flags;
            public IntPtr Cursor;
            public Point Position;
        }

        delegate bool Visit(IntPtr h, IntPtr param);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visit cb, IntPtr state);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int thread, ref Gui info);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect rect);
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr LoadCursorW(IntPtr instance, IntPtr name);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int which);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int what);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int index);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int size);
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out int value, int size);
        [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeoutW(IntPtr h, int msg, IntPtr w, IntPtr l, int flags, int ms, out IntPtr result);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpi);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int size);
        [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int index, int value);

        // The session background of the RAS server arrives as a transparent, screen-sized window.
        // It comes to the front on focus changes and swallows every local click.
        static readonly Regex Backdrop = new Regex(@"^\{[0-9A-Fa-f-]{36}\}_Memshell",RegexOptions.CultureInvariant);
        internal static bool IsBackdrop(string cls, string title) { return cls=="RAIL_WINDOW" && Backdrop.IsMatch(title); }

        static string Title(IntPtr h) {
            var title=new StringBuilder(128);
            GetWindowTextW(h,title,title.Capacity);
            return title.ToString();
        }

        // Only layered windows can pass clicks on. Position, order and content stay as they are.
        internal static bool LetThrough(IntPtr h) {
            int ex=GetWindowLongW(h,-20);
            if ((ex & 0x80020)!=0x80000) return false;
            SetWindowLongW(h,-20,ex|0x20);
            return (GetWindowLongW(h,-20)&0x20)!=0;
        }

        internal static int ReleaseBackdrop() {
            int released=0;
            EnumWindows(delegate(IntPtr h, IntPtr unused) {
                if (ClassName(h)!="RAIL_WINDOW" || (GetWindowLongW(h,-20) & 0x80020)!=0x80000) return true;
                if (!IsBackdrop("RAIL_WINDOW",Title(h))) return true;
                int pid;
                GetWindowThreadProcessId(h,out pid);
                try {
                    using (var p=Process.GetProcessById(pid)) {
                        var client=Client.Identify(p);
                        if (client!=null && client.Name=="TSClient" && LetThrough(h)) released++;
                    }
                } catch (Exception) { }
                return true;
            }, IntPtr.Zero);
            return released;
        }

        static string ClassName(IntPtr h) {
            var name = new StringBuilder(256);
            return GetClassName(h, name, name.Capacity) > 0 ? name.ToString() : "";
        }

        internal static Target Describe(IntPtr h) {
            if (h == IntPtr.Zero) return null;
            int pid;
            int tid = GetWindowThreadProcessId(h, out pid);
            if (tid == 0 || pid <= 0) return null;
            var t = new Target { Handle = h.ToInt64(), Pid = pid, Thread = tid, Hung = IsHungAppWindow(h) };
            try { using (var p = Process.GetProcessById(pid)) t.Name = p.ProcessName; }
            catch (Exception) { t.Name = "?"; }
            return t;
        }

        static Target At(Point p) { return Describe(GetAncestor(WindowFromPoint(p), 2)); }

        internal static bool ButtonsDown() {
            foreach (int key in new [] {1, 2, 4, 5, 6})
                if (GetAsyncKeyState(key) < 0) return true;
            return false;
        }

        internal static bool Capture(int tid, out IntPtr hwnd) {
            var info = new Gui { Size = Marshal.SizeOf(typeof(Gui)) };
            bool ok = GetGUIThreadInfo(tid, ref info);
            hwnd = info.Capture;
            return ok;
        }

        internal static Window DescribeWindow(Target t, Client p, Snapshot s, int z) {
            IntPtr h = t.H;
            Rect r;
            if (!GetWindowRect(h, out r)) return null;
            int style = GetWindowLongW(h, -16), ex = GetWindowLongW(h, -20), cloak;
            var w = new Window {
                Id=t, Started=p.Started, Class=ClassName(h), Z=z,
                SessionWindow=p.Name == "TSClient", Visible=IsWindowVisible(h), Enabled=IsWindowEnabled(h),
                Minimized=IsIconic(h), Maximized=IsZoomed(h), Owned=GetWindow(h, 4) != IntPtr.Zero,
                X=r.Left, Y=r.Top, Width=r.Right-r.Left, Height=r.Bottom-r.Top,
                Topmost=(ex & 8)!=0, Transparent=(ex & 0x20)!=0, Layered=(ex & 0x80000)!=0,
                NoActivate=(ex & 0x08000000)!=0, Tool=(ex & 0x80)!=0,
                Framed=(style & 0x00C40000)!=0, UnderMouse=s.Pointer != null && s.Pointer.Handle == t.Handle
            };
            if (DwmGetWindowAttribute(h, 14, out cloak, 4) == 0) w.Cloaked=cloak;
            w.Backdrop=IsBackdrop(w.Class,Title(h));
            uint key, flags; byte alpha;
            if (w.Layered && GetLayeredWindowAttributes(h, out key, out alpha, out flags) && (flags & 2)!=0)
                w.Alpha=alpha;
            foreach (Target b in s.BarSamples) if (b != null && b.Handle == t.Handle) w.BarHits++;
            if (w.Visible && !w.Minimized && w.Width > 0 && w.Height > 0) {
                var rect = new Rectangle(w.X, w.Y, w.Width, w.Height);
                foreach (var monitor in Screen.AllScreens) {
                    var bounds = monitor.Bounds;
                    var overlap = Rectangle.Intersect(rect, bounds);
                    if ((long)overlap.Width*overlap.Height >= 0.80*bounds.Width*bounds.Height) w.Large=true;
                }
            }
            return w;
        }

        static void SampleBar(Snapshot s, IntPtr h) {
            var bar = Describe(h);
            if (bar == null || bar.Name != "explorer" || !IsWindowVisible(h)) return;
            if (ClassName(h) == "Shell_TrayWnd") s.Taskbar=bar;
            Rect r;
            if (!GetWindowRect(h, out r)) return;
            int width=r.Right-r.Left, height=r.Bottom-r.Top;
            if (width <= 0 || height <= 0) return;
            for (int i=1; i<=3; i++)
                s.BarSamples.Add(At(new Point(r.Left + width*(width>height ? i : 2)/4,
                                              r.Top + height*(height>width ? i : 2)/4)));
        }

        internal static Snapshot Read() {
            var s = new Snapshot { Displays=Screen.AllScreens.Length, Foreground=Describe(GetForegroundWindow()), MouseDown=ButtonsDown(), Cursor="unknown" };
            var ci = new CursorInfo { Size=Marshal.SizeOf(typeof(CursorInfo)) };
            if (GetCursorInfo(ref ci)) {
                s.Cursor=(ci.Flags & 1)==0 ? "hidden" :
                    ci.Cursor==LoadCursorW(IntPtr.Zero,new IntPtr(32514)) ? "wait" :
                    ci.Cursor==LoadCursorW(IntPtr.Zero,new IntPtr(32650)) ? "working" : "other";
                s.Pointer=At(ci.Position);
            }
            var threads=new HashSet<int>();
            var top=new List<IntPtr>();
            foreach (string name in new [] {"TSClient","APPServerClient","2xKOff"}) {
                foreach (var p in Process.GetProcessesByName(name)) using (p) {
                    try {
                        if (p.SessionId!=Session) continue;
                        var client=Client.Identify(p);
                        if (client==null) { s.UnverifiedClients++; continue; }
                        s.Known[p.Id]=client;
                        s.Clients.Add(client.Name+" #"+p.Id);
                        foreach (ProcessThread t in p.Threads) using (t) threads.Add(t.Id);
                    } catch (Exception) { s.UnverifiedClients++; }
                }
            }
            if (!EnumWindows(delegate(IntPtr h, IntPtr unused) { top.Add(h); return true; }, IntPtr.Zero))
                throw new InvalidOperationException("Windows konnte die Desktopfenster nicht auflisten.");
            var shell=Describe(GetShellWindow());
            var owners=new HashSet<IntPtr>();
            foreach (IntPtr h in top) {
                owners.Add(GetWindow(h,4));
                int pid;
                int tid=GetWindowThreadProcessId(h, out pid);
                if (tid==0) continue;
                threads.Add(tid);
                if (shell!=null && pid==shell.Pid) {
                    var cls=ClassName(h);
                    if (cls=="Shell_TrayWnd" || cls=="Shell_SecondaryTrayWnd") SampleBar(s,h);
                }
            }
            var captured=new HashSet<IntPtr>();
            foreach (int thread in threads) {
                IntPtr h;
                if (!Capture(thread, out h)) { s.UnknownThreads++; continue; }
                if (h==IntPtr.Zero || !captured.Add(h)) continue;
                var t=Describe(h);
                if (t!=null) s.Captures.Add(t);
            }
            for (int z=0;z<top.Count;z++) {
                int pid;
                GetWindowThreadProcessId(top[z], out pid);
                Client c;
                if (!s.Known.TryGetValue(pid,out c)) continue;
                var t=Describe(top[z]);
                if (t==null || pid!=t.Pid) continue;
                var window=DescribeWindow(t,c,s,z);
                if (window!=null) { window.HasOwnedWindows=owners.Contains(t.H); s.Windows.Add(window); }
            }
            return s;
        }

        internal static bool Matches(Target t, Client c) {
            if (t==null || c==null || !c.CanRelease) return false;
            try {
                using (var p=Process.GetProcessById(t.Pid)) {
                    var current=Client.Identify(p);
                    if (current==null || current.Started!=c.Started || current.Name!=c.Name) return false;
                    int pid;
                    return GetWindowThreadProcessId(t.H,out pid)==t.Thread && pid==t.Pid;
                }
            } catch (Exception) { return false; }
        }

        // ReleaseCapture would only affect our own thread. Ask the actual capture owner.
        internal static bool Cancel(Target t, Client c) {
            IntPtr captured;
            if (!Matches(t,c) || !Capture(t.Thread,out captured) || captured!=t.H || ButtonsDown()) return false;
            return CancelMode(t.H);
        }

        internal static bool CancelMode(IntPtr h) {
            IntPtr result;
            const int WM_CANCELMODE=0x1F, flags=0x01|0x02|0x20; // BLOCK | ABORTIFHUNG | ERRORONEXIT
            return SendMessageTimeoutW(h, WM_CANCELMODE, IntPtr.Zero, IntPtr.Zero, flags, 180, out result)!=IntPtr.Zero;
        }

        internal static bool FocusBar(Snapshot s) {
            var bar=s.Taskbar;
            var shell=Describe(GetShellWindow());
            if (bar==null || bar.Hung || shell==null || shell.Pid!=bar.Pid || shell.Name!="explorer" ||
                ClassName(bar.H)!="Shell_TrayWnd" || GetForegroundWindow()!=s.Foreground.H) return false;
            return SetForegroundWindow(bar.H);
        }
    }
}
