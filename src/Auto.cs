using System; using System.IO; using System.Linq; using System.Threading; using System.Windows.Forms;
namespace TyhyiPK { partial class MainForm {
 static void L(string s){ File.AppendAllText(Environment.GetEnvironmentVariable("GLOG"), DateTime.Now.ToString("HH:mm:ss ")+s+"\r\n"); }
 string St(){ string r=null; Invoke(new MethodInvoker(()=>{ OnLangShown(); r=typeof(HeroCard).GetField("title",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(heroLang)+" | "+btnLang.Text+" en="+btnLang.Enabled+" out="+btnLangOut.Visible; })); return r; }
 void Ps(string c){ string o; Tool.Run(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c start \"\" /b /wait /machine arm64 powershell -NoProfile -Command \""+c+"\"",out o,90000); L(o.Trim()); }
 void Go(string tag){ Invoke(new MethodInvoker(()=>{ lang=WinLang.Get(tag); ShowLang(); })); L("## "+tag+" before: "+St()); Invoke(new MethodInvoker(LangApply)); Thread.Sleep(1500); L("busy: "+St()); while(langBusy!=null) Thread.Sleep(1000); Thread.Sleep(1500); L("after: "+St()+" err="+langErr+" pending="+WinLang.Pending());
  Ps("Get-WinUserLanguageList | %{$_.LanguageTag+'='+($_.InputMethodTips -join '+')}; 'kb='+(Get-WinDefaultInputMethodOverride).InputMethodTip; 'ov='+(Get-WinUILanguageOverride).Name; 'cult='+(Get-ItemProperty 'HKCU:\\Control Panel\\International').LocaleName; 'sys='+(Get-SystemPreferredUILanguage); Get-InstalledLanguage | %{$_.LanguageId+' '+$_.LanguagePacks+' '+$_.LanguageFeatures}; reg query 'HKU\\.DEFAULT\\Control Panel\\Desktop' /f Preferred; reg query 'HKU\\.DEFAULT\\Control Panel\\International' /v LocaleName; reg query 'HKU\\.DEFAULT\\Keyboard Layout\\Preload'"); }
 void Demo(){ var t=new Thread(()=>{ try{ Thread.Sleep(6000); Settings.Set("LangOld","");
   L("cur="+WinLang.Current()); Invoke(new MethodInvoker(()=>ShowView(SecSettings,SubLang)));
   Go("uk-UA"); Go("uk-UA");
   typeof(WinLang).GetField("session",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).SetValue(null,null); L("restart: cur="+WinLang.Current()+" "+St());
   typeof(WinLang).GetField("session",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).SetValue(null,"uk-UA"); langDone=false; Invoke(new MethodInvoker(()=>{lang=WinLang.Get("uk-UA");})); L("after reboot sim: "+St()); Go("en-US");
   Ps("Get-CimInstance -Namespace root\\cimv2\\mdm\\dmmap -ClassName MDM_EnterpriseModernAppManagement_AppManagement01 | Invoke-CimMethod -MethodName UpdateScanMethod | Out-String; (New-Object -ComObject Microsoft.Update.AutoUpdate).DetectNow(); 'scan ok'");
 }catch(Exception e){ L("ERR "+e); } L("DONE"); Environment.Exit(0); }); t.IsBackground=true; t.Start(); } } }
