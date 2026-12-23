using System; using System.IO; using System.Drawing; using System.Linq; using System.Windows.Forms; using System.Collections.Generic; using System.Runtime.InteropServices;
namespace TyhyiPK { partial class MainForm {
  [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr x);
  void Shot(string f) { using (var b=new Bitmap(Width,Height)) using (var g=Graphics.FromImage(b)) { g.CopyFromScreen(Location, Point.Empty, Size); b.Save(f); } }
  void Demo() {
    string dir = Environment.GetEnvironmentVariable("OUT"); var log = new List<string>(); int sec = 0;
    Action<string> L = s => log.Add(sec + " " + s);
    var t = new Timer { Interval = 1000 };
    t.Tick += (s,e) => { sec++;
      try {
        if (sec == 4) { StartMic(); }
        if (sec == 8) { L("silence db=" + noLive.Db.ToString("0.0")); }
        if (sec >= 10 && sec < 40 && (sec - 10) % 5 == 0) { int k = (sec - 10) / 5; Array.Clear(tiles.Level,0,6); tiles.Level[k] = 0.7; tiles.Invalidate(); SoundsChanged(); }
        if (sec >= 14 && sec < 44 && (sec - 14) % 5 == 0) { int k = (sec - 14) / 5; L(CalmSynth.Names[k] + " playing=" + player.Playing + " db=" + noLive.Db.ToString("0.0")); }
        if (sec == 40) { StopSounds(); }
        if (sec == 44) { L("stopped playing=" + player.Playing + " db=" + noLive.Db.ToString("0.0")); StopMic(); ShowView(SecCalm, 3); L("mode=" + cpu.Current); keybd_event(0x11,0,0,IntPtr.Zero); keybd_event(0x12,0,0,IntPtr.Zero); keybd_event(0x54,0,0,IntPtr.Zero); keybd_event(0x54,0,2,IntPtr.Zero); keybd_event(0x12,0,2,IntPtr.Zero); keybd_event(0x11,0,2,IntPtr.Zero); }
        if (sec == 47) { L("hotkey -> calm=" + CalmOn + " mode=" + cpu.Current + " status=" + lblStatus.Text); Shot(Path.Combine(dir,"a.png")); calmFrom = calmFrom.AddMinutes(-49); calmTill = DateTime.UtcNow.AddSeconds(3); }
        if (sec == 53) { L("end calm=" + CalmOn + " mode=" + cpu.Current + " log=" + Settings.Get("CalmLog","")); ShowView(SecCalm, 0); }
        if (sec == 58) { L("score=" + scoreRing.Big + " " + string.Join(" | ", scoreList.Items.Select(i => i.Key + ":" + (i.Known ? i.Got + "/" + i.Max : "?")))); Shot(Path.Combine(dir,"b.png")); OpenSearch(); }
        if (sec == 60) { var f = Application.OpenForms.OfType<SearchForm>().First(); f.Controls[0].Text = "ljo"; }
        if (sec == 62) { Shot(Path.Combine(dir,"c.png")); SendKeys.Send("{ENTER}"); }
        if (sec == 66) { L("after search playing=" + player.Playing + " title=" + lblTitle.Text); File.WriteAllLines(Path.Combine(dir,"log.txt"), log); SilenceExit(); Environment.Exit(0); }
      } catch (Exception ex) { log.Add("EX " + ex); File.WriteAllLines(Path.Combine(dir,"log.txt"), log); if (sec > 70) Environment.Exit(1); }
    }; t.Start(); } } }
