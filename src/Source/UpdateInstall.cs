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
    new Version(build)==new Version(v.FileVersion),Assets.T("UpdateInstall711"));
 }
 internal static string Stage(Offer offer,Func<Item,byte[]> fetch,string[] selected){
  Require(selected.Length>0&&selected.Distinct().Count()==selected.Length&&selected.All(k=>offer.Changes.Any(c=>c.Key==k)),Assets.T("UpdateInstall712"));
  string dir=NewStage();
  try{
   File.WriteAllBytes(Path.Combine(dir,"update.json"),offer.Bytes);
   var plan=new List<string>();
   foreach(string key in selected){
    var installed=Installed(Root,key,offer.Data);
    Require(installed!=null&&installed.version==offer.Changes.Single(c=>c.Key==key).From,Assets.T("UpdateInstall713")+key);
    plan.Add(key+" "+Digest(Local(Root,NameOf(key))));
    if(offer.Previous.ContainsKey(key))File.WriteAllBytes(Path.Combine(dir,"previous-"+key+".json"),offer.Previous[key]);
    foreach(var item in offer.Data.apps[key].files){
     if(Matches(Root,item))continue;
     string path=Path.Combine(dir,item.sha256);
     if(!File.Exists(path))File.WriteAllBytes(path,fetch(item));
     Require(Digest(path)==item.sha256,Assets.T("UpdateInstall714")+item.path);
     if(item.installPath==NameOf(key))CheckExe(path,offer.Data,key);
    }
   }
   File.WriteAllLines(Path.Combine(dir,"selected.txt"),plan,Utf);
   string helper=Path.Combine(dir,"Apply.exe");
   File.Copy(Application.ExecutablePath,helper);
   Require(Digest(helper)==Digest(Application.ExecutablePath),Assets.T("UpdateInstall715"));
   return dir;
  }catch{Clean(dir);throw;}
 }
 internal static void Clean(string dir){
  if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
  foreach(string file in Directory.GetFiles(dir)){
   if(Regex.IsMatch(Path.GetFileName(file),@"\A(Apply\.exe|previous-HUD\.json|lists\.json|selected\.txt|update\.json|[a-f0-9]{64})\z"))File.Delete(file);
  }
  if(Directory.GetFileSystemEntries(dir).Length==0)Directory.Delete(dir);
 }
 static string[] Selection(string dir,string root,Feed feed,bool applied){
  string plan=Local(dir,"selected.txt");
  Require(new FileInfo(plan).Length<512,Assets.T("UpdateInstall716"));
  var keys=new List<string>();
  foreach(string line in File.ReadAllLines(plan,Utf)){
   string[] parts=line.Split(' ');string key=parts[0];
   Require(parts.Length==2&&Keys.Contains(key)&&feed.apps.ContainsKey(key)&&!keys.Contains(key),Assets.T("UpdateInstall717"));
   if(applied)Require(Owns(feed,root,key)&&feed.apps[key].files.All(i=>Matches(root,i)),Assets.T("UpdateInstall718"));
   else Require(Installed(root,key)!=null&&Digest(Local(root,NameOf(key)))==parts[1],Assets.T("UpdateInstall719"));
   keys.Add(key);
  }
  Require(keys.Count>0,Assets.T("UpdateInstall720"));return keys.ToArray();
 }
 static List<Item> Retired(string root,Feed next,Feed prior,string key,string[] selected){
  var keep=new HashSet<string>(selected.SelectMany(k=>next.apps[k].files).Select(i=>i.installPath),StringComparer.OrdinalIgnoreCase);
  return prior==null?new List<Item>():prior.apps[key].files.Where(i=>AllowedTarget(i.installPath,NameOf(key))&&!keep.Contains(i.installPath)&&
    Matches(root,i)).ToList();
 }
 internal static void Apply(string root,string dir,Feed next,Dictionary<string,Feed> history,string[] selected,Action finish){
  var changes=new List<Item>();var remove=new List<Item>();
  var originals=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var retired=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string key in selected){
   var local=Installed(root,key,next);
   Require(local!=null&&local.version!=null&&new Version(next.apps[key].version)>=new Version(local.version),Assets.T("UpdateInstall721")+key);
   bool repair=next.apps[key].version==local.version;
   Feed prior;
   if(!history.TryGetValue(key,out prior)||!Owns(prior,root,key))prior=null;
   if(repair){Require(Owns(next,root,key),Assets.T("UpdateInstall722"));if(prior==null)prior=next;}
   foreach(var item in Retired(root,next,prior,key,selected))if(retired.Add(item.installPath)){remove.Add(item);originals[item.installPath]=item.sha256;}
   foreach(var item in next.apps[key].files){
    if(Matches(root,item)||!seen.Add(item.installPath))continue;
    string file=Local(root,item.installPath),src=Local(dir,item.sha256);
    Require(Digest(src)==item.sha256,Assets.T("UpdateInstall723")+item.path);
    originals[item.installPath]=File.Exists(file)?Digest(file):null;
    if(item.installPath==NameOf(key))CheckExe(src,next,key);
    else if(File.Exists(file)){
     Item owned=prior==null?null:prior.apps[key].files.SingleOrDefault(p=>p.installPath==item.installPath);
     Require(owned!=null&&(repair||Matches(root,owned)),
       Assets.T("UpdateInstall724")+file);
    }
    changes.Add(item);
   }
  }
  changes=changes.OrderBy(i=>selected.Any(k=>NameOf(k)==i.installPath)).ToList();
  var undo=new Stack<Action>();
  string backup=Local(root,"DB/Backup/Update-"+Guid.NewGuid().ToString("N"));
  try{
   foreach(var item in remove.Concat(changes)){
    string file=Local(root,item.installPath),old=Local(backup,item.installPath);
    bool exists=File.Exists(file);
    string original=originals[item.installPath];
    Require((exists?Digest(file):null)==original,Assets.T("UpdateInstall725")+item.installPath);
    if(exists){
     Directory.CreateDirectory(Path.GetDirectoryName(old));
     File.Copy(file,old);Require(original==Digest(old)&&original==Digest(file),Assets.T("UpdateInstall726"));
    }
    if(remove.Contains(item))File.Delete(file);
    else{
     string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
     Directory.CreateDirectory(Path.GetDirectoryName(file));
     try{
      File.Copy(Local(dir,item.sha256),tmp);
      Require(Digest(tmp)==item.sha256,Assets.T("UpdateInstall727"));
      if(exists){Require(Digest(file)==original,Assets.T("UpdateInstall728"));File.Replace(tmp,file,null);}else File.Move(tmp,file);
     }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    undo.Push(delegate{
     Require(remove.Contains(item)?!File.Exists(file):Matches(root,item),Assets.T("UpdateInstall729")+file);
     if(exists)File.Copy(old,file,true);else{File.Delete(file);Prune(root,item.installPath);}
    });
   }
   Require(selected.All(k=>next.apps[k].files.All(x=>Matches(root,x))),Assets.T("UpdateInstall730"));
   finish();
  }catch(Exception failure){
   var errors=new List<Exception>{failure};
   while(undo.Count>0)try{undo.Pop()();}catch(Exception e){errors.Add(e);}
   if(errors.Count>1)throw new AggregateException(Assets.T("UpdateInstall731")+backup,errors);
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
 internal static void Start(string dir,string commit,string lists="-"){
  Require(ValidCommit(commit),Assets.T("UpdateInstall732"));
  Process.Start(new ProcessStartInfo(Path.Combine(dir,"Apply.exe"),"--apply-update "+Process.GetCurrentProcess().Id+" "+commit+" "+lists){UseShellExecute=false,WorkingDirectory=dir});
 }
 static void Wait(string id){
  Process p;
  try{p=Process.GetProcessById(int.Parse(id));}catch(ArgumentException){return;}
  using(p)Require(p.WaitForExit(30000),Assets.T("UpdateInstall733"));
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
   Require(args.Length==4&&ValidCommit(args[2])&&Regex.IsMatch(stage.Name,@"\A\.czn-update-[a-f0-9]{32}\z")&&
    (stage.Attributes&FileAttributes.ReparsePoint)==0&&Path.GetFileName(Application.ExecutablePath)=="Apply.exe",Assets.T("UpdateInstall734"));
   string home=stage.Parent.FullName,app=Local(home,ExeName);
   var next=Verify(File.ReadAllBytes(Local(Root,"update.json")));
   Wait(args[1]);
   using(var gate=new System.Threading.Mutex(false,@"Local\CZNGuideDesktop")){
    try{Require(gate.WaitOne(0),Assets.T("UpdateInstall735"));}catch(System.Threading.AbandonedMutexException){}
    try{
     Require(Digest(app)==Digest(Application.ExecutablePath),Assets.T("UpdateInstall736"));
     string[] selected=Selection(Root,home,next,false);
     var history=new Dictionary<string,Feed>();
     foreach(string key in selected){
      string path=Local(Root,"previous-"+key+".json");
      if(File.Exists(path))history.Add(key,Verify(File.ReadAllBytes(path)));
     }
     Apply(home,Root,next,history,selected,()=>CommitLists(home,Root,next,args[3],delegate{
      string resume="--updated "+stage.Name.Substring(StageName("").Length)+" "+Process.GetCurrentProcess().Id+" "+args[2];
      Process.Start(new ProcessStartInfo(app,resume){WorkingDirectory=home,UseShellExecute=false});
     }));
    }finally{gate.ReleaseMutex();}
   }
   return 0;
  }catch(Exception ex){MessageBox.Show(ex.Message,Edition.Name+Assets.T("UpdateInstall737"));return 1;}
 }
}