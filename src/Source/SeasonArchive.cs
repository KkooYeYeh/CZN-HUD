using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using System.Web.Script.Serialization;

// Only the named entries below are accepted. Never extract user-provided paths.
static class SeasonArchive {
 internal sealed class Metadata {
  public int format=1;
  public string season,name,version;
 }
 static readonly string[] Parts={"Catalog.xml","Choices.xml","Options.txt","Tiles.txt","Chaos.txt"};
 const string Info="Metadata.json";
 const int Limit=64000000;
 static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
 static readonly Dictionary<string,string> Seen=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static string Digest(byte[] bytes){
  using(var hash=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(bytes));
 }
 static string Text(byte[] bytes){return Utf8.GetString(bytes).TrimStart('\uFEFF');}
 static void Plain(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("연결된 경로는 사용할 수 없습니다. "+path);
 }
 static Dictionary<string,string> Decode(byte[] bytes){
  var parts=new Dictionary<string,string>();long total=0;
  using(var z=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read)){
   foreach(var e in z.Entries){
    if((e.FullName!=Info&&!Parts.Contains(e.FullName))||e.Length<0||e.Length>Limit||(total+=e.Length)>Limit)
     throw new InvalidDataException("시즌 파일의 구성이나 크기를 확인하세요.");
    var data=new byte[(int)e.Length];
    using(var stream=e.Open()){
     int offset=0,n;while(offset<data.Length&&(n=stream.Read(data,offset,data.Length-offset))>0)offset+=n;
     if(offset!=data.Length||stream.ReadByte()!=-1)throw new InvalidDataException("시즌 파일이 손상되었습니다.");
    }
    parts.Add(e.FullName,Text(data));
   }
  }
  Metadata m=Meta(parts);Version v;
  if(m==null||m.format!=1||String.IsNullOrWhiteSpace(m.name)||String.IsNullOrWhiteSpace(m.season)||!Version.TryParse(m.version,out v)||
    !parts.ContainsKey("Catalog.xml")||!parts.ContainsKey("Choices.xml"))throw new InvalidDataException("지원하지 않는 시즌 파일입니다.");
  return parts;
 }
 static Metadata Meta(Dictionary<string,string> parts){return new JavaScriptSerializer().Deserialize<Metadata>(parts[Info]);}
 static void InfoSet(Dictionary<string,string> parts,Metadata m){parts[Info]=new JavaScriptSerializer().Serialize(m);}
 static Dictionary<string,string> Load(string file){
  Plain(file);
  if(new FileInfo(file).Length>Limit)throw new InvalidDataException("시즌 파일 용량을 확인하세요.");
  var bytes=File.ReadAllBytes(file);var parts=Decode(bytes);
  string digest=Digest(bytes),old;
  if(Seen.TryGetValue(file,out old)&&old!=digest)throw new IOException("외부에서 시즌 파일을 변경했습니다. 다시 실행해 주세요.");
  Seen[file]=digest;return parts;
 }
 internal static Metadata Inspect(string path){
  Plain(path);if(new FileInfo(path).Length>Limit)throw new InvalidDataException("시즌 파일 용량을 확인하세요.");
  return Meta(Decode(File.ReadAllBytes(path)));
 }
 internal static Metadata Describe(string file){return Meta(Load(file));}
 static void Save(string file,Dictionary<string,string> parts,bool create){
  Plain(Path.GetDirectoryName(file));
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    using(var z=new ZipArchive(output,ZipArchiveMode.Create,true)){
     foreach(var p in parts)using(var stream=z.CreateEntry(p.Key,CompressionLevel.Fastest).Open()){
      var b=Utf8.GetBytes(p.Value);stream.Write(b,0,b.Length);
     }
    }
    output.Flush(true);
   }
   var bytes=File.ReadAllBytes(tmp);
   var verify=Decode(bytes);
   if(parts.Any(p=>verify[p.Key]!=p.Value))throw new InvalidDataException("기록 확인 실패");
   if(create)File.Move(tmp,file);
   else{
    string old;
    if(!Seen.TryGetValue(file,out old)||Digest(File.ReadAllBytes(file))!=old)throw new IOException("시즌 파일이 바뀌었습니다. 다시 실행해 주세요.");
    File.Replace(tmp,file,null);
   }
   Seen[file]=Digest(bytes);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static string Read(string path){
  if(!Path.GetDirectoryName(path).EndsWith(".czn",StringComparison.OrdinalIgnoreCase))return File.Exists(path)?File.ReadAllText(path):null;
  string value;return Load(Path.GetDirectoryName(path)).TryGetValue(Path.GetFileName(path),out value)?value:null;
 }
 internal static string[] Lines(string path){
  string s=Read(path);return s==null?new string[0]:s.Replace("\r","").Split('\n');
 }
 [ThreadStatic] static Action committed;
 internal static void OnSaved(Action finish){if(batch==null)finish();else committed+=finish;}
 [ThreadStatic] static string batchFile;
 [ThreadStatic] static Dictionary<string,string> batch;
 // Catalog and choice records are replaced in a single commit.
 internal static void Write(string path,string value,Action together=null){
  var file=Path.GetDirectoryName(path);var key=Path.GetFileName(path);
  if(!file.EndsWith(".czn",StringComparison.OrdinalIgnoreCase)){
   if(together!=null)together();Guide.Write(path,value);return;
  }
  if(batch!=null){
   if(batchFile!=file||together!=null)throw new InvalidOperationException("시즌 저장 중복");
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
 internal static void Create(string file,string code,string catalog,string version=null,string legacy=null){
  var parts=new Dictionary<string,string>{{"Catalog.xml",catalog},{"Choices.xml","<choices />"},{"Options.txt",""},{"Tiles.txt","9,8,7"}};
  if(legacy!=null)foreach(var key in Parts){
   string src=Path.Combine(legacy,key);
   if(File.Exists(src)){Plain(src);parts[key]=File.ReadAllText(src,Utf8);}
  }
  InfoSet(parts,new Metadata{season=code,name=Storage.Display(Path.GetFileNameWithoutExtension(file)),version=version??(code=="S06"?"1.0.0":"0.0.0")});
  Save(file,parts,true);
 }
 internal static void Rename(string file,string target){
  var parts=Load(file);var m=Meta(parts);m.name=Storage.Display(Path.GetFileNameWithoutExtension(target));InfoSet(parts,m);
  Save(target,parts,true);
 }
 internal static string Backup(string file){
  string folder=Path.Combine(Path.GetDirectoryName(file),"Backup");Directory.CreateDirectory(folder);Plain(folder);
  string dest=Path.Combine(folder,DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff")+"-"+Path.GetFileName(file));
  Load(file);File.Copy(file,dest);return dest;
 }
 internal static bool ImportFolder(string dir,string target){
   Plain(dir);
   foreach(string part in Parts.Concat(new[]{"ExcelSync.xml","Achievements.xlsx"})){
    string file=Path.Combine(dir,part);if(File.Exists(file))Plain(file);
   }
   string cat=Path.Combine(dir,"Catalog.xml");
   if(File.Exists(Path.Combine(dir,"ExcelSync.pending")))throw new IOException("이전 버전의 미반영 기록을 확인하세요. "+dir);

   var book=new SeasonBook(dir);
   string snapshot=Path.Combine(dir,"ExcelSync.xml"),workbook=Path.Combine(dir,"Achievements.xlsx");
   if(File.Exists(workbook)&&(!File.Exists(snapshot)||File.GetLastWriteTimeUtc(workbook)>File.GetLastWriteTimeUtc(snapshot).AddSeconds(2)))
    throw new IOException("기존 목록과 비교하지 않은 변경 사항이 있습니다. 기존 버전에서 반영한 뒤 다시 실행하세요.");
   var log=new ChoiceLog(dir,book);if(log.Error!="")throw new InvalidDataException(log.Error);
   if(!File.Exists(target))Create(target,book.Code,File.ReadAllText(cat),"0.0.0",dir);
   var converted=new SeasonBook(target);
   if(converted.Code!=book.Code||Parts.Any(k=>File.Exists(Path.Combine(dir,k))&&File.ReadAllText(Path.Combine(dir,k))!=Read(Path.Combine(target,k))))
    return false;
   if(new ChoiceLog(target,converted).Error!="")throw new InvalidDataException("변환된 선택지 기록 오류");
   TileProfile.Open(target);
   return true;
 }
 internal static void Revise(string file,string version,Action merge){
  var parts=Load(file);var meta=Meta(parts);
  if(new Version(version)<=new Version(meta.version))throw new InvalidOperationException("이미 적용된 목록입니다.");
  meta.version=version;InfoSet(parts,meta);
  CommitChanges(file,parts,merge);
 }
 internal static void Review(string file,Action merge){
  CommitChanges(file,Load(file),merge);
 }
 static void CommitChanges(string file,Dictionary<string,string> parts,Action merge){
  if(batch!=null)throw new InvalidOperationException("시즌 저장 중복");
  Backup(file);
  batchFile=file;batch=parts;
  try{if(merge!=null)merge();Save(file,parts,false);if(committed!=null)committed();}finally{batch=null;batchFile=null;committed=null;}
 }
}
