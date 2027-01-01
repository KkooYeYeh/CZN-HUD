using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Windows.Forms;
using System.Threading;

sealed class Package {
 public string Code,Name;
 public Dictionary<string,string[]> Items=new Dictionary<string,string[]>();
 static void CheckName(string name){
  if(String.IsNullOrWhiteSpace(name)||name.Trim()!=name||name.StartsWith(".")||name.EndsWith(".")||
    !Regex.IsMatch(name,@"\A[가-힣A-Za-z0-9_. -]{1,36}\z")||Regex.IsMatch(name,@"^(CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase))
   throw new InvalidDataException(Assets.T("Package527"));
 }
 public string Version,Sample="";
 public string[] Answers=new string[0];
 public int[] Tiles=Assets.Game.tileDefaults;
 public bool Meals;
 public int[] BadgeRule;
 public readonly Dictionary<string,string> Clues=new Dictionary<string,string>();
 internal static Package FromArchive(string file){
  var meta=SeasonArchive.Describe(file);
  return meta.format==2?Open(SeasonArchive.ReadList(file,meta)):null;
 }
 internal static Package ReadFile(string file){return Open(ReadBytes(file));}
 internal static byte[] ReadBytes(string file){
  if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0||new FileInfo(file).Length>32000000)throw new InvalidDataException(file);
  return File.ReadAllBytes(file);
 }
 internal static Package Unused(string file){
  var p=ReadFile(SeasonArchive.ListPath(file));
  if(p.Version==null)throw new InvalidDataException(Assets.T("Package528"));
  return p;
 }
 void Profile(XElement doc){
  Version=(string)doc.Attribute("version");
  System.Version v;
  if(!System.Version.TryParse(Version,out v)||v.Build<0||v.Revision>=0||v.ToString()!=Version)throw new InvalidDataException(Assets.T("Package529"));
  var rules=doc.Elements("rules").Single();
  Meals=(bool?)rules.Attribute("meals")??false;
  if(rules.Attribute("badgeRule")!=null){
   BadgeRule=rules.Attribute("badgeRule").Value.Split(',').Select(Int32.Parse).ToArray();
   if(BadgeRule.Length!=7||BadgeRule.Any(x=>x< -1024||x>1024))throw new InvalidDataException("badgeRule");
  }
  Tiles=((string)rules.Attribute("tiles")??"").Split(',').Select(Int32.Parse).ToArray();
  if(Tiles.Length!=3||Tiles.Any(i=>!Assets.Game.tileKinds.Contains(i)))throw new InvalidDataException(Assets.T("Package530"));
  foreach(var child in rules.Elements()){
   if(child.HasElements||child.Value.Length>4096)throw new InvalidDataException(Assets.T("Package531"));
   if(child.Name=="clue"){
    string chaos=(string)child.Attribute("chaos"),room=(string)child.Attribute("room");
    if(!Items.Values.Any(a=>a[1]==chaos&&a[2]==room))throw new InvalidDataException(Assets.T("Package532"));
    Clues.Add(chaos+"\t"+room,child.Value);
   }else if(child.Name=="example"){
    Sample=(string)child.Attribute("room")??"";Answers=child.Value.Split('|');
   }else throw new InvalidDataException(Assets.T("Package533"));
  }
 }
 internal static string Digest(byte[] bytes){
  using(var stream=new MemoryStream(bytes))return Updater.Hash(stream);
 }
 public static Package Open(byte[] bytes){
  if(bytes==null||bytes.Length>32000000)throw new InvalidDataException(Assets.T("SeasonFiles586"));
  XElement doc;
  using(var reader=XmlReader.Create(new MemoryStream(bytes),new XmlReaderSettings{CloseInput=true,DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=32000000}))
   doc=XElement.Load(reader);
  var p=new Package{Code=(string)doc.Attribute("season"),Name=(string)doc.Attribute("name")};
  if(doc.Name!="catalog"||(string)doc.Attribute("format")!="2"||!Regex.IsMatch(p.Code??"",@"\A(S[0-9]{2,}|[a-f0-9]{32})\z"))throw new InvalidDataException(Assets.T("Package534"));
  CheckName(p.Name);
  foreach(var row in doc.Elements()){
   if(row.Name=="rules")continue;
   if(row.Name!="task"||row.HasElements)throw new InvalidDataException(Assets.T("Package535"));
   p.Items.Add((string)row.Attribute("id"),("0\t"+row.Value).Split('\t'));
  }
  if(p.Items.Count==0)throw new InvalidDataException(Assets.T("Package536"));
  SeasonBook.Validate(p.Items.Values.ToList(),p.Items.Keys.ToList());
  p.Profile(doc);
  return p;
 }
}

