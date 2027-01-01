using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;

// Official packages are immutable. Only the companion archive contains user data.
static partial class SeasonArchive {
 internal static string ListPath(string file){return Path.ChangeExtension(file,".cnlist");}
 internal static byte[] ReadList(string file,Metadata meta){
  string path=ListPath(file);
  if(!File.Exists(path))throw new FileNotFoundException(Assets.T("SeasonFiles586")+path);
  Plain(path);
  if(new FileInfo(path).Length>32000000)throw new InvalidDataException(Assets.T("SeasonFiles587"));
  byte[] data=File.ReadAllBytes(path);
  if(Package.Digest(data)!=meta.listSha256)throw new InvalidDataException(Assets.T("SeasonFiles588")+path);
  return data;
 }
 internal static void VerifyPair(string file,Metadata meta){
  if(meta.format==2)ReadList(file,meta);
 }
 // Retry only a transient sharing violation. Never replace a changed file.
 internal static void ReplaceList(string tmp,string path,string undo,string expected,string next){
  for(int wait=20;;wait*=2){
   try{
    Plain(path);Plain(tmp);
    if(File.Exists(undo)||Directory.Exists(undo))throw new IOException(Assets.T("SeasonFiles593")+undo);
    if(Updater.Digest(tmp)!=next||Updater.Digest(path)!=expected)throw new IOException(Assets.T("SeasonFiles592"));
    File.Replace(tmp,path,undo);
    return;
   }catch(IOException e){
    if(wait>160||e.HResult!=unchecked((int)0x80070020))throw;
    System.Threading.Thread.Sleep(wait);
   }
  }
 }
 // The new list is fully written and verified before the archive switches to its hash.
 static void SavePair(string file,Dictionary<string,string> parts,bool create,byte[] bytes){
  if(bytes==null){Save(file,parts,create);return;}
  var meta=Meta(parts);
  var next=Package.Digest(bytes);
  if((!String.IsNullOrEmpty(meta.listSha256)&&meta.listSha256!=next)||Package.Open(bytes).Code!=meta.season)
   throw new InvalidDataException(Assets.T("SeasonFiles589"));
  if(XElement.Parse(parts[Storage.Catalog]).Element("stock")!=null)
   throw new InvalidDataException(Assets.T("SeasonFiles590"));
  meta.format=2;meta.listSha256=next;InfoSet(parts,meta);
  Plain(Path.GetDirectoryName(file));
  string path=ListPath(file),tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  var prior=create?null:Describe(file);
  bool replace=prior!=null&&prior.format==2;
  if(replace)ReadList(file,prior);
  if(File.Exists(path)){
   Plain(path);
   if(Updater.Digest(path)==next){Save(file,parts,create);return;}
   if(!replace)throw new IOException(Assets.T("SeasonFiles591")+path);
  }
  string undo=path+".previous";
  bool changed=false;
  try{
   using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    stream.Write(bytes,0,bytes.Length);stream.Flush(true);
   }
   if(Updater.Digest(tmp)!=next)throw new IOException(Assets.T("SeasonFiles592"));
   if(replace){
    ReplaceList(tmp,path,undo,prior.listSha256,next);
   }else File.Move(tmp,path);
   changed=true;
   ReadList(file,meta);
   Save(file,parts,create);
  }catch{
   if(changed&&File.Exists(path)&&Updater.Digest(path)==next){
    if(replace)File.Replace(undo,path,null);else File.Delete(path);
   }
   throw;
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
  if(replace)try{File.Delete(undo);}catch(IOException ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
 }
 internal static void RecoverList(string file,Metadata meta){
  string path=ListPath(file),undo=path+".previous";
  if(File.Exists(undo)){
   Plain(undo);
   if(File.Exists(path))Plain(path);
   string dir=BackupPath(file);Directory.CreateDirectory(dir);Plain(dir);
   string preserved=Path.Combine(dir,Guid.NewGuid().ToString("N")+"-"+Path.GetFileName(path));
   if(Updater.Digest(undo)==meta.listSha256){
    if(File.Exists(path))File.Replace(undo,path,preserved);
    else File.Move(undo,path);
   }else if(File.Exists(path)&&Updater.Digest(path)==meta.listSha256){
    // Do not discard a file that could have been supplied by the user.
    File.Move(undo,preserved);
   }
  }
  if(File.Exists(path))Plain(path);
  if(meta.format==2&&(!File.Exists(path)||Updater.Digest(path)!=meta.listSha256)){
   string folder=BackupPath(file);
   if(!Directory.Exists(folder))return;
   Plain(folder);
   var dirs=new[]{folder}.Concat(Directory.GetDirectories(folder,"Lists-*"));
   foreach(string dir in dirs){
    Plain(dir);
    foreach(string candidate in Directory.GetFiles(dir,"*.cnlist")){
     Plain(candidate);
     if(Updater.Digest(candidate)!=meta.listSha256)continue;
     string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{
      File.Copy(candidate,temp);
      if(Updater.Digest(temp)!=meta.listSha256)throw new IOException(candidate);
      if(File.Exists(path))File.Replace(temp,path,Path.Combine(folder,Guid.NewGuid().ToString("N")+"-"+Path.GetFileName(path)));
      else File.Move(temp,path);
     }finally{if(File.Exists(temp))File.Delete(temp);}
     return;
    }
   }
  }
 }
}

sealed partial class SeasonBook {
 // Keep order and tombstones by stable id. No title, condition or clue is copied for unchanged tasks.
 HashSet<string> retired=new HashSet<string>();
 static void Compact(XElement doc,Dictionary<string,string[]> source,HashSet<string> archived){
  var stockNode=doc.Element("stock");
  if(archived.Count==0)stockNode.Remove();
  else{
   stockNode.Name="retired";
   stockNode.Elements("row").Where(x=>!archived.Contains((string)x.Attribute("id"))).Remove();
  }
  foreach(var row in doc.Element("tasks").Elements("row")){
   string[] baseline;
   if(!source.TryGetValue((string)row.Attribute("id"),out baseline))continue;
   var local=row.Value.Split('\t');
   if(local.Skip(1).SequenceEqual(baseline.Skip(1))){
    row.RemoveNodes();
    if(local[0]=="1")row.SetAttributeValue("done",1);
   }
  }
 }
 void Expand(XElement doc,SeasonArchive.Metadata meta){
  var official=Package.Open(SeasonArchive.ReadList(Dir,meta));
  if(official.Code!=Code||official.Version!=meta.version||doc.Element("stock")!=null)throw new InvalidDataException(Assets.T("SeasonFiles594"));
  var all=official.Items;
  var old=doc.Element("retired");
  if(old!=null)foreach(var item in old.Elements("row")){
   string key=(string)item.Attribute("id");
   retired.Add(key);all.Add(key,item.Value.Split('\t'));
  }
  doc.Add(new XElement("stock",all.Select(x=>Row(x.Key,x.Value))));
  foreach(var row in doc.Element("tasks").Elements("row").Where(r=>r.Value=="")){
   string[] source;
   string done=(string)row.Attribute("done")??"0";
   if(!all.TryGetValue((string)row.Attribute("id"),out source))throw new InvalidDataException(Assets.T("SeasonFiles595"));
   row.Value=done+"\t"+String.Join("\t",source.Skip(1));
  }
 }
}
