using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using System.Web.Script.Serialization;

// Only immutable reads on the scan thread. Do not prime SeasonArchive.Seen or create an unused season.
static partial class SeasonArchive {
 internal static Dictionary<string,string> ImportSnapshot(string file,out string hash,out Metadata meta){
  Plain(file);
  if(new FileInfo(file).Length>Limit)throw new InvalidDataException(Assets.T("SeasonArchive574"));
  var bytes=File.ReadAllBytes(file);
  hash=Package.Digest(bytes);
  var parts=Decode(bytes);meta=Meta(parts);return parts;
 }
}

static partial class LegacyImport {
 internal sealed class Ledger {
  public string stamp="",pair="",catalog="",choices="",target="",date="",result="";
  public string[] done=new string[0],attempts=new string[0];
 }
 internal sealed class Source {
  internal string Folder,Catalog,Choices,Stamp,Code;
  internal bool Backup;
  internal XElement Tasks,Log;
  internal string CatalogHash="",ChoicesHash="";
 }
 internal sealed class Plan {
  internal Source Input;
  internal string Code,Name,File,ListHash,TargetHash,Prior;
  internal string Setting{get{return "DataLink."+Code;}}
  internal Dictionary<string,string[]> Rows;
  internal HashSet<string> Stock,Done,Attempts;
  internal XElement Log;
  internal int Added,Count,Visits,Skipped;
  internal bool HasChanges{get{return Added>0||Count>0||Visits>0;}}
  public override string ToString(){return Name;}
 }
 internal sealed class Scan {
  internal readonly List<Plan> Items=new List<Plan>();
  internal readonly List<string> Warnings=new List<string>();
 }
 static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
 static string Hash(string value){return Package.Digest(Encoding.UTF8.GetBytes(value));}
 static bool Plain(string path){
  try{return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;}
  catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}
 }
 static string Stamp(string path){
  if(!Plain(path))return "-";
  var f=new FileInfo(path);
  return f.Length+"/"+f.LastWriteTimeUtc.Ticks;
 }
 static IEnumerable<Source> Library(string root,bool korean,bool backup){
  if(!Plain(root))yield break;
  string dir=Path.Combine(root,korean?"도전과제":"Seasons");
  if(!Plain(dir))yield break;
  foreach(var folder in Directory.EnumerateDirectories(dir).OrderBy(s=>s,Paths)){
   if(Path.GetFileName(folder).StartsWith(".")||!Plain(folder))continue;
   var s=new Source{Folder=folder,Backup=backup,Catalog=Path.Combine(folder,korean?"목록.xml":"Catalog.xml"),
                    Choices=Path.Combine(folder,korean?"선택지기록.xml":"Choices.xml")};
   string a=Stamp(s.Catalog),b=Stamp(s.Choices);
   if(a=="-"&&b=="-")continue;
   s.Stamp=Hash(folder)+"|"+a+"|"+b;
   yield return s;
  }
 }
 static IEnumerable<Source> Sources(){
  string root=Updater.Root;
  if(!Plain(root))yield break;
  foreach(var s in Library(Path.Combine(root,"Data"),false,false))yield return s;
  foreach(var s in Library(Path.Combine(root,"통합판 데이터"),true,false))yield return s;
  string backup=Path.Combine(root,"backup");
  if(!Plain(backup))yield break;
  foreach(var dir in Directory.EnumerateDirectories(backup,"통합판 데이터*")
     .Where(d=>Regex.IsMatch(Path.GetFileName(d),@"^통합판 데이터(?: \((?:[2-9]|[1-9][0-9]+)\))?$"))
     .OrderByDescending(d=>Path.GetFileName(d).Length).ThenByDescending(d=>d,Paths))
   foreach(var s in Library(dir,true,true))yield return s;
 }
 static XElement Read(string file,string kind,out string hash){
  hash="";
  if(!Plain(file))return null;
  using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(stream.Length>32000000)throw Invalid();
   hash=Updater.Hash(stream);stream.Position=0;
   using(var reader=XmlReader.Create(stream,new XmlReaderSettings{XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=32000000})){
    XElement x=XElement.Load(reader);
    if(x.Name!=kind)throw Invalid();
    return x;
   }
  }
 }
 static InvalidDataException Invalid(){return new InvalidDataException(Assets.T("LinkInvalid"));}
 static void Parse(Source s){
  var catalog=Read(s.Catalog,"season",out s.CatalogHash);
  if(catalog!=null){
   s.Code=(string)catalog.Attribute("code");
   s.Tasks=catalog.Element("tasks");
   if(String.IsNullOrWhiteSpace(s.Code)||s.Tasks==null||s.Tasks.Elements().Count()>5000)throw Invalid();
  }
  s.Log=Read(s.Choices,"choices",out s.ChoicesHash);
  if(catalog==null&&s.Log==null)throw new FileNotFoundException();
 }
 static Plan Target(string file){
  var p=new Plan{File=file,Name=Storage.Display(Path.GetFileNameWithoutExtension(file)),Log=new XElement("choices")};
  p.Rows=new Dictionary<string,string[]>();
  string list=SeasonArchive.ListPath(file);
  if(File.Exists(file)&&!Plain(file)||File.Exists(list)&&!Plain(list))throw Invalid();
  if(Plain(list)){
   var bytes=Package.ReadBytes(list);
   var pack=Package.Open(bytes);p.ListHash=Package.Digest(bytes);p.Code=pack.Code;
   p.Rows=pack.Items;
  }
  p.Stock=new HashSet<string>(p.Rows.Keys);
  if(Plain(file)){
   SeasonArchive.Metadata meta;
   var parts=SeasonArchive.ImportSnapshot(file,out p.TargetHash,out meta);
   var doc=XElement.Parse(parts[Storage.Catalog]);
   if(meta.season!=(string)doc.Attribute("code")||meta.listSha256!=p.ListHash||
      (meta.format==2&&(meta.season!=p.Code||p.ListHash==null)))throw Invalid();
   p.Code=meta.season;
   var rows=new Dictionary<string,string[]>();
   foreach(var r in doc.Element("tasks").Elements("row")){
    string key=(string)r.Attribute("id");string[] a;
    if(r.Value.Length==0){
     if(!p.Rows.TryGetValue(key,out a)){
      var archived=doc.Elements("retired").Elements("row").Single(x=>(string)x.Attribute("id")==key);
      a=archived.Value.Split('\t');
     }
     a[0]=(string)r.Attribute("done")??"0";
    }else a=r.Value.Split('\t');
    rows.Add(key,a);
   }
   p.Rows=rows;p.Log=XElement.Parse(parts[ChoiceLog.FileName]);
  }
  if(p.Code==null||p.Log.Name!="choices"||p.Rows.Values.Any(r=>r.Length<5))throw Invalid();
  p.Name=(p.Name+" "+String.Join(", ",p.Rows.Values.Select(a=>a[1]).Where(x=>x!="").Distinct())).Trim();
  return p;
 }
 static string Resolve(Plan p,string key,string[] row){
  if(key!=""&&p.Rows.ContainsKey(key))return key;
  // Removed official IDs must never be redirected to a user-created lookalike.
  if(p.Stock.Contains(key)||key.StartsWith(p.Code+"-",StringComparison.Ordinal))return null;
  var hits=p.Rows.Where(k=>k.Value.Skip(1).Take(4).SequenceEqual(row.Skip(1).Take(4))).Take(2).ToList();
  return hits.Count==1?hits[0].Key:null;
 }
 static Dictionary<string,string> MergeDone(Plan p){
  var map=new Dictionary<string,string>();
  if(p.Input.Tasks==null)return map;
  foreach(var row in p.Input.Tasks.Elements("row")){
   var a=row.Value.Split('\t');string id=(string)row.Attribute("id")??"";
   if(a.Length<5||row.HasElements||(a[0]!="0"&&a[0]!="1")){p.Skipped++;continue;}
   string key=Resolve(p,id,a);
   if(id!=""){
    if(map.ContainsKey(id))throw Invalid();
    map.Add(id,key);
   }
   if(a[0]!="1")continue;
   if(key==null){p.Skipped++;continue;}
   if(p.Done.Add(key)&&p.Rows[key][0]!="1"){p.Rows[key][0]="1";p.Added++;}
  }
  return map;
 }
 static string GoalKey(Plan p,XElement ev,XElement row,Dictionary<string,string> map){
  string key=(string)row.Attribute("taskId")??"",resolved;
  if(map.TryGetValue(key,out resolved))return resolved;
  if(key!="")return p.Rows.ContainsKey(key)?key:null;
  var found=p.Rows.Where(k=>k.Value[1]==(string)ev.Attribute("chaos")&&k.Value[2]==(string)ev.Attribute("room")&&
           k.Value[3]==(string)row.Attribute("goal")).Take(2).ToList();
  return found.Count==1?found[0].Key:null;
 }
 static bool ValidEvent(XElement e){
  var s=ChoiceScene.Parse(e);
  int visits;
  return s.Names.Length>=2&&s.Names.Length<=3&&s.Names.All(x=>!String.IsNullOrWhiteSpace(x))&&
   s.Effects.All(x=>x!=null)&&s.Story!=null&&s.Names.Select(Recognizer.Key).Distinct().Count()==s.Names.Length&&
   Int32.TryParse((string)e.Attribute("visits")??"0",out visits)&&visits>=0;
 }
 static string Token(XElement row){
  return Hash(String.Join("\t",new[]{"time","key","taskId","dice","result"}.Select(k=>(string)row.Attribute(k)??(k=="taskId"?(string)row.Attribute("goal"):""))));
 }
 static void MergeChoices(Plan p,Dictionary<string,string> map){
  if(p.Input.Log==null)return;
  var events=p.Log.Elements("event").ToList();
  var byId=events.ToDictionary(x=>(string)x.Attribute("id"));
  var byKey=events.ToLookup(x=>ChoiceScene.Parse(x).Key);
  var sourceIds=new HashSet<string>();
  var seenBatches=new HashSet<string>();
  foreach(var e in p.Input.Log.Elements("event")){
   if(!ValidEvent(e)){p.Skipped++;continue;}
   var scene=ChoiceScene.Parse(e);
   string id=scene.Id!=""?scene.Id:Hash(scene.Key).Substring(0,32);
   if(!sourceIds.Add(id))throw Invalid();
   XElement dest;
   if(!byId.TryGetValue(id,out dest)){
    var matches=byKey[scene.Key].Take(2).ToList();
    if(matches.Count>1){p.Skipped++;continue;}
    dest=matches.FirstOrDefault();
   }
   bool fresh=dest==null;
   if(fresh){
    dest=new XElement("event",e.Attributes(),e.Elements("option"));
    dest.SetAttributeValue("id",id);
   }
   var d=ChoiceScene.Parse(dest);
   if(d.Names.Length!=scene.Names.Length||d.Chaos!=scene.Chaos||d.Room!=scene.Room){p.Skipped++;continue;}
   var keys=d.Names.Select(Recognizer.Key).ToList();
   var parts=new HashSet<string>(dest.Elements("part").Select(x=>(string)x.Attribute("id")));
   foreach(var sub in e.Elements("part")){
    string subId=(string)sub.Attribute("id");
    if(!String.IsNullOrEmpty(subId)&&ValidEvent(sub)&&parts.Add(subId))dest.Add(new XElement(sub));
   }
   var existing=dest.Elements("try").GroupBy(Token).ToDictionary(g=>g.Key,g=>g.Count());
   var current=new Dictionary<string,int>();
   int before=p.Count;
   foreach(var row in e.Elements("try")){
    int dice,result;
    string key=GoalKey(p,e,row,map),origin=(string)row.Attribute("origin");
    string choice=(string)row.Attribute("key");
    int slot=scene.Names.Select(Recognizer.Key).ToList().IndexOf(choice);
    if(key==null||slot<0||String.IsNullOrEmpty((string)row.Attribute("time"))||
       !Int32.TryParse((string)row.Attribute("dice"),out dice)||dice<0||dice>3||
       !Int32.TryParse((string)row.Attribute("result"),out result)||result<0||result>2||
       (origin!=null&&!parts.Contains(origin))){p.Skipped++;continue;}
    if(!keys.Contains(choice)){p.Skipped++;continue;}
    var next=new XElement(row);
    next.SetAttributeValue("slot",keys.IndexOf(choice)+1);
    next.SetAttributeValue("key",choice);next.SetAttributeValue("taskId",key);next.SetAttributeValue("goal",p.Rows[key][3]);
    string sig=Token(next);
    int n;current.TryGetValue(sig,out n);current[sig]=++n;
    string batch=(string)row.Attribute("batch");
    if(!p.Attempts.Add(Hash(id+"|"+sig+"|"+n))||(existing.ContainsKey(sig)&&existing[sig]>=n))continue;
    dest.Add(next);
    if(String.IsNullOrEmpty(batch)||seenBatches.Add(id+"|"+batch))p.Count++;
   }
   if(fresh){
    bool visit=!e.Elements("try").Any()&&p.Attempts.Add(Hash("visit|"+id));
    if(visit)p.Visits++;
    if(visit||p.Count>before){p.Log.Add(dest);byId.Add(id,dest);}
   }else if(p.Count>before){
    dest.SetAttributeValue("visits",Math.Max((int?)dest.Attribute("visits")??0,(int?)e.Attribute("visits")??0));
   }
  }
 }
}

