using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Entfrierer
{
    // Compiled with the sources only by Run.ps1. No test hooks in the production CLI.
    public static class Checks
    {
        static int count;
        static void Check(bool ok, string step) {
            if (!ok) throw new Exception(step);
            count++;
        }

        static Window Sample() {
            return new Window {
                Id=new Target { Pid=123, Thread=456, Handle=789, Name="TSClient" },
                Visible=true, Enabled=true, SessionWindow=true, Cloaked=0, Started=55,
                Class="RAIL_WINDOW", Width=1920, Height=1080, Layered=true, Backdrop=true
            };
        }

        static void Rules() {
            const string guid="{00000000-1111-2222-3333-444444444444}";
            Check(Desktop.IsBackdrop("RAIL_WINDOW",guid+"_MemshellMSBkg (remote)"),"session background recognised");
            Check(!Desktop.IsBackdrop("RAIL_WINDOW","Bericht_Memshell – Editor (remote)"),"remote app stays clickable");
            Check(!Desktop.IsBackdrop("RAIL_WINDOW",guid+" – Editor (remote)"),"GUID alone is not enough");
            Check(!Desktop.IsBackdrop("Chrome_WidgetWin_1",guid+"_MemshellMSBkg (remote)"),"local window untouched");
            Check(Sample().Blocking,"visible background blocks");
            foreach (var change in new Action<Window>[] {
                x=>x.Transparent=true, x=>x.Visible=false, x=>x.Minimized=true, x=>x.Backdrop=false, x=>x.SessionWindow=false
            }) {
                var w=Sample(); change(w);
                Check(!w.Blocking,"does not block "+count);
            }
            var s=new Snapshot();
            s.Known.Add(123,new Client { Name="TSClient", Started=55 });
            Check(Rescue.Owner(s,Sample().Id)!=null,"client recognised");
            s.Known[123].Name="2xKOff";
            Check(Rescue.Owner(s,Sample().Id)==null,"helper not actionable");
            s.Known.Clear();
            Check(Rescue.Owner(s,Sample().Id)==null,"unverified identity");
        }

        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
        [DllImport("user32.dll",SetLastError=true)] static extern bool SetThreadDesktop(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint id);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr CreateWindowEx(int ex, string cls, string title, int style, int x, int y, int width, int height,
                                             IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")] static extern IntPtr SetCapture(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetCapture();
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int index);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);

        // Match the real separation of the user's GUI thread and our rescue thread.
        static bool FromHelper(IntPtr isolated, Func<bool> request) {
            Exception error=null;
            bool result=false;
            var helper=new Thread(new ThreadStart(delegate {
                try {
                    if (!SetThreadDesktop(isolated)) throw new Exception("attach helper");
                    result=request();
                } catch (Exception ex) { error=ex; }
            }));
            helper.IsBackground=true;
            helper.Start();
            while (!helper.Join(2)) Application.DoEvents();
            Application.DoEvents();
            if (error!=null) throw error;
            return result;
        }

        static void Native() {
            IntPtr home=GetThreadDesktop(GetCurrentThreadId());
            IntPtr isolated=CreateDesktop("PeCheck"+Guid.NewGuid().ToString("N"),IntPtr.Zero,IntPtr.Zero,0,0xC7,IntPtr.Zero);
            Check(isolated!=IntPtr.Zero,"create isolated desktop "+Marshal.GetLastWin32Error());
            IntPtr local=IntPtr.Zero, cover=IntPtr.Zero, glass=IntPtr.Zero;
            try {
                Check(SetThreadDesktop(isolated),"assign desktop "+Marshal.GetLastWin32Error());
                // Never switch the user's input desktop. Only these synthetic windows exist here.
                Check(GetThreadDesktop(GetCurrentThreadId())==isolated && home!=isolated,"desktop separation");
                local=CreateWindowEx(0,"STATIC","Local",0x10CF0000,10,10,200,100,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
                cover=CreateWindowEx(8,"STATIC","Surface",unchecked((int)0x90000000),0,0,300,200,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
                Check(local!=IntPtr.Zero && cover!=IntPtr.Zero,"fixture windows");
                var id=Desktop.Describe(cover);
                var forged=new Client { Name="TSClient", Started=System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks };
                Check(!Desktop.Matches(id,forged),"real process check rejects impostor");
                Check(!FromHelper(isolated,()=>Desktop.LetThrough(local)) && (GetWindowLongW(local,-20)&0x20)==0,"opaque window untouched");
                SetCapture(cover);
                Check(GetCapture()==cover,"capture established");
                IntPtr actual=IntPtr.Zero;
                Check(FromHelper(isolated,()=>Desktop.Capture(id.Thread,out actual)) && actual==cover,"foreign capture measured");
                Check(!Desktop.Cancel(id,forged) && GetCapture()==cover,"foreign capture untouched");
                Check(FromHelper(isolated,()=>Desktop.CancelMode(cover)) && GetCapture()==IntPtr.Zero,"WM_CANCELMODE releases foreign capture");
                glass=CreateWindowEx(0x80000,"STATIC","Glass",unchecked((int)0x90000000),0,0,300,200,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
                Check(FromHelper(isolated,()=>Desktop.LetThrough(glass)) && (GetWindowLongW(glass,-20)&0x80020)==0x80020,"layered surface passes clicks");
                Check(!FromHelper(isolated,()=>Desktop.LetThrough(glass)),"second call changes nothing");
                Check(IsWindow(cover) && IsWindow(local) && IsWindow(glass),"all test windows remain open");
            } finally {
                if (glass!=IntPtr.Zero) DestroyWindow(glass);
                if (cover!=IntPtr.Zero) DestroyWindow(cover);
                if (local!=IntPtr.Zero) DestroyWindow(local);
                if (SetThreadDesktop(home)) CloseDesktop(isolated);
            }
        }

        public static string Run() {
            count=0;
            Rules();
            int rules=count;
            Exception error=null;
            var thread=new Thread(new ThreadStart(delegate {
                try { Native(); } catch(Exception e) { error=e; }
            }));
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground=true;
            thread.Start();
            if (!thread.Join(4500)) throw new TimeoutException("desktop test timed out");
            if (error!=null) throw new Exception("Test "+(count+1)+" after "+rules+" rules: "+error.Message,error);
            return rules+" Regelprüfungen und "+(count-rules)+" Win32-Prüfungen bestanden.";
        }
    }
}
