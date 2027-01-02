using System; using System.IO; using System.Linq; using System.Threading; using System.Windows.Forms;
namespace TyhyiPK { partial class MainForm {
 static void L(string s){ File.AppendAllText(Environment.GetEnvironmentVariable("GLOG"), DateTime.Now.ToString("HH:mm:ss ")+s+"\r\n"); }
 void Demo(){ var t=new Thread(()=>{ try{ Thread.Sleep(6000); L("cur="+WinLang.Current()); Invoke(new MethodInvoker(()=>{ ShowView(SecSettings,SubLang); lang=WinLang.Get("uk-UA"); LangApply(); }));
   for(int i=0;i<110 && langBusy!=null;i++){ Thread.Sleep(8000); string q=null; Invoke(new MethodInvoker(()=>{ q=barLang.Label+" | "+barLang.Value+" vis="+barLang.Visible; })); L(q); }
   Thread.Sleep(9000); L("end err="+langErr+" pending="+WinLang.Pending()+" bar="+barLang.Visible+" btn="+btnLang.Visible); string o; Tool.Run("tasklist.exe","/fi \"imagename eq powershell.exe\"",out o,20000); L(o.Trim());
 }catch(Exception e){ L("ERR "+e); } L("DONE"); Environment.Exit(0); }); t.IsBackground=true; t.Start(); } } }
