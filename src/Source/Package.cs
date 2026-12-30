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
   throw new InvalidDataException("시즌 이름이 올바르지 않습니다.");
 }
 public static Package Open(byte[] bytes){
  XElement doc;
  using(var reader=XmlReader.Create(new MemoryStream(bytes),new XmlReaderSettings{CloseInput=true,DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=32000000}))
   doc=XElement.Load(reader);
  var p=new Package{Code=(string)doc.Attribute("season"),Name=(string)doc.Attribute("name")};
  if(doc.Name!="catalog"||(string)doc.Attribute("format")!="1"||!Regex.IsMatch(p.Code??"",@"\A(S[0-9]{2,}|[a-f0-9]{32})\z"))throw new InvalidDataException("지원하지 않는 목록 파일입니다.");
  CheckName(p.Name);
  foreach(var row in doc.Elements()){
   if(row.Name!="task"||row.HasElements)throw new InvalidDataException("과제 형식을 확인하세요.");
   p.Items.Add((string)row.Attribute("id"),("0\t"+row.Value).Split('\t'));
  }
  if(p.Items.Count==0)throw new InvalidDataException("목록이 비어 있습니다.");
  SeasonBook.Validate(p.Items.Values.ToList(),p.Items.Keys.ToList());
  return p;
 }
}

