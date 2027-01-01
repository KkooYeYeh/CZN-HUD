using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Collections.Generic;

// Stable keys are part of the bundled catalog. Never regenerate keys when sorting or correcting a row.
// The saved catalog snapshot retains tombstones: a missing previously published task was deleted locally.
sealed partial class SeasonBook {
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
   throw new InvalidDataException(Assets.T("Catalog017"));
  var seen=new HashSet<string>();
  foreach(var a in rows){
   if(a.Any(v=>v.Length>4096||v.IndexOfAny(new[]{'\r','\n','\t'})>=0))throw new InvalidDataException(Assets.T("Catalog018"));
   TaskBook.Validate(a,seen,Assets.T("Catalog019"));
   if(a[0]!="1"&&a[0]!="0")throw new InvalidDataException(Assets.T("Catalog020"));
  }
 }
 public static void Create(string dir,Dictionary<string,string[]> defaults=null,string code=null,string listVersion=null,string listHash=null,byte[] official=null){
  if(File.Exists(dir))throw new IOException(Assets.T("Catalog021"));
  var doc=new XElement("season",new XAttribute("code",code??Guid.NewGuid().ToString("N")),new XAttribute("version",release));
  if(defaults!=null){
   doc.Add(new XElement("stock",defaults.Select(p=>Row(p.Key,p.Value))));
   doc.Add(new XElement("tasks",defaults.Select(p=>Row(p.Key,p.Value))));
   if(official==null)throw new ArgumentNullException("official");
   Compact(doc,defaults,new HashSet<string>());
  }else doc.Add(new XElement("tasks"));
  SeasonArchive.Create(dir,(string)doc.Attribute("code"),doc.ToString(),listVersion,listHash,official);
 }
 public SeasonBook(string dir,bool recover=true){
  Dir=dir;path=Path.Combine(dir,FileName);
  original=SeasonArchive.Read(path);
  XElement doc;
  using(var sr=new StringReader(original))
  using(var xml=XmlReader.Create(sr,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))
   doc=XElement.Load(xml);
  Code=(string)doc.Attribute("code");if(String.IsNullOrEmpty(Code))throw new InvalidDataException(Assets.T("Catalog022"));
  var meta=SeasonArchive.Describe(dir);
  if(meta.season!=Code)throw new InvalidDataException(Assets.T("Catalog023"));
  if(meta.format==1&&doc.Element("stock")!=null)throw new InvalidDataException(Assets.T("Catalog023"));
  if(meta.format==2){
   if(recover)SeasonArchive.RecoverList(dir,meta);
   Expand(doc,meta);
  }
  ReadReviews(doc);
  version=new Version((string)doc.Attribute("version"));
  var items=doc.Element("tasks").Elements("row").ToList();
  Data=items.Select(e=>e.Value.Split('\t')).ToList();
  Keys=items.Select(e=>(string)e.Attribute("id")).ToList();
  Validate(Data,Keys);
  if(doc.Element("stock")!=null){
   stock=doc.Element("stock").Elements("row").ToDictionary(e=>(string)e.Attribute("id"),e=>e.Value.Split('\t'));
   for(int i=0;i<Keys.Count;i++){
    string[] source;
    if(stock.TryGetValue(Keys[i],out source)&&Data[i][4]==source[4])Data[i]=TaskBook.ForDisplay(Data[i]);
   }
  }
 }
 public void CheckDisk(){
  SeasonArchive.VerifyPair(Dir,SeasonArchive.Describe(Dir));
  if(SeasonArchive.Read(path)!=original)throw new InvalidDataException(Assets.T("Catalog024"));
 }
 public void Commit(List<string[]> rows,List<string> keys=null){
  keys=keys??Keys;
  var state=reviews.Copy();
  foreach(var pair in reviews.History){
   int i=keys.IndexOf(pair.Key),previous=Keys.IndexOf(pair.Key);
   if(i<0||previous<0){state.History.Remove(pair.Key);continue;}
   if(!rows[i].Skip(1).SequenceEqual(Data[previous].Skip(1)))
    state.History[pair.Key]=new Record{User=rows[i].ToArray(),Decision=Resolution.User,Date=DateTime.Now.ToString("yyyy-MM-dd HH:mm")};
  }
  Save(rows,keys,stock,version,state);
 }
 void Save(List<string[]> rows,List<string> keys,Dictionary<string,string[]> baseline,Version revision,Reviews decisions=null,HashSet<string> removed=null){
  Validate(rows,keys);
  var doc=new XElement("season",new XAttribute("code",Code),new XAttribute("version",revision));
  var state=decisions??reviews;
  state.Save(doc,keys);
  if(baseline!=null)doc.Add(new XElement("stock",baseline.Select(p=>Row(p.Key,p.Value))));
  doc.Add(new XElement("tasks",rows.Select((a,i)=>{
   // Changing completion alone must not rewrite an official condition.
   string[] source;
   if(baseline!=null&&baseline.TryGetValue(keys[i],out source)&&a[4]!=source[4]&&a[4]==TaskBook.ForDisplay(source)[4]){
    a=a.ToArray();a[4]=source[4];
   }
   return Row(keys[i],a);
  })));
  var archiveIds=removed??retired;
  if(baseline!=null)Compact(doc,baseline,archiveIds);
  string value=doc.ToString();
  CheckDisk();
  SeasonArchive.Write(path,value);
  SeasonArchive.OnSaved(()=>{Data=rows;Keys=keys;stock=baseline;reviews=state;retired=archiveIds;version=revision;original=value;});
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
 public Action Plan(Dictionary<string,string[]> incoming,List<string> notes,Action<List<Candidate>> ask=null,bool manual=false){
  if(stock==null)throw new InvalidDataException(Assets.T("Catalog025"));
  if(!manual&&incoming.Count==stock.Count-retired.Count&&
     incoming.All(p=>stock.ContainsKey(p.Key)&&!retired.Contains(p.Key)&&stock[p.Key].SequenceEqual(p.Value)))return null;
  var rows=Data.Select(r=>r.ToArray()).ToList();var keys=Keys.ToList();
  var snapshot=new Dictionary<string,string[]>(stock);
  var state=reviews.Copy();
  var locals=Keys.Select((key,i)=>new{key,i}).Where(x=>!stock.ContainsKey(x.key)).ToDictionary(x=>x.key,x=>Data[x.i]);
  var added=new HashSet<string>();
  var candidates=new List<Candidate>();
  string season=Storage.Display(Path.GetFileNameWithoutExtension(Dir));
  var used=new HashSet<string>(rows.Select(Goal.Id));
  foreach(var p in incoming){
   string[] prior;var latest=TaskBook.ForDisplay(p.Value);
   if(!stock.TryGetValue(p.Key,out prior)){
    if(keys.Contains(p.Key))throw new InvalidDataException(Assets.T("Catalog026"));
    added.Add(p.Key);
   }else{
    int i=keys.IndexOf(p.Key);
    if(i<0){
     // Keep the updated baseline even for a local deletion.
     snapshot[p.Key]=p.Value.ToArray();continue;
    }
    prior=TaskBook.ForDisplay(prior);
    var local=rows[i];Record record;
    bool known=state.History.TryGetValue(p.Key,out record);
    if(manual&&!known)continue;
    if(!manual&&prior.SequenceEqual(latest))continue;
    var user=known?record.User.ToArray():local.ToArray();
    bool conflict=false;
    for(int j=1;j<user.Length;j++){
     if(user[j]==prior[j])user[j]=latest[j];
     else if(latest[j]!=prior[j]&&user[j]!=latest[j])conflict=true;
    }
    try{TaskBook.Validate(user,new HashSet<string>(),"");}
    catch(InvalidDataException){user=known?record.User.ToArray():local.ToArray();conflict=true;}
    if(manual||conflict&&(!known||record.Decision==Resolution.User)){
     candidates.Add(new Candidate{Season=season,Id=p.Key,Official=latest,Options=new[]{new KeyValuePair<string,string[]>(p.Key,user)},
      Decision=manual?record.Decision:Resolution.Later,Date=manual?record.Date:null});
    }else{
     var merged=known&&record.Decision!=Resolution.User?latest.ToArray():user.ToArray();
     merged[0]=local[0];
     string oldKey=Goal.Id(local),newKey=Goal.Id(merged);
     if(oldKey!=newKey&&used.Contains(newKey))Array.Copy(local,1,merged,1,3);
     if(known)state.History[p.Key]=new Record{User=user,Decision=record.Decision,Date=record.Date};
     used.Remove(oldKey);used.Add(Goal.Id(merged));rows[i]=merged;
    }
   }
   snapshot[p.Key]=p.Value.ToArray();
  }
  foreach(string id in added.Concat(state.Pending).Concat(manual?state.Separate.Keys:Enumerable.Empty<string>()).Distinct().ToArray()){
   if(!snapshot.ContainsKey(id)||(!added.Contains(id)&&!state.Pending.Contains(id)&&!keys.Contains(id)))continue;
   if(state.History.ContainsKey(id))continue;
   var task=TaskBook.ForDisplay(snapshot[id]);
   var matches=locals.Where(x=>Similar(x.Value,task)||manual&&state.Kept(id,x.Key))
    .Where(x=>manual||!state.Kept(id,x.Key)).OrderByDescending(x=>Goal.Id(x.Value)==Goal.Id(task)).ToArray();
   if(matches.Length>0)candidates.Add(new Candidate{Season=season,Id=id,Official=task,Options=matches});
   else if(!keys.Contains(id)&&used.Add(Goal.Id(task))){
    state.Pending.Remove(id);rows.Add(task.ToArray());keys.Add(id);notes.Add(Assets.T("Catalog027")+task[3]);
   }else if(!keys.Contains(id)){
    state.Pending.Add(id);notes.Add(Assets.T("Catalog028")+task[3]+Assets.T("Catalog029"));
   }
  }
  candidates=candidates.OrderBy(c=>c.Decision!=Resolution.Later).ToList();
  if(candidates.Count>0&&ask!=null)ask(candidates);
  var mapping=new Dictionary<string,string>();
  var before=Keys.Select((k,i)=>new{k,i}).ToDictionary(x=>x.k,x=>Data[x.i]);
  foreach(var c in candidates.OrderByDescending(x=>x.Touched)){
   if(manual&&!c.Touched)continue;
   int index=keys.IndexOf(c.Id);
   var option=c.Options[c.Selected];
   string local=option.Key;
   if(!c.Touched&&(c.Options.Length>1||mapping.ContainsKey(local))){
    if(index<0)state.Pending.Add(c.Id);
    continue;
   }
   int slot=keys.IndexOf(local);
   if(slot<0||mapping.ContainsKey(local))throw new InvalidOperationException(Assets.T("Catalog030"));
   var official=(c.Decision==Resolution.User?option.Value:c.Official).ToArray();
   official[0]=rows[slot][0]=="1"||index>=0&&rows[index][0]=="1"?"1":"0";
   state.Pending.Remove(c.Id);
   state.History[c.Id]=new Record{User=option.Value.ToArray(),Decision=c.Decision,Date=c.Date};
   if(local==c.Id)rows[index]=official;
   else{
    if(index<0){keys[slot]=c.Id;rows[slot]=official;}
    else{rows[index]=official;rows.RemoveAt(slot);keys.RemoveAt(slot);}
    mapping.Add(local,c.Id);
   }
   // The recognition engine identifies a task by chaos, room and title.
   foreach(var opt in c.Options){
    int other=keys.IndexOf(opt.Key);
    if(opt.Key==c.Id||other<0||Goal.Id(rows[other])!=Goal.Id(official))continue;
    int suffix=1;string stem=rows[other][3];
    do{
     rows[other][3]=stem+Assets.T("Catalog031")+(suffix==1?"":" "+suffix)+")";suffix++;
    }while(rows.Where((r,i)=>i!=other).Any(r=>Goal.Id(r)==Goal.Id(rows[other]))||snapshot.Values.Any(r=>Goal.Id(r)==Goal.Id(rows[other])));
   }
  }
  if(manual&&!candidates.Any(c=>c.Touched)&&keys.SequenceEqual(Keys))return null;
  var current=keys.Select((k,i)=>new{k,i}).ToDictionary(x=>x.k,x=>rows[x.i]);
  var renamed=new Dictionary<string,string[]>(current);
  foreach(var pair in mapping)renamed.Add(pair.Key,current[pair.Value]);
  Link(rows.Where((r,i)=>before.ContainsKey(keys[i])).ToList(),before,renamed);
  Link(rows,incoming,current);
  foreach(var parent in rows.Where(Bundle.Has)){
   var names=Bundle.Names(parent);
   var unique=new HashSet<string>();
   var fixedNames=names.Where(n=>Bundle.Locked(n)||unique.Add(n)).ToArray();
   if(names.Length!=fixedNames.Length)parent[7]=String.Join(" | ",fixedNames);
  }
  Validate(rows,keys);
  foreach(var key in before.Keys.Where(renamed.ContainsKey)){
   if(!before[key].SequenceEqual(renamed[key]))notes.Add(Assets.T("Catalog032")+before[key][3]);
  }
  if(notes.Count==0)notes.Add(Assets.T("Catalog033"));
  return ()=>{
   CheckDisk();
   if(mapping.Count>0||before.Any(p=>renamed.ContainsKey(p.Key)&&Goal.Id(renamed[p.Key])!=Goal.Id(p.Value)))
    new ChoiceLog(Dir,this).Remap(mapping,current);
   Save(rows,keys,snapshot,release,state,manual?null:new HashSet<string>(snapshot.Keys.Except(incoming.Keys)));
  };
 }
}