static partial class SeasonArchive {
 internal static void ApplyImport(LegacyImport.Plan p,Action commitLedger){
  var file=p.File;
  bool create=p.TargetHash==null;
  string backup=null;
  if(!create){
   if(!PlainMatch(file,p.TargetHash))throw new IOException(Assets.T("LinkChanged"));
   var current=new SeasonBook(file,false);
   if(current.Code!=p.Code||new ChoiceLog(file,current).Error!="")throw new InvalidDataException(Assets.T("LinkInvalid"));
   backup=Backup(file);
   if(!PlainMatch(backup,p.TargetHash))throw new IOException(Assets.T("LinkChanged"));
  }
  bool written=false;
  try{
   if(create){
    var bytes=Package.ReadBytes(ListPath(file));var pack=Package.Open(bytes);
    if(pack.Code!=p.Code||Package.Digest(bytes)!=p.ListHash)throw new IOException(Assets.T("LinkChanged"));
    SeasonBook.Create(file,pack.Items,pack.Code,pack.Version,p.ListHash,bytes);
    written=true;
   }
   var parts=Load(file);
   var doc=XElement.Parse(parts[Storage.Catalog]);
   foreach(var row in doc.Element("tasks").Elements("row")){
    var target=p.Rows[(string)row.Attribute("id")];
    if(target[0]!="1")continue;
    if(row.Value=="")row.SetAttributeValue("done",1);
    else if(row.Value.StartsWith("0\t"))row.Value="1"+row.Value.Substring(1);
   }
   parts[Storage.Catalog]=doc.ToString();
   parts[ChoiceLog.FileName]=p.Log.ToString();
   Save(file,parts,false);written=true;
   var result=new SeasonBook(file,false);
   if(result.Keys.Count!=p.Rows.Count||result.Keys.Where((id,i)=>p.Rows[id][0]!=result.Data[i][0]).Any()||
      new ChoiceLog(file,result).Error!=""||Read(Path.Combine(file,ChoiceLog.FileName))!=parts[ChoiceLog.FileName])
     throw new InvalidDataException(Assets.T("LinkInvalid"));
   commitLedger();
  }catch{
   if(written){
    string seen;
    if(!Seen.TryGetValue(file,out seen)||!SeenMatch(file,seen))throw new IOException(Assets.T("LinkChanged"));
    if(create)File.Delete(file);
    else{
     string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{
      File.Copy(backup,tmp);
      if(!PlainMatch(tmp,p.TargetHash)||!SeenMatch(file,seen))throw new IOException(Assets.T("LinkChanged"));
      File.Replace(tmp,file,null);
     }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    Forget(file);
   }
   throw;
  }
 }
 static bool SeenMatch(string path,string hash){Plain(path);return Digest(File.ReadAllBytes(path))==hash;}
 static bool PlainMatch(string path,string hash){Plain(path);return Updater.Digest(path)==hash;}
}

static partial class LegacyImport {
 static Ledger History(string raw){
  if(String.IsNullOrEmpty(raw))return new Ledger();
  var h=new JavaScriptSerializer().Deserialize<Ledger>(raw);
  if(h==null||h.done==null||h.attempts==null)throw Invalid();
  return h;
 }
 static string Identify(Source s,List<Plan> targets){
  if(!String.IsNullOrEmpty(s.Code))return s.Code;
  if(s.Log==null)return null;
  var ids=s.Log.Descendants("try").Attributes("taskId").Select(a=>a.Value).Distinct().ToList();
  var hits=targets.Where(p=>ids.Any(k=>p.Rows.ContainsKey(k))).ToList();
  if(hits.Count==1)return hits[0].Code;
  if(hits.Count>1)return null;
  string name=Storage.Display(Path.GetFileName(s.Folder));
  var byName=targets.Where(p=>Storage.Display(Path.GetFileNameWithoutExtension(p.File))==name).ToList();
  return byName.Count==1?byName[0].Code:null;
 }
 // Fast path only for successful, unchanged pairs. A manual scan always reads the files.
 static string PairStamp(string file){
  string record=Stamp(file);
  if(record=="-")return "";
  return Hash(Path.GetFileName(file)+"|"+record+"|"+Stamp(SeasonArchive.ListPath(file)));
 }
 static bool Unchanged(List<Source> candidates,string[] files,Dictionary<string,object> settings){
  if(files.Length==0)return false;
  var pairs=new HashSet<string>(files.Select(PairStamp).Where(s=>s!=""));
  var known=new HashSet<string>();
  foreach(var item in settings){
   if(!item.Key.StartsWith("DataLink.",StringComparison.Ordinal)||!(item.Value is string))continue;
   Ledger h;
   try{h=History((string)item.Value);}catch(Exception){return false;}
   if(h.result=="ok"&&pairs.Remove(h.pair))known.Add(h.stamp);
  }
  // Respect the priority of a primary source over lower-priority backups.
  int remaining=files.Length;
  foreach(var source in candidates){
   if(!known.Remove(source.Stamp))return false;
   if(--remaining==0)return true;
  }
  return true;
 }
 static string[] TargetFiles(string library){
  return Directory.EnumerateFiles(library)
    .Where(f=>Paths.Equals(Path.GetExtension(f),".czn")||Paths.Equals(Path.GetExtension(f),".cnlist"))
    .Where(f=>!Path.GetFileName(f).StartsWith(".")&&Plain(f)).Select(f=>Path.ChangeExtension(f,".czn")).Distinct(Paths).ToArray();
 }
 internal static Scan Find(bool force){
  var scan=new Scan();
  var candidates=Sources().ToList();
  if(candidates.Count==0)return scan;
  string library=Updater.Local(Updater.Root,"DB/Archv");
  var files=TargetFiles(library);
  var settings=AppSettings.Snapshot();
  if(!force&&Unchanged(candidates,files,settings))return scan;
  var targets=new List<Plan>();
  foreach(var file in files){
   try{
    var p=Target(file);
    object value;
    if(settings.TryGetValue(p.Setting,out value))p.Prior=value as string;
    targets.Add(p);
   }catch(Exception){scan.Warnings.Add(Assets.T("LinkInvalid")+" "+Path.GetFileName(file));}
  }
  var used=new HashSet<string>();
  foreach(var s in candidates){
   try{
    if(used.Count==targets.Count&&targets.Count>0)break;
    Parse(s);
    string code=Identify(s,targets);
    var matches=targets.Where(x=>x.Code==code).ToArray();
    if(matches.Length!=1){scan.Warnings.Add(Assets.T("LinkNoSeason")+" "+Path.GetFileName(s.Folder));continue;}
    if(!used.Add(code))continue;
    Plan p=matches[0];p.Input=s;
    var old=History(p.Prior);
    p.Done=new HashSet<string>(old.done);p.Attempts=new HashSet<string>(old.attempts);
    var map=MergeDone(p);
    MergeChoices(p,map);
    if(p.HasChanges)scan.Items.Add(p);
    else if(p.Skipped>0)scan.Warnings.Add(String.Format(Assets.T("LinkSkip"),p.Skipped));
   }catch(Exception){
    scan.Warnings.Add(Assets.T("LinkInvalid")+" "+Path.GetFileName(s.Folder));
   }
  }
  return scan;
 }
 internal static bool Same(Plan a,Plan b){
  return b!=null&&a.File==b.File&&a.Code==b.Code&&a.Input.Folder==b.Input.Folder&&
   a.Input.CatalogHash==b.Input.CatalogHash&&a.Input.ChoicesHash==b.Input.ChoicesHash&&
   a.ListHash==b.ListHash&&a.TargetHash==b.TargetHash&&a.Prior==b.Prior;
 }
 internal static void Apply(Plan shown){
  var ticket=Find(true).Items.FirstOrDefault(x=>x.Code==shown.Code);
  if(!Same(shown,ticket))throw new IOException(Assets.T("LinkChanged"));
  var p=ticket;
  var h=new Ledger{stamp=p.Input.Stamp,catalog=p.Input.CatalogHash,choices=p.Input.ChoicesHash,target=p.ListHash,
    date=DateTime.UtcNow.ToString("o"),done=p.Done.OrderBy(x=>x).ToArray(),attempts=p.Attempts.OrderBy(x=>x).ToArray(),
    result=p.Skipped>0?"partial":"ok"};
  SeasonArchive.ApplyImport(p,delegate{
   h.pair=PairStamp(p.File);
   var value=new JavaScriptSerializer().Serialize(h);
   if(AppSettings.Get(p.Setting)!=p.Prior)throw new IOException(Assets.T("LinkChanged"));
   try{AppSettings.Set(p.Setting,value);}
   catch{
    if(AppSettings.Get(p.Setting)==value)AppSettings.Set(p.Setting,p.Prior);
    throw;
   }
  });
 }
}


partial class Guide {
 sealed class LinkButton:Button{
  internal bool Dark;
  internal int ContentWidth{get{return TextRenderer.MeasureText(Text,Font).Width;}}
  protected override void OnPaint(PaintEventArgs e){
   if(Width<4||Height<4)return;
   PaintSurface(this,e.Graphics);
   var ink=Enabled?(Dark?Palette.B17.C("dark"):Palette.B17.C("text")):Palette.B17.C("muted");
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using(var pen=new Pen(ink,Math.Max(1,Height/32f)))
   using(var shape=Round(new Rectangle(0,0,Width-1,Height-1),Math.Max(3,Height/10)))e.Graphics.DrawPath(pen,shape);
   TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ink,LineFlags|TextFormatFlags.HorizontalCenter);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4),ink,Parent.BackColor);
  }
 }
 ToolStripMenuItem legacyMenu;
 readonly ToolStripSeparator legacyLine=new ToolStripSeparator();
 LinkButton linkButton;
 int linkScan;
 bool linking;
 void InstallLegacy(Control head){
  linkButton=new LinkButton{Text=Assets.T("LinkTitle"),Name="dataLink",Cursor=SystemPointer.Hand,Visible=false,AutoSize=false};
  linkButton.BackColor=Color.Transparent;
  head.Controls.Add(linkButton);
  legacyMenu=Command("LinkTitle",()=>ScanLegacy(true,true));
  legacyMenu.Available=legacyLine.Available=false;
  dataMenu.DropDownItems.Add(legacyLine);
  dataMenu.DropDownItems.Add(legacyMenu);
  linkButton.Click+=delegate{ScanLegacy(true,true);};
  Shown+=delegate{ScanLegacy(false,false);};
 }
 void PlaceLegacy(Control check,int end){
  if(linkButton==null)return;
  int x=check.Right+Px(9);
  linkButton.SetBounds(x,check.Top,Math.Min(end-x,Math.Max(linkButton.ContentWidth,TextRenderer.MeasureText(Assets.T("LinkClean"),linkButton.Font).Width)+Px(26)),check.Height);
 }
 bool CanImport(){
  return ReadyForUpdate()&&!checkingUpdate&&!busy&&!grid.IsCurrentCellDirty&&!panel.ChoosingAgain&&!TrayReviewPending();
 }
 async void ScanLegacy(bool force,bool prompt){
  if(linking||IsDisposed||Disposing)return;
  if(prompt&&!CanImport()){status.Text=Assets.T("LinkBusy");return;}
  int seq=++linkScan;
  try{
   if(prompt){linking=true;legacyMenu.Enabled=linkButton.Enabled=false;}
   var scan=await Task.Run(()=>LegacyImport.Find(force));
   if(seq!=linkScan||IsDisposed||Disposing)return;
   if(scan.Warnings.Count>0)status.Text=Assets.T("LinkIssue")+" "+String.Join(" · ",scan.Warnings.Distinct().Take(2));
   if(!prompt){
    bool clean=scan.Items.Count==0&&await Task.Run(()=>LegacyImport.Inspect(false).Files.Count>0);
    if(seq==linkScan&&!IsDisposed&&!Disposing)LinkState(scan.Items.Count>0,clean);
    return;
   }
   if(scan.Items.Count==0){
    if(linkButton.Text==Assets.T("LinkClean")||LegacyImport.Inspect(false).Files.Count>0){await OfferCleanup(false);return;}
    if(scan.Warnings.Count==0){using(var missing=LinkDialog(null))missing.ShowDialog(this);}
    else MessageBox.Show(this,status.Text,Assets.T("LinkTitle"),MessageBoxButtons.OK,MessageBoxIcon.Information);
    linkButton.Visible=false;
    return;
   }
   if(!CanImport()){status.Text=Assets.T("LinkBusy");return;}
   LegacyImport.Plan p;
   using(var form=LinkDialog(scan.Items)){
    if(form.ShowDialog(this)!=DialogResult.OK)return;
    p=(LegacyImport.Plan)form.Tag;
   }
   if(!CanImport()){status.Text=Assets.T("LinkBusy");return;}
   if(!File.Exists(p.Input.Catalog)&&!File.Exists(p.Input.Choices)){
    using(var missing=LinkDialog(null))missing.ShowDialog(this);
    LinkState(false,false);return;
   }else{
    LegacyImport.Apply(p);
    if(String.Equals(season.Dir,p.File,StringComparison.OrdinalIgnoreCase)){
     season=new SeasonBook(p.File,false);choiceLog=new ChoiceLog(p.File,season);
     ReloadLists();ShowSeason();
    }
    Updater.NoteInstall(false);
    status.Text=String.Format(Assets.T("LinkSuccess"),p.Added,p.Count);
   }
   var rest=await Task.Run(()=>LegacyImport.Find(true));
   if(IsDisposed||Disposing)return;
   if(rest.Items.Count==0)await OfferCleanup(true);else LinkState(true,false);
  }catch(Exception ex){
   if(IsDisposed||Disposing)return;
   status.Text=Assets.T("LinkFailed")+" "+ex.Message;
   if(prompt)MessageBox.Show(this,status.Text,Assets.T("LinkTitle"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
  }finally{
   if(prompt&&!IsDisposed&&!Disposing){linking=false;legacyMenu.Enabled=linkButton.Enabled=true;}
  }
 }
 Form LinkDialog(List<LegacyImport.Plan> plans){
  bool missing=plans==null;
  int delta=Math.Max(0,BodyPixels-15);
  int w=missing?590+delta*23:790+delta*23;
  int h=missing?222+delta*10:410+delta*16;
  var form=Popup(Assets.T("LinkTitle"),w,h);
  var icon=ReviewIcon();form.Icon=icon;form.Disposed+=delegate{icon.Dispose();};
  form.MaximizeBox=false;form.FormBorderStyle=FormBorderStyle.FixedDialog;
  form.Padding=Padding.Empty;
  var body=new Panel{Size=new Size(Px(w),Px(h)),BackColor=Color.White};
  form.Controls.Add(body);form.AutoScrollMinSize=body.Size;
  int gap=Px(12),pad=Px(20),width=body.Width-pad*2,unit=uiFont.Height,bh=Math.Max(Px(40),unit+Px(14));
  Func<string,int,int,Label> line=(text,y,height)=>{
   var l=new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true};
   l.SetBounds(pad,y,width,height);body.Controls.Add(l);return l;
  };
  var titleLine=line(Assets.T(missing?"LinkLost":"LinkAsk"),gap,heading.Height+gap);
  titleLine.Font=heading;
  var reason=line(missing?Assets.T("LinkMoved"):"",titleLine.Bottom,unit+gap);
  var primary=B(Assets.T(missing?"LinkOk":"LinkApply"),()=>form.DialogResult=DialogResult.OK,true);
  ((StyledButton)primary).TopBar=true;
  var cancel=B(Assets.T("LinkCancel"),()=>form.DialogResult=DialogResult.Cancel);
  body.Controls.Add(primary);if(!missing)body.Controls.Add(cancel);else cancel.Dispose();
  StyleControls(form);
  int bw=Px(120),by=body.Height-pad-bh;
  primary.AutoSize=false;primary.SetBounds(pad+width-bw,by,bw,bh);
  form.AcceptButton=primary;form.CancelButton=missing?primary:cancel;
  var note=line("   ⓘ   "+Assets.T(missing?"LinkSafe":"LinkInfo"),by-bh-gap,bh);
  note.BackColor=Mint;note.ForeColor=DarkMint;
  if(missing)return form;
  cancel.AutoSize=false;cancel.SetBounds(primary.Left-gap-bw,by,bw,bh);
  var footer=line(Assets.T("LinkFooter"),by,bh);footer.Width=cancel.Left-pad-gap;
  footer.ForeColor=Palette.B16.C("muted");
  var select=new ComboBox{Font=uiFont,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=Assets.T("LinkReview")};
  select.SetBounds(pad,reason.Bottom+gap,width,bh);body.Controls.Add(select);
  var extra=line("",note.Top-unit-gap,unit+gap);extra.ForeColor=DarkMint;
  int top=select.Top+Math.Max(select.Height,unit+Px(10))+gap,cardHeight=extra.Top-top,cardWidth=(width-gap)/2;
  var counts=new Label[2];
  for(int i=0;i<2;i++){
   var card=new Panel{BackColor=Color.White};
   card.SetBounds(pad+i*(cardWidth+gap),top,cardWidth,cardHeight);
   var caption=new Label{Text=Assets.T(i==0?"LinkDone":"LinkHistory"),TextAlign=ContentAlignment.MiddleLeft};
   caption.SetBounds(gap,Px(3),cardWidth-gap*2,bh-Px(6));
   var count=new Label{Font=heading,ForeColor=Teal,TextAlign=ContentAlignment.MiddleCenter};
   count.SetBounds(gap,bh+Px(3),cardWidth-gap*2,cardHeight-bh-Px(6));
   card.Paint+=(s,e)=>{
    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    using(var pen=new Pen(Edge,Math.Max(1,Px(1))))
    using(var path=Round(new Rectangle(1,1,cardWidth-3,cardHeight-3),Px(8))){
     e.Graphics.DrawPath(pen,path);e.Graphics.DrawLine(pen,gap,bh,cardWidth-gap,bh);
    }
   };
   card.Controls.AddRange(new Control[]{caption,count});body.Controls.Add(card);counts[i]=count;
  }
  select.SelectedIndexChanged+=delegate{
   var p=(LegacyImport.Plan)select.SelectedItem;
   if(p==null)return;
   form.Tag=p;reason.Text=Assets.T(p.Input.Backup?"LinkBackup":"LinkFound");
   counts[0].Text=String.Format(Assets.T("LinkDoneCount"),p.Added);
   counts[1].Text=String.Format(Assets.T("LinkCount"),p.Count);
   extra.Text=String.Join(" · ",new[]{p.Visits==0?"":String.Format(Assets.T("LinkVisits"),p.Visits),
       p.Skipped==0?"":String.Format(Assets.T("LinkSkip"),p.Skipped)}.Where(s=>s.Length>0));
  };
  select.Items.AddRange(plans.ToArray());
  select.SelectedIndex=Math.Max(0,plans.FindIndex(x=>x.Code==season.Code));
  return form;
 }
}


