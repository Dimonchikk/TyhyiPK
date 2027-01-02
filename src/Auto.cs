using System; using System.IO; using System.Linq; using System.Threading; using System.Windows.Forms; using System.Diagnostics;
namespace TyhyiPK { partial class MainForm {
 static void L(string s){ File.AppendAllText(Environment.GetEnvironmentVariable("GLOG"), DateTime.Now.ToString("HH:mm:ss ")+s+"\r\n"); }
 void Ps(string c){ string o; Tool.Run(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c start \"\" /b /wait /machine arm64 powershell -NoProfile -Command \""+c+"\"",out o,1500000); L(o.Trim()); }
 const string LS="Get-WinUserLanguageList | %{$_.LanguageTag+'='+($_.InputMethodTips -join '+')}; 'kb='+(Get-WinDefaultInputMethodOverride).InputMethodTip; 'ov='+(Get-WinUILanguageOverride).Name; 'packs='+((Get-InstalledLanguage|%{$_.LanguageId+':'+$_.LanguagePacks}) -join ',')";
 void Demo(){ var t=new Thread(()=>{ try{ Thread.Sleep(6000); 
  if (Environment.GetEnvironmentVariable("PART")=="fast") {
   Invoke(new MethodInvoker(()=>ShowView(SecProtect,2)));
   var d=Process.Start(new ProcessStartInfo("curl.exe","-s --limit-rate 3M -o c.bin https://speed.cloudflare.com/__down?bytes=99000000"){UseShellExecute=false,CreateNoWindow=true});
   long p0=0; DateTime t0=DateTime.UtcNow; for(int i=0;i<9;i++){ Thread.Sleep(3000); long f=File.Exists("c.bin")?new FileInfo("c.bin").Length:0; using(var fs=new FileStream("c.bin",FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) f=fs.Length; var t1=DateTime.UtcNow; string q=""; Invoke(new MethodInvoker(()=>{ foreach(var it in lstNet.Items) if(it.Title=="curl") q=it.Right; })); L("speed app="+q+" file="+((f-p0)/(t1-t0).TotalSeconds/1048576).ToString("0.0")+" MB/s"); p0=f; t0=t1; }
   try{ d.Kill(); }catch{}
   L("DONE"); Environment.Exit(0);
   Ps("$o=New-WinUserLanguageList ru-RU;$o.Add((New-WinUserLanguageList en-US)[0]);$o.Add((New-WinUserLanguageList de-DE)[0]);Set-WinUserLanguageList $o -Force;Set-WinDefaultInputMethodOverride -InputTip '0419:00000419';"+LS);
   L("apply uk drop ru: "+(WinLang.Apply("uk-UA",false,"uk-UA","ru-RU",s=>L("step "+s))??"ok")); Ps(LS); L("inlist ru="+WinLang.InList("ru-RU")+" uk="+WinLang.InList("uk-UA")+" de="+WinLang.InList("de-DE"));
   L("remove de: "+(WinLang.Remove("de-DE",s=>{})??"ok")); Ps(LS); L("inlist de="+WinLang.InList("de-DE"));
  } else {
   Ps("Install-Language pl-PL -ExcludeFeatures | Out-Null; $o=Get-WinUserLanguageList;$o.Add((New-WinUserLanguageList pl-PL)[0]);Set-WinUserLanguageList $o -Force;"+LS);
   L("remove pl: "+(WinLang.Remove("pl-PL",s=>{})??"ok")); Ps(LS); L("inst="+string.Join(",",WinLang.Installed().ToArray()));
  }
 }catch(Exception e){ L("ERR "+e); } L("DONE"); Environment.Exit(0); }); t.IsBackground=true; t.Start(); } } }
