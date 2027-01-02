using System; using System.IO; using System.Linq; using System.Threading; using System.Windows.Forms;
namespace TyhyiPK { partial class MainForm {
 static void L(string s){ File.AppendAllText(Environment.GetEnvironmentVariable("GLOG"), DateTime.Now.ToString("HH:mm:ss ")+s+"\r\n"); }
 string St(){ string r=null; Invoke(new MethodInvoker(()=>{ r=typeof(HeroCard).GetField("title",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(heroLang)+" | "+btnLang.Text+" en="+btnLang.Enabled+" out="+btnLangOut.Visible; })); return r; }
 void Go(string tag){ Invoke(new MethodInvoker(()=>{ lang=WinLang.Get(tag); ShowLang(); })); L(tag+" before: "+St()); Invoke(new MethodInvoker(LangApply)); Thread.Sleep(1500); L("busy: "+St()); while(langBusy!=null) Thread.Sleep(1000); Thread.Sleep(1500); L(tag+" after: "+St()+" err="+langErr+" pending="+WinLang.Pending()+" inst="+string.Join(",",WinLang.Installed().ToArray())); 
  string o; Tool.Run(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell\\v1.0\\powershell.exe"),"-NoProfile -Command \"(Get-WinUserLanguageList | %{$_.LanguageTag+'='+($_.InputMethodTips -join '+')}) -join ' ; '; 'kb='+(Get-WinDefaultInputMethodOverride).InputMethodTip; 'ov='+(Get-WinUILanguageOverride); 'cult='+(Get-ItemProperty 'HKCU:\\Control Panel\\International').LocaleName\"",out o,60000); L(o.Trim()); }
 void Demo(){ var t=new Thread(()=>{ try{ Thread.Sleep(6000);
   L("cur="+WinLang.Current()+" can="+WinLang.CanDownload+" single="+WinLang.SingleLanguage); Invoke(new MethodInvoker(()=>ShowView(SecSettings,SubLang)));
   Go("uk-UA"); Invoke(new MethodInvoker(OnLangShown)); L("reopen: "+St());
 typeof(WinLang).GetField("session",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).SetValue(null,null); Invoke(new MethodInvoker(OnLangShown)); L("restart: cur="+WinLang.Current()+" "+St()); Go("en-US");
 }catch(Exception e){ L("ERR "+e); } L("DONE"); Environment.Exit(0); }); t.IsBackground=true; t.Start(); } } }