static partial class LegacyImport {
 internal sealed class Cleanup {
  internal readonly Dictionary<string,string> Files=new Dictionary<string,string>(Paths);
  internal bool Protected;
  internal string[] Names {get{return Files.Keys.OrderBy(s=>s.Contains("\\")).ThenBy(s=>s,Paths).ToArray();}}
 }
 internal sealed class Result {
  internal string Backup;
  internal int Count;
  internal readonly List<string> Left=new List<string>();
 }
 static readonly string Root=Updater.Root;
 static string InRoot(string path){
  string full=Path.GetFullPath(path);
  if(!full.StartsWith(Root+"\\",StringComparison.OrdinalIgnoreCase))throw Invalid();
  return full.Substring(Root.Length+1);
 }
 // Do not follow links, including at intermediate levels, even on a retry.
 static void Safe(string path){
  string rel=InRoot(path),p=Root;
  if(!Plain(p))throw Invalid();
  foreach(var part in rel.Split('\\')){
   if(part==""||part.Contains(":")||part.TrimEnd(' ','.')!=part)throw Invalid();
   p=Path.Combine(p,part);
   if(!Plain(p))throw Invalid();
  }
 }
 static IEnumerable<string> Subdirs(string dir){
  if(!Plain(dir))return new string[0];
  Safe(dir);
  return Directory.GetDirectories(dir).Where(x=>!Path.GetFileName(x).StartsWith(".")&&Plain(x));
 }
 static bool KnownSetting(string path){
  if(new FileInfo(path).Length>1048576)return false;
  var lines=File.ReadAllLines(path,new UTF8Encoding(false,true));
  string s=lines.Length==1?lines[0].Trim():"";
  switch(Path.GetFileName(path)){
   case "KoreanOCR.txt":case "한국어 OCR 확인.txt":return s=="ko-ok"||lines.Length==0;
   case "NavigationTray.txt":case "AchievementsTray.txt":return s=="0"||s=="1";
   case "Selected.txt":case "선택.txt":
    return Regex.IsMatch(s,@"^(?:Season|시즌)[0-9]+$")||
     (s.Length>0&&s.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!s.StartsWith(".")&&Plain(Path.Combine(Path.GetDirectoryName(path),s))&&Directory.Exists(Path.Combine(Path.GetDirectoryName(path),s)));
   case "Navigation Anchors.txt":return Regex.IsMatch(s,@"^-?\d+,\d+(?:,chaos)?$");
   case "Tiles.txt":return Regex.IsMatch(s,@"^\d+,\d+,\d+$");
   case "Navigation.txt":return lines.Length==2&&Regex.IsMatch(lines[0],@"^[0-8],[0-8],[0-8],[01](?:,\d{1,3})?$")&&Regex.IsMatch(lines[1],"^[01]$");
   case "Options.txt":return lines.Length>=3&&lines.Length<=12&&Regex.IsMatch(lines[0],@"^-?\d+(,-?\d+){2,30}$")&&
     Regex.IsMatch(lines[1],@"^-?\d+(,-?\d+)*$")&&Regex.IsMatch(lines[2],@"^(?:[MA]\|)?[-0-9.,;]*$");
  }
  return false;
 }
 // Read only known directory levels. The noninteractive probe never hashes release binaries.
 sealed class Inventory {
  readonly bool preview;
  readonly Cleanup plan=new Cleanup();
  readonly List<Plan> targets=new List<Plan>();
  readonly Dictionary<string,object> prefs;
  internal Inventory(bool full){
   preview=!full;
   if(preview)return;
   prefs=AppSettings.Snapshot();
   string library=Updater.Local(Root,"DB/Archv");
   foreach(var f in TargetFiles(library)){
    try{targets.Add(Target(f));}catch{plan.Protected=true;}
   }
  }
  void Include(string path,string hash,string group){
   plan.Files[InRoot(path)]=hash+":"+group+":"+Stamp(path);
  }
  void Setting(string dir,string name){
   string path=Path.Combine(dir,name);
   if(!File.Exists(path))return;
   try{
    Safe(path);
    if(preview){Include(path,"","");return;}
    using(var stream=File.OpenRead(path)){
     if(KnownSetting(path))Include(path,Updater.Hash(stream),"");
     else plan.Protected=true;
    }
   }catch{plan.Protected=true;}
  }
  void Records(Source s,bool archive){
   try{
    if(preview){
     foreach(var path in new[]{s.Catalog,s.Choices})if(path!=null&&Plain(path))Include(path,"","");
     return;
    }
    Safe(s.Folder);
    if(archive){
     var doc=Read(s.Catalog,"season",out s.CatalogHash);
     s.Code=(string)doc.Attribute("code");s.Tasks=doc.Element("tasks");
     if(s.Tasks==null||String.IsNullOrEmpty(s.Code))throw Invalid();
    }else Parse(s);
    if(s.Tasks!=null&&(s.Tasks.Elements().Any(r=>r.Name!="row")||!s.Tasks.Elements().Any())||
       s.Log!=null&&s.Log.Elements().Any(r=>r.Name!="event"))throw Invalid();
    string code=Identify(s,targets);
    var target=targets.Single(t=>t.Code==code);
    object value;
    prefs.TryGetValue(target.Setting,out value);
    var history=History(value as string);
    if(history.result=="partial"&&(history.stamp==s.Stamp||
       (s.CatalogHash!=""&&history.catalog==s.CatalogHash)||(s.ChoicesHash!=""&&history.choices==s.ChoicesHash)))throw Invalid();
    // Never let the import ledger suppress evidence missing from the actual current record.
    var probe=new Plan{Code=code,Stock=target.Stock,Input=s,Log=new XElement(target.Log),
     Rows=target.Rows.ToDictionary(k=>k.Key,k=>(string[])k.Value.Clone()),Done=new HashSet<string>(),Attempts=new HashSet<string>()};
    var map=MergeDone(probe);
    MergeChoices(probe,map);
    if(probe.HasChanges||probe.Skipped!=0)throw Invalid();
    if(s.Log!=null)foreach(var e in s.Log.Elements("event")){
     var id=(string)e.Attribute("id");
     var dest=target.Log.Elements("event").FirstOrDefault(d=>!String.IsNullOrEmpty(id)&&(string)d.Attribute("id")==id)
       ??target.Log.Elements("event").SingleOrDefault(d=>ChoiceScene.Parse(d).Key==ChoiceScene.Parse(e).Key);
     if(dest==null||((int?)dest.Attribute("visits")??0)<((int?)e.Attribute("visits")??0)||
        e.Elements().Any(x=>x.Name!="option"&&x.Name!="try"&&x.Name!="part")||
        e.Elements("part").Any(x=>!dest.Elements("part").Any(y=>XElement.DeepEquals(x,y))))throw Invalid();
    }
    string group=Hash(s.CatalogHash+"|"+s.ChoicesHash+"|"+target.TargetHash+"|"+target.ListHash);
    if(!String.IsNullOrEmpty(s.CatalogHash))Include(s.Catalog,s.CatalogHash,group);
    if(!String.IsNullOrEmpty(s.ChoicesHash))Include(s.Choices,s.ChoicesHash,group);
   }catch{plan.Protected=true;}
  }
  void Data(string dir,bool korean,bool route){
   if(!Plain(dir))return;
   Safe(dir);
   if(!korean||route)Setting(dir,"Options.txt");
   if(route)return;
   Setting(dir,korean?"한국어 OCR 확인.txt":"KoreanOCR.txt");
   string lib=Path.Combine(dir,korean?"도전과제":"Seasons");
   if(Plain(lib)){
    Setting(lib,korean?"선택.txt":"Selected.txt");
    foreach(string sub in Subdirs(lib)){
     Setting(sub,"Options.txt");Setting(sub,"Tiles.txt");
    }
   }
   string saved=Path.Combine(dir,korean?"목록 백업":"Catalog Backups");
   if(Plain(saved)){
    Safe(saved);
    foreach(string f in Directory.EnumerateFiles(saved,"*.xml"))
     if(Plain(f)&&Regex.IsMatch(Path.GetFileName(f),@"^.+_\d{8}_\d{6}_\d{7}\.xml$"))Records(new Source{Folder=saved,Catalog=f},true);
   }
   if(korean)return;
   foreach(string name in new[]{"Navigation.txt","Navigation Anchors.txt","AchievementsTray.txt","NavigationTray.txt"})Setting(dir,name);
   foreach(string d in Subdirs(Path.Combine(dir,"Navigation Backups"))){
    if(!Regex.IsMatch(Path.GetFileName(d),@"^\d{8}-\d{6}-\d{7}$"))continue;
    Setting(Path.Combine(d,"Navi"),"Options.txt");
    foreach(string sub in Subdirs(Path.Combine(d,"HUD")))Setting(sub,"Options.txt");
   }
  }
  internal Cleanup Collect(){
   foreach(var entry in Assets.T("LinkReleaseFiles").Split(';').Select(row=>row.Split('|')).GroupBy(row=>row[0])){
    if(!Regex.IsMatch(entry.Key,@"^(?:CZN (?:Navi|Achv)|Chaos (?:Achievements|Navigation)|Achievements Update|카오스 네비게이션 (?:통합판|전용판)|도전과제 목록 업데이트)\.exe$|^(?:사용 설명서|(?:CZN (?:HUD|Navi|Achv)|Chaos (?:Achievements|Navigation)) - (?:User Guide|(?:통합판|전용판) 사용 설명서))\.html$"))continue;
    var path=Path.Combine(Root,entry.Key);
    if(!File.Exists(path))continue;
    try{
     Safe(path);
     var size=new FileInfo(path).Length.ToString();
     if(!entry.Any(r=>r[1]==size))continue;
     string hash=preview?"":Updater.Digest(path);
     if(preview||entry.Any(r=>r[1]==size&&r[2]==hash))Include(path,hash,"");
    }catch{plan.Protected=true;}
   }
   foreach(var s in Sources())Records(s,false);
   Data(Path.Combine(Root,"Data"),false,false);
   Data(Path.Combine(Root,"통합판 데이터"),true,false);
   Data(Path.Combine(Root,"전용판 데이터"),true,true);
   foreach(var dir in Subdirs(Path.Combine(Root,"backup"))){
    string name=Path.GetFileName(dir);
    if(Regex.IsMatch(name,@"^(통합판|전용판) 데이터(?: \((?:[2-9]|[1-9]\d+)\))?$"))Data(dir,true,name.StartsWith("전용판"));
   }
   return plan;
  }
 }
 internal static Cleanup Inspect(bool full){return new Inventory(full).Collect();}

