using System; using System.IO; using System.Drawing; using System.Linq; using System.Windows.Forms; using System.Collections.Generic;
namespace TyhyiPK { partial class MainForm {
  static byte[] Wav() { int r=48000, n=r*150; var ms=new MemoryStream(); var w=new BinaryWriter(ms); var rnd=new Random(1);
    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36+n*2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(r); w.Write(r*2); w.Write((short)2); w.Write((short)16); w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n*2);
    for (int i=0;i<n;i++) { double t=i/(double)r, a = t<14 ? 0.003 : t<70 ? 0.03 : 0.012; w.Write((short)(32767*a*(rnd.NextDouble()*2-1))); } return ms.ToArray(); }
  void Shot(string f) { using (var b=new Bitmap(Width,Height)) using (var g=Graphics.FromImage(b)) { g.CopyFromScreen(Location, Point.Empty, Size); b.Save(f); } }
  void Demo() {
    string dir = Environment.GetEnvironmentVariable("OUT"); var log = new List<string>(); int sec = 0;
    var wav = new MemoryStream(Wav()); var pl = new System.Media.SoundPlayer(wav); pl.Load();
    var t = new Timer { Interval = 1000 };
    t.Tick += (s,e) => { sec++;
      try {
      if (sec == 3) { ShowView(0, 2); pl.Play(); StartCompare(); log.Add("start test=" + noTest + " mode=" + cpu.Current + " avail=" + cpu.Available); }
      if (sec == 30) { Shot(Path.Combine(dir, "a.png")); HostOf(noiseView).ScrollTo(Ui.S(560)); }
      if (sec == 33) Shot(Path.Combine(dir, "b.png"));
      if (sec % 15 == 0) log.Add(sec + " mode=" + cpu.Current + " step=" + noBars.Step + " db=" + noLive.Db.ToString("0.0") + " mic=" + (mic != null));
      if (sec > 60 && !noTest) { t.Stop(); log.Add("end mode=" + cpu.Current + " saved=" + Settings.Get("NoiseTests","") + " mic=" + (mic != null)); var x = NoiseResult.Load().LastOrDefault(); if (x != null) { string a,b; x.Verdict(out a, out b); log.Add(a + " " + b); }
        var t2 = new Timer { Interval = 1500 }; t2.Tick += (q,w) => { t2.Stop(); Shot(Path.Combine(dir, "c.png")); ShowView(0,0); File.WriteAllLines(Path.Combine(dir, "log.txt"), log); Environment.Exit(0); }; t2.Start(); }
      if (sec > 200) { log.Add("timeout"); File.WriteAllLines(Path.Combine(dir, "log.txt"), log); Environment.Exit(1); }
      } catch (Exception ex) { log.Add("EX " + ex); }
    }; t.Start(); } } }
