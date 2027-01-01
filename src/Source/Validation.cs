using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class TaskBook {
 public static readonly string[] Header={Assets.G("Validation027"),Assets.G("Validation028"),Assets.G("Validation029"),Assets.G("Validation030"),Assets.G("Validation031"),Assets.G("Validation032"),Assets.G("Validation033"),Assets.G("Validation034")};
 public static readonly string[] Categories={Assets.G("Validation029"),Assets.G("Core025"),Assets.G("Validation035"),Assets.G("Validation036")};
 internal static bool IsCompletion(string key){
  return key.EndsWith(Assets.G("completionTitle")+Assets.G("Core018"),StringComparison.Ordinal)||key.EndsWith(Recognizer.Key(Header[3])+Assets.G("Core018"),StringComparison.Ordinal);
 }
 // Preserve the signed catalog and custom text. Translate unedited conditions only.
 internal static string[] ForDisplay(string[] row){
  string condition=row[4].Replace(Assets.G("Validation038"),Header[3]).Replace(Assets.G("completionTitle"),Header[3]);
  if(condition==row[4])return row;
  var copy=row.ToArray();copy[4]=condition;return copy;
 }
 public static void Validate(string[] a,HashSet<string> seen,string msg){
  Require(a.Length==Header.Length&&Categories.Contains(a[6]),msg+Assets.T("Validation754"));
  Require(a[3]!=""&&a[4]!="",msg+Assets.T("Validation755"));
  if(Goal.Area(a))Require(Recognizer.Key(a[1]).Length>=2&&Recognizer.Key(a[2]).Length>=2,msg+Assets.T("Validation756"));
  else Require(a[2]==""&&a[5]=="",msg+Assets.T("Validation757"));
  Require(a[2].IndexOfAny(new[]{'|','+'})<0&&(a[5]==""||a[5].Split('|','+').All(v=>Recognizer.Key(v).Length>=2)),msg+Assets.T("Validation758"));
  if(Bundle.Has(a)){
   var children=Bundle.Names(a);
   Require(children.All(v=>v!=""&&v!=a[3]),msg+Assets.T("Validation759"));
   var named=children.Where(v=>!Bundle.Locked(v)).ToList();
   Require(named.Distinct().Count()==named.Count,msg+Assets.T("Validation760"));
  }
  Require(seen.Add(Goal.Id(a)),msg+Assets.T("Validation761"));
 }
 static void Require(bool valid,string error){if(!valid)throw new InvalidDataException(error);}
}
