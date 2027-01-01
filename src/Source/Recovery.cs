using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// Startup runs under the same mutex as the installer. The update helper never enters here.
static partial class Updater {
 internal static bool CheckStartup(bool restarted,Func<string,bool> confirm,string[] args){
  return new Recovery(restarted,confirm,LatestCommit,Download).Run(args);
 }
 sealed class Recovery {
  readonly bool restarted;
  readonly Func<string,bool> ask;
  readonly Func<string> latest;
  readonly Func<string,string,int,byte[]> download;
  readonly Dictionary<string,byte[]> changes=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,string> before=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  readonly HashSet<string> verifyRecords=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,Feed> feeds=new Dictionary<string,Feed>();
  Inventory index;
  LocalApp app;
  string backup,archive,head,exeHash,sourceCommit;
  Feed source,applied;
  bool online;
  const string Index="update.json",Settings="Settings.json",Library="DB/Archv/";
  internal Recovery(bool retry,Func<string,bool> prompt,Func<string> tip,Func<string,string,int,byte[]> fetch){
   restarted=retry;ask=prompt;latest=tip;download=fetch;
  }
  static string Sum(byte[] bytes){using(var stream=new MemoryStream(bytes))return Hash(stream);}
  static string Current(string file){return File.Exists(file)?Digest(file):null;}
  static byte[] Read(string file,int limit){
   if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0||new FileInfo(file).Length>limit)throw new InvalidDataException(file);
   return File.ReadAllBytes(file);
  }
  static string Under(string dir,string name){
   Require(Regex.IsMatch(name,@"\A[A-Za-z가-힣0-9_~-][A-Za-z가-힣0-9._ ~-]*\z")&&name==name.TrimEnd(' ','.')&&
    !Regex.IsMatch(name,@"^(CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9]) *(\.|$)",RegexOptions.IgnoreCase),"잘못된 파일 이름");
   string path=Path.Combine(dir,name);
   if(File.Exists(path)||Directory.Exists(path))Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,path);
   return path;
  }
  static string PathAt(string root,string rel){
   return rel.StartsWith(Library,StringComparison.Ordinal)?Under(Local(root,"DB/Archv"),rel.Substring(Library.Length)):Local(root,rel);
  }
  void Consent(string question){
   Require(!restarted,"복구 후에도 문제가 남아 재시작을 중단했습니다.\n"+question.Split('\n')[0]);
   if(!ask(question))throw new OperationCanceledException();
  }
  IEnumerable<string> Copies(string rel){
   string name=Path.GetFileName(rel);
   var files=new List<string>();
   if(rel.EndsWith(".cnlist"))files.Add(PathAt(Root,rel)+".previous");
   if(Directory.Exists(backup)){
    files.Add(Under(backup,name));
    if(rel.StartsWith(Library))
     files.AddRange(Directory.GetFiles(backup).Where(f=>Path.GetFileName(f).EndsWith("-"+name,StringComparison.OrdinalIgnoreCase)));
    foreach(string folder in Directory.GetDirectories(backup)){
     string key=Path.GetFileName(folder);
     if(!Regex.IsMatch(key,@"\A(Update|Lists|Index|Recovery)-[0-9a-f]{32}\z")||
       (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)continue;
     try{files.Add(key.StartsWith("Lists-")?Under(folder,name):PathAt(folder,rel));}
     catch(IOException){continue;}
    }
   }
   return files.Where(File.Exists).Distinct().OrderByDescending(File.GetLastWriteTimeUtc);
  }
  IEnumerable<string> Commits(){
   if(app!=null&&ValidCommit(app.commit))yield return app.commit;
   if(head==null)head=latest();
   Require(ValidCommit(head),"GitHub 배포 경로 오류");
   if(app==null||app.commit!=head)yield return head;
  }
  bool Bound(Feed f){
   if(exeHash==null)exeHash=Digest(Local(Root,ExeName));
   return Executable(f,Edition.Key).sha256==exeHash&&f.apps[Edition.Key].build==Edition.Build;
  }
  Feed Remote(string commit){
   Feed f;
   if(!feeds.TryGetValue(commit,out f))feeds.Add(commit,f=Verify(download(commit,Index,2097152)));
   return f;
  }
  byte[] Fetch(string rel,string expected,string code){
   if(!online){Consent(rel+" 파일이 없거나 손상되었습니다.\n일치하는 백업이 없습니다. GitHub에서 서명과 파일을 확인한 뒤 복구할까요?");online=true;}
   Exception error=null;
   foreach(var commit in Commits()){
    try{
     Feed f=Remote(commit);
     bool same=Bound(f);
     Item item;
     if(code==null){
      if(!same)continue;
      item=f.apps[Edition.Key].files.SingleOrDefault(i=>i.installPath==rel);
     }else{
      item=f.seasons.SingleOrDefault(i=>i.season==code);
      if(item!=null&&!same){
       var installed=Resolve(Root,Edition.Key,index,f,false);
       if(installed==null||installed.version==null||ReleaseNumber(installed.version)<ReleaseNumber(item.minVersion))continue;
      }
     }
     if(item==null||item.sha256!=expected)continue;
     var bytes=download(commit,item.path,code==null?2097152:32000000);
     Require(Sum(bytes)==expected,rel+" 해시 불일치");
     if(same){source=f;sourceCommit=commit;}
     return bytes;
    }catch(Exception e){error=e;}
   }
   throw new InvalidDataException(rel+" 파일과 일치하는 공개 자료를 확인하지 못했습니다.",error);
  }
  void Official(string rel,string expected,string code){
   var file=PathAt(Root,rel);
   string original;
   if(!before.TryGetValue(rel,out original))original=Current(file);
   if(original==expected&&original!=null)return;
   Require(!String.IsNullOrEmpty(expected),rel+" 기준 해시가 없습니다.");
   before[rel]=original;
   foreach(string copy in Copies(rel)){
    byte[] bytes;
    try{bytes=Read(copy,code==null?2097152:32000000);}catch(IOException){continue;}
    if(Sum(bytes)!=expected)continue;
    Consent(rel+" 파일이 없거나 손상되었습니다.\n일치하는 로컬 백업으로 복구할까요?");
    changes.Add(rel,bytes);return;
   }
   changes.Add(rel,Fetch(rel,expected,code));
  }
  static Dictionary<string,object> Preferences(byte[] bytes){
   var d=AppSettings.Parse(Utf.GetString(bytes).TrimStart('\uFEFF'));
   object selected;
   if(d.TryGetValue("Selected",out selected)){
    string name=(string)selected;
    Require(!String.IsNullOrWhiteSpace(name)&&Storage.Folder(Storage.Display(name))==name,"시즌 이름 오류");
    Under(Local(Root,"DB/Archv"),name+".czn");
   }
   return d;
  }
  Dictionary<string,object> CheckSettings(bool installed){
   var file=Local(Root,Settings);
   if(!File.Exists(file)&&!installed)return new Dictionary<string,object>();
   before[Settings]=Current(file);
   if(before[Settings]!=null)try{return Preferences(Read(file,2097152));}catch(Exception){}
   foreach(string copy in Copies(Settings)){
    Dictionary<string,object> data;byte[] bytes;
    try{bytes=Read(copy,2097152);data=Preferences(bytes);}catch(Exception){continue;}
    Consent(Settings+" 파일이 없거나 손상되었습니다.\n"+File.GetLastWriteTime(copy)+" 백업에서 설정을 복원할까요?");
    changes.Add(Settings,bytes);return data;
   }
   Consent("Settings.json 파일이 없거나 손상되었고 유효한 백업이 없습니다.\n설정만 기본값으로 재설정할까요? 시즌 기록은 유지됩니다.");
   changes.Add(Settings,Utf.GetBytes("{}"));return new Dictionary<string,object>();
  }
  static void ValidateRecord(string file){
   SeasonArchive.Forget(file);
   try{
    var book=new SeasonBook(file,false);
    Require(String.IsNullOrEmpty(new ChoiceLog(file,book).Error),file);
   }finally{SeasonArchive.Forget(file);}
  }
  SeasonArchive.Metadata Record(string rel,string code){
   string file=PathAt(Root,rel);
   before[rel]=Current(file);
   verifyRecords.Add(rel);
   if(before[rel]!=null){
    try{
     var meta=SeasonArchive.CheckRecord(Read(file,64000000));
     if(meta.format!=2||Current(SeasonArchive.ListPath(file))==meta.listSha256)ValidateRecord(file);
     return meta;
    }catch(Exception){}
   }
   foreach(string copy in Copies(rel)){
    byte[] bytes;SeasonArchive.Metadata meta;
    try{
     bytes=Read(copy,64000000);
     meta=SeasonArchive.CheckRecord(bytes);
     if(code!=null&&code!=meta.season)continue;
     if(meta.format==1||Current(SeasonArchive.ListPath(copy))==meta.listSha256)ValidateRecord(copy);
    }catch(Exception){continue;}
    Consent(rel+" 사용자 기록이 없거나 손상되었습니다.\n"+File.GetLastWriteTime(copy)+" 백업으로 복원할까요?\n백업 이후의 진행 내용은 반영되지 않을 수 있습니다.");
    changes.Add(rel,bytes);return meta;
   }
   throw new InvalidDataException(rel+" 사용자 기록을 복원할 수 있는 로컬 백업이 없습니다.");
  }
  void CheckCommon(bool expected){
   const string rel=SeasonArchive.CommonPath;
   string file=Local(Root,rel);
   before[rel]=Current(file);
   if(before[rel]!=null)try{SeasonArchive.CheckCommon(Read(file,SeasonArchive.CommonLimit));return;}catch(Exception){}
   var prior=Local(Root,"DB/Backup/Common/common.czn");
   if(before[rel]==null&&!expected&&!File.Exists(prior))return;
   foreach(var copy in new[]{prior}.Concat(Copies(rel).Where(x=>Path.GetDirectoryName(x)!=backup)).Where(File.Exists)){
    byte[] bytes;
    try{bytes=Read(copy,SeasonArchive.CommonLimit);SeasonArchive.CheckCommon(bytes);}catch(Exception){continue;}
    Consent(rel+" 파일이 없거나 손상되었습니다.\n"+File.GetLastWriteTime(copy)+" 백업에서 공통 기록을 복원할까요?");
    changes.Add(rel,bytes);return;
   }
   throw new InvalidDataException(rel+" 파일을 복원할 수 있는 공통 기록 백업이 없습니다.");
  }
  void CheckSeasons(){
   var saved=index==null||index.seasons==null?new SeasonStamp[0]:index.seasons.Where(x=>x!=null).ToArray();
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   if(Directory.Exists(archive))
    foreach(var path in Directory.GetFiles(archive))
     if(!Path.GetFileName(path).StartsWith(".")&&Regex.IsMatch(path,@"\.(cnlist|czn)\z",RegexOptions.IgnoreCase))
      names.Add(Path.GetFileNameWithoutExtension(path));
   bool hasRecords=saved.Any(x=>x.file!=null)||names.Any(n=>File.Exists(Under(archive,n+".czn")));
   var prefs=CheckSettings(hasRecords);
   CheckCommon(prefs.ContainsKey("CommonSaved")&&Equals(prefs["CommonSaved"],true));
   string selected=prefs.ContainsKey("Selected")?(string)prefs["Selected"]:null;
   if(selected!=null)names.Add(selected);
   foreach(var s in saved)if(s.file!=null||s.listFile!=null)names.Add(Path.GetFileNameWithoutExtension(s.file??s.listFile));
   var seed=index!=null&&index.format==null?index.Sources.FirstOrDefault():null;
   if(seed!=null&&Bound(seed))foreach(var item in seed.seasons)names.Add(Path.GetFileNameWithoutExtension(item.path));
   Require(names.Count>0,"DB/Archv에 설치된 시즌 목록이 없습니다.");
   foreach(var name in names){
    string file=name+".czn",list=name+".cnlist";
    string record=Under(archive,file),catalog=Under(archive,list);
    var cached=saved.FirstOrDefault(s=>s.file==file||s.listFile==list);
    var item=seed==null?null:seed.seasons.FirstOrDefault(i=>Path.GetFileName(i.path)==list);
    bool has=File.Exists(record);
    bool paired=has||cached!=null&&cached.file!=null||String.Equals(name,selected,StringComparison.OrdinalIgnoreCase);
    if(paired){
     if(has&&cached!=null&&cached.file==file&&cached.stamp==Stamp(record)&&
        (cached.listFile==null&&cached.listSha256==null||cached.listFile==list&&File.Exists(catalog)&&cached.listStamp==Stamp(catalog)))continue;
     var meta=Record(Library+file,cached==null?null:cached.season);
     if(meta.format==2)Official(Library+list,meta.listSha256,meta.season);
    }else{
     if(cached!=null&&File.Exists(catalog)&&cached.listStamp==Stamp(catalog))continue;
     if(applied!=null&&File.Exists(catalog)&&applied.seasons.Any(i=>i.path=="dist/"+Library+list&&i.sha256==Digest(catalog)))continue;
     if(cached!=null)Official(Library+list,cached.listSha256,cached.season);
     else if(item!=null)Official(Library+list,item.sha256,item.season);
     else Package.ReadFile(catalog);
    }
   }
  }
  void CheckIndex(){
   var file=Local(Root,Index);
   before[Index]=Current(file);
   index=ReadIndex(Root);
   if(index!=null&&index.format==LocalFormat){
    if(!index.apps.TryGetValue(Edition.Key,out app)||app==null||app.files==null||app.files.Any(i=>i==null)||
     index.seasons==null||index.proofs==null||index.proofs.Length!=index.Sources.Count||
     app.version!=null&&index.Sources.Count==0)index=null;
   }
   if(index!=null)return;
   app=null;
   Consent("update.json 설치 정보가 없거나 손상되었습니다.\n설치된 파일로 정보를 다시 만들까요?");
   foreach(var copy in Copies(Index)){
    var prior=ReadIndex(Path.GetDirectoryName(copy));
    if(prior==null)continue;
    source=prior.Sources.FirstOrDefault(f=>Bound(f));
    if(source!=null)break;
   }
   if(source==null&&ask("GitHub에서 서명된 배포 이력을 확인해 배포 버전도 복원할까요?\n아니요를 선택하면 로컬 정보만 복구합니다.")){
    online=true;
    try{
     var f=Remote(Commits().Last());
     if(Resolve(Root,Edition.Key,null,f,false).version!=null){source=f;sourceCommit=head;}
    }catch(Exception){/* The inventory can be rebuilt offline. */}
   }
  }
  void WriteChanges(){
   string dir=Local(Root,"DB/Backup/Recovery-"+Guid.NewGuid().ToString("N"));
   var undo=new Stack<Action>();
   try{
    foreach(var pair in changes){
     string rel=pair.Key,target=PathAt(Root,rel),saved=PathAt(dir,rel);
     Directory.CreateDirectory(Path.GetDirectoryName(target));
     string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
     string digest=Sum(pair.Value);
     try{
      File.WriteAllBytes(tmp,pair.Value);
      Require(Digest(tmp)==digest&&Current(target)==before[rel],rel+" 복구 중 파일이 변경되었습니다.");
      if(before[rel]==null)File.Move(tmp,target);
      else{
       Directory.CreateDirectory(Path.GetDirectoryName(saved));
       File.Replace(tmp,target,saved);
      }
      undo.Push(delegate{
       Require(Current(target)==digest,target);
       if(before[rel]==null)File.Delete(target);else File.Copy(saved,target,true);
      });
      Require(Current(target)==digest&&(before[rel]==null||Current(saved)==before[rel]),rel);
     }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    foreach(var rel in verifyRecords)ValidateRecord(PathAt(Root,rel));
    foreach(var rel in changes.Keys.Where(x=>x.EndsWith(".cnlist")))Package.ReadFile(PathAt(Root,rel));
    string path=Local(Root,Index);
    Require(Current(path)==before[Index],"설치 정보가 복구 중 변경되었습니다.");
    if(before[Index]!=null){
     Directory.CreateDirectory(dir);
     File.Copy(path,Local(dir,Index));
     Require(Digest(Local(dir,Index))==before[Index],Index);
    }
    foreach(var rel in Assets.Paths)
     Require(Current(Local(Root,rel))==(changes.ContainsKey(rel)?Sum(changes[rel]):before[rel]),rel+" 파일이 복구 도중 변경되었습니다.");
    RefreshLocal(source,sourceCommit);
   }catch(Exception problem){
    var failures=new List<Exception>{problem};
    while(undo.Count>0)try{undo.Pop()();}catch(Exception e){failures.Add(e);}
    if(failures.Count>1)throw new AggregateException("백업을 확인하세요. "+dir,failures);
    throw;
   }
  }
  internal bool Run(string[] args){
   try{
    Assets.Bootstrap=true;
    archive=Local(Root,"DB/Archv");
    backup=Local(Root,"DB/Backup");
    // Snapshot all required runtime targets before opening any consent dialog.
    foreach(var rel in Assets.Paths)before[rel]=Current(Local(Root,rel));
    CheckIndex();
    using(var hashes=new StreamReader(typeof(Updater).Assembly.GetManifestResourceStream("RuntimeHashes")))
     foreach(string rel in Assets.Paths)Official(rel,hashes.ReadLine(),null);
    Assets.Prepared=changes;
    Assets.Bootstrap=false;
    Assets.Validate();
    if(args.Length==4&&args[0]=="--updated"&&Regex.IsMatch(args[1],@"\A[a-f0-9]{32}\z")&&ValidCommit(args[3])){
     string dir=Path.Combine(Root,StageName(args[1]));
     if(Directory.Exists(dir)){
      var signed=Verify(Read(Local(dir,Index),2097152));
      if(Bound(signed))applied=signed;
     }
    }
    CheckSeasons();
    if(index!=null&&changes.Count==0)return false;
    WriteChanges();
    return true;
   }finally{Assets.Prepared=null;Assets.Bootstrap=false;}
  }
 }
}
