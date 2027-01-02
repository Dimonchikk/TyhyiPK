using System; using System.IO; using System.Linq; using System.Threading; using System.Windows.Forms; using System.Diagnostics;
namespace TyhyiPK { partial class MainForm {
 static void L(string s){ File.AppendAllText(Environment.GetEnvironmentVariable("GLOG"), DateTime.Now.ToString("HH:mm:ss ")+s+"\r\n"); }
 void Ps(string c){ string o; Tool.Run(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c start \"\" /b /wait /machine arm64 powershell -NoProfile -Command \""+c+"\" 2>&1",out o,1500000); L(o.Trim()); }
 const string LS="'list='+((Get-WinUserLanguageList|%{$_.LanguageTag}) -join ','); 'packs='+((Get-InstalledLanguage|%{$_.LanguageId}) -join ','); 'dism='+((Get-WindowsPackage -Online|?{$_.PackageName -like '*pl-PL*' -and $_.PackageName -like '*Client-Language*'}|%{[string]$_.PackageName+'='+$_.PackageState}) -join ' ; '); 'key='+(Test-Path HKLM:\\SYSTEM\\CurrentControlSet\\Control\\MUI\\UILanguages\\pl-PL)";
 void Demo(){ var t=new Thread(()=>{ try{ Thread.Sleep(5000); 
   Ps("Install-Language pl-PL -ExcludeFeatures | Out-Null; $o=Get-WinUserLanguageList;$o.Add((New-WinUserLanguageList pl-PL)[0]);Set-WinUserLanguageList $o -Force 3>$null;"+LS);
   L("remove pl: "+(WinLang.Remove("pl-PL",s=>{})??"ok")); Ps(LS); Thread.Sleep(45000); Ps(LS);
   Ps("'GIL: '+(Get-InstalledLanguage pl-PL|fl|Out-String); try{ Uninstall-Language pl-PL -Verbose|fl|Out-String }catch{ 'EX '+$_ }; Get-Help Uninstall-Language|Out-String"); Ps(LS);
   Ps("lpksetup.exe /u pl-PL /s; Start-Sleep 90; "+LS);
   Ps("Get-WindowsPackage -Online|?{$_.PackageName -like '*Client-LanguagePack*pl-PL*'}|%{ try{ $r=Remove-WindowsPackage -Online -PackageName $_.PackageName -NoRestart; 'RWP restart='+$r.RestartNeeded }catch{ 'EX '+$_ } }; "+LS);
 }catch(Exception e){ L("ERR "+e); } L("DONE"); Environment.Exit(0); }); t.IsBackground=true; t.Start(); } } }
