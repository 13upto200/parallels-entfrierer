using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Entfrierer
{
    public sealed class Report
    {
        public string Time = DateTimeOffset.Now.ToString("o");
        public string Mode, Message;
        public Snapshot Before, After;
        public List<string> Steps = new List<string>();
        public int Requested, Confirmed;
        public bool Error, Logged;
    }

    public static class Rescue
    {
        static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                                     "ParallelsEntfrierer");
        public static string LogPath { get { return Path.Combine(Folder,"diagnose.jsonl"); } }

        internal static Client Owner(Snapshot s, Target t) {
            Client p;
            return t!=null && s.Known.TryGetValue(t.Pid,out p) && p.CanRelease ? p : null;
        }
        static bool SameTarget(Target a, Target b) {
            return a!=null && b!=null && a.Pid==b.Pid && a.Thread==b.Thread && a.Handle==b.Handle;
        }
        static string NameOf(Target t) { return t==null ? "unbekannt" : t.Name+" (#"+t.Pid+")"; }

        static void Step(Report r, string label, bool sent, bool verified) {
            r.Requested++;
            if (sent && verified) r.Confirmed++;
            r.Steps.Add(label+" – "+(!sent ? "Anfrage abgelehnt oder Ziel geändert" :
                verified ? "Änderung bestätigt" : "Wirkung nicht bestätigt"));
        }

        static void Release(Report r, Snapshot s) {
            foreach (Target capture in s.Captures) {
                var client=Owner(s,capture);
                if (client==null || !r.Before.Captures.Any(t=>SameTarget(t,capture))) continue;
                bool sent=Desktop.Cancel(capture,client);
                IntPtr handle;
                bool verified=Desktop.Capture(capture.Thread,out handle) && handle==IntPtr.Zero;
                Step(r,"Mausbindung von "+client.Name+" lösen",sent,verified);
            }
            var foreground=Owner(s,s.Foreground);
            if (foreground!=null && SameTarget(s.Foreground,r.Before.Foreground) &&
                Desktop.Matches(s.Foreground,foreground) && s.Taskbar!=null && !Desktop.ButtonsDown()) {
                bool sent=Desktop.FocusBar(s);
                if (sent) Thread.Sleep(45);
                Step(r,"Fokus an die Windows-Taskleiste",sent,SameTarget(Desktop.Read().Foreground,s.Taskbar));
            }
        }

        static void Execute(Report r) {
            var s=r.Before=Desktop.Read();
            if (r.Mode=="Diagnose") {
                int blocking=s.Windows.Count(w=>w.Blocking);
                r.Message=blocking>0 ? "Die unsichtbare Hintergrundfläche der Parallels-Sitzung fängt Klicks ab." :
                    s.Windows.Any(w=>w.Backdrop) ? "Die Hintergrundfläche der Parallels-Sitzung lässt Klicks durch." :
                    "Keine Hintergrundfläche einer Parallels-Sitzung gefunden.";
                r.Steps.Add("Unter der Maus liegt "+NameOf(s.Pointer)+". Im Vordergrund ist "+NameOf(s.Foreground)+".");
                for (int i=0;i<s.BarSamples.Count;i+=3)
                    r.Steps.Add("Über Taskleiste "+(1+i/3)+" liegt "+String.Join(" / ",s.BarSamples.Skip(i).Take(3).Select(NameOf)));
                foreach (var cap in s.Captures) r.Steps.Add("Mausbindung bei "+NameOf(cap));
                return;
            }
            if (!s.Known.Values.Any(c=>c.CanRelease)) {
                r.Message="Kein Parallels-Client in dieser Windows-Sitzung aktiv. Keine Änderung.";
                return;
            }
            for (int i=Desktop.ReleaseBackdrop();i>0;i--) Step(r,"Hintergrundfläche klickdurchlässig",true,true);
            Thread.Sleep(85);
            var now=Desktop.Read();
            if (s.MouseDown || now.MouseDown) {
                r.Message="Bitte alle Maustasten loslassen und erneut auslösen.";
                return;
            }
            Release(r,now);
            r.After=Desktop.Read();
            r.Message=(r.Requested==0 ? "Keine Blockade erkannt." : r.Confirmed+" von "+r.Requested+" Änderungen bestätigt.")+
                      " Teste einen Klick auf dem Desktop.";
        }

        static void Append(Report r) {
            try {
                Directory.CreateDirectory(Folder);
                r.Logged=true;
                File.AppendAllText(LogPath,new JavaScriptSerializer().Serialize(r)+Environment.NewLine,new UTF8Encoding(false));
            } catch (Exception) { r.Logged=false; }
        }

        // Called by the tray every second. Changes nothing unless a new session background appears.
        internal static void Watch() {
            if (Desktop.ReleaseBackdrop()>0)
                Append(new Report { Mode="Auto", Message="Hintergrundfläche der Sitzung klickdurchlässig gemacht." });
        }

        public static Report Run(string mode) {
            if (mode!="Once" && mode!="Diagnose") throw new ArgumentException("Unbekannte Aktion.");
            var r=new Report { Mode=mode };
            IntPtr dpi=IntPtr.Zero;
            try {
                dpi=Desktop.SetThreadDpiAwarenessContext(new IntPtr(-4));
                Execute(r);
            } catch (Exception ex) {
                r.Error=true;
                r.Message="Prüfung unterbrochen ("+ex.GetType().Name+").";
            } finally {
                if (dpi!=IntPtr.Zero) Desktop.SetThreadDpiAwarenessContext(dpi);
                Append(r);
            }
            return r;
        }
    }
}
