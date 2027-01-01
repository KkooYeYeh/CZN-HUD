using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using System.Web.Script.Serialization;

// Only the named entries below are accepted. Never extract user-provided paths.
static partial class SeasonArchive {
 internal sealed class Metadata {
  public int format;
  public string season,name,version,listSha256;
 }
 static readonly string[] Parts={"Catalog.xml","Choices.xml","Chaos.txt"};
 const string Info="Metadata.json";
 const int Limit=64000000;
 static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
 static readonly Dictionary<string,string> Seen=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static string Digest(byte[] bytes){
  using(var hash=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(bytes));
 }
 static string Text(byte[] bytes){return Utf8.GetString(bytes).TrimStart('\uFEFF');}
 static void Plain(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(Assets.T("SeasonArchive570")+path);
 }
 static Dictionary<string,string> Unzip(byte[] bytes,string[] allowed,int max){
  var parts=new Dictionary<string,string>();long total=0;
  using(var z=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read)){
   foreach(var e in z.Entries){
    if((!allowed.Contains(e.FullName))||e.Length<0||e.Length>max||(total+=e.Length)>max)
     throw new InvalidDataException(Assets.T("SeasonArchive571"));
    var data=new byte[(int)e.Length];
    using(var stream=e.Open()){
     int offset=0,n;while(offset<data.Length&&(n=stream.Read(data,offset,data.Length-offset))>0)offset+=n;
     if(offset!=data.Length||stream.ReadByte()!=-1)throw new InvalidDataException(Assets.T("SeasonArchive572"));
    }
    parts.Add(e.FullName,Text(data));
   }
  }
  return parts;
 }
 static Dictionary<string,string> Decode(byte[] bytes){
  var parts=Unzip(bytes,Parts.Concat(new[]{Info}).ToArray(),Limit);
  Metadata m=Meta(parts);Version v;
  if(m==null||(m.format!=1&&m.format!=2)||String.IsNullOrWhiteSpace(m.name)||String.IsNullOrWhiteSpace(m.season)||!Version.TryParse(m.version,out v)||
    !parts.ContainsKey("Catalog.xml")||!parts.ContainsKey("Choices.xml"))throw new InvalidDataException(Assets.T("SeasonArchive573"));
  // Custom seasons are local only. Official records always require a paired catalog.
  Guid id;
  if(m.format==1&&(!Guid.TryParseExact(m.season,"N",out id)||m.listSha256!=null))
   throw new InvalidDataException(Assets.T("SeasonArchive573"));
  return parts;
 }
 static Metadata Meta(Dictionary<string,string> parts){return new JavaScriptSerializer().Deserialize<Metadata>(parts[Info]);}
 static void InfoSet(Dictionary<string,string> parts,Metadata m){parts[Info]=new JavaScriptSerializer().Serialize(m);}
 static Dictionary<string,string> Load(string file){
  Plain(file);
  if(new FileInfo(file).Length>Limit)throw new InvalidDataException(Assets.T("SeasonArchive574"));
  var bytes=File.ReadAllBytes(file);var parts=Decode(bytes);
  string digest=Digest(bytes),old;
  if(Seen.TryGetValue(file,out old)&&old!=digest)throw new IOException(Assets.T("SeasonArchive575"));
  Seen[file]=digest;return parts;
 }
 internal static void Forget(string file){Seen.Remove(file);}
 internal static string BackupPath(string file){
  string dir=Path.GetDirectoryName(file);
  if(Path.GetFileName(dir)=="Archv"&&Path.GetFileName(Path.GetDirectoryName(dir))=="DB")
   return Updater.Local(Path.GetDirectoryName(dir),"Backup");
  return Path.Combine(dir,"Backup");
 }
 internal static Metadata Inspect(string path){
  Plain(path);if(new FileInfo(path).Length>Limit)throw new InvalidDataException(Assets.T("SeasonArchive574"));
  return Meta(Decode(File.ReadAllBytes(path)));
 }
 internal static Metadata CheckRecord(byte[] bytes){
  var parts=Decode(bytes);
  var meta=Meta(parts);
  var catalog=System.Xml.Linq.XElement.Parse(parts["Catalog.xml"]);
  if(catalog.Name!="season"||(string)catalog.Attribute("code")!=meta.season||
     System.Xml.Linq.XElement.Parse(parts["Choices.xml"]).Name!="choices"||
     meta.format==2&&!System.Text.RegularExpressions.Regex.IsMatch(meta.listSha256??"",@"\A[0-9a-f]{64}\z"))
   throw new InvalidDataException("시즌 기록 형식 오류");
  return meta;
 }
 internal static Metadata Describe(string file){return Meta(Load(file));}
 static void WriteZip(string tmp,Dictionary<string,string> parts){
   using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    using(var z=new ZipArchive(output,ZipArchiveMode.Create,true)){
     foreach(var p in parts)using(var stream=z.CreateEntry(p.Key,CompressionLevel.Fastest).Open()){
      var b=Utf8.GetBytes(p.Value);stream.Write(b,0,b.Length);
     }
    }
    output.Flush(true);
   }
 }
 static void Save(string file,Dictionary<string,string> parts,bool create){
  var targetInfo=Meta(parts);
  if(create)VerifyPair(file,targetInfo);
  Plain(Path.GetDirectoryName(file));
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   WriteZip(tmp,parts);
   var bytes=File.ReadAllBytes(tmp);
   var verify=Decode(bytes);
   if(parts.Any(p=>verify[p.Key]!=p.Value))throw new InvalidDataException(Assets.T("SeasonArchive576"));
   if(create)File.Move(tmp,file);
   else{
    string old;
    Seen.TryGetValue(file,out old);
    // Retry only transient sharing violations. Recheck the original on every attempt.
    for(int wait=20;;wait*=2){
     try{
      Plain(file);
      if(old==null||Digest(File.ReadAllBytes(file))!=old)throw new IOException(Assets.T("SeasonArchive577"));
      VerifyPair(file,targetInfo);
      File.Replace(tmp,file,null);
      break;
     }catch(IOException ex){
      if(wait>160||ex.HResult!=unchecked((int)0x80070020))throw;
      System.Threading.Thread.Sleep(wait);
     }
    }
   }
   Seen[file]=Digest(bytes);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static string Read(string path){
  string value;return Load(Path.GetDirectoryName(path)).TryGetValue(Path.GetFileName(path),out value)?value:null;
 }
 [ThreadStatic] static Action committed;
 internal static void OnSaved(Action finish){if(batch==null)finish();else committed+=finish;}
 [ThreadStatic] static string batchFile;
 [ThreadStatic] static Dictionary<string,string> batch;
 // Catalog and choice records are replaced in a single commit.
 internal static void Write(string path,string value,Action together=null){
  var file=Path.GetDirectoryName(path);var key=Path.GetFileName(path);
  if(batch!=null){
   if(batchFile!=file||together!=null)throw new InvalidOperationException(Assets.T("SeasonArchive578"));
   batch[key]=value;return;
  }
  var parts=Load(file);
  if(together==null&&parts.ContainsKey(key)&&parts[key]==value)return;
  parts[key]=value;
  if(together!=null){
   batchFile=file;batch=parts;
   try{together();Save(file,parts,false);if(committed!=null)committed();return;}finally{batchFile=null;batch=null;committed=null;}
  }
  Save(file,parts,false);
 }
 internal static void Create(string file,string code,string catalog,string version,string hash,byte[] list=null){
  var parts=new Dictionary<string,string>{{"Catalog.xml",catalog},{"Choices.xml","<choices />"}};
  InfoSet(parts,new Metadata{format=list==null?1:2,season=code,listSha256=hash,name=Storage.Display(Path.GetFileNameWithoutExtension(file)),version=version??"0.0.0"});
  SavePair(file,parts,true,list);
 }
 internal static void Rename(string file,string target){
  var parts=Load(file);var m=Meta(parts);m.name=Storage.Display(Path.GetFileNameWithoutExtension(target));InfoSet(parts,m);
  SavePair(target,parts,true,m.format==2?ReadList(file,m):null);
 }
 internal static string Backup(string file){return BackupAt(file,DateTime.Now);}
 static string BackupAt(string file,DateTime stamp){
  string folder=BackupPath(file);Directory.CreateDirectory(folder);Plain(folder);
  var meta=Meta(Load(file));
  byte[] list=meta.format==2?ReadList(file,meta):null;
  // The system clock can repeat. Reserve a fresh name before copying the paired list.
  for(;;stamp=stamp.AddTicks(1)){
   string dest=Path.Combine(folder,stamp.ToString("yyyyMMdd-HHmmss-fffffff")+"-"+Path.GetFileName(file));
   if(File.Exists(ListPath(dest)))continue;
   try{File.Copy(file,dest);}
   catch(IOException ex){
    if(ex.HResult==unchecked((int)0x80070050)||ex.HResult==unchecked((int)0x800700B7))continue;
    throw;
   }
   if(list!=null)using(var stream=new FileStream(ListPath(dest),FileMode.CreateNew,FileAccess.Write,FileShare.None))
    stream.Write(list,0,list.Length);
   if(Updater.Digest(file)!=Updater.Digest(dest))throw new IOException(Assets.T("SeasonArchive581"));
   VerifyPair(dest,meta);return dest;
  }
 }
 internal static void Revise(string file,string version,Action merge,byte[] list,bool backedUp=false){
  var parts=Load(file);var meta=Meta(parts);
  if(new Version(version)<=new Version(meta.version))throw new InvalidOperationException(Assets.T("SeasonArchive585"));
  meta.version=version;meta.listSha256=Package.Digest(list);InfoSet(parts,meta);
  CommitChanges(file,parts,merge,backedUp,list);
 }
 internal static void Review(string file,Action merge){
  CommitChanges(file,Load(file),merge);
 }
 static void CommitChanges(string file,Dictionary<string,string> parts,Action merge,bool backedUp=false,byte[] list=null){
  if(batch!=null)throw new InvalidOperationException(Assets.T("SeasonArchive578"));
  if(!backedUp)Backup(file);
  batchFile=file;batch=parts;
  try{if(merge!=null)merge();SavePair(file,parts,false,list);if(committed!=null)committed();}finally{batch=null;batchFile=null;committed=null;}
 }
}
