using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

// Stage only signed catalog bytes and the user's resolutions. Resolve actual local paths again under the app lock.
static partial class Updater {
 internal sealed class Decision {
  public string id{get;set;}
  public string choice{get;set;}
  public int action{get;set;}
  public bool touched{get;set;}
  public string date{get;set;}
 }
 internal sealed class PendingList {
  public string id{get;set;}
  public string original{get;set;}
  public string originalList{get;set;}
  public List<Decision> decisions{get;set;}
 }
 internal static string NewStage(){
  return Directory.CreateDirectory(Path.Combine(Root,StageName(Guid.NewGuid().ToString("N")))).FullName;
 }
 static string Target(string library,Package package){
  var path=Directory.GetFiles(library,"*.czn").Where(f=>!Path.GetFileName(f).StartsWith("."))
    .SingleOrDefault(f=>SeasonArchive.Inspect(f).season==package.Code);
  if(path!=null)return path;
  var unused=Directory.GetFiles(library,"*.cnlist").Where(f=>!Path.GetFileName(f).StartsWith(".")&&!File.Exists(Path.ChangeExtension(f,".czn"))&&Package.ReadFile(f).Code==package.Code).SingleOrDefault();
  if(unused!=null)return Path.ChangeExtension(unused,".czn");
  var target=Path.Combine(library,"Season"+Int32.Parse(package.Code.Substring(1))+".czn");
  Require(!File.Exists(target)&&!Directory.Exists(target),Assets.T("SeasonUpdate627"));
  return target;
 }
 static Package Catalog(Item item,byte[] bytes){
  using(var s=new MemoryStream(bytes))Require(Hash(s)==item.sha256,Assets.T("SeasonUpdate628"));
  var p=Package.Open(bytes);
  Require(p.Code==item.season&&p.Version==item.version,Assets.T("Catalog023"));
  return p;
 }
 internal static string StageLists(string root,string dir,Dictionary<Item,byte[]> packages,Action<List<SeasonBook.Candidate>> review){
  if(packages.Count==0)return "-";
  string data=Local(root,"DB/Archv");
  Directory.CreateDirectory(data);
  var selected=new List<PendingList>();
  foreach(var pair in packages){
   var item=pair.Key;
   var pack=Catalog(item,pair.Value);
   var target=Target(data,pack);
   var record=new PendingList{id=item.season,decisions=new List<Decision>()};
   if(File.Exists(target)){
    record.original=Digest(target);
    Require(new Version(SeasonArchive.Describe(target).version)<new Version(item.version),Assets.T("SeasonUpdate629"));
    var book=new SeasonBook(target,false);
    if(SeasonArchive.Describe(target).format==2)record.originalList=Digest(SeasonArchive.ListPath(target));
    book.Plan(pack.Items,new List<string>(),items=>{
     if(review!=null)review(items);
     foreach(var c in items)record.decisions.Add(new Decision{id=c.Id,action=(int)c.Decision,touched=c.Touched,date=c.Date,choice=c.Options[c.Selected].Key});
    });
   }
   else if(File.Exists(SeasonArchive.ListPath(target))){
    var before=Package.Unused(target);
    Require(before.Code==item.season&&new Version(before.Version)<new Version(item.version),Assets.T("SeasonUpdate630"));
    record.originalList=Digest(SeasonArchive.ListPath(target));
   }
   File.WriteAllBytes(Local(dir,item.sha256),pair.Value);
   selected.Add(record);
  }
  string path=Local(dir,"lists.json");
  File.WriteAllText(path,IndexJson().Serialize(selected),Utf);
  return Digest(path);
 }
 internal static void CommitLists(string root,string dir,Feed feed,string expected,Action finish){
  if(expected=="-"){finish();return;}
  var raw=File.ReadAllBytes(Local(dir,"lists.json"));
  using(var s=new MemoryStream(raw))Require(Hash(s)==expected,Assets.T("SeasonUpdate631"));
  var selected=IndexJson().Deserialize<PendingList[]>(Utf.GetString(raw));
  Require(selected.Length>0&&selected.Select(x=>x.id).Distinct().Count()==selected.Length,Assets.T("SeasonUpdate632"));
  var data=Local(root,"DB/Archv");
  var undo=new Stack<Action>();
  var backup=Local(root,"DB/Backup/Lists-"+Guid.NewGuid().ToString("N"));
  try{
   foreach(var record in selected){
    var item=feed.seasons.Single(i=>i.season==record.id);
    var bytes=File.ReadAllBytes(Local(dir,item.sha256));
    var pack=Catalog(item,bytes);
    string path=Target(data,pack);
    bool exists=File.Exists(path);
    string old=Path.Combine(backup,Path.GetFileName(path));
    string list=SeasonArchive.ListPath(path),oldList=SeasonArchive.ListPath(old);
    Require((File.Exists(list)?Digest(list):null)==record.originalList,Assets.T("SeasonUpdate633"));
    Require((exists?Digest(path):null)==record.original,Assets.T("SeasonUpdate634"));
    if(exists){
     Directory.CreateDirectory(backup);
     File.Copy(path,old);
     Require(Digest(old)==record.original,Assets.T("SeasonUpdate635"));
     if(record.originalList!=null){
      File.Copy(list,oldList);
      Require(Digest(oldList)==record.originalList,Assets.T("SeasonUpdate636"));
     }
     var book=new SeasonBook(path,false);
     var plan=book.Plan(pack.Items,new List<string>(),items=>{
      foreach(var c in items){
       var d=record.decisions.Single(x=>x.id==c.Id);
       c.Selected=Array.FindIndex(c.Options,o=>o.Key==d.choice);
       Require(c.Selected>=0&&Enum.IsDefined(typeof(SeasonBook.Resolution),d.action),Assets.T("SeasonUpdate637"));
       c.Decision=(SeasonBook.Resolution)d.action;c.Touched=d.touched;c.Date=d.date;
      }
     });
     Require(Digest(path)==record.original,Assets.T("SeasonUpdate638"));
     SeasonArchive.Revise(path,item.version,plan,bytes,true);
    }else{
     // A downloaded catalog becomes selectable immediately, without creating progress.
     string tmp=list+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{
      File.WriteAllBytes(tmp,bytes);
      Require(Digest(tmp)==item.sha256&&!File.Exists(path),Assets.T("SeasonUpdate639"));
      if(record.originalList==null)File.Move(tmp,list);
      else{
       Directory.CreateDirectory(backup);
       Require(Digest(list)==record.originalList,Assets.T("SeasonUpdate640"));
       SeasonArchive.ReplaceList(tmp,list,oldList,record.originalList,item.sha256);
      }
     }finally{if(File.Exists(tmp))File.Delete(tmp);}
     undo.Push(delegate{
      Require(!File.Exists(path)&&Digest(list)==item.sha256,Assets.T("SeasonUpdate641"));
      if(record.originalList==null)File.Delete(list);else File.Copy(oldList,list,true);
     });
     Require(Digest(list)==item.sha256&&Package.Unused(path).Code==record.id,Assets.T("SeasonUpdate642"));
     continue;
    }
    string written=Digest(path);
    undo.Push(delegate{
     Require(Digest(path)==written,Assets.T("SeasonUpdate643")+path);
     Require(Digest(list)==item.sha256,Assets.T("SeasonUpdate644")+list);
     if(record.originalList!=null)File.Copy(oldList,list,true);else File.Delete(list);
     if(exists)File.Copy(old,path,true);else File.Delete(path);
     SeasonArchive.Forget(path);
    });
    var meta=SeasonArchive.Inspect(path);
    SeasonArchive.VerifyPair(path,meta);
    Require(meta.format==2&&meta.season==record.id&&meta.version==item.version&&meta.listSha256==item.sha256,Assets.T("SeasonUpdate645"));
   }
   finish();
  }catch(Exception failure){
   var errors=new List<Exception>{failure};
   while(undo.Count>0)try{undo.Pop()();}catch(Exception ex){errors.Add(ex);}
   if(errors.Count>1)throw new AggregateException(Assets.T("SeasonUpdate646")+backup,errors);
   throw;
  }
 }
}
