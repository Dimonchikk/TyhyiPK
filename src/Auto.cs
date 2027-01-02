using System; using System.IO; using System.Linq; using System.Threading; using System.Windows.Forms; using System.Diagnostics;
namespace TyhyiPK { partial class MainForm {
 static void L(string s){ File.AppendAllText(Environment.GetEnvironmentVariable("GLOG"), DateTime.Now.ToString("HH:mm:ss ")+s+"\r\n"); }
 void Ps(string c){ string o; Tool.Run(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c start \"\" /b /wait /machine arm64 powershell -NoProfile -Command \""+c+"\"",out o,1500000); L(o.Trim()); }
 const string LS="Get-WinUserLanguageList | %{$_.LanguageTag+'='+($_.InputMethodTips -join '+')}; 'kb='+(Get-WinDefaultInputMethodOverride).InputMethodTip; 'ov='+(Get-WinUILanguageOverride).Name; 'packs='+((Get-InstalledLanguage|%{$_.LanguageId+':'+$_.LanguagePacks}) -join ',')";
 void Demo(){ var t=new Thread(()=>{ try{ Thread.Sleep(6000); 
  if (Environment.GetEnvironmentVariable("PART")=="fast") {
   Invoke(new MethodInvoker(()=>ShowView(SecProtect,2)));
   var d=Process.Start(new ProcessStartInfo("curl.exe","-s --limit-rate 3M -o NUL https://cdimage.debian.org/debian-cd/current/amd64/iso-cd/SHA256SUMS https://download.microsoft.com/download/2/0/E/20E90413-712F-438C-988E-FDAA79A8AC3D/dotnetfx35.exe"){UseShellExecute=false,CreateNoWindow=true});
   for(int i=0;i<7;i++){ Thread.Sleep(3500); string q=""; Invoke(new MethodInvoker(()=>{ foreach(var it in lstNet.Items) q+="\r\n   "+it.Title+" | "+it.Sub+" | "+it.Right; })); L("net "+i+q); }
   try{ d.Kill(); }catch{}
   Ps("$o=New-WinUserLanguageList ru-RU;$o.Add((New-WinUserLanguageList en-US)[0]);$o.Add((New-WinUserLanguageList de-DE)[0]);Set-WinUserLanguageList $o -Force;Set-WinDefaultInputMethodOverride -InputTip '0419:00000419';"+LS);
   L("apply uk drop ru: "+(WinLang.Apply("uk-UA",false,"uk-UA","ru-RU",s=>L("step "+s))??"ok")); Ps(LS); L("inlist ru="+WinLang.InList("ru-RU")+" uk="+WinLang.InList("uk-UA")+" de="+WinLang.InList("de-DE"));
   L("remove de: "+(WinLang.Remove("de-DE",s=>{})??"ok")); Ps(LS); L("inlist de="+WinLang.InList("de-DE"));
  } else {
   Ps("Install-Language pl-PL -ExcludeFeatures | Out-Null; $o=Get-WinUserLanguageList;$o.Add((New-WinUserLanguageList pl-PL)[0]);Set-WinUserLanguageList $o -Force;"+LS);
   L("remove pl: "+(WinLang.Remove("pl-PL",s=>{})??"ok")); Ps(LS); L("inst="+string.Join(",",WinLang.Installed().ToArray()));
  }
 }catch(Exception e){ L("ERR "+e); } L("DONE"); Environment.Exit(0); }); t.IsBackground=true; t.Start(); } } }
