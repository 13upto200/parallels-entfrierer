using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Entfrierer
{
    // Starts the tray with Windows for the current user only. No administrator rights needed.
    public static class Autostart
    {
        const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run", Name="ParallelsEntfrierer";
        static string Command(string folder) {
            return "\""+Path.Combine(Environment.SystemDirectory,"wscript.exe")+"\" //B //Nologo \""+
                   Path.Combine(folder,"Parallels-Entfrierer-Tray.vbs")+"\"";
        }
        public static bool Get(string folder) {
            using (var run=Registry.CurrentUser.OpenSubKey(Key))
                return run!=null && String.Equals(run.GetValue(Name) as string,Command(folder),StringComparison.OrdinalIgnoreCase);
        }
        public static void Set(string folder, bool on) {
            using (var run=Registry.CurrentUser.CreateSubKey(Key)) {
                if (on) run.SetValue(Name,Command(folder));
                else run.DeleteValue(Name,false);
            }
        }
    }

    public sealed class TrayApp : NativeWindow, IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr prev, string cls, string name);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, int message, IntPtr w, IntPtr l, int flags, int ms, out IntPtr result);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        const int StatusQuery=0x8000+0x3A1;
        const string Title="Parallels-Entfrierer";
        const string Caption="ParallelsEntfrierer.Tray.v1";
        static readonly string[] Shortcuts = { null, "Strg+Alt+F9", "Strg+Alt+Umschalt+F9" };
        readonly NotifyIcon icon = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval=1000 };
        readonly int hotkey;
        bool running;

        TrayApp(string folder) {
            CreateHandle(new CreateParams { Caption=Caption, Parent=new IntPtr(-3) });
            hotkey=RegisterHotKey(Handle,1,0x4003,0x78) ? 1 : RegisterHotKey(Handle,1,0x4007,0x78) ? 2 : 0;
            var once=new ToolStripMenuItem("Klicks jetzt lösen",null,delegate { Trigger("Once"); });
            once.ShortcutKeyDisplayString=Shortcuts[hotkey] ?? "kein Kürzel frei";
            menu.Items.Add(once);
            menu.Items.Add("Nur Diagnose",null,delegate { Trigger("Diagnose"); });
            menu.Items.Add("Protokollordner öffnen",null,delegate {
                try {
                    string dir=Path.GetDirectoryName(Rescue.LogPath);
                    Directory.CreateDirectory(dir);
                    Process.Start(new ProcessStartInfo(dir) { UseShellExecute=true });
                } catch (Exception) { Notify("Der Protokollordner lässt sich nicht öffnen.",true); }
            });
            menu.Items.Add(new ToolStripSeparator());
            var auto=new ToolStripMenuItem("Mit Windows starten");
            auto.Click+=delegate {
                try { Autostart.Set(folder,!Autostart.Get(folder)); }
                catch (Exception) { Notify("Der Autostart lässt sich nicht ändern.",true); }
            };
            menu.Items.Add(auto);
            menu.Opening+=delegate { try { auto.Checked=Autostart.Get(folder); } catch (Exception) { auto.Enabled=false; } };
            menu.Items.Add("Entfrierer beenden",null,delegate { Application.ExitThread(); });
            icon.Icon=SystemIcons.Information;
            icon.Text=Title;
            icon.ContextMenuStrip=menu;
            icon.DoubleClick+=delegate { Trigger("Once"); };
            watch.Tick+=delegate { Rescue.Watch(); };
            watch.Start();
        }

        // Read-only, live query. No status file is trusted after the process has exited.
        public static object Status() {
            IntPtr h=FindWindowEx(new IntPtr(-3),IntPtr.Zero,null,Caption);
            int pid=0, key=0;
            IntPtr reply;
            bool ok=h!=IntPtr.Zero && GetWindowThreadProcessId(h,out pid)!=0 &&
                SendMessageTimeoutW(h,StatusQuery,IntPtr.Zero,IntPtr.Zero,0x23,400,out reply)!=IntPtr.Zero &&
                (key=reply.ToInt32()-0x400)>=0 && key<Shortcuts.Length;
            return new { Running=ok, Pid=pid, Once=ok ? Shortcuts[key] : null };
        }

        void Notify(string msg, bool warning) {
            icon.ShowBalloonTip(5000,Title,msg,warning ? ToolTipIcon.Warning : ToolTipIcon.Info);
        }
        void Trigger(string mode) {
            if (running) return;
            running=true;
            try {
                Report r=Rescue.Run(mode);
                Notify(r.Message+(r.Logged ? "" : " Protokoll nicht verfügbar."),r.Error || r.Confirmed<r.Requested || !r.Logged);
            } finally { running=false; }
        }

        protected override void WndProc(ref Message m) {
            if (m.Msg==StatusQuery) m.Result=new IntPtr(0x400+hotkey);
            else if (m.Msg==0x0312) Trigger("Once");
            else base.WndProc(ref m);
        }

        public void Dispose() {
            if (hotkey!=0) UnregisterHotKey(Handle,1);
            watch.Dispose();
            icon.Visible=false;
            icon.Dispose();
            menu.Dispose();
            DestroyHandle();
        }
        public static void Run(string folder) {
            bool first;
            using (var single=new Mutex(false,@"Local\ParallelsEntfrierer.Tray.v1",out first)) {
                if (!first) return;
                Application.EnableVisualStyles();
                using (var app=new TrayApp(folder)) {
                    app.icon.Visible=true;
                    Application.Run();
                }
            }
        }
    }
}
