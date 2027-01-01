using System;
using System.IO;
using System.Xml.Linq;
using System.Linq;
using System.Collections.Generic;

sealed partial class ChoiceLog {
 // Called inside the same archive transaction as the catalog update.
 internal void Remap(Dictionary<string,string> mapping,Dictionary<string,string[]> rows){
  if(Error!="")throw new InvalidDataException(Error);
  AttachKeys();
  foreach(var scene in Events){
   var references=new List<string[]>();
   foreach(var t in scene.Elements("try")){
    string key=(string)t.Attribute("taskId")??"",next;string[] row;
    if(mapping.TryGetValue(key,out next))key=next;
    if(!rows.TryGetValue(key,out row))continue;
    t.SetAttributeValue("taskId",key);t.SetAttributeValue("goal",row[3]);references.Add(row);
   }
   if(references.Count!=0&&references.All(r=>Goal.Local(r)&&r[1]==references[0][1]&&r[2]==references[0][2])){
    scene.SetAttributeValue("chaos",references[0][1]);scene.SetAttributeValue("room",references[0][2]);
   }
  }
  if(original!=null&&!XNode.DeepEquals(XElement.Parse(original),root))Change(()=>{});
 }
}

sealed partial class SeasonBook {
 internal enum Resolution{Later,User,Official}
 sealed class Record{
  internal string[] User;
  internal Resolution Decision;
  internal string Date;
 }
 internal sealed class Candidate{
  internal string Id,Season;
  internal string[] Official;
  internal KeyValuePair<string,string[]>[] Options;
  internal int Selected;
  internal bool Touched;
  internal string Date;
  internal void Choose(Resolution decision,int selected){
   Selected=selected;Decision=decision;Touched=true;
   Date=DateTime.Now.ToString("yyyy-MM-dd HH:mm",System.Globalization.CultureInfo.InvariantCulture);
  }
  internal Resolution Decision;
 }
 static bool Similar(string[] a,string[] b){
  return (a[6]==b[6]||Goal.Id(a)==Goal.Id(b))&&a[1].Trim()==b[1].Trim()&&a[2].Trim()==b[2].Trim()&&
   (a[3].Trim()==b[3].Trim()||!String.IsNullOrWhiteSpace(a[4])&&a[4].Trim()==b[4].Trim());
 }
 sealed class Reviews{
  internal readonly Dictionary<string,Record> History=new Dictionary<string,Record>();
  internal readonly HashSet<string> Pending=new HashSet<string>();
  internal readonly Dictionary<string,HashSet<string>> Separate=new Dictionary<string,HashSet<string>>();
  internal Reviews Copy(){
   var copy=new Reviews();copy.Pending.UnionWith(Pending);
   foreach(var pair in History)copy.History.Add(pair.Key,pair.Value);
   foreach(var pair in Separate)copy.Separate.Add(pair.Key,new HashSet<string>(pair.Value));
   return copy;
  }
  internal bool Kept(string id,string key){return Separate.ContainsKey(id)&&Separate[id].Contains(key);}
  internal void Keep(string id,string key){
   if(!Separate.ContainsKey(id))Separate.Add(id,new HashSet<string>());
   Separate[id].Add(key);
  }
  internal void Save(XElement doc,List<string> keys){
   var ids=new HashSet<string>(keys);
   var body=new XElement("review");
   foreach(string id in Pending.Where(id=>!ids.Contains(id)))body.Add(new XElement("pending",new XAttribute("id",id)));
   foreach(var p in Separate.Where(p=>ids.Contains(p.Key)))foreach(string local in p.Value.Where(ids.Contains))
    body.Add(new XElement("separate",new XAttribute("id",p.Key),new XAttribute("local",local)));
   foreach(var pair in History.Where(p=>ids.Contains(p.Key))){
    var entry=pair.Value;
    body.Add(new XElement("choice",new XAttribute("id",pair.Key),new XAttribute("state",entry.Decision),
     new XAttribute("date",entry.Date??""),String.Join("\t",entry.User.Skip(1))));
   }
   if(body.HasElements)doc.Add(body);
  }
 }
 Reviews reviews=new Reviews();
 void ReadReviews(XElement doc){
  foreach(var e in doc.Elements("review").Elements()){
   string id=(string)e.Attribute("id"),key=(string)e.Attribute("local");
   if(String.IsNullOrEmpty(id))throw new InvalidDataException(Assets.T("Review540"));
   if(e.Name=="choice"){
    Resolution state;
    if(!Enum.TryParse((string)e.Attribute("state"),out state)||!Enum.IsDefined(typeof(Resolution),state))
     throw new InvalidDataException(Assets.T("Review541"));
    var row=("0\t"+e.Value).Split('\t');
    Validate(new List<string[]>{row},new List<string>{id});
    reviews.History.Add(id,new Record{Decision=state,Date=(string)e.Attribute("date"),User=row});
   }
   if(e.Name=="pending")reviews.Pending.Add(id);
   if(e.Name=="separate"&&!String.IsNullOrEmpty(key))reviews.Keep(id,key);
  }
 }
 internal bool Revisit(Action<List<Candidate>> review){
  if(stock==null)return false;
  var plan=Plan(stock,new List<string>(),review,true);
  if(plan==null)return false;
  SeasonArchive.Review(Dir,plan);return true;
 }
}

partial class Guide {
#region CZN-Achievements
 void ReviewTasks(){
  if(!ReadyForUpdate())throw new InvalidOperationException(Assets.T("Review542"));
  bool shown=false;
  if(season.Revisit(items=>{shown=true;ReviewCandidates(items);})){
   LoadChoiceLog();ReloadLists();ShowSeason();Configure(panel);status.Text=Assets.T("Review543")+SyncState();
  }else status.Text=shown?Assets.T("Review544"):Assets.T("Review545");
 }
#endregion
 void ReviewCandidates(List<SeasonBook.Candidate> items){
  using(var form=ReviewDialog(items))form.ShowDialog(this);
 }
}
