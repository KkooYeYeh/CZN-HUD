using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static partial class Updater {
 static string StageName(string id){return ".czn-update-"+id;}
 internal static void CheckExe(string path,Feed feed,string key){
  var v=FileVersionInfo.GetVersionInfo(path);
  string build=feed.apps[key].build;
  Require(v.ProductName=="CZN "+key&&v.ProductVersion=="CZN "+key+" Dev "+build&&
    new Version(build)==new Version(v.FileVersion),"실행 파일과 서명 목록의 제품·개발 버전 불일치");
 }
 internal static string Stage(Offer offer,Func<Item,byte[]> fetch,string[] selected){
  Require(selected.Length>0&&selected.Distinct().Count()==selected.Length&&selected.All(k=>offer.Changes.Any(c=>c.Key==k)),"업데이트 대상 오류");
  string dir=Path.Combine(Root,StageName(Guid.NewGuid().ToString("N")));
  Directory.CreateDirectory(dir);
  try{
   File.WriteAllBytes(Path.Combine(dir,"update.json"),offer.Bytes);
   var plan=new List<string>();
   foreach(string key in selected){
    var installed=Installed(Root,key,offer.Data);
    Require(installed!=null&&installed.version==offer.Changes.Single(c=>c.Key==key).From,"설치 앱 변경 · "+key);
    plan.Add(key+" "+Digest(Local(Root,NameOf(key))));
    if(offer.Previous.ContainsKey(key))File.WriteAllBytes(Path.Combine(dir,"previous-"+key+".json"),offer.Previous[key]);
    foreach(var item in offer.Data.apps[key].files){
     if(Matches(Root,item))continue;
     string path=Path.Combine(dir,item.sha256);
     if(!File.Exists(path))File.WriteAllBytes(path,fetch(item));
     Require(Digest(path)==item.sha256,"다운로드 파일 검증 실패 · "+item.path);
     if(item.installPath==NameOf(key))CheckExe(path,offer.Data,key);
    }
   }
   File.WriteAllLines(Path.Combine(dir,"selected.txt"),plan,Utf);
   string helper=Path.Combine(dir,"Apply.exe");
   File.Copy(Application.ExecutablePath,helper);
   Require(Digest(helper)==Digest(Application.ExecutablePath),"업데이트 도우미 검증 실패");
   return dir;
  }catch{Clean(dir);throw;}
 }
 internal static void Clean(string dir){
  if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
  foreach(string file in Directory.GetFiles(dir)){
   if(Regex.IsMatch(Path.GetFileName(file),@"\A(Apply\.exe|previous-(HUD|Navi|Achv)\.json|selected\.txt|update\.json|[a-f0-9]{64})\z"))File.Delete(file);
  }
  if(Directory.GetFileSystemEntries(dir).Length==0)Directory.Delete(dir);
 }
 static string[] Selection(string dir,string root,Feed feed,bool applied){
  string plan=Local(dir,"selected.txt");
  Require(new FileInfo(plan).Length<512,"앱 선택 파일 오류");
  var keys=new List<string>();
  foreach(string line in File.ReadAllLines(plan,Utf)){
   string[] parts=line.Split(' ');string key=parts[0];
   Require(parts.Length==2&&Keys.Contains(key)&&feed.apps.ContainsKey(key)&&!keys.Contains(key),"선택한 앱 확인 실패");
   if(applied)Require(Owns(feed,root,key)&&feed.apps[key].files.All(i=>Matches(root,i)),"업데이트 적용 확인 실패");
   else Require(Installed(root,key)!=null&&Digest(Local(root,NameOf(key)))==parts[1],"설치 파일이 변경되었습니다.");
   keys.Add(key);
  }
  Require(keys.Count>0,"선택한 앱이 없습니다.");return keys.ToArray();
 }
 static bool Shared(string root,Feed f,string name,string[] selected){
  return f.apps.Any(e=>!selected.Contains(e.Key)&&File.Exists(Local(root,NameOf(e.Key)))&&e.Value.files.Any(x=>String.Equals(x.installPath,name,StringComparison.OrdinalIgnoreCase)));
 }
 static List<Item> Retired(string root,Feed next,Feed prior,string key,string[] selected){
  var keep=new HashSet<string>(selected.SelectMany(k=>next.apps[k].files).Select(i=>i.installPath),StringComparer.OrdinalIgnoreCase);
  return prior==null?new List<Item>():prior.apps[key].files.Where(i=>!keep.Contains(i.installPath)&&
    !Shared(root,prior,i.installPath,selected)&&!Shared(root,next,i.installPath,selected)&&Matches(root,i)).ToList();
 }
 internal static void Apply(string root,string dir,Feed next,Dictionary<string,Feed> history,string[] selected,Action finish){
  var changes=new List<Item>();var remove=new List<Item>();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var retired=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string key in selected){
   var local=Installed(root,key,next);
   Require(local!=null&&local.version!=null&&new Version(next.apps[key].version)>=new Version(local.version),"설치 상태 또는 버전 오류 · "+key);
   bool repair=next.apps[key].version==local.version;
   Feed prior;
   if(!history.TryGetValue(key,out prior)||!Owns(prior,root,key))prior=null;
   if(repair){Require(Owns(next,root,key),"설치된 정식 버전을 확인할 수 없습니다.");if(prior==null)prior=next;}
   foreach(var item in Retired(root,next,prior,key,selected))if(retired.Add(item.installPath))remove.Add(item);
   foreach(var item in next.apps[key].files){
    if(Matches(root,item)||!seen.Add(item.installPath))continue;
    string file=Local(root,item.installPath),src=Local(dir,item.sha256);
    Require(Digest(src)==item.sha256,"설치 전 검증 실패 · "+item.path);
    if(item.installPath==NameOf(key))CheckExe(src,next,key);
    else if(File.Exists(file)){
     Item owned=prior==null?null:prior.apps[key].files.SingleOrDefault(p=>p.installPath==item.installPath);
     Require(owned!=null&&(repair||Matches(root,owned))&&!Shared(root,next,item.installPath,selected)&&!Shared(root,prior,item.installPath,selected),
       "기존 파일을 보호하기 위해 교체를 중단했습니다. "+file);
    }
    changes.Add(item);
   }
  }
  changes=changes.OrderBy(i=>selected.Any(k=>NameOf(k)==i.installPath)).ToList();
  var undo=new Stack<Action>();
  string backup=Local(root,"Data/Backup/Update-"+Guid.NewGuid().ToString("N"));
  try{
   foreach(var item in remove.Concat(changes)){
    string file=Local(root,item.installPath),old=Local(backup,item.installPath);
    bool exists=File.Exists(file);
    if(exists){
     Directory.CreateDirectory(Path.GetDirectoryName(old));
     File.Copy(file,old);Require(Digest(file)==Digest(old),"백업 검증 실패");
    }
    if(remove.Contains(item))File.Delete(file);
    else{
     string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
     Directory.CreateDirectory(Path.GetDirectoryName(file));
     try{
      File.Copy(Local(dir,item.sha256),tmp);
      Require(Digest(tmp)==item.sha256,"교체 파일 검증 실패");
      if(exists)File.Replace(tmp,file,null);else File.Move(tmp,file);
     }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    undo.Push(delegate{if(exists)File.Copy(old,file,true);else File.Delete(file);});
   }
   Require(selected.All(k=>next.apps[k].files.All(x=>Matches(root,x))),"교체 후 파일 검증 실패");
   finish();
  }catch(Exception failure){
   var errors=new List<Exception>{failure};
   while(undo.Count>0)try{undo.Pop()();}catch(Exception e){errors.Add(e);}
   if(errors.Count>1)throw new AggregateException("일부 파일 복원 실패 · "+backup,errors);
   throw;
  }
  // A non-empty folder may contain user files. Never descend into it.
  foreach(var gone in remove)Prune(root,gone.installPath);
 }
 static void Prune(string root,string relative){
  int end;
  while((end=relative.LastIndexOf('/'))>0){
   relative=relative.Substring(0,end);
   try{
    var dir=Local(root,relative);
    if(!Directory.Exists(dir)||Directory.EnumerateFileSystemEntries(dir).Any())break;
    Directory.Delete(dir,false);
   }catch(Exception e){Trace.WriteLine(e.Message);break;}
  }
 }
 internal static void Start(string dir,string commit){
  Require(ValidCommit(commit),"커밋 정보 오류");
  Process.Start(new ProcessStartInfo(Path.Combine(dir,"Apply.exe"),"--apply-update "+Process.GetCurrentProcess().Id+" "+commit){UseShellExecute=false,WorkingDirectory=dir});
 }
 static void Wait(string id){
  Process p;
  try{p=Process.GetProcessById(int.Parse(id));}catch(ArgumentException){return;}
  using(p)Require(p.WaitForExit(30000),"이전 앱이 종료되지 않았습니다.");
 }
 internal static void CleanAfterRestart(string[] args){
  if(args.Length!=4||args[0]!="--updated"||!Regex.IsMatch(args[1],@"\A[a-f0-9]{32}\z")||!ValidCommit(args[3]))return;
  Wait(args[2]);
  string dir=Path.Combine(Root,StageName(args[1]));
  if(!Directory.Exists(dir))return;
  var feed=Verify(File.ReadAllBytes(Local(dir,"update.json")));
  var applied=Selection(dir,Root,feed,true);
  foreach(string key in Keys.Except(applied))feed.apps.Remove(key);
  RefreshLocal(feed,args[3]);
  Clean(dir);
 }
 internal static int RunHelper(string[] args){
  try{
   var stage=new DirectoryInfo(Root);
   Require(args.Length==3&&ValidCommit(args[2])&&Regex.IsMatch(stage.Name,@"\A\.czn-update-[a-f0-9]{32}\z")&&
    (stage.Attributes&FileAttributes.ReparsePoint)==0&&Path.GetFileName(Application.ExecutablePath)=="Apply.exe","업데이트 경로 오류");
   string home=stage.Parent.FullName,app=Local(home,ExeName);
   var next=Verify(File.ReadAllBytes(Local(Root,"update.json")));
   Wait(args[1]);
   using(var gate=new System.Threading.Mutex(false,@"Local\CZNGuideDesktop")){
    try{Require(gate.WaitOne(0),"다른 CZN 앱을 먼저 종료해 주세요.");}catch(System.Threading.AbandonedMutexException){}
    try{
     Require(Digest(app)==Digest(Application.ExecutablePath),"실행 중인 앱 버전이 바뀌었습니다.");
     string[] selected=Selection(Root,home,next,false);
     var history=new Dictionary<string,Feed>();
     foreach(string key in selected){
      string path=Local(Root,"previous-"+key+".json");
      if(File.Exists(path))history.Add(key,Verify(File.ReadAllBytes(path)));
     }
     Apply(home,Root,next,history,selected,delegate{
      string resume="--updated "+stage.Name.Substring(StageName("").Length)+" "+Process.GetCurrentProcess().Id+" "+args[2];
      Process.Start(new ProcessStartInfo(app,resume){WorkingDirectory=home,UseShellExecute=false});
     });
    }finally{gate.ReleaseMutex();}
   }
   return 0;
  }catch(Exception ex){MessageBox.Show(ex.Message,Edition.Name+" 업데이트 실패");return 1;}
 }
}