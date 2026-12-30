using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Collections.Generic;

// Stable keys are part of the bundled catalog. Never regenerate keys when sorting or correcting a row.
// The saved catalog snapshot retains tombstones: a missing previously published task was deleted locally.
sealed class SeasonBook {
 public const string FileName=Storage.Catalog;
 public readonly string Dir;
 readonly string path;
 string original;
 public List<string[]> Data;
 public List<string> Keys;
 Dictionary<string,string[]> stock;
 public readonly string Code;
 Version version;
 static readonly Version release=typeof(SeasonBook).Assembly.GetName().Version;
 static XElement Row(string id,string[] data){
  return new XElement("row",new XAttribute("id",id),String.Join("\t",data));
 }
 public static void Validate(List<string[]> rows,List<string> keys){
  if(rows.Count>5000||keys.Any(k=>!System.Text.RegularExpressions.Regex.IsMatch(k??"",@"^[A-Za-z0-9_-]{1,80}$"))||rows.Count!=keys.Count||keys.Any(String.IsNullOrWhiteSpace)||keys.Distinct().Count()!=keys.Count)
   throw new InvalidDataException("과제 고유 번호가 없거나 중복됩니다.");
  var seen=new HashSet<string>();
  foreach(var a in rows){
   if(a.Any(v=>v.Length>4096||v.IndexOfAny(new[]{'\r','\n','\t'})>=0))throw new InvalidDataException("과제 문구를 확인하세요.");
   TaskBook.Validate(a,seen,"과제 목록  ");
   if(a[0]!="1"&&a[0]!="0")throw new InvalidDataException("완료 상태를 확인하세요.");
  }
 }
 public static Dictionary<string,string[]> Defaults(string text){
  var lines=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
  if(lines.Length<2||lines[0]!="고유 번호\t"+TaskBook.TsvHeader)throw new InvalidDataException("기본 과제 목록 머리글 오류");
  var result=new Dictionary<string,string[]>();
  foreach(var line in lines.Skip(1)){
   var parts=line.Split('\t');
   if(!parts[0].StartsWith("S06-")||parts[1]!="0")throw new InvalidDataException("기본 과제 번호 또는 완료 상태 오류");
   result.Add(parts[0],parts.Skip(1).ToArray());
  }
  Validate(result.Values.ToList(),result.Keys.ToList());
  return result;
 }
 public static void Create(string dir,Dictionary<string,string[]> defaults=null,string code=null){
  var file=Path.Combine(dir,FileName);
  if(File.Exists(file))throw new IOException("이미 과제 목록이 있습니다.");
  var doc=new XElement("season",new XAttribute("code",code??Guid.NewGuid().ToString("N")),new XAttribute("version",release));
  if(defaults!=null){
   doc.Add(new XElement("stock",defaults.Select(p=>Row(p.Key,p.Value))));
   doc.Add(new XElement("tasks",defaults.Select(p=>Row(p.Key,p.Value))));
  }else doc.Add(new XElement("tasks"));
  Guide.Write(file,doc.ToString());
 }
 public SeasonBook(string dir){
  Dir=dir;path=Path.Combine(dir,FileName);
  original=File.ReadAllText(path);
  XElement doc;
  using(var sr=new StringReader(original))
  using(var xml=XmlReader.Create(sr,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))
   doc=XElement.Load(xml);
  Code=(string)doc.Attribute("code");if(String.IsNullOrEmpty(Code))throw new InvalidDataException("시즌 번호가 없습니다.");
  version=new Version((string)doc.Attribute("version"));
  var items=doc.Element("tasks").Elements("row").ToList();
  Data=items.Select(e=>e.Value.Split('\t')).ToList();
  Keys=items.Select(e=>(string)e.Attribute("id")).ToList();
  Validate(Data,Keys);
  if(doc.Element("stock")!=null)
   stock=doc.Element("stock").Elements("row").ToDictionary(e=>(string)e.Attribute("id"),e=>e.Value.Split('\t'));
 }
 public void CheckDisk(){
  if(File.ReadAllText(path)!=original)throw new InvalidDataException("목록이 바뀌었습니다. 프로그램을 다시 열어 주세요.");
 }
 public void Commit(List<string[]> rows,List<string> keys=null){
  Save(rows,keys??Keys,stock,version);
 }
 void Save(List<string[]> rows,List<string> keys,Dictionary<string,string[]> baseline,Version revision){
  Validate(rows,keys);
  var doc=new XElement("season",new XAttribute("code",Code),new XAttribute("version",revision));
  if(baseline!=null)doc.Add(new XElement("stock",baseline.Select(p=>Row(p.Key,p.Value))));
  doc.Add(new XElement("tasks",rows.Select((a,i)=>Row(keys[i],a))));
  string value=doc.ToString();
  CheckDisk();
  Guide.Write(path,value);
  Data=rows;Keys=keys;stock=baseline;version=revision;original=value;
 }
 // Remap only unambiguous bundle references. Preserve hand-edited group membership.
 static void Link(List<string[]> rows,Dictionary<string,string[]> before,Dictionary<string,string[]> after){
  var changes=before.Where(p=>after.ContainsKey(p.Key)&&after[p.Key][3]!=p.Value[3]).ToList();
  if(changes.Count==0)return;
  foreach(var parent in rows.Where(Bundle.Has)){
   var names=Bundle.Names(parent);bool changed=false;
   for(int j=0;j<names.Length;j++){
    var matches=changes.Where(p=>p.Value[3]==names[j]&&(parent[1]==""||p.Value[1]==""||p.Value[1]==parent[1])).Take(2).ToList();
    if(matches.Count!=1)continue;
    names[j]=after[matches[0].Key][3];changed=true;
   }
   if(changed)parent[7]=String.Join(" | ",names);
  }
 }
 public void CommitGrid(List<string[]> rows,List<string> keys){
  Link(rows,Keys.Select((s,i)=>new {s,i}).ToDictionary(p=>p.s,p=>Data[p.i]),
   keys.Select((s,i)=>new {s,i}).ToDictionary(p=>p.s,p=>rows[p.i]));
  Commit(rows,keys);
 }
 public Action Plan(Dictionary<string,string[]> incoming,List<string> notes){
  if(stock==null)throw new InvalidDataException("기본 과제 정보가 없는 시즌입니다.");
  if(incoming.All(p=>stock.ContainsKey(p.Key)&&stock[p.Key].SequenceEqual(p.Value)))return null;
  var rows=Data.Select(r=>r.ToArray()).ToList();var keys=Keys.ToList();
  var snapshot=new Dictionary<string,string[]>(stock);
  var used=new HashSet<string>(rows.Select(Goal.Id));
  foreach(var p in incoming){
   string[] prior;var latest=p.Value;
   if(!stock.TryGetValue(p.Key,out prior)){
    if(!keys.Contains(p.Key)&&used.Add(Goal.Id(latest))){rows.Add(latest.ToArray());keys.Add(p.Key);notes.Add("추가   "+latest[3]);}
    else notes.Add("유지   "+latest[3]+"  ·  이미 있는 과제");
   }else{
    int i=keys.IndexOf(p.Key);
    if(i>=0){
     var local=rows[i];var merged=local.ToArray();
     // Completion (index 0) is owned exclusively by the user.
     for(int j=1;j<merged.Length;j++)if(local[j]==prior[j])merged[j]=latest[j];
     string oldKey=Goal.Id(local),newKey=Goal.Id(merged);
     if(oldKey!=newKey&&used.Contains(newKey))Array.Copy(local,1,merged,1,3);
     try{TaskBook.Validate(merged,new HashSet<string>(),"");}
     catch(InvalidDataException){merged=local;}
     for(int j=1;j<merged.Length;j++)if(latest[j]!=prior[j]&&merged[j]!=latest[j])notes.Add("직접 수정 유지   "+local[3]+"  ·  "+TaskBook.Header[j]);
     used.Remove(oldKey);used.Add(Goal.Id(merged));rows[i]=merged;
    }
   }
   snapshot[p.Key]=latest.ToArray();
  }
  var current=keys.Select((s,i)=>new {s,i}).ToDictionary(p=>p.s,p=>rows[p.i]);
  Link(rows,stock,current);
  Link(rows,incoming,current);
  Validate(rows,keys);
  for(int i=0;i<Data.Count;i++){
   var diff=new List<string>();
   for(int j=1;j<8;j++)if(Data[i][j]!=rows[i][j])diff.Add(TaskBook.Header[j]+"  "+Data[i][j]+" → "+rows[i][j]);
   if(diff.Count>0)notes.Add("수정   "+Data[i][3]+"\r\n     "+String.Join("\r\n     ",diff));
  }
  if(notes.Count==0)notes.Add("직접 삭제하거나 변경한 항목을 유지하고 배포 기준만 갱신합니다.");
  return ()=>Save(rows,keys,snapshot,release);
 }
}
