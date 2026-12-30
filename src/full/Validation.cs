using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class TaskBook {
 public static readonly string[] Header={"상태","카오스","미확인 구역","도전과제","조건","인식 단서","분류","하위 과제"};
 public static readonly string[] Categories={"미확인 구역","전투","누적","기타"};
 public static readonly string TsvHeader="완료\t"+String.Join("\t",Header.Skip(1));
 public static string[] Normalize(string[] a){
  if(a.Length==6)a=a.Concat(new[]{Categories[0]}).ToArray();
  return a.Length==7?a.Concat(new[]{""}).ToArray():a;
 }
 public static void Validate(string[] a,HashSet<string> seen,string msg){
  Require(a.Length==Header.Length&&Categories.Contains(a[6]),msg+"분류를 미확인 구역, 전투, 누적, 기타 중에서 선택하세요.");
  Require(a[3]!=""&&a[4]!="",msg+"과제명과 조건을 입력하세요.");
  if(Goal.Area(a))Require(Recognizer.Key(a[1]).Length>=2&&Recognizer.Key(a[2]).Length>=2,msg+"미확인 구역 과제는 카오스와 구역을 두 글자 이상 입력하세요.");
  else Require(a[2]==""&&a[5]=="",msg+"미확인 구역 외의 과제는 구역과 인식 단서를 비워 주세요.");
  Require(a[2].IndexOfAny(new[]{'|','+'})<0&&(a[5]==""||a[5].Split('|','+').All(v=>Recognizer.Key(v).Length>=2)),msg+"대체 표현은 인식 단서에 두 글자 이상으로 입력하세요.");
  if(Bundle.Has(a)){
   var children=Bundle.Names(a);
   Require(children.All(v=>v!=""&&v!=a[3]),msg+"하위 과제 이름과 구분 기호를 확인하세요.");
   var named=children.Where(v=>!Bundle.Locked(v)).ToList();
   Require(named.Distinct().Count()==named.Count,msg+"같은 묶음에 중복된 하위 과제가 있습니다.");
  }
  Require(seen.Add(Goal.Id(a)),msg+"같은 카오스와 구역에 과제명이 중복됩니다.");
 }
 static void Require(bool valid,string error){if(!valid)throw new InvalidDataException(error);}
}