 // IFileOperation, one item per request. Never substitute a permanent delete.
 [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ShellOperation {
  void Advise();void Unadvise();void SetOperationFlags(uint flags);
  void SetProgressMessage();void SetProgressDialog();void SetProperties();void SetOwnerWindow();
  void ApplyPropertiesToItem();void ApplyPropertiesToItems();void RenameItem();void RenameItems();
  void MoveItem();void MoveItems();void CopyItem();void CopyItems();
  void DeleteItem(IntPtr item,IntPtr sink);void DeleteItems();void NewItem();void PerformOperations();
  void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string name,IntPtr bind,ref Guid id,out IntPtr item);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern uint GetFinalPathNameByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle handle,StringBuilder result,uint size,uint flags);
 static string FinalName(FileStream locked){
  var actual=new StringBuilder(1024);
  uint n=GetFinalPathNameByHandle(locked.SafeFileHandle,actual,1024,0);
  if(n==0||n>=1024)throw Invalid();
  return actual.ToString();
 }
 static void Recycle(string file,FileStream locked){
  if(new DriveInfo(Path.GetPathRoot(file)).DriveType!=DriveType.Fixed||Environment.OSVersion.Version.Major<6)
   throw new NotSupportedException();
  Guid id=new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
  var op=(ShellOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
  IntPtr item=IntPtr.Zero;
  try{
   SHCreateItemFromParsingName(file,IntPtr.Zero,ref id,out item);
   op.SetOperationFlags(0x80000|0x400|0x10|0x4); // recycle on delete, no shell UI
   op.DeleteItem(item,IntPtr.Zero);
   op.PerformOperations();
  }finally{
   if(item!=IntPtr.Zero)Marshal.Release(item);
   Marshal.FinalReleaseComObject(op);
   if(!File.Exists(file)){
    // Keep a readable handle throughout, including on volumes where recycling is disabled.
    bool recycled=false;
    try{recycled=FinalName(locked).IndexOf(@"\$Recycle.Bin\",StringComparison.OrdinalIgnoreCase)>=0;}catch(IOException){}
    if(!recycled){
     locked.Position=0;
     if(!File.Exists(file)){
      using(var restore=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))locked.CopyTo(restore);
     }
     throw new NotSupportedException();
    }
   }
  }
  if(File.Exists(file))throw new NotSupportedException();
 }
 static string BackupPath(string relative){
  string dir=Root;
  foreach(var part in relative.Split('\\')){
   dir=Path.Combine(dir,part);
   if(!Directory.Exists(dir))Directory.CreateDirectory(dir);
   Safe(dir);
  }
  return dir;
 }
 static void CleanParents(string file){
  for(string dir=Path.GetDirectoryName(file);!Paths.Equals(dir,Root);dir=Path.GetDirectoryName(dir)){
   Safe(dir);
   if(Directory.EnumerateFileSystemEntries(dir).Any())break;
   Directory.Delete(dir,false);
  }
 }
 internal static Result Execute(Cleanup shown,bool trash){
  var result=new Result();
  var now=Inspect(true);
  if(Find(true).Items.Count>0)now.Files.Clear();
  string folder=@"DB\Backup\Legacy\"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
  for(int n=2;Directory.Exists(Path.Combine(Root,folder))||File.Exists(Path.Combine(Root,folder));n++)
   folder=folder.Split(' ')[0]+" ("+n+")";
  foreach(var rel in shown.Names){
   string file=Path.Combine(Root,rel),reason="LinkCleanChange";
   try{
    string expected;
    if(!now.Files.TryGetValue(rel,out expected)||expected!=shown.Files[rel])throw Invalid();
    Safe(file);
    string digest=expected.Split(':')[0];
    using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
     if(!expected.EndsWith(":"+Stamp(file),StringComparison.Ordinal)||Updater.Hash(locked)!=digest||!Paths.Equals(FinalName(locked),@"\\?\"+file))throw Invalid();
     if((File.GetAttributes(file)&FileAttributes.ReadOnly)!=0)throw new UnauthorizedAccessException();
     if(trash){
      reason="LinkCleanNoTrash";
      Recycle(file,locked);
     }else{
      string dest=Path.Combine(BackupPath(Path.GetDirectoryName(folder+"\\"+rel)),Path.GetFileName(rel));
      locked.Position=0;
      using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
       locked.CopyTo(output);output.Flush(true);
      }
      Safe(dest);
      using(var saved=File.OpenRead(dest)){
       if(Updater.Hash(saved)!=digest)throw new IOException();
       Safe(file);
       if(!Paths.Equals(FinalName(locked),@"\\?\"+file))throw Invalid();
       File.Delete(file);
       result.Backup=folder;
      }
     }
    }
    result.Count++;
    try{CleanParents(file);}catch(IOException){}catch(UnauthorizedAccessException){}
    continue;
   }catch(UnauthorizedAccessException){reason="LinkCleanAccess";}
    catch(InvalidDataException){reason="LinkCleanChange";}
    catch(IOException){reason="LinkCleanLocked";}
    catch(COMException){reason="LinkCleanNoTrash";}
    catch(NotSupportedException){reason="LinkCleanNoTrash";}
    catch(Exception){reason="LinkCleanFailed";}
   result.Left.Add(rel+"   ·   "+Assets.T(reason));
  }
  return result;
 }
}

partial class Guide {
 Form CleanupDialog(string mode,string[] names,bool linked,int count,string location){
  bool main=mode=="list",confirm=mode=="confirm",result=!main&&!confirm,hasBackup=!String.IsNullOrEmpty(location);
  int step=Math.Max(0,BodyPixels-15);
  bool details=main||result&&names.Length!=0;
  int w=(main?790:690)+step*26,h=(main?535:details?396:222)+step*14;
  var form=Popup(Assets.T(main?"LinkCleanTitle":confirm?"LinkCleanConfirm":"LinkCleanResult"),w,h);
  var icon=ReviewIcon();form.Icon=icon;form.Disposed+=delegate{icon.Dispose();};
  form.MaximizeBox=false;form.FormBorderStyle=FormBorderStyle.FixedDialog;form.Padding=Padding.Empty;
  var body=new Panel{Size=new Size(Px(w),Px(h)),BackColor=Color.White};
  form.Controls.Add(body);form.AutoScrollMinSize=body.Size;
  int pad=Px(20),gap=Px(12),width=body.Width-pad*2,bh=Math.Max(Px(40),uiFont.Height+Px(14));
  int by=body.Height-pad-bh;
  Func<string,int,int,Label> line=(text,y,height)=>{
   var label=new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true};
   label.SetBounds(pad,y,width,height);body.Controls.Add(label);return label;
  };
  string title=main?Assets.T("LinkCleanAsk"):String.Format(Assets.T(confirm?"LinkCleanTrashAsk":mode=="trash"?"LinkCleanRecycled":"LinkCleanSaved"),count);
  var headingLine=line(title,gap,heading.Height+gap);headingLine.Font=heading;
  int top=headingLine.Bottom;
  Label disclosure=null;
  if(main||confirm||details){
   string message=main?(linked?Assets.T("LinkCleanDone"):"")+String.Format(Assets.T("LinkCleanTotal"),names.Length):
    confirm?Assets.T("LinkCleanKeep"):String.Format(Assets.T("LinkCleanLeft"),names.Length);
   disclosure=line(message,top,uiFont.Height+gap);
   top=disclosure.Bottom+gap;
  }
  int bottom=by-gap;
  if(!confirm){
   var note=line("   ⓘ   "+(hasBackup?Assets.T("LinkCleanLocation")+location:Assets.T("LinkCleanInfo")),bottom-bh,bh);
   note.BackColor=Mint;note.ForeColor=DarkMint;bottom=note.Top-gap;
  }
  if(details){
   var grid=ReadOnlyGrid(Assets.T("LinkCleanList"));
   grid.Dock=DockStyle.None;grid.ColumnHeadersVisible=false;grid.RowHeadersVisible=false;
   grid.BackgroundColor=Color.White;grid.BorderStyle=BorderStyle.FixedSingle;
   grid.DefaultCellStyle.SelectionBackColor=Color.White;grid.DefaultCellStyle.SelectionForeColor=Navy;
   grid.AllowUserToResizeColumns=false;grid.RowTemplate.Height=uiFont.Height+Px(8);
   grid.DefaultCellStyle.Padding=new Padding(gap,Px(3),gap,Px(3));
   grid.SetBounds(pad,top,width,bottom-top);
   body.Controls.Add(grid);
   foreach(var name in names)grid.Rows.Add(name);
   grid.ClearSelection();
   if(result){
    var caption=disclosure.Text;
    int change=bottom-top+gap;
    bool expanded=true;
    var limit=form.ClientSize;
    Control[] footer=null;
    Action toggle=()=>{
     if(footer==null)footer=body.Controls.Cast<Control>().Where(item=>item.Top>=bottom).ToArray();
     expanded=!expanded;
     int delta=expanded?change:-change;
     foreach(Control item in footer)item.Top+=delta;
     grid.Visible=expanded;
     body.Height+=delta;form.AutoScrollMinSize=body.Size;
     form.ClientSize=new Size(limit.Width,Math.Min(limit.Height,body.Height));
     disclosure.Text=(expanded?"▼  ":"▶  ")+caption;
    };
    disclosure.Cursor=SystemPointer.Hand;
    disclosure.Click+=delegate{toggle();};
    form.Load+=delegate{toggle();};
   }
  }
  int right=pad+width;
  Func<string,int,DialogResult,bool,Button> button=(key,size,action,red)=>{
   bool primary=action==DialogResult.OK&&!red;
   string text=Assets.T(key);
   Button b;
   if(red)b=new LinkButton{Text=text,Font=uiFont,Cursor=SystemPointer.Hand,Dark=true};
   else{
    b=B(text,()=>{},primary);
    ((StyledButton)b).TopBar=primary;
   }
   b.DialogResult=action;body.Controls.Add(b);b.AutoSize=false;
   int bw=Math.Max(Px(size),TextRenderer.MeasureText(text,uiFont).Width+Px(32));
   b.SetBounds(right-bw,by,bw,bh);right=b.Left-gap;
   return b;
  };
  if(main){
   form.CancelButton=button("LinkCancel",120,DialogResult.Cancel,false);
   button("LinkCleanSave",120,DialogResult.OK,false);
   button("LinkCleanDelete",120,DialogResult.Yes,true);
  }else if(confirm){
   button("LinkCleanTrash",172,DialogResult.Yes,true);
   form.CancelButton=button("LinkCancel",120,DialogResult.Cancel,false);
  }else{
   form.AcceptButton=button("LinkOk",120,DialogResult.OK,false);
   if(hasBackup){
    var open=button("LinkCleanOpen",165,DialogResult.None,false);
    open.Click+=delegate{
     try{OpenBackupFolder();}catch{status.Text=Assets.T("LinkCleanAccess");}
    };
   }
  }
  StyleControls(form);
  if(form.CancelButton!=null)form.ActiveControl=(Control)form.CancelButton;
  return form;
 }
 void LinkState(bool pending,bool clean){
  linkButton.Text=Assets.T(pending?"LinkTitle":"LinkClean");
  legacyMenu.Text=Assets.T(pending?"LinkTitle":"LinkMenuClean");
  legacyLine.Available=legacyMenu.Available=linkButton.Visible=pending||clean;
  linkButton.Parent.PerformLayout();
 }
 async Task OfferCleanup(bool linked){
  var plan=await Task.Run(()=>LegacyImport.Inspect(true));
  if(IsDisposed||Disposing)return;
  LinkState(false,plan.Files.Count!=0);
  if(plan.Protected)status.Text=Assets.T("LinkCleanProtected");
  if(plan.Files.Count==0){
   if(!linked&&!plan.Protected)status.Text=Assets.T("LinkCleanNone");
   return;
  }
  if(!CanImport()){status.Text=Assets.T("LinkBusy");return;}
  DialogResult answer;
  using(var form=CleanupDialog("list",plan.Names,linked,0,null))answer=form.ShowDialog(this);
  if(answer!=DialogResult.OK&&answer!=DialogResult.Yes)return;
  bool trash=answer==DialogResult.Yes;
  if(trash)using(var confirm=CleanupDialog("confirm",new string[0],false,plan.Files.Count,null))
   if(confirm.ShowDialog(this)!=DialogResult.Yes)return;
  if(!CanImport()){status.Text=Assets.T("LinkBusy");return;}
  LegacyImport.Result result;
  try{result=LegacyImport.Execute(plan,trash);}
  catch(Exception ex){
   status.Text=Assets.T("LinkCleanFailed")+" "+ex.Message;
   MessageBox.Show(this,status.Text,Assets.T("LinkCleanTitle"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
   return;
  }
  using(var dialog=CleanupDialog(trash?"trash":"save",result.Left.ToArray(),false,result.Count,result.Backup))dialog.ShowDialog(this);
  var scan=await Task.Run(()=>LegacyImport.Find(true));
  bool clean=result.Left.Count!=0||await Task.Run(()=>LegacyImport.Inspect(true).Files.Count>0);
  if(!IsDisposed&&!Disposing)LinkState(scan.Items.Count>0,clean);
 }
}
