using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Globalization;
using Windows.Storage.Streams;

[assembly:System.Reflection.AssemblyTitle(Edition.Name)]
[assembly:System.Reflection.AssemblyProduct(Edition.Name)]
#if ACHV
[assembly:System.Reflection.AssemblyVersion(Edition.Achv+".0")]
#elif !FULL
[assembly:System.Reflection.AssemblyVersion(Edition.Navi+".0")]
#endif
class Line {
 public string Text; public Rectangle Box;
 public Line(string t,Rectangle b){Text=t;Box=b;}
}
class OcrReadException:Exception {
 public OcrReadException(Exception cause):base(cause.Message,cause){}
}
static class Recognizer {
 static OcrEngine KoreanEngine(){return OcrEngine.TryCreateFromLanguage(new Language("ko"));}
 internal static bool HasKoreanOcr(){return KoreanEngine()!=null;}
 public static string Key(string text){return Regex.Replace(text.ToLowerInvariant(),"[^가-힣a-z0-9]","");}
 // The toast has a violet strip to the right of the two lines. Avoid running OCR on ordinary frames.
 public static bool HasToast(Bitmap frame){
  if(Math.Abs((double)frame.Width/frame.Height-16.0/9)>.04)return false;
  int violet=0;
  for(int y=1090;y<1200;y+=10)for(int x=1560;x<1750;x+=10){
   Color c=frame.GetPixel(x*frame.Width/2560,y*frame.Height/1440);
   if(c.B>125&&c.B>c.G+48&&c.B>c.R+25&&c.R>=c.G-10)violet++;
  }
  return violet>=65;
 }
 public static string TitleKey(string value){return Regex.Replace(value.Normalize(NormalizationForm.FormKC),@"\s+","");}
 public static string Toast(Bitmap frame){
  if(!HasToast(frame))return "";
  using(var area=new Bitmap(690,121,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(area)){
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(frame,new Rectangle(0,0,690,121),1070f*frame.Width/2560,1083f*frame.Height/1440,690f*frame.Width/2560,121f*frame.Height/1440,GraphicsUnit.Pixel);
   }
   var lines=ReadRaw(area);
   if(lines.Count!=2||!Key(lines[0].Text).EndsWith("도전과제완료",StringComparison.Ordinal))return "";
   return lines[1].Text.Trim();
  }
 }
 static List<Line> ReadRaw(Bitmap source){
  try{return ReadKorean(source);}
  catch(Exception e){throw new OcrReadException(e);}
 }
 static List<Line> ReadKorean(Bitmap source){
  var engine=KoreanEngine();
  if(engine==null)throw new Exception("윈도우 언어 설정에서 한국어 문자 인식 기능을 설치하세요.");
  double ratio=Math.Min(2000.0/source.Width,1400.0/source.Height);ratio=Math.Min(1.45,ratio);
  int w=Math.Max(2,(int)(source.Width*ratio)),h=Math.Max(2,(int)(source.Height*ratio));
  using(var b=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(b)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(source,new Rectangle(0,0,w,h));}
   var bytes=new byte[w*h*4];var bd=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
   try{Marshal.Copy(bd.Scan0,bytes,0,bytes.Length);}finally{b.UnlockBits(bd);}
   long sum=0;int samples=0;for(int j=0;j<bytes.Length;j+=256){sum+=bytes[j+1];samples++;}
   bool invert=sum<samples*130;
   for(int j=0;j<bytes.Length;j+=4){
    int v=(bytes[j]*29+bytes[j+1]*150+bytes[j+2]*77)>>8;
    if(invert)v=255-v;
    byte value=(byte)Math.Max(0,Math.Min(255,((v-128)*13/10)+128));
    bytes[j]=bytes[j+1]=bytes[j+2]=value;bytes[j+3]=255;
   }
   using(var sw=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore))
   using(var writer=new DataWriter()){
    writer.WriteBytes(bytes);sw.CopyFromBuffer(writer.DetachBuffer());
    var op=engine.RecognizeAsync(sw);
    var watch=System.Diagnostics.Stopwatch.StartNew();
    while(op.Status==Windows.Foundation.AsyncStatus.Started){if(watch.ElapsedMilliseconds>12000){op.Cancel();throw new Exception("문자 인식 시간 초과");}System.Threading.Thread.Sleep(20);}
    var result=op.GetResults();var list=new List<Line>();
    foreach(var line in result.Lines){
     Rectangle rect=Rectangle.Empty;
     foreach(var word in line.Words){
      var r=word.BoundingRect;var a=new Rectangle((int)(r.X/ratio),(int)(r.Y/ratio),(int)(r.Width/ratio)+1,(int)(r.Height/ratio)+1);
      rect=rect.IsEmpty?a:Rectangle.Union(rect,a);
     }
     if(!rect.IsEmpty)list.Add(new Line(line.Text,rect));
    }
    return list;
   }
  }
 }
 public static bool IsList(List<Line> lines){return lines.Any(l=>Key(l.Text)=="카오스규명")||lines.Count(l=>Key(l.Text).StartsWith("미확인구역"))>=2;}
 // Only the event title and narration are needed. No recognition of outcomes or option labels.
 // Normalize just the OCR strip, retaining source coordinates for file and live mode.
 public static List<Line> Header(Bitmap b,List<string[]> rules=null){
  var first=ReadBand(b);
  if(rules==null||rules.Count==0||Excluded(first)||Region(first,b.Size,rules,false)!="")return first;
  bool hasHeader=first.Any(l=>l.Box.X<b.Width*.25&&Key(l.Text).Length>=2);
  if(!hasHeader&&!Cards(b)&&!first.Any(l=>l.Box.X>=b.Width*.25&&Key(l.Text).Length>=10))return first;
  int width=b.Width>=2150||b.Width<1750?1920:1600;
  int height=(int)Math.Round(b.Height*(double)width/b.Width);
  if(height<40||height>2400)return first;
  int top=(int)(height*.165),bottom=(int)(height*.15);
  // Use the same sampling grid as a full frame resize, without a full frame allocation.
  using(var band=new Bitmap(width,bottom,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(band))g.DrawImage(b,new Rectangle(0,-top,width,height));
   var retry=ReadRaw(band);
   foreach(var l in retry){
    var r=l.Box;
    l.Box=new Rectangle(r.X*b.Width/width,(r.Y+top)*b.Height/height,
                        Math.Max(1,r.Width*b.Width/width),Math.Max(1,r.Height*b.Height/height));
   }
   if(Excluded(retry))return first;
   if(Region(retry,b.Size,rules,false)!="")return retry;
   // Reconcile OCR readings of this frame only, never across visits.
   foreach(var l in retry)if(!first.Any(a=>Key(a.Text)==Key(l.Text)))first.Add(l);
  }
  if(Region(first,b.Size,rules)!="")return first;
  // Portrait events place the text at left below the title. Keep the bottom
  // options out of the OCR crop and avoid reading this area on unrelated frames.
  bool scope=rules.Select(a=>a[1]).Distinct().Any(s=>first.Any(l=>l.Box.X<b.Width*.23&&Key(l.Text).Contains(Key(s))));
  if(scope||Cards(b)){
   var rect=new Rectangle((int)(b.Width*.04),(int)(b.Height*.294),(int)(b.Width*.35),(int)(b.Height*.42));
   if(rect.Width>=32&&rect.Height>=32)using(var crop=b.Clone(rect,PixelFormat.Format32bppArgb)){
    foreach(var l in ReadRaw(crop)){l.Box.Offset(rect.Location);first.Add(l);}
   }
  }
  return first;
 }
 static List<Line> ReadBand(Bitmap b){
  Rectangle rect=new Rectangle(0,(int)(b.Height*.165),b.Width,(int)(b.Height*.15));
  using(var crop=b.Clone(rect,PixelFormat.Format32bppArgb)){
   var list=ReadRaw(crop);
   foreach(var line in list)line.Box.Offset(rect.Location);
   if(!list.Any(l=>l.Box.X<b.Width*.23 && Key(l.Text).Length>=3)){
    var roi=new Rectangle((int)(b.Width*.058),(int)(b.Height*.19),(int)(b.Width*.19),(int)(b.Height*.091));
    using(var title=b.Clone(roi,PixelFormat.Format32bppArgb))foreach(var l in ReadRaw(title)){l.Box.Offset(roi.Location);list.Add(l);}
   }
   return list;
  }
 }
 // Only the effect text belongs to a reward. Keep each choice separate.
 public static string[] ReadChoices(Bitmap b){string[] ignore;return ReadChoices(b,false,out ignore);}
 // A card has two bright horizontal runs around its center notch. Read the label
 // separately from effects so item recognition cannot match a name in the title.
 // A selected card moves up by 88 pixels at 1440p. Require a complete row
 // and a check mark, not just a bright spot or a mouse hover.
 // White strokes of "계속 진행", sampled in 4px cells at 2560x1440.
 // Check the orange fill and play icon first. Works on the bottom strip or the full frame.
 static readonly string[] continueText={
  "..............#...............#....#..#...",
  ".###.#..#.....#.........####..#..####.#.#.",
  "...###..#...#####........#....#...##..###.",
  "...#.#..#..#.....#.......##...#..##.#.#.#.",
  "...#.#.##.....#.........##.#..#..##.#.#.#.",
  "..#..#..#..########....##...#.#....#......",
  "..#..#..#.....................#.....####..",
  ".#...#..#...######.......#.........#....#.",
  ".....#..#........#.......#.........#....#.",
  ".................#.......######.....####.."
 };
 public static bool ContinueButton(Bitmap bottom,int height){
  int top=height-bottom.Height;
  if(height<540||top>height*1260/1440||Math.Abs((double)bottom.Width/height-16.0/9)>.04)return false;
  Func<int,int,Color> at=(x,y)=>bottom.GetPixel(x*bottom.Width/2560,y*height/1440-top);
  int orange=0,icon=0;
  for(int y=1286;y<=1354;y+=34)for(int x=2060;x<=2470;x+=40){
   var p=at(x,y);
   if(p.R>190&&p.R>p.G+40&&p.G>p.B+42)orange++;
  }
  if(orange<24)return false;
  for(int i=0;i<=32;i+=4){
   int dy=21-i*3/5;
   if(at(2084,1303+i).B>140)icon++;
   if(at(2085+i,1319-dy).B>140)icon++;
   if(at(2085+i,1319+dy).B>140)icon++;
  }
  if(icon<14)return false;
  int hits=0,extra=0;
  for(int y=0;y<continueText.Length;y++)for(int x=0;x<continueText[y].Length;x++){
   int px=2290+x*4,py=1300+y*4;
   int blue=at(px+1,py+1).B+at(px+3,py+1).B+at(px+1,py+3).B+at(px+3,py+3).B;
   if(blue>=560){if(continueText[y][x]=='#')hits++;else extra++;}
  }
  return hits>=89&&extra<=60;
 }
 public static int ChoiceTop(int h){return h*1260/1440;}
 public static int ChoiceMark(Bitmap bottom,int height,out int count){
  int top=height-bottom.Height;
  Func<int,int,Color> at=(x,y)=>bottom.GetPixel(x*bottom.Width/2560,y*height/1440-top);
  Func<int,int,bool> edge=(center,y)=>{
   int hits=0;
   for(int dx=-260;dx<=260;dx+=40){
    if(Math.Abs(dx)<40)continue;
    if(at(center+dx,y-12).G>150)continue;
    for(int dy=-4;dy<=4;dy+=2){
     var p=at(center+dx,y+dy);
     if(p.R>166&&p.G>166&&p.B>166){hits++;break;}
    }
   }
   return hits>=9;
  };
  count=0;
  foreach(var xs in new[]{new[]{612,1280,1948},new[]{946,1614}}){
   int raised=-1;bool valid=true;
   for(int i=0;i<xs.Length;i++){
    int x=xs[i];
    if(edge(x,1380))continue;
    if(raised>=0||!edge(x,1292)){valid=false;break;}
    int gold=0;
    for(int dx=-26;dx<=26;dx+=4){
     int y=1382-Math.Abs(dx+6)*11/10;
     for(int j=-4;j<=4;j+=2){
      var p=at(x+dx,y+j);
      if(p.R>213&&p.G>203&&p.R-p.B>17){gold++;break;}
     }
    }
    if(gold<10){valid=false;break;}
    raised=i;
   }
   if(valid){count=xs.Length;return raised;}
  }
  return -1;
 }
 static int[] Centers(Bitmap b){
  var best=new List<int>();
  for(int y=1376;y<=1384;y+=2){
   var runs=new List<int>();int start=-1;
   for(int x=0;x<2560;x+=5){
    Color p=b.GetPixel(x*b.Width/2560,y*b.Height/1440);
    if(p.R>165&&p.G>165&&p.B>165){if(start<0)start=x;}
    else if(start>=0){if(x-start>=170&&x-start<=315)runs.Add((start+x)/2);start=-1;}
   }
   var centers=new List<int>();
   for(int j=1;j<runs.Count;j++)if(Math.Abs(runs[j]-runs[j-1]-320)<45){
    int center=(runs[j]+runs[j-1])/2;
    if(center>=300&&center<=2260)centers.Add(center);j++;
   }
   if(centers.Count>best.Count)best=centers;
   if(best.Count==3)break;
  }
  if(best.Count==2&&Math.Abs(best[0]-946)<45&&Math.Abs(best[1]-1614)<45)return new[]{946,1614};
  return new[]{612,1280,1948};
 }
 public static string[] ReadChoices(Bitmap b,bool capture,out string[] names){
  int count;int mark=ChoiceMark(b,b.Height,out count);
  var centers=count==2?new[]{946,1614}:count==3?new[]{612,1280,1948}:Centers(b);
  var keys=new string[centers.Length];names=capture?new string[keys.Length]:null;
  for(int i=0;i<keys.Length;i++){
   int x=(centers[i]-280)*b.Width/2560,dy=i==mark?88:0;
   if(capture){
    var title=new Rectangle(x,(1120-dy)*b.Height/1440,586*b.Width/2560,56*b.Height/1440);
    using(var part=b.Clone(title,PixelFormat.Format32bppArgb))
     names[i]=String.Join(" ",ReadRaw(part).Select(l=>l.Text.Trim())).Trim();
   }
   var rect=new Rectangle(x,(1176-dy)*b.Height/1440,
    588*b.Width/2560,160*b.Height/1440);
   using(var part=b.Clone(rect,PixelFormat.Format32bppArgb))
    keys[i]=Key(String.Join("",ReadRaw(part).Select(l=>l.Text)));
  }
  return keys;
 }
 public static int ChoiceStamp(Bitmap b){
  // Sample bright glyphs, ignoring most of the animated background.
  int h=17;
  for(int y=1130;y<1336;y+=8)for(int x=335;x<2250;x+=9){
   Color p=b.GetPixel(x*b.Width/2560,y*b.Height/1440);
   h=unchecked(h*31+((p.R>185&&p.G>116||p.B>193&&p.G>117)?1:0));
  }
  return h;
 }
 public static bool Cards(Bitmap b){return Cards(b,b.Height);}
 public static bool Cards(Bitmap b,int fullHeight){
  // Bright bottom edge of the option panels, sampled at normalized coordinates.
  int offset=fullHeight-b.Height;
  for(int y=(int)(fullHeight*.953)-offset;y<=(int)(fullHeight*.963)-offset;y++){
   if(y<Math.Max(3,fullHeight/120)||y>=b.Height)continue;
   int run=0;
   for(int i=0;i<240;i++){
    var p=b.GetPixel((i+8)*b.Width/256,y);
    if(p.R>183&&p.G>183&&p.B>183&&b.GetPixel((i+8)*b.Width/256,y-Math.Max(3,fullHeight/120)).G<140){if(++run>=19)return true;}else run=0;
   }
  }
  return false;
 }
 // Keys are scoped to the installed campaign. An exact area must exist in
 // the active list. Alternatives are OR, the terms in each alternative are AND.
 // The remaining cues are conservative candidates from achievement conditions.
 internal static readonly Dictionary<string,string> StoryClues=new Dictionary<string,string>{
  {"달콤한 유혹","인간의모습+열매+유혹한다|밀렵꾼+열매+나무"},
  {"뿌리 내린 정원사","정원사+식물+한송이|정원사+손님+꽃한송이|정원사+푸른꽃|정원사+붉은꽃"},
  {"아낌없이 주는","밀렵꾼+새싹+정령|정령+새싹+줄지어|밀렵꾼+새싹+쓰러"},
  {"사위어 가는 불씨","저지선+정령|저지선+오염|작은정령+불씨+오염"},
  {"삼켜진 자리","정령+삼켜진자리|정령+삼켜+노랫소리|기계+마지막단계|기계+열세번째+절차"},
  {"수상한 솥단지","솥단지+자국|솥아래+검은자국|솥단지+수상한|솥밑+검은자국"},
  {"숲을 품은 둥지","둥지+구체+일행|둥지+숲의기운|둥지+숲을품|둥지+숲의시작"},
  {"숲의 순환","작은정령+악령+분해|작은정령+쓰러진악령|정령+악령+분해하"},
  {"숲의 요리사","밀렵꾼+흙에+심긴|밀렵꾼+흙더미|흙더미+작은악령|흙에+심긴+악령|에테아+악령+협조|요리사+밀렵꾼"},
  {"신목의 뿌리","신목+피난|신목+행렬|신목+쇠약|신목+생명의힘|신목+되살아+정령"},
  {"연구자의 야영지","연구자+야영지|연구자+떠날+남을|오염측정기+기록|에테아+정화장치|정화효율+기록표"},
  {"자연의 선택","대리자+불씨|대리자+굴레|불씨+계승+미숙"},
  {"작은 나무","어린숲지기+새싹+밀렵꾼|숲의길라잡이+가리키|길라잡이+작은나무|서툰+대리자+오염|대리자+오염+걷어내"},
  {"잠식된 문명","요새+악령|이동식요새+껍데기|요새+운전법|악령+운전법"}
 };
 static bool MatchesStory(string alternatives,List<string> body){
  foreach(string option in alternatives.Split('|')){
   if(!option.Contains("+"))continue;
   var terms=option.Split('+').Select(Key).Distinct().ToArray();
   if(terms.Length<2||terms.Any(t=>t.Length<2))continue;
   if(terms.All(t=>body.Any(line=>line.Contains(t))))return true;
  }
  return false;
 }
 static bool Excluded(List<Line> lines){
  return IsList(lines)||lines.Any(l=>Key(l.Text).Contains("주간진척도")||Key(l.Text).StartsWith("미확인구역")&&Key(l.Text).Contains("에서"));
 }
 public static string Region(List<Line> lines,Size size,List<string[]> rules,bool allowStory=true){
  if(size.Height<=0||size.Width<=0||Excluded(lines))return "";
  var upper=lines.Where(l=>l.Box.Y>=size.Height*.16&&l.Box.Y<size.Height*.285).ToList();
  var title=upper.Where(l=>l.Box.X<size.Width*.23).Select(l=>Key(l.Text)).ToList();
  var local=rules.Where(Goal.Local).ToList();
  var found=new HashSet<string>();
  foreach(var row in local){
   foreach(string alias in (row[2]+"|"+row[5]).Split('|')){
    if(alias.Contains("+"))continue;
    var term=Key(alias);
    if(term.Length>=2&&title.Any(k=>k.Contains(term))){found.Add(row[2]);break;}
   }
  }
  if(found.Count>0||!allowStory)return found.Count==1?found.First():"";
  var body=lines.Where(l=>
    (l.Box.Y>=size.Height*.16&&l.Box.Y<size.Height*.285&&l.Box.X>=size.Width*.23&&l.Box.X<size.Width*.82)||
    (l.Box.Y>=size.Height*.29&&l.Box.Y<size.Height*.72&&l.Box.X>=size.Width*.035&&l.Box.X<size.Width*.395))
    .Select(l=>Key(l.Text)).Where(k=>k.Length>=2).Distinct().ToList();
  if(body.Count==0)return "";
  var scopes=local.Select(a=>a[1]).Distinct().Where(s=>title.Any(k=>k.Contains(Key(s)))).ToList();
  if(scopes.Count>1)return "";
  foreach(var group in local.GroupBy(a=>new{Scope=a[1],Name=a[2]})){
   if(scopes.Count==1&&group.Key.Scope!=scopes[0])continue;
   string defaults;
   bool builtin=group.Key.Scope=="파종된 진화"&&StoryClues.TryGetValue(group.Key.Name,out defaults)&&MatchesStory(defaults,body);
   if(builtin||group.Select(a=>a[5]).Distinct().Any(clue=>MatchesStory(clue,body))){
    if(found.Count>0)return "";
    found.Add(group.Key.Name);
   }
  }
  return found.Count==1?found.First():"";
 }
}
// Relations are scoped to the current season. A name is never resolved by OCR similarity.
sealed class Bundle {
 public string[] Parent;
 public string[] Slots;
 public string[][] Members;
 public static bool Has(string[] r){return r.Length>7&&!String.IsNullOrWhiteSpace(r[7]);}
 public static string[] Names(string[] r){return r[7].Split('|').Select(s=>s.Trim()).ToArray();}
 public static bool Locked(string s){return Regex.IsMatch(s,@"^미공개(?:\(\d+일\))?$");}
 public static List<Bundle> Read(List<string[]> rules){
  var byName=rules.ToLookup(a=>a[3]);
  var list=new List<Bundle>();
  foreach(var r in rules.Where(Has)){
   var b=new Bundle{Parent=r,Slots=Names(r)};
   b.Members=b.Slots.Select(name=>{
    if(Locked(name))return null;
    var possible=byName[name].Where(a=>r[1]==""||a[1]==r[1]||a[1]=="").Take(2).ToArray();
    return possible.Length==1?possible[0]:null;
   }).ToArray();
   list.Add(b);
  }
  return list;
 }
 public int Done{get{return Members.Count(a=>a!=null&&a[0]=="1");}}
 public bool Unresolved{get{return Slots.Where((s,i)=>!Locked(s)&&Members[i]==null).Any();}}
 public string Progress{get{return Done+"/"+Slots.Length+(Unresolved?" · 연결 확인":"");}}
 public string Caption{get{return Parent[3]+" "+Progress;}}
 public static string Hint(string[] row,List<Bundle> list){
  if(row[0]=="1")return "";
  return String.Join(" · ",list.Where(b=>b.Parent[0]=="0"&&b.Members.Contains(row)).Select(b=>b.Caption));
 }
 public override string ToString(){return (Parent[0]=="1"?"[완료] ":"")+Caption;}
 public string Detail(){
  var lines=new List<string>{Caption+"   ·   "+(Parent[0]=="1"?"완료 저장됨":"미완료"),
   Regex.Replace(Parent[4],@"\s*\(확인 당시 [\d,]+/[\d,]+\)$",""),""};
  for(int i=0;i<Slots.Length;i++){
   var a=Members[i];
   string state=a==null?(Locked(Slots[i])?"잠금":"연결 확인"):a[0]=="1"?"완료":"미완료";
   string where=a==null?"":Goal.Local(a)?"   ·   "+a[2]:"   ·   "+a[6];
   lines.Add((i+1)+".  ["+state+"]  "+Slots[i]+where);
   if(a!=null&&a[0]=="0")lines.Add("       "+a[4]);
  }
  if(Done==Slots.Length&&Parent[0]=="0")lines.Add("\r\n하위 과제를 모두 완료했습니다. 게임에서 묶음 달성을 확인한 뒤 따로 저장하세요.");
  if(Slots.Any(Locked))lines.Add("\r\n미공개 항목은 아직 이름이 등록되지 않았습니다.");
  if(Unresolved)lines.Add("\r\n과제명과 카오스를 확인하세요. 누락되거나 이름이 겹친 항목은 완료 수에서 제외했습니다.");
  return String.Join("\r\n",lines);
 }
}
sealed class RewardHint {
 public const int MaxLines=2;
 public int Choice;
 public string Kind,Item,Name,Group="",Detail="";
 public string Caption{get{
  if(Group!="")return Choice+"번   "+Group+" 과제  ·  "+Name+"   —   "+Detail;
  return Choice+"번   "+Kind+" ["+Item+"]   →   "+Name+"   ·   미완료";
 }}
 static readonly Regex Target=new Regex(@"(?:^|\s)(장비|카드)\s+(?:\[([^\]]+)\]|([가-힣A-Za-z0-9 ]+?))\s+획득(?:$|[\s,.(])");
 static readonly Regex Collection=new Regex(@"(?:^|\s)(장비|카드)\s+(?:모두|전부|전체)\s+획득");
 static bool Shared(string[] row){return Goal.Area(row)&&!Goal.Local(row);}
 static bool Deferred(string[] row){
  return row[3]=="위험한 변수"||Recognizer.Key(row[4]).Contains("재해등급");
 }
 // Opt-in effect cues in the existing clue cell. Never reuse a room alias or
 // combine keywords from different choices.
 static bool Effect(string clue,string key){
  foreach(string part in clue.Split('|')){
   if(!part.StartsWith("선택지:",StringComparison.Ordinal))continue;
   if(part.Substring(4).Split('+').Select(Recognizer.Key).All(s=>s.Length>=2&&key.Contains(s)))return true;
  }
  return false;
 }
 public static bool CanShow(string[] r,bool rewards,bool related){
  if(r[0]=="1"||Deferred(r))return false;
  if(Shared(r)){
   if(!related)return false;
   if(r[5].Contains("선택지:"))return true;
  }else if(!rewards)return false;
  return r[4].Contains("획득")&&(r[4].Contains("장비")||r[4].Contains("카드"));
 }
 public static List<RewardHint> Match(string[] choices,List<string[]> rules,string scope,bool rewards,bool related){
  var hits=new List<RewardHint>();
  if(choices==null)return hits;
  bool ambiguous=scope==""&&rules.Where(r=>r[1]!="").Select(r=>r[1]).Distinct().Skip(1).Any();
  var bundles=related?Bundle.Read(rules):new List<Bundle>();
  var sets=new List<string[]>();
  var known=new List<Tuple<string,RewardHint>>();
  foreach(var row in rules){
   if(ambiguous&&row[1]!=""||scope!=""&&row[1]!=""&&scope!=row[1]||Deferred(row))continue;
   bool shared=Shared(row);
   if(shared&&related&&row[0]=="0"&&!Bundle.Has(row))sets.Add(row);
   if(!row[4].Contains("획득"))continue;
   var m=Target.Match(row[4]);
   if(!m.Success)continue;
   string kind=m.Groups[1].Value,item=(m.Groups[2].Success?m.Groups[2]:m.Groups[3]).Value.Trim();
   if(item=="모두"||item=="전체"||item=="전부"||item.Contains("무작위"))continue;
   string key=Recognizer.Key(kind+item+"획득");
   for(int i=0;i<choices.Length;i++){
    if(!choices[i].Contains(key))continue;
    var hit=new RewardHint{Choice=i+1,Kind=kind,Item=item,Name=row[3]};
    // A completed named reward can identify a collection member. It never
    // makes the collection complete, and is not shown as a pending task.
    if(!shared&&row[1]!="")known.Add(Tuple.Create(row[1],hit));
    if(row[0]=="1")continue;
    string link=Bundle.Hint(row,bundles);
    if(link!=""){
     hit.Group="묶음";hit.Detail=kind+" ["+item+"] 획득"+(row[3]==item?"":" · "+row[3]);hit.Name=link;
     hits.Add(hit);continue;
    }
    if(!(shared?related:rewards))continue;
    if(shared){hit.Group=row[2];hit.Detail=row[4];}
    hits.Add(hit);
   }
  }
  foreach(var row in sets){
   var collection=Collection.Match(row[4]);
   for(int i=0;i<choices.Length;i++){
    bool member=collection.Success&&known.Any(k=>k.Item1==row[1]&&k.Item2.Choice==i+1&&k.Item2.Kind==collection.Groups[1].Value);
    if(!member&&!Effect(row[5],choices[i]))continue;
    hits.Add(new RewardHint{Choice=i+1,Group=row[2],Name=row[3],Detail=row[4]});
   }
  }
  return hits.OrderBy(h=>h.Group=="공통"?0:h.Group=="묶음"?1:2).ThenBy(h=>h.Choice)
   .GroupBy(h=>h.Group+"\t"+h.Name+(h.Group=="묶음"?h.Choice.ToString():"")).Select(g=>g.First()).Take(MaxLines).ToList();
 }
}
class Goal {
 public string Name,Condition,Link="";public bool Done;
 public string DisplayName{get{return Name+(Link==""?"":"   [묶음 · "+Link+"]");}}
 public static bool Area(string[] r){return r.Length<7||r[6]=="미확인 구역";}
 public static bool Local(string[] r){return Area(r)&&r[2]!="공통"&&r[2]!="묶음";}
 public static string Id(string[] r){return String.Join("\t",r.Skip(1).Take(3));}
 public static string Resolve(List<Line> lines,List<string[]> rules,string area,string selected){
  var possible=rules.Where(r=>Local(r)&&r[2]==area).Select(r=>r[1]).Distinct().ToList();
  if(selected!="")return possible.Contains(selected)?selected:"";
  var visible=rules.Where(Area).Select(r=>r[1]).Distinct().Where(c=>lines.Any(l=>Recognizer.Key(l.Text).Contains(Recognizer.Key(c)))).ToList();
  if(visible.Count>0)return visible.Count==1&&possible.Contains(visible[0])?visible[0]:"";
  return possible.Count==1?possible[0]:"";
 }
 public static List<Goal> For(string region,List<string[]> rules,string chaos,bool related=false){
  var bundles=related?Bundle.Read(rules):new List<Bundle>();
  return rules.Where(r=>r[1]==chaos&&r[2]==region&&Local(r)).GroupBy(r=>r[3])
    .Select(g=>new Goal{Name=g.Key,Link=Bundle.Hint(g.First(),bundles),Done=g.All(a=>a[0]=="1"),Condition=String.Join(" / ",g.Select(r=>r[4]).Where(s=>s!="").Distinct())})
    .OrderBy(a=>a.Done).ToList();
 }
}
class Visit {
 public string Scope="";
 public string Name="";public bool Seen,Ask,Closed,AtMap,OpenedManually;
 public bool CompletedOnly;
 public ChoiceScene Scene;
 public MenuScan Scan=new MenuScan();
 public ChoiceReview Review=new ChoiceReview();
 public string GoalName="";
 public int Picking=-1,Roll;
 public readonly Dictionary<string,int[]> Paths=new Dictionary<string,int[]>();
 public void ClearMenu(){Scene=null;Scan=new MenuScan();Review=new ChoiceReview();GoalName="";Picking=-1;Roll=0;Paths.Clear();}
 public readonly HashSet<string> Suggested=new HashSet<string>(),Touched=new HashSet<string>();
 // Keep a completed notice across OCR dropouts until a map or another room is identified.
 public void Clear(){ClearMenu();Suggested.Clear();Touched.Clear();Name="";Seen=Ask=Closed=AtMap=CompletedOnly=OpenedManually=false;}
 public void SeeContinue(){
  if(Closed||CompletedOnly||!Seen&&Scene==null||Review.Left)return;
  Review.Continued=true;Review.Paused=true;Ask=true;
 }
 public void Observe(string region,bool cards,bool mini,bool prompt,bool pending){
  if(mini){
   if(!Closed&&prompt&&pending&&Name!=""&&(Seen||Ask)){Ask=true;AtMap=true;Review.Left=true;}
   else Clear();
   return;
  }
  if(AtMap&&cards&&(region==""||region==Name)&&CanResume){AtMap=Review.Left=false;}
  if(AtMap||region!=""&&region!=Name)Clear();
  if(region!="")Name=region;
  if(Name=="")return;
  if(!prompt||!pending){Ask=Seen=false;return;}
  // An animation or missed edge is never evidence of a completed choice.
  if(Closed||!cards)return;
  Seen=true;
  if(Ask&&CanResume&&!Review.Left){
   Ask=false;Review.Continued=Review.Paused=false;
   Review.Invalidate();
  }
 }
 public bool CanResume{
  get{return !Closed&&!OpenedManually&&!Review.Manual&&Touched.Count==0&&Suggested.Count==0&&Paths.Count==0;}
 }
}
// Track the observed room separately from the unanswered one on screen.
sealed class VisitInbox {
 readonly List<Visit> queue=new List<Visit>();
 Visit active,possibleReturn;
 public Visit Current{get{return active;}}
 public Visit Advance(){
  var previous=active;
  if(previous.CompletedOnly)queue.Remove(previous);
  else{previous.Ask=true;previous.Review.Left=true;}
  active=new Visit{Name=previous.Name,Scope=previous.Scope,Seen=previous.Seen,CompletedOnly=previous.CompletedOnly};
  queue.Add(active);return active;
 }
 public IEnumerable<Visit> Open{get{return queue.Where(v=>!v.Closed&&!v.CompletedOnly);}}
 public Visit Head {get{return queue.Count==0?null:queue[0];}}
 public int Waiting {get{return Math.Max(0,queue.Count-1);}}
 public void Clear(){queue.Clear();active=possibleReturn=null;}
 public void Dismiss(){
  if(Head==null)return;
  Head.Closed=true;queue.RemoveAt(0);
 }
 public void Refresh(List<string[]> rules){
  queue.RemoveAll(v=>!rules.Any(a=>a[1]==v.Scope&&a[2]==v.Name&&Goal.Local(a)));
  foreach(var v in queue)v.CompletedOnly=Goal.For(v.Name,rules,v.Scope).All(g=>g.Done);
  queue.RemoveAll(v=>v.CompletedOnly&&v!=active);
  if(active!=null&&!queue.Contains(active)&&!active.Closed)active=null;
 }
 public void Observe(string scope,string name,bool cards,bool map,bool prompt,bool text,bool done,List<string[]> rules){
  // A single spurious map frame can be followed by the very same menu.
  // A second map frame, another room or a manual review seals the prior visit.
  if(possibleReturn!=null){
   if(!map&&cards&&queue.Contains(possibleReturn)&&possibleReturn.CanResume&&
      (name==""||possibleReturn.Scope==scope&&possibleReturn.Name==name)){
    active=possibleReturn;active.Review.Left=false;
   }
   possibleReturn=null;
  }
  if(map&&active!=null&&active.Seen&&!active.CompletedOnly&&!active.Review.Ready&&active.CanResume)possibleReturn=active;
  bool changed=active!=null&&name!=""&&(active.Scope!=scope||active.Name!=name);
  if(map||changed||active!=null&&active.CompletedOnly&&!done){
   if(active!=null&&active.CompletedOnly)queue.Remove(active);
   else if(active!=null&&!active.Closed&&prompt){active.Ask=true;active.Review.Left=true;}
   active=null;
  }
  if(map)return;
  if(name!=""&&active==null){
   active=queue.Find(v=>v.Scope==scope&&v.Name==name&&!v.Review.Left);
   if(active==null){
    var goals=Goal.For(name,rules,scope);
    bool pending=goals.Any(g=>!g.Done);
    if(goals.Count==0||!(pending&&(text||prompt)||done&&goals.Any(g=>g.Done)))return;
    active=new Visit{Name=name,Scope=scope,CompletedOnly=!pending};
    queue.Add(active);
   }
  }
  if(active!=null&&!active.Closed&&!active.CompletedOnly)active.Observe("",cards,false,prompt,true);
 }
}
class Node{
 public bool Shop,Ingredient,Cutlery,Sortie;
 public int Points(int[] w){return w[Kind==5?8:Kind]+((Kind==2||Kind==4)&&w.Length>10?w[10]:0)+(Shop&&Kind>=2&&Kind!=6?w[6]:0);}
 public string Label{get{return Route.Names[Kind]+(Shop&&Kind>=2&&Kind!=6?"+상점":"")+(Sortie?"+앵커":"");}}
 public float X,Y;public int Kind;public List<Node> Next=new List<Node>();
 public Node(float x,float y,int k){X=x;Y=y;Kind=k;}
 public PointF At(Rectangle r){return new PointF(r.Left+X*r.Width,r.Top+Y*r.Height);}
}
// Memoize each tile for at most 4 x 4 x 2 states. Only visits up to the
// requested minimum influence the condition rank, never visits beyond it.
sealed class RoutePlan {
 sealed class Step { public Node Tile; public Step Next; public long Value; }
 readonly Dictionary<Node,Step[]> memo=new Dictionary<Node,Step[]>();
 readonly Func<Node,bool> finish;
 readonly int[] weight;
 readonly int goals;
 public readonly List<Node> Path=new List<Node>();
 public readonly Dictionary<Node,long> Values=new Dictionary<Node,long>();
 Step Search(Node n,int elite,int unknown,bool passed,bool root){
  bool marked=(goals&Route.SortieGoal)!=0&&(passed||n.Sortie);
  int key=elite*4+unknown+(marked?16:0);
  Step[] table;
  if(!memo.TryGetValue(n,out table))memo[n]=table=new Step[goals==0?1:(goals&Route.SortieGoal)!=0?32:16];
  if(table[key]!=null)return table[key];
  var best=table[key]=new Step{Tile=n,Value=long.MinValue};
  if(finish(n)){
   // Completed conditions, then least total deficit, then the ordinary score.
   int met=(elite==3?1:0)+(unknown==3?1:0);
   // The ordinary condition rank is at most 20. A single marked visit
   // outranks every unmarked route, without rewarding additional visits.
   best.Value=(long)((marked?32:0)+met*7+elite+unknown)<<32;
   return best;
  }
  foreach(var t in n.Next){
   int e=elite+(((goals&1)!=0&&t.Kind==4&&elite<3)?1:0);
   int u=unknown+(((goals&2)!=0&&t.Kind==3&&unknown<3)?1:0);
   var tail=Search(t,e,u,marked,false);
   if(tail.Value==long.MinValue)continue;
   long value=tail.Value+t.Points(weight);
   if(root)Values[t]=value;
   if(value>best.Value){best.Value=value;best.Next=tail;}
  }
  return best;
 }
 public RoutePlan(Route r,Node start,Func<Node,bool> end,int elite=0,int unknown=0,bool visitedSortie=false){
  weight=r.Weight;finish=end;goals=r.Goals;
  int e=(goals&1)==0?0:Math.Min(3,elite),u=(goals&2)==0?0:Math.Min(3,unknown);
  var first=Search(start,e,u,visitedSortie,true);
  if(first.Value==long.MinValue)return;
  for(var step=first;step!=null;step=step.Next)Path.Add(step.Tile);
  r.Score=Path.Skip(1).Sum(t=>t.Points(weight));
  r.GoalText="";
  if(goals==0)return;
  var labels=new List<string>();
  if((goals&Route.SortieGoal)!=0){
   bool passed=visitedSortie||start.Sortie;
   bool planned=Path.Any(t=>t.Sortie);
   labels.Add(passed?"카오스 앵커 파괴 완료":planned?"카오스 앵커 파괴":
    Path.Last().Kind==1?"카오스 앵커 경유 불가 · 기존 순위 적용":"카오스 앵커 미확인 · 전체 지도 필요");
  }
  Action<string,int,int> add=(name,done,kind)=>{
   int total=done+Path.Skip(1).Count(t=>t.Kind==kind);
   labels.Add(name+" "+total+"회"+(total<3?" ("+(3-total)+"회 부족)":""));
  };
  if((goals&1)!=0)add("엘리트",elite,4);
  if((goals&2)!=0)add("미확인",unknown,3);
  r.GoalText=((goals&Route.SortieGoal)!=0?"  ·  ":"  ·  예상 ")+String.Join(" / ",labels);
 }
}
// Shared live overlay styling. The map editor keeps its solid selection colors.
static class RouteMark {
 internal static readonly Color Mint=Color.FromArgb(74,246,199),Gold=Color.FromArgb(255,195,87);
 internal static Color Accent(bool primary,bool second){return primary?Route.PickEdge:second?Gold:Mint;}
 internal static void Frame(Graphics g,Rectangle box,Color accent,float scale){
  using(var fill=new SolidBrush(Color.FromArgb(77,37,72,106)))
  using(var edge=new Pen(Color.FromArgb(170,accent),Math.Max(1f,scale))){
   // Replace route pixels under the label, keeping the game itself visible through the fill.
   var mode=g.CompositingMode;
   try{g.CompositingMode=CompositingMode.SourceCopy;g.FillRectangle(fill,box);}
   finally{g.CompositingMode=mode;}
   g.DrawRectangle(edge,box.X,box.Y,box.Width-1,box.Height-1);
   fill.Color=accent;
   g.FillRectangle(fill,box.X,box.Y,Math.Max(2,(int)(3*scale)),box.Height);
  }
 }
 internal static void Text(Graphics g,Rectangle cell,string label,Font font,Color color,float scale,StringFormat fmt){
  using(var ink=new SolidBrush(Color.FromArgb(235,2,8,25))){
   int d=Math.Max(1,(int)Math.Round(scale));
   foreach(var delta in new[]{new Point(0,-d),new Point(-d,0),new Point(d,0),new Point(0,d)}){
    var shadow=cell;shadow.Offset(delta);g.DrawString(label,font,ink,shadow,fmt);
   }
   ink.Color=color;g.DrawString(label,font,ink,cell,fmt);
  }
 }
 // Center compact labels over tiles; align numbered options to the left of their targets.
 internal static Rectangle Tag(Graphics g,Rectangle bounds,Point anchor,string prefix,string label,Font font,Color accent,float scale,bool tile,int limit=0){
  int pad=(int)Math.Ceiling((tile?6:11)*scale),gap=(int)Math.Ceiling((tile?6:9)*scale);
  int height=(int)Math.Ceiling((tile?25:36)*scale);
  int lead=prefix.Length==0?0:(int)Math.Ceiling(g.MeasureString(prefix,font).Width);
  int fixedWidth=2*pad+(lead==0?0:lead+2*gap);
  int width=fixedWidth+(int)Math.Ceiling(g.MeasureString(label,font).Width);
  if(limit>0&&width>limit){
   label=label.Replace("엘리트 전투","엘리트").Replace("일반 전투","일반").Replace("시즌 전용","시즌").Replace("추천+상점","상점");
   width=Math.Min(limit,fixedWidth+(int)Math.Ceiling(g.MeasureString(label,font).Width));
  }
  width=Math.Min(width,bounds.Width);
  int left=anchor.X-(tile?width/2:width),top=anchor.Y-(tile?height:height/2);
  var box=new Rectangle(Math.Max(bounds.Left,Math.Min(left,bounds.Right-width)),Math.Max(bounds.Top,Math.Min(top,bounds.Bottom-height)),width,height);
  Frame(g,box,accent,scale);
  using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter}){
   int x=box.Left+pad+1;
   if(lead>0){
    Text(g,new Rectangle(x,box.Top,lead,height),prefix,font,accent,scale,fmt);
    int div=x+lead+gap;
    using(var pen=new Pen(Color.FromArgb(180,accent),Math.Max(1,scale)))
     g.DrawLine(pen,div,box.Top+height/4,div,box.Bottom-height/4);
    x=div+gap;
   }
   Text(g,new Rectangle(x,box.Top,Math.Max(1,box.Right-pad+1-x),height),label,font,lead==0?accent:Color.White,scale,fmt);
  }
  return box;
 }
 internal static void Target(Graphics g,RectangleF box,Color color,float scale,bool primary){
  float weight=(primary?4:3)*scale,arm=Math.Min(box.Width,box.Height)*.21f;
  using(var shadow=new Pen(Color.FromArgb(185,3,13,26),weight+2*scale))
  using(var pen=new Pen(Color.FromArgb(175,color),Math.Max(1f,scale))){
   float l=box.Left,t=box.Top,r=box.Right,b=box.Bottom;
   g.DrawRectangle(shadow,l,t,box.Width,box.Height);
   g.DrawRectangle(pen,l,t,box.Width,box.Height);
   pen.Width=weight;pen.Color=color;
   foreach(var corner in new[]{new PointF(l,t),new PointF(r,t),new PointF(l,b),new PointF(r,b)})
    g.DrawLines(pen,new[]{new PointF(corner.X+(corner.X==l?arm:-arm),corner.Y),corner,
      new PointF(corner.X,corner.Y+(corner.Y==t?arm:-arm))});
  }
 }
}
class Route{
 public const int SortieGoal=4;
 public int Goals; // bit 0 = elite, bit 1 = unknown, bit 2 = sortie
 public string GoalText="";
 static string RankName(int kind){return kind==10?"전투":Names[kind];}
 static readonly string[] ShortNames={"현재","목표","일반","미확","엘리트","휴식","상점","기타","휴식","시즌"};
 public static readonly string[] Names={"현재","목적지","일반 전투","미확인","엘리트 전투","휴식(수동)","상점","기타","휴식","시즌 전용"};
 public static readonly int[][] Presets={new[]{0,0,8,0,8,0,0,0,0,0},new[]{0,0,1,9,0,1,0,0,1,0},new[]{0,0,-2,1,-6,10,3,0,10,3},new[]{0,0,-1,-1,-1,-1,-1,-1,-1,-1},new[]{0,0,8,0,0,0,0,0,0,0},new[]{0,0,0,0,8,0,0,0,0,0}};
 public List<Node> Nodes=new List<Node>(),Best=new List<Node>();
 public int[] Weight=(int[])Presets[0].Clone();
 public int Score,StepBase;public bool Auto,Mini,Fresh,Global;
 public string Hint="";public int Number;public List<Point> Arrows=new List<Point>();
 public readonly List<Node> Top=new List<Node>(),Second=new List<Node>();
 public readonly List<int> FirstNumbers=new List<int>(),SecondNumbers=new List<int>();
 public bool ShowSecond=true;
 public static readonly Color PickEdge=Color.FromArgb(255,70,82);
 // Number comes from Best[1], not the first tied row in screen order.
 public bool HasPick{get{return Mini&&StepBase==0&&Best.Count>1&&Number>0&&Number<=Arrows.Count&&FirstNumbers.Contains(Number);}}
 public void ClearRanks(){
  Top.Clear();Second.Clear();FirstNumbers.Clear();SecondNumbers.Clear();Number=0;
 }
 // At most 250 nodes. A single extra primary visit outweighs every secondary visit.
 public static int[] Priority(int first,int second,int third=0){
  var w=new int[Names.Length+1];w[first]=251*251;
  if(second>=2&&second!=first)w[second]=251;
  if(third>=2&&third!=first&&third!=second)w[third]=1;
  return w;
 }
 public string ScoreText(){
  int primary=Array.IndexOf(Weight,251*251),secondary=Array.IndexOf(Weight,251),third=Array.IndexOf(Weight,1);
  if(primary<2)return Score+"점"+GoalText;
  return RankName(primary)+" "+(Score/63001)+"회"+(secondary<2?"":"  ·  "+RankName(secondary)+" "+(Score/251%251)+"회")+(third<2?"":"  ·  "+RankName(third)+" "+(Score%251)+"회")+GoalText;
 }
 public void Rank(Node start,Dictionary<Node,long> remaining,Func<Node,Node> project){
  ClearRanks();
  var groups=start.Next.Where(remaining.ContainsKey).GroupBy(n=>remaining[n]).OrderByDescending(g=>g.Key).Take(2).ToList();
  for(int i=0;i<groups.Count;i++){
   if(i==1&&!ShowSecond)break;
   foreach(var n in groups[i]){
    var shown=project(n);
    if(shown!=null)(i==0?Top:Second).Add(shown);
   }
  }
 }
 public string Solve(){
  ClearRanks();Best.Clear();Score=0;GoalText="";
  if(Auto&&!Nodes.Any(n=>n.Kind==0))return "현재 위치가 보이지 않습니다. Shift + 클릭으로 지정하거나 확대 지도를 연결하세요.";
  if(Nodes.Count(n=>n.Kind==0)!=1||Nodes.Count(n=>n.Kind==1)>1||!Auto&&Nodes.All(n=>n.Kind!=1))return "현재 위치와 목적지를 각각 한 곳씩 지정하세요.";
  var start=Nodes.First(n=>n.Kind==0);var end=Nodes.FirstOrDefault(n=>n.Kind==1);
  bool anyLast=end==null;
  var degree=Nodes.ToDictionary(n=>n,n=>0);
  foreach(var n in Nodes)foreach(var next in n.Next)degree[next]++;
  var queue=new Queue<Node>(Nodes.Where(n=>degree[n]==0));
  int count=0;
  while(queue.Count!=0){
   var n=queue.Dequeue();count++;
   foreach(var to in n.Next)if(--degree[to]==0)queue.Enqueue(to);
  }
  if(count!=Nodes.Count)return "순환 연결이 있습니다. 진행 방향으로만 연결하세요.";
  float last=anyLast?Nodes.Max(n=>n.X):end.X;
  var plan=new RoutePlan(this,start,n=>anyLast?n.X==last:n==end);
  if(plan.Path.Count<2)return anyLast?"마지막 열까지 연결되지 않았습니다. 연결선과 현재 위치를 확인하세요.":"목적지까지 연결되지 않았습니다.";
  Best.AddRange(plan.Path);
  Rank(start,plan.Values,n=>n);
  return (Auto?(Nodes.Any(n=>n.Kind==1)?"목적지  ·  ":"보이는 구간  ·  "):"")+ScoreText()+"    "+String.Join(" → ",Best.Select(n=>n.Label));
 }
 public void Remove(Node n){Nodes.Remove(n);foreach(var k in Nodes)k.Next.Remove(n);}
 public string Save(){
  return (Auto?(Mini?"M|":"A|"):"")+String.Join(";",Nodes.Select(n=>(int)Math.Round(n.X*10000)+","+(int)Math.Round(n.Y*10000)+","+n.Kind+","+String.Join(".",n.Next.Select(t=>Nodes.IndexOf(t).ToString()))+(n.Sortie?","+(n.Shop?"1":"0")+","+(n.Ingredient?"1":"0")+",1":n.Ingredient&&n.Kind==9?",0,1":n.Shop?",1":"")));
 }
 public void Read(string text){
  Mini=text.StartsWith("M|");Auto=Mini||text.StartsWith("A|");if(Auto)text=text.Substring(2);
  var next=new List<Node>();
  if(!String.IsNullOrEmpty(text)){
   var all=text.Split(';').Select(s=>s.Split(',')).ToList();
   if(all.Count>250)throw new Exception("노드가 너무 많습니다.");
   foreach(var v in all){
    var node=new Node(Int32.Parse(v[0])/10000f,Int32.Parse(v[1])/10000f,Int32.Parse(v[2]));
    if(node.X<0||node.X>1||node.Y<0||node.Y>1||node.Kind<0||node.Kind>=Names.Length)throw new Exception("지도 좌표 확인 필요");
    node.Ingredient=node.Kind==9&&v.Length>5&&v[5]=="1";
    node.Sortie=v.Length>6&&v[6]=="1";
    node.Shop=!node.Ingredient&&v.Length>4&&v[4]=="1";next.Add(node);
   }
   for(int i=0;i<all.Count;i++)if(all[i][3]!="")foreach(var s in all[i][3].Split('.'))next[i].Next.Add(next[Int32.Parse(s)]);
  }
  Nodes=next;Solve();
 }
 public void Draw(Graphics g,Rectangle r,Node selected,bool live){
  g.SmoothingMode=SmoothingMode.AntiAlias;
  float zoom=live?Math.Max(.75f,Math.Min(1.5f,r.Width/2304f)):1f;
  using(var thin=new Pen(Color.FromArgb(143,170,191),2))
  using(var glow=new Pen(Color.FromArgb(16,31,47),9))
  using(var best=new Pen(Color.FromArgb(62,246,195),5))
  using(var font=new Font("맑은 고딕",14*zoom,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var dark=new SolidBrush(Color.FromArgb(17,31,48)))
  using(var light=new SolidBrush(Color.FromArgb(62,246,195))){
   best.EndCap=LineCap.ArrowAnchor;thin.EndCap=LineCap.ArrowAnchor;
   if(!live)foreach(var n in Nodes)foreach(var j in n.Next)g.DrawLine(thin,n.At(r),j.At(r));
   if(Best.Count>1&&StepBase==0){
    using(var alt=new Pen(Color.FromArgb(255,195,87),4)){
     alt.DashStyle=DashStyle.Dash;
     foreach(var n in Second)g.DrawLine(alt,Best[0].At(r),n.At(r));
    }
    foreach(var n in Top)if(n!=Best[1]){
     g.DrawLine(glow,Best[0].At(r),n.At(r));g.DrawLine(best,Best[0].At(r),n.At(r));
    }
   }
   for(int i=1;i<Best.Count;i++){
    var a=Best[i-1].At(r);var b=Best[i].At(r);g.DrawLine(glow,a,b);g.DrawLine(best,a,b);
   }
   bool dense=!live&&Nodes.Select(n=>n.X).Distinct().Count()>10&&r.Width<1700;
   foreach(var n in Nodes){
    bool primary=live&&HasPick&&n==Best[1];
    bool runner=Second.Contains(n),tie=!primary&&Top.Count>1&&Top.Contains(n);
    bool pick=Best.Contains(n)||tie||runner;if(live&&!pick)continue;
    light.Color=live?RouteMark.Accent(primary,runner):runner?RouteMark.Gold:Color.FromArgb(62,246,195);
    var p=n.At(r);int step=tie||runner?1:StepBase+Best.IndexOf(n);var str=(pick&&step>0?step+" ":"")+n.Label;
    if(dense)str=ShortNames[n.Kind]+(n.Sortie?"·앵커":"");
    if(Mini&&r.Width<1550)str=pick?(step==0?"현":step.ToString()):Names[n.Kind].Substring(0,1);if(tie||runner)str=(runner?"차선":"동점")+(r.Width<1550&&Mini?"":" "+Names[n.Kind]);
    if(n.Shop&&(dense||tie||runner||Mini&&r.Width<1550))str+="+상점";
    if(primary)str=Number+"번 "+(r.Width<1550?(n.Shop?"추천+상점":"추천"):n.Label);
    if(live){
     int split=(primary||tie||runner||step>0)?str.IndexOf(' '):-1;
     string prefix=split>0?str.Substring(0,split):"";
     string caption=split>0?str.Substring(split+1):str;
     float radius=10*zoom;
     RouteMark.Tag(g,r,new Point((int)p.X,(int)(p.Y-radius-4*zoom)),prefix,caption,font,light.Color,zoom,true,(Mini?146:316)*r.Width/2560);
     using(var ring=new Pen(Color.FromArgb(205,5,16,28),(primary?6:5)*zoom)){
      g.DrawEllipse(ring,p.X-radius,p.Y-radius,2*radius,2*radius);
      ring.Color=light.Color;ring.Width=(primary?4:3)*zoom;
      g.DrawEllipse(ring,p.X-radius,p.Y-radius,2*radius,2*radius);
     }
     continue;
    }
    var size=g.MeasureString(str,font);
    var box=new RectangleF(Math.Min(r.Right-size.Width-6,Math.Max(r.X,p.X-size.Width/2-3)),Math.Max(r.Y,p.Y-34),size.Width+6,23);
    if(!dense||r.Height>326){
    g.FillRectangle(n==selected?Brushes.Gold:pick?light:dark,box);g.DrawString(str,font,n==selected||pick?dark:Brushes.White,box.X+3,box.Y+1);
    }
    if(dense&&pick){
     g.FillEllipse(n==selected?Brushes.Gold:light,p.X-12,p.Y-12,24,24);
     using(var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
      g.DrawString(runner?"차":tie?"동":Best.IndexOf(n)==0?"현":Best.IndexOf(n).ToString(),font,dark,p,center);
     continue;
    }
    using(var pen=new Pen(n==selected?Color.Gold:pick?light.Color:Color.White,3))g.DrawEllipse(pen,p.X-10,p.Y-10,20,20);
   }
  }
 }
}
// The game uses a five-row lattice. Read only its visible side connectors.
static class MapReader {
 class Raster {
  int[] data=new int[2560*1440];
  public Raster(Bitmap source){
   using(var b=new Bitmap(2560,1440,PixelFormat.Format32bppArgb)){
    using(var g=Graphics.FromImage(b)){g.DrawImage(source,new Rectangle(0,0,2560,1440));}
    var bd=b.LockBits(new Rectangle(0,0,2560,1440),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
    try{Marshal.Copy(bd.Scan0,data,0,data.Length);}finally{b.UnlockBits(bd);}
   }
  }
  int At(int x,int y){return x<0||x>=2560||y<0||y>=1440?0:data[y*2560+x];}
  bool Light(int x,int y,int lim){
   int p=At(x,y),r=p>>16&255,g=p>>8&255,b=p&255;
   return Math.Min(r,Math.Min(g,b))>=lim && Math.Abs(r-g)<62 && Math.Abs(r-b)<65;
  }
  int White(int x,int y,int w,int h,int lim){
   int count=0;for(int j=y-h;j<=y+h;j++)for(int i=x-w;i<=x+w;i++)if(Light(i,j,lim))count++;return count;
  }
  bool Pin(int x,int y,bool mini){
   int hit=0;int yc=y-(mini?32:68);
   for(int j=-19;j<=19;j++)for(int i=-21;i<=21;i++){
    int p=At(x+i,yc+j);if((p&255)>223&&(p>>8&255)>222&&(p>>16&255)>144&&(p>>16&255)<244)hit++;
   }
   if(hit>520&&White(x,yc,5,5,192)<38)return true;
   // At the bottom edge a cyan pin darkens. Require the hollow ring
   // and its pointed stem instead of relaxing the whole palette.
   if(mini||!Cyan(x,yc+16))return false;
   int center=0,ring=0,stem=0;
   for(int j=-3;j<=3;j++)for(int i=-3;i<=3;i++){
    center+=At(x+i,yc+j)>>8&255;
    if(Cyan(x-15+i,yc+j))ring++;
    if(Cyan(x+15+i,yc+j))ring++;
    if(Cyan(x+i,yc-16+j))ring++;
    if(Cyan(x+i,yc+15+j))ring++;
    if(Cyan(x+i,yc+28+j))stem++;
   }
   return center<49*144&&ring>=158&&stem>=34;
  }
  bool Cyan(int x,int y){
   int p=At(x,y),b=p&255,g=p>>8&255,r=p>>16&255;
   return g>=147&&b>=150&&g-r>=15&&b-r>=15&&Math.Abs(g-b)<28;
  }
  // A season-6 ingredient encounter has an orange exclamation point
  // on a yellow diamond. Its offset differs between the two maps.
  bool Ingredient(int x,int y,bool mini){
   int cx=x+(mini?43:-54),cy=y-(mini?0:29);
   int yellow=0,stem=0,dot=0;
   for(int j=-16;j<=16;j++)for(int i=-16;i<=16;i++){
    int p=At(cx+i,cy+j),r=p>>16&255,g=p>>8&255,b=p&255;
    if(Math.Abs(i)+Math.Abs(j)<=17&&r>125&&g>108&&r-b>32&&g-b>18&&r-g<64)yellow++;
    if(Math.Abs(i)>6||r<120||r-g<49||g-b<5||g>=185)continue;
    if(j>=-14&&j<6)stem++;
    if(j>=7&&j<=15)dot++;
   }
   return yellow>=225&&stem>=32&&dot>=4;
  }
  // Expanded map: a magenta flame above the white glyph and a violet
  // lower edge. Never count the purple diamond itself as a sortie marker.
  bool SortieBadge(int x,int y){
   int tip=0,body=0,white=0,foot=0;
   for(int dy=-94;dy<=-26;dy+=2)for(int dx=50;dx<=86;dx+=2){
    int p=At(x+dx,y+dy),r=p>>16&255,g=p>>8&255,b=p&255;
    if(b>=105&&r>=87&&b-g>35&&r-g>18){
     if(dy<=-78&&Math.Abs(dx-68)<=13&&r+32>=b)tip++;
     if(dy>=-74&&dy<=-34)body++;
     if(dy>=-43&&b-r>22)foot++;
    }
    if(dy>=-74&&dy<=-32&&r>=135&&g>=125&&b>=145&&Math.Abs(r-g)<45&&b-g<58)white++;
   }
   return tip>=12&&body>=85&&white>=25&&foot>=18;
  }
  bool Shop(int x,int y,bool mini){
   // The mini-map uses a round cream badge. The larger sign is tilted.
   int cx=x+(mini?47:68),cy=y-(mini?0:50);
   int bright=0,brown=0,rim=0,frame=0,slats=0,bar=0,shade=0;
   for(int i=-16;i<=16;i++)for(int j=-18;j<=18;j++){
    if(mini&&i*i+j*j>18*18)continue;
    int p=At(cx+i,cy+j+(mini?0:(int)Math.Round(i*.58)));
    int r=p>>16&255,g=p>>8&255,b=p&255;
    if(r>=196&&g>=174&&b>=124&&r>=b+14&&g>=b+7){
     bright++;if(Math.Abs(i)>=13||Math.Abs(j)>=14)rim++;
    }else if(r>60&&r>g+16&&g>b+6&&g<154)brown++;
    if(!mini){
     bool cream=r>=130&&g>=116&&b>=75&&r-b>=14&&g-b>=7;
     if(cream&&(Math.Abs(i)>=13||Math.Abs(j)>=14))frame++;
     if(cream&&Math.Abs(i)<=10&&j>=0&&j<=4)bar++;
     if(r>42&&r>g+10&&g>b+4&&g<142){
      if(j<=-5&&Math.Abs(i)<=13)slats++;
      if(j>=8&&j<=12&&Math.Abs(i)<=10)shade++;
     }
    }
   }
   if(bright>=(mini?320:300)&&rim>=(mini?130:100)&&brown>=85)return true;
   return !mini&&frame>=230&&slats>=92&&bar>=72&&shade>=55;
  }
  int Kind(int x,int y,bool mini,bool dim=false){
   var votes=new int[8];
   // Confirm the hue on BOTH sides of a small glyph, including shaded pixels.
   int[] left=mini?new int[8]:null,right=mini?new int[8]:null;
   for(int d=-1;d<=1;d+=2)for(int i=mini?16:28;i<=(mini?26:48);i+=2)
    for(int j=mini?2:5;j<=(mini?10:19);j+=2){
     int p=At(x+d*i,y+j),r=p>>16&255,g=p>>8&255,b=p&255;
     int hue=0;
     if(r>g*1.52&&r>b*1.13&&b>g)hue=2;
     else if(r>g*1.15&&g>b*1.26)hue=5;
     else if(b>r*1.32&&b>g*1.55&&r>g*1.08)hue=4;
     else if(!mini&&b>r*1.78&&g>r*1.7&&g>b*.62)hue=3;
     if(hue==0)continue;
     int value=hue==2||hue==5?r:b;
     int low=hue==5?65:hue==3?61:63;
     if(mini&&value>low)(d<0?left:right)[hue]++;
     if(value>(dim?low:hue==5?94:hue==2?92:hue==3?100:90))votes[hue]++;
    }
   int k=Array.IndexOf(votes,votes.Max());
   if(mini&&White(x,y,13,13,170)<55)return -1;
   if(mini&&votes[k]<36){
    for(int h=2;h<=5;h++){
     if(left[h]>=21&&right[h]>=21&&left[h]+right[h]>=48){
      k=h;votes[h]=left[h]+right[h];break;
     }
    }
   }
   if(votes[k]<(mini?36:dim?124:98)){
    // A vignette darkens the outer diamonds. Retry with the same colour ratios
    // only for a bright glyph between two actual junctions. Link still checks each edge.
    if(!mini&&!dim&&(x<=460||x>=2100||y==296||y==1160)
      &&White(x,y,18,22,115)>=110&&White(x-104,y+22,4,3,80)>=9&&White(x+104,y+22,4,3,80)>=9)
     return Kind(x,y,false,true);
    if(mini&&White(x,y-12,11,2,185)>42&&White(x,y+12,6,2,175)>9)return 3;
    return -1;
   }
   if(k==5){
    if(mini){
     // Fork and spoon: two bright tips with a dark valley. A flame has a central tip.
     int tipLeft=0,center=0,tipRight=0;
     for(int j=-13;j<=-5;j++)for(int i=-14;i<=14;i++){
      int p=At(x+i,y+j);
      if((p&255)<=110||(p&255)<=.60*(p>>16&255))continue;
      if(i<-4)tipLeft++;else if(i>4)tipRight++;else center++;
     }
     if(Math.Min(tipLeft,tipRight)>=31&&tipLeft+tipRight>=88&&tipLeft+tipRight>center*2)return 9;
     int fill=0;
     for(int j=-4;j<=-1;j++)for(int i=-14;i<=14;i++){
      int p=At(x+i,y+j);if((p&255)>110&&(p&255)>.60*(p>>16&255))fill++;
     }
     if(fill<50)return 7;
    }
    else {
     int top=0,mid=0;
     for(int j=-13;j<=1;j++)for(int i=-26;i<=26;i++){
      int p=At(x+i,y+j);
      if((p&255)>105&&(p&255)>.61*(p>>16&255)){if(j<=-6)top++;else mid++;}
     }
     if(top>=164)return 9;
     if(mid<121)return 7;
    }
   }
   return k==5?8:k;
  }
  // The mini boss platform starts at the next regular tile but its
  // emblem sits another 64 px to the right. Check both wings above
  // the red base before Kind can misread its left edge as a fight.
  bool MiniBoss(int center){
   if(center+46>960)return false;
   for(int side=-1;side<=1;side+=2){
    if(White(center+side*30,1072,27,36,155)<180)return false;
    int red=0;
    for(int i=6;i<=56;i+=2)for(int y=1156;y<=1186;y+=2){
     int p=At(center+side*i,y),r=p>>16&255,g=p>>8&255,b=p&255;
     if(r>90&&r>g*1.52&&r>b*1.13&&b>g)red++;
    }
    if(red<190)return false;
   }
   return true;
  }
  bool Link(int x,int y,int v,bool mini){
   int hits=0,thin=0,dx=mini?50:104,w=mini?52:120,dy=mini?8:22;
   // Sample across the line on its shorter axis. A bright panel fills
   // both sides, while a map link has a darker background on either side.
   int limit=mini?129:87,step=mini?7:12;
   int sx=y==v?0:step,sy=y==v?step:0;
   for(int i=1;i<24;i++){
    int a=x+dx+(int)Math.Round(w*i/24.0),b=y+dy+(int)Math.Round((v-y)*i/24.0);
    if(White(a,b,mini?2:3,2,limit)==0)continue;
    hits++;
    if(!Light(a-sx,b-sy,limit)&&!Light(a+sx,b+sy,limit))thin++;
   }
   // Allow crossings, route highlights and badges to obscure some edges.
   return hits>=18&&thin>=8;
  }
  // Find the pin wherever it has moved. If it has scrolled out, fold
  // the white icon centers into a single 152 px period to register the grid.
  int MiniOffset(out bool pinned){
   pinned=false;
   for(int y=974;y<=1334;y+=90)for(int x=80;x<=936;x+=4){
    int q=At(x,y-32);
    if((q&255)>220||(At(x-14,y-32)&255)<221||(At(x+14,y-32)&255)<221)continue;
    if(!Pin(x,y,true))continue;
    int left=x+28,right=x-28;
    for(int i=x-28;i<=x+28;i++)for(int j=-3;j<=3;j++){
     int p=At(i,y-32+j);
     if((p&255)>223&&(p>>8&255)>222&&(p>>16&255)>144&&(p>>16&255)<244){
      left=Math.Min(left,i);right=Math.Max(right,i);
     }
    }
    int center=(left+right+1)/2;
    if(right-left>=32&&right-left<=46&&Pin(center,y,true)){pinned=true;return center;}
   }
   int dark=0;
   for(int x=80;x<951;x+=24)for(int y=940;y<1395;y+=24){
    int p=At(x,y);
    if((p>>16&255)<72&&(p>>8&255)<100&&(p&255)<120)dark++;
   }
   if(dark<450)return -1;
   int[] hist=new int[152];
   for(int y=974;y<=1334;y+=90)for(int x=65;x<=948;x++)
    for(int i=-15;i<=15;i++)if(Light(x,y+i,174))hist[x%152]++;
   int best=-1,peak=0;
   for(int x=0;x<152;x++){
    int score=0;
    for(int i=-22;i<=22;i++)score+=(484-i*i)*hist[(x+i+152)%152];
    if(score>peak){peak=score;best=x;}
   }
   if(peak<120000)return -1;
   return best<88?best+152:best;
  }
  int Phase(){
   int best=-1,bestScore=0;
   for(int offset=0;offset<328;offset++){
    int score=0;
    for(int x=offset;x<2560;x+=328)for(int y=318;y<=1182;y+=216){
     if(Light(x+104,y,110))score+=White(x+104,y,3,3,125);
     if(Light(x-104,y,110))score+=White(x-104,y,3,3,125);
    }
    if(score>bestScore){best=offset;bestScore=score;}
   }
   return bestScore>320?best:-1;
  }
  void ReadBadges(Route route){
   var pin=route.Nodes.Find(n=>n.Kind==0);
   if(pin==null)return;
   int x=(int)Math.Round(pin.X*2560),y=(int)Math.Round(pin.Y*1440);
   if(route.Mini){
    route.Fresh=White(x,y+11,6,4,75)>75;
    foreach(var p in new[]{new Point(1253,338),new Point(1617,764),new Point(1253,1189)}){
     int pixels=0;
     for(int i=-11;i<=9;i++)for(int j=-14;j<=14;j++){
      int c=At(p.X+i,p.Y+j),b=c&255,g=c>>8&255,r=c>>16&255;
      if(g>164&&b>164&&r>125&&g-r>=18&&Math.Abs(b-g)<15)pixels++;
     }
     if(pixels>275)route.Arrows.Add(p);
    }
   }else route.Fresh=White(x,y,20,14,145)<55;
  }
  public Route Read(bool mini){
   bool pinned=false;
   int offset=mini?MiniOffset(out pinned):Phase(),dx=mini?152:328,dy=mini?90:216;
   if(offset<0)return null;
   var r=new Route{Auto=true,Mini=mini};var prev=new Dictionary<int,Node>();
   for(int x=offset;x<=(mini?928:2470);x+=dx){
    if(!mini&&(x<110||x>2449))continue;
    var col=new Dictionary<int,Node>();
    for(int j=0;j<5;j++){
     int y=(mini?974:296)+j*dy;
     int k=(!mini||pinned&&x==offset)&&Pin(x,y,mini)?0:Kind(x,y,mini);
     if(k<0||mini&&pinned&&x==offset&&k!=0)continue;
     if(!mini&&k!=0&&White(x-104,y+22,4,3,85)<5&&White(x+104,y+22,4,3,85)<5)continue;
     // Classify before creating the node, so every scoring and visit
     // path sees a single canonical kind. Exclamation badges are never shops.
     bool fork=k==9;
     bool ingredient=k==3&&Ingredient(x,y,mini);
     bool shop=k>=2&&!ingredient&&Shop(x,y,mini);
     if(ingredient)k=9;
     else if(k==9&&shop)k=8;
     var n=new Node(x/2560f,y/1440f,k){Shop=shop,Ingredient=ingredient,Cutlery=fork,Sortie=!mini&&k!=1&&SortieBadge(x,y)};r.Nodes.Add(n);col.Add(y,n);
     foreach(var p in prev)if(Math.Abs(p.Key-y)<=2*dy&&Link(x-dx,p.Key,y,mini))p.Value.Next.Add(n);
    }
    // The final junction can be shared by several rows. Inspect it before
    // the left edge of the large red platform is sampled as a combat tile.
    if(mini&&col.Count>0&&MiniBoss(x+216)&&col.Keys.All(y=>Link(x,y,1154,true))){
     var boss=new Node((x+216)/2560f,1154/1440f,1);r.Nodes.Add(boss);
     foreach(var last in col.Values)last.Next.Add(boss);
     break;
    }
    if(!mini&&col.Count>0&&x+328<=2449&&col.Keys.All(y=>Link(x,y,728,false))){
     int center=x+470;
     if(center+14<2560&&White(center,613,104,115,189)>5400){
      var boss=new Node(center/2560f,728/1440f,1);r.Nodes.Add(boss);
      foreach(var last in col.Values)last.Next.Add(boss);
      break;
     }
     // At the viewport edge wait for an emblem, not just a red patch
     // without either the crossed swords or the exit junction.
     if(center+104>=2560&&Kind(x+328,728,false)==2&&
        White(x+328,728,10,10,145)<16&&White(x+432,750,5,4,87)<5)break;
    }
    prev=col;
   }
   if(r.Nodes.Count<(mini?2:4)||r.Nodes.Sum(n=>n.Next.Count)<(mini?1:3)||r.Nodes.Count(n=>n.Kind==0)>1||mini&&!pinned&&(r.Nodes.Count<4||r.Nodes.Sum(n=>n.Next.Count)<3))return null;
   ReadBadges(r);return r;
  }
 }
 public static Route Scan(Bitmap b,TileProfile tiles=null,bool solve=true){
  if(b.Width<800||Math.Abs(b.Width/(double)b.Height-16.0/9)>.025)return null;
  var raster=new Raster(b);var result=raster.Read(true)??raster.Read(false);
  if(result!=null&&solve){
   if(tiles!=null)foreach(var n in result.Nodes){
    if(n.Ingredient)n.Kind=tiles.Badge;
    else if(n.Cutlery)n.Kind=tiles.Meal;
    else if(n.Kind==7)n.Kind=tiles.Diamond;
   }
   result.Solve();
  }
  return result;
 }

 public static Route Join(IEnumerable<Route> input){
  var remaining=input.ToList();
  if(remaining.Count<2||remaining.Count>10||remaining.Any(p=>p==null||p.Mini)||remaining.Sum(p=>p.Nodes.Count(n=>n.Kind==0))!=1)
   throw new Exception("현재 위치가 한 장에만 보이는 같은 판의 확대 지도 2~10장을 선택하세요.");
  var first=remaining.Single(p=>p.Nodes.Any(n=>n.Kind==0));remaining.Remove(first);
  var cols=Columns(first);var result=new Route{Auto=true};
  while(remaining.Count>0){
   var candidates=new List<Tuple<Route,int>>();
   foreach(var r in remaining){
    var right=Columns(r);
    for(int len=1;len<right.Count&&len<=cols.Count;len++){
     var left=cols.Skip(cols.Count-len).ToList();
     if(left.Sum(c=>c.Count)<3)continue;
     if(Enumerable.Range(0,len).All(i=>Signature(left[i])==Signature(right[i])&&(i==len-1||Links(left[i])==Links(right[i]))))
      candidates.Add(Tuple.Create(r,len));
    }
   }
   if(candidates.Count!=1)throw new Exception("겹치는 구간이 부족하거나 중복됩니다. 같은 판에서 두 열 정도씩 겹치게 찍어 주세요.");
   var part=candidates[0];var next=Columns(part.Item1);remaining.Remove(part.Item1);
   for(int c=0;c<part.Item2;c++)for(int row=0;row<next[c].Count;row++)
   {
    var target=cols[cols.Count-part.Item2+c][row];
    target.Shop|=next[c][row].Shop;target.Sortie|=next[c][row].Sortie;
   }
   for(int i=0;i<cols.Last().Count;i++)cols.Last()[i].Next=next[part.Item2-1][i].Next.ToList();
   cols.AddRange(next.Skip(part.Item2));
  }
  for(int i=0;i<cols.Count;i++)foreach(var n in cols[i]){
   n.X=.035f+.93f*i/(cols.Count-1);result.Nodes.Add(n);
  }
  if(result.Nodes.Count>250)throw new Exception("지점이 250개를 초과합니다.");
  result.Solve();if(result.Best.Count!=cols.Count)throw new Exception("연결이 끊겼습니다. 각 지도를 확인하세요.");
  return result;
 }
 static List<List<Node>> Columns(Route r){return r.Nodes.GroupBy(n=>n.X).OrderBy(g=>g.Key).Select(g=>g.OrderBy(n=>n.Y).ToList()).ToList();}
 static string Signature(List<Node> c){return String.Join(",",c.Select(n=>Math.Round(n.Y*1440)+"-"+n.Kind));}
 static string Links(List<Node> c){return String.Join("/",c.Select(n=>String.Join(",",n.Next.Select(t=>Math.Round(t.Y*1440)))));}
}

// Keep only the graph between frames. No source bitmap or game state is retained.
#if !ACHV
sealed class Journey {
 readonly List<List<Node>> cols=new List<List<Node>>();
 Node current;HashSet<Node> expected;
 Route partial;
 bool gap;
 string previous="";
 public int Count { get{return cols.Count;} }
 public int Position {get{return current==null?-1:cols.FindIndex(c=>c.Contains(current));}}
 public bool Complete {get{return Count>0&&cols.Last().Any(n=>n.Kind==1);}}
 List<List<Node>> pendingMini;
 public void Clear(){cols.Clear();pendingMini=null;partial=null;current=null;counted=null;visitedE=visitedU=0;visitedSortie=false;expected=null;gap=false;bossTail=null;misses=0;previous="";}
 static string Sig(List<Node> c){return Cells(c,false);}
 static string Edges(List<Node> c){return LinksAt(c,false);}
 static int Row(Node n,bool mini){return (int)Math.Round((n.Y*1440-(mini?974:296))/(mini?90:216));}
 static List<List<Node>> Split(Route frame){
  return frame.Nodes.GroupBy(n=>n.X).OrderBy(g=>g.Key).Select(g=>g.OrderBy(n=>n.Y).ToList()).ToList();
 }
 static HashSet<Node> Reach(Node start){
  var seen=new HashSet<Node>{start};var q=new Queue<Node>();q.Enqueue(start);
  while(q.Count>0)foreach(var t in q.Dequeue().Next)if(seen.Add(t))q.Enqueue(t);
  return seen;
 }
 static bool Connected(List<List<Node>> list){
  if(list.Count<2)return false;
  for(int i=1;i<list.Count;i++){
   var s=new HashSet<Node>(list[i-1].SelectMany(n=>n.Next));
   if(!s.SetEquals(list[i])||list[i-1].Any(n=>n.Next.Count==0))return false;
  }
  return true;
 }
 static List<List<Node>> From(Route r,Node pin){
  var active=Reach(pin);return Split(r).Select(c=>c.Where(active.Contains).ToList()).Where(c=>c.Count>0).ToList();
 }
 // Compare all visible outgoing edges. Never match a branch solely on its colour.
 static bool Orange(int kind){return kind==7||kind==8||kind==9;}
 // Only a positive badge can override a glyph. An unmarked fork is
 // also kind 9, but is never evidence for converting a question mark.
 static int BadgeKind(Node a,Node b){
  if(a.Kind==b.Kind)return 0;
  if(a.Kind!=9&&b.Kind!=9)return 0;
  var season=a.Kind==9?a:b;var other=season==a?b:a;
  if(season.Ingredient&&!other.Ingredient&&other.Kind==3)return 9;
  if(!season.Ingredient&&!season.Cutlery&&other.Kind==8&&other.Shop)return 8;
  return 0;
 }
 static bool SyncBadge(Node real,Node cell){
  int kind=BadgeKind(real,cell);
  if(kind!=0){
   real.Kind=cell.Kind=kind;real.Ingredient=cell.Ingredient=kind==9;
   real.Shop=cell.Shop=kind==8;
  }
  if(real.Kind!=cell.Kind)return false;
  real.Sortie|=cell.Sortie;cell.Sortie=real.Sortie;
  real.Ingredient|=cell.Ingredient;cell.Ingredient=real.Ingredient;
  real.Shop=!real.Ingredient&&(real.Shop||cell.Shop);cell.Shop=real.Shop;
  return kind!=0;
 }
 List<Node> Candidates(List<List<Node>> seen,bool mini,Dictionary<Node,KeyValuePair<Node,int>> fixes=null,bool badges=false){
  var found=new List<Node>();int depth=seen.Count;
  if(depth<2||seen[0].Count!=1||seen[0][0].Kind!=0)return found;
  // Different rows can feed the same successor. The pin replaces the tile
  // icon, but its row is still visible on both the expanded map and mini-map.
  int pinRow=Row(seen[0][0],mini);
  for(int i=0;i+depth<=Count;i++)foreach(var n in cols[i]){
   if(n.Kind==1||Row(n,false)!=pinRow)continue;
   Node ambiguous=null,verified=null;
   bool anchor=false;int corrected=0;
   var frontier=new List<Node>{n};bool ok=true;
   for(int j=0;j<depth-1&&ok;j++){
    var next=frontier.SelectMany(v=>v.Next).Distinct().OrderBy(v=>v.Y).ToList();
    if(next.Count!=seen[j+1].Count){ok=false;break;}
    for(int a=0;a<next.Count;a++){
     var b=seen[j+1][a];var t=next[a];
     if(Row(t,false)!=Row(b,mini)){ok=false;break;}
     if(t.Kind==b.Kind){if(!Orange(t.Kind)||t.Shop&&b.Shop)anchor=true;continue;}
     if(badges&&BadgeKind(t,b)!=0&&++corrected<=2)continue;
     if(fixes==null||ambiguous!=null||!Orange(t.Kind)||!Orange(b.Kind)||t.Ingredient||b.Ingredient){ok=false;break;}
     ambiguous=b;verified=t;
    }
    for(int a=0;a<frontier.Count&&ok;a++){
     var real=frontier[a].Next.Select(v=>Row(v,false)).OrderBy(y=>y);
     var read=seen[j][a].Next.Select(v=>Row(v,mini)).OrderBy(y=>y);
     ok=real.SequenceEqual(read);
    }
    frontier=next;
   }
   if(ok&&badges&&(corrected==0||!anchor))continue;
   if(ok&&fixes!=null){
    if(!anchor||ambiguous==null)continue;
    fixes[n]=new KeyValuePair<Node,int>(ambiguous,verified.Kind);
   }
   if(ok)found.Add(n);
  }
  return found;
 }
 Route Notice(Route r,string message){
  r.ClearRanks();r.Best.Clear();r.Hint=message;r.Number=0;return r;
 }
 string Progress(){
  return Complete?"지도 연결 완료  ·  "+Count+"열  ·  보스까지 확인":"지도 인식 중  ·  "+Count+"열 연결  ·  오른쪽으로 천천히 이동";
 }
 // Only a unique, connected run of matching columns can identify a splice.
 // Keep the actual junctions from the newer frame, never interpolate missing edges.
 List<List<Node>> bossTail;
 static bool Matches(List<List<Node>> left,int at,List<List<Node>> right,int n){
  for(int j=0;j<n;j++){
   if(Sig(left[at+j])!=Sig(right[j]))return false;
   if(j+1<n&&Edges(left[at+j])!=Edges(right[j]))return false;
  }
  return true;
 }
 // During a pan, require three overlapping columns and a unique
 // alignment before carrying any badge across the seam.
 int BadgeOverlap(List<List<Node>> incoming){
  int answer=-1;
  for(int i=Math.Max(0,Position);i+3<=Count;i++){
   int length=Math.Min(Count-i,incoming.Count);
   if(length<3||Complete&&length<incoming.Count)continue;
   int edits=0,same=0;bool valid=true;
   for(int j=0;j<length&&valid;j++){
    var a=cols[i+j];var b=incoming[j];
    if(a.Count!=b.Count||j+1<length&&Edges(a)!=Edges(b)){valid=false;break;}
    for(int k=0;k<a.Count;k++){
     if(Row(a[k],false)!=Row(b[k],false)){valid=false;break;}
     if(a[k].Kind==b[k].Kind){same++;continue;}
     if(BadgeKind(a[k],b[k])==0||++edits>2){valid=false;break;}
    }
   }
   if(!valid||same<3||edits==0)continue;
   if(answer>=0)return -1;
   answer=i;
  }
  return answer;
 }
 void Splice(int at,List<List<Node>> incoming,int anchor){
  int cut=at+anchor;
  var first=cols[cut];
  for(int i=0;i<first.Count;i++){
   first[i].Shop|=incoming[anchor][i].Shop;
   first[i].Sortie|=incoming[anchor][i].Sortie;
  }
  for(int k=0;k<first.Count;k++)first[k].Next=incoming[anchor][k].Next.ToList();
  cols.RemoveRange(cut+1,Count-cut-1);
  cols.AddRange(incoming.Skip(anchor+1));
  gap=false;
 }
 // If an interior fork was missed, a later, centered view can confirm it
 // even after the boss was found. Only add observed edges, with a unique match.
 bool RecoverFork(List<List<Node>> part){
  if(part.Count<4||!Connected(part))return false;
  int at=-1;
  for(int i=0;i+part.Count<=Count;i++){
   if(Enumerable.Range(0,part.Count).All(j=>Sig(cols[i+j])==Sig(part[j]))){
    if(at>=0)return false;
    at=i;
   }
  }
  if(at<0)return false;
  var edits=Enumerable.Range(0,part.Count-1).Where(j=>Edges(cols[at+j])!=Edges(part[j])).ToList();
  if(edits.Count!=1)return false;
  int p=edits[0];
  if(part[p][0].X<.16f||part[p+1][0].X>.84f)return false;
  var source=cols[at+p];var dest=cols[at+p+1];
  var links=part[p].Select(n=>n.Next.Select(t=>dest[part[p+1].IndexOf(t)]).ToList()).ToList();
  if(Enumerable.Range(0,source.Count).Any(k=>source[k].Next.Except(links[k]).Any()))return false;
  for(int k=0;k<source.Count;k++)source[k].Next=links[k];
  gap=false;misses=0;return true;
 }
 bool Repair(List<List<Node>> input){
  if(Complete||input.Count<3)return false;
  // The outermost column on the left can also be clipped.
  var options=new Dictionary<int,int>();
  for(int skip=0;skip<=1&&input.Count-skip>=3;skip++){
   if(skip==1&&input[0][0].X>.18f)break;
   for(int i=Math.Max(0,Count-input.Count);i+skip+2<Count;i++){
    int n=Count-i;
    if(i+input.Count>60||i+skip<Position)continue;
    int m=skip,points=0;
    while(m<n&&Sig(cols[i+m])==Sig(input[m])){
     if(m>skip&&Edges(cols[i+m-1])!=Edges(input[m-1]))break;
     points+=input[m].Count;m++;
    }
    if(m-skip<2||points<3||n-m>3)continue;
    if(m==n&&input.Count==n)continue;
    if(m<n){
     // Require corroboration in the damaged area; reject a different map.
     int diff=0,same=0;
     for(int k=m;k<n;k++){
      var old=cols[i+k];var now=input[k];
      var ids=new HashSet<string>(Sig(old).Split(','));
      int shared=Sig(now).Split(',').Count(ids.Contains);
      same+=shared;diff+=Math.Max(old.Count,now.Count)-shared;
     }
     if(diff>2||same==0&&points<5)continue;
     // Never replace a fuller central observation with a cropped margin.
     if(input[m][0].X>.85f&&input[m].Count<=cols[i+m].Count)continue;
    }
    if(!Connected(input.Skip(skip).ToList()))continue;
    if(!options.ContainsKey(i))options[i]=m-1;
   }
  }
  if(options.Count!=1)return false;
  var fix=options.Single();Splice(fix.Key,input,fix.Value);return true;
 }
 void RetryBoss(){
  if(Complete){bossTail=null;return;}
  if(bossTail==null)return;
  var hits=new List<int>();
  for(int i=Math.Max(0,Count-bossTail.Count+1);i<=Count-2;i++){
   int n=Count-i;
   if(i+bossTail.Count<=60&&cols.Skip(i).Sum(c=>c.Count)>=3&&Matches(cols,i,bossTail,n))hits.Add(i);
  }
  if(hits.Count==1){Splice(hits[0],bossTail,Count-hits[0]-1);bossTail=null;}
 }
 // A failed mini-map is a second observation, not a reason to discard
 // the route. Both scales must agree on the new section, including links.
 static string Cells(List<Node> column,bool mini){
  return String.Join(",",column.Select(n=>Row(n,mini)+"-"+n.Kind));
 }
 static string LinksAt(List<Node> column,bool mini){
  return String.Join("/",column.Select(n=>String.Join(",",n.Next.Select(t=>Row(t,mini)).OrderBy(x=>x))));
 }
 Node RepairVisible(List<List<Node>> view){
  if(pendingMini==null||view.Count<4)return null;
  int shared=Math.Min(pendingMini.Count,view.Count);
  if(shared<4)return null;
  for(int k=0;k<shared;k++){
   if(Cells(pendingMini[k],true)!=Sig(view[k]))return null;
   if(k+1<shared&&LinksAt(pendingMini[k],true)!=Edges(view[k]))return null;
  }
  var reachable=Reach(current);
  Node origin=null;List<List<Node>> prior=null;
  int left=0,right=0,at=0;
  for(int i=Position;i+view.Count<=Count;i++){
   var pin=cols[i].Find(n=>reachable.Contains(n)&&Row(n,false)==Row(view[0][0],false));
   if(pin==null||pin.Kind==1)continue;
   var old=new List<List<Node>>{new List<Node>{pin}};
   int lo=view.Count,hi=0,anchors=0,errors=0;
   for(int k=1;k<view.Count;k++){
    var prev=old[k-1];
    var next=prev.SelectMany(n=>n.Next).Distinct().OrderBy(n=>n.Y).ToList();
    old.Add(next);
    if(Edges(prev)!=Edges(view[k-1])){
     lo=Math.Min(lo,k-1);hi=Math.Max(hi,k);
    }
    if(Sig(next)!=Sig(view[k])){
     lo=Math.Min(lo,k-1);hi=Math.Max(hi,k+1);
     errors+=Math.Max(next.Count,view[k].Count)-Sig(next).Split(',').Intersect(Sig(view[k]).Split(',')).Count();
    }else anchors+=next.Count;
   }
   // Keep both boundary columns. No guessed incoming or outgoing links.
   if(hi<=lo||hi>=view.Count||hi>shared||hi-lo>3||errors>2||anchors<4)continue;
   if(hi==shared&&(Sig(old[hi])!=Sig(view[hi])||Edges(old[hi-1])!=Edges(view[hi-1])))continue;
   if(origin!=null)return null;
   origin=pin;prior=old;left=lo;right=hi;at=i;
  }
  if(origin==null)return null;
  // Keep any node still used by another branch. Do not disconnect an
  // unseen predecessor or modify the already visited part of this run.
  var layers=new List<List<Node>>{prior[left]};
  var removed=new List<Node>();var added=new List<Node>();
  for(int k=left+1;k<right;k++){
   var layer=new List<Node>();
   foreach(var cell in view[k]){
    int row=Row(cell,false);
    var real=cols[at+k].Find(n=>Row(n,false)==row);
    if(real==null){
     real=new Node(cols[at+k][0].X,cell.Y,cell.Kind);added.Add(real);
    }else if(!prior[k].Contains(real))return null;
    layer.Add(real);
   }
   foreach(var dropped in prior[k].Except(layer)){
    if(cols[at+k-1].Except(prior[k-1]).Any(n=>n.Next.Contains(dropped)))return null;
    removed.Add(dropped);
   }
   layers.Add(layer);
  }
  layers.Add(prior[right]);
  for(int k=left;k<right;k++){
   var layer=layers[k-left];
   if(k>left){
    var column=cols[at+k];
    column.RemoveAll(removed.Contains);
    column.AddRange(layer.Where(added.Contains));
    column.Sort((a,b)=>a.Y.CompareTo(b.Y));
   }
   for(int a=0;a<layer.Count;a++){
    var real=layer[a];var cell=view[k][a];
    if(k>left){
     if(real.Kind!=cell.Kind){real.Shop=false;real.Ingredient=false;}
     real.Sortie|=cell.Sortie;
     real.Kind=cell.Kind;real.Shop|=cell.Shop;real.Ingredient|=cell.Ingredient;
    }
    real.Next=cell.Next.Select(t=>layers[k-left+1][view[k+1].IndexOf(t)]).ToList();
   }
  }
  gap=false;misses=0;return origin;
 }
 int misses;
 Route Extend(Route r){
  var pin=r.Nodes.FirstOrDefault(n=>n.Kind==0);
  var incoming=pin==null?Split(r):From(r,pin);
  if(pin!=null){
   int shown=Split(r).Count(c=>c[0].X>=pin.X);
   if(!Connected(incoming)||incoming.Count!=shown){
    // A partially visible last column must not prevent a reliable start.
    // Only store the complete prefix. A later overlapping frame must supply the rest.
    int valid=1;
    while(valid<incoming.Count&&Connected(incoming.GetRange(valid-1,2)))valid++;
    if(Count==0&&valid>=3&&valid>=shown-2){
     var prefix=incoming.Take(valid).ToList();
     foreach(var n in prefix.Last())n.Next.Clear();
     cols.AddRange(prefix);current=pin;
    }
    if(Count>0)return Notice(r,Progress());
    return Notice(r,"지도 "+valid+"열 다음 연결 불명확  ·  오른쪽으로 반 칸 이동해 주세요");
   }
   var matches=Candidates(incoming,false);
   if(Complete&&!r.Fresh&&matches.Count==0){
    if(incoming.Count>=3&&r.Nodes.Count>=5)matches=Candidates(incoming,false,null,true);
    if(matches.Count==0){
     var origin=RepairVisible(incoming);
     if(origin==null)return Notice(r,"전체 지도 보관  ·  미니맵과 현재 위치를 다시 대조해 주세요");
     var restored=Project(r,incoming,origin,false);
     if(restored.Global)restored.Hint+="  ·  구간 복구";
     return restored;
    }
   }
   if(Count>0&&matches.Count==1&&(!r.Fresh||Position==0&&matches[0]==current)){
    if(r.Fresh&&Complete){gap=false;return Project(r,incoming,current,false);}
    if(current!=null&&!Reach(current).Contains(matches[0]))return Notice(r,"이전 위치에서 연결되지 않음  ·  지도 다시 읽기");
    current=matches[0];Visit(current);expected=null;
    if(Complete)return Project(r,incoming,current,false);
    if(Position+incoming.Count<=Count){gap=false;return Notice(r,Progress());}
   }
   if(Count==0||r.Fresh||matches.Count==0){
    Clear();cols.AddRange(incoming);current=pin;
    if(Complete)return Project(r,incoming,current,false);
    return Notice(r,Progress());
   }
   return Notice(r,Progress());
  }
  if(Count==0)return Notice(r,"현재 위치가 보이도록 왼쪽으로 이동한 뒤 다시 시작하세요");
  if(incoming.Count<2)return Notice(r,"지도를 읽고 있습니다");
  var offsets=new List<int>();
  for(int i=0;i<Count;i++){
   int overlap=Math.Min(Count-i,incoming.Count);
   var left=cols.GetRange(i,overlap);
   if(left.Sum(c=>c.Count)<3)continue;
   if(Matches(cols,i,incoming,overlap))
    offsets.Add(i);
  }
  if(offsets.Count==0&&incoming.Count>=3&&Connected(incoming)){
   int align=BadgeOverlap(incoming);
   if(align>=0)offsets.Add(align);
  }
  if(offsets.Count!=1){
   if(offsets.Count==0&&RecoverFork(incoming))return Notice(r,"갈림길 복구  ·  "+Progress());
   if(Complete)return Notice(r,"보스까지 "+Count+"열 보관  ·  미니맵에서 위치 대조");
   if(offsets.Count==0&&Repair(incoming)){
    misses=0;RetryBoss();return Notice(r,"끝 구간 복구  ·  "+Progress());
   }
   if(incoming.Last().Any(v=>v.Kind==1)&&Connected(incoming))bossTail=incoming;
   gap=true;misses++;
   string hint=misses<5?"마지막 열을 화면 가운데로 옮겨 주세요":"시작 지점으로 돌아가 다시 읽거나 ‘지도 다시 읽기’를 누르세요";
   return Notice(r,"연결 구간 누락  ·  "+Count+"열 보관  ·  "+hint);
  }
  int at=offsets[0],len=Count-at;
  for(int j=0;j<Math.Min(len,incoming.Count);j++)
   for(int k=0;k<incoming[j].Count;k++)SyncBadge(cols[at+j][k],incoming[j][k]);
  if(len<incoming.Count){
   if(Complete||Count+incoming.Count-len>60||!Connected(incoming.Skip(len-1).ToList())){
    gap=true;return Notice(r,Count+"열 보관  ·  연결선이 잘렸습니다. 두 열을 겹쳐 다시 이동하세요");
   }
   Splice(at,incoming,len-1);
  }
  misses=0;gap=false;RetryBoss();return Notice(r,Progress());
 }
 // Only confirmed pinned locations count. Panning and recalculation never advance visits.
 int visitedE,visitedU;
 bool visitedSortie;
 struct Visits {
  public int Elite,Unknown;
  public bool Sortie;
 }
 Node counted;
 void Visit(Node n){
  visitedSortie|=n.Sortie;
  if(n==counted)return;
  var start=counted??cols[0][0];
  // When frames were missed, count only visits guaranteed across all
  // connecting paths. The suggested route itself is never proof of a visit.
  if(start!=n){
   var frontier=new Dictionary<Node,Visits>{{start,new Visits{Sortie=start.Sortie}}};
   while(frontier.Count>0&&!frontier.ContainsKey(n)){
    var next=new Dictionary<Node,Visits>();
    foreach(var pair in frontier)foreach(var t in pair.Key.Next){
     Visits value=pair.Value,old;
     if(t.Kind==4)value.Elite++;
     if(t.Kind==3)value.Unknown++;
     value.Sortie|=t.Sortie;
     if(next.TryGetValue(t,out old)){
      value.Elite=Math.Min(value.Elite,old.Elite);
      value.Unknown=Math.Min(value.Unknown,old.Unknown);
      value.Sortie&=old.Sortie;
     }
     next[t]=value;
    }
    frontier=next;
   }
   Visits confirmed;
   if(frontier.TryGetValue(n,out confirmed)){
    visitedE+=confirmed.Elite;visitedU+=confirmed.Unknown;visitedSortie|=confirmed.Sortie;
   }
  }
  counted=n;
 }
 // A window without a pin is a view, never a move by the player.
 // Match the observed rows and all edges between observed cells. Require a
 // unique origin and a continuous visible section of the same optimal path.
 Route Follow(Route r){
  var view=Split(r);
  if(view.Count<2||r.Nodes.Count<4||r.Nodes.Sum(v=>v.Next.Count)<3)return r;
  bool local=!Complete;
  if(local&&(partial==null||!r.Mini||Count!=0))return r;
  var grid=local?Split(partial):cols;
  int first=local?0:Position;
  if(first<0)return r;
  int start=-1,length=0;
  for(int i=first+1;i<grid.Count;i++){
   int count=Math.Min(view.Count,grid.Count-i);
   if(!local&&count!=view.Count||count<2)continue;
   if(local&&(count<3||view.Take(count).Sum(c=>c.Count)<5))continue;
   bool valid=true;
   for(int j=0;j<count&&valid;j++){
    var refCol=grid[i+j];
    foreach(var b in view[j]){
     var t=refCol.Find(v=>Row(v,local)==Row(b,r.Mini)&&v.Kind==b.Kind);
     if(t==null){valid=false;break;}
     if(j+1==count)continue;
     foreach(var dest in view[j+1]){
      int row=Row(dest,r.Mini);
      if(t.Next.Any(v=>Row(v,local)==row)!=b.Next.Contains(dest)){valid=false;break;}
     }
     if(!valid)break;
    }
   }
   if(!valid)continue;
   if(start>=0)return r;
   start=i;length=count;
  }
  if(start<0)return r;
  List<Node> path;
  if(local){
   partial.Weight=(int[])r.Weight.Clone();partial.Goals=r.Goals;partial.Solve();path=partial.Best;
   r.GoalText=partial.GoalText;
  }else{
   path=new RoutePlan(r,current,v=>v.Kind==1,visitedE,visitedU,visitedSortie).Path;
   if(path.Count==0)return r;
  }
  int skip=start-first;
  if(skip+length>path.Count)return r;
  var shown=new List<Node>();
  for(int k=0;k<length;k++){
   var refNode=path[skip+k];
   var v=view[k].Find(n=>Row(n,r.Mini)==Row(refNode,local)&&n.Kind==refNode.Kind);
   if(v==null||k>0&&!shown.Last().Next.Contains(v))return r;
   shown.Add(v);
  }
  r.Best=shown;r.StepBase=skip;r.Global=!local;r.Number=0;
  r.Hint=(local?"부분 경로":r.Mini?"전체 경로":"지도 연결 완료")+"  ·  "+(start+1)+"~"+(start+length)+" / "+grid.Count+"열"+r.GoalText;
  return r;
 }
 Route Project(Route r,List<List<Node>> seen,Node origin,bool change){
  pendingMini=null;
  // Commit badge corrections only after a unique, reachable match.
  bool corrected=false;
  origin.Sortie|=seen[0][0].Sortie;
  var layer=new List<Node>{origin};
  for(int j=1;j<seen.Count;j++){
   layer=layer.SelectMany(t=>t.Next).Distinct().ToList();
   foreach(var cell in seen[j]){
    var real=layer.FirstOrDefault(t=>Row(t,false)==Row(cell,r.Mini));
    if(real==null)continue;
    corrected|=SyncBadge(real,cell);
   }
  }
  // Calculate from the actual position through the boss, then draw only the visible prefix.
  Visit(origin);
  var plan=new RoutePlan(r,origin,v=>v.Kind==1,visitedE,visitedU,visitedSortie);
  if(plan.Path.Count<2)return Notice(r,"보스까지 경로가 끊겼습니다. 확대 지도를 다시 확인하세요");
  var path=new List<Node>{seen[0][0]};
  for(int j=1;j<seen.Count&&j<plan.Path.Count;j++){
   var p=plan.Path[j];
   var target=path.Last().Next.FirstOrDefault(b=>b.Kind==p.Kind&&Row(b,r.Mini)==Row(p,false));
   if(target==null)return Notice(r,"경로 대조 실패  ·  확대 지도 재인식 필요");
   path.Add(target);
  }
  if(path.Count<2)return Notice(r,"다음 지점 확인 중");
  string prefs=String.Join(",",r.Weight)+"/"+r.Goals;
  bool weightsChanged=previous!=""&&previous!=prefs;
  previous=prefs;current=origin;
  long top=plan.Values.Values.Max();
  expected=new HashSet<Node>(plan.Values.Where(pair=>pair.Value==top).Select(pair=>pair.Key));
  r.Rank(origin,plan.Values,t=>path[0].Next.FirstOrDefault(b=>b.Kind==t.Kind&&Row(b,r.Mini)==Row(t,false)));
  r.Best=path;r.Global=true;
  string reason=change?"경로 이탈 · 재계산":weightsChanged?"우선순위 변경 · 재계산":r.Mini?"전체 경로":"지도 연결 완료";
  r.Hint=reason+"  ·  "+(Position+1)+" / "+Count+"열  ·  보스까지 "+(Count-1-Position)+"회"+r.GoalText;
  if(corrected)r.Hint+="  ·  시즌 표식 보정";
  return Number(r);
 }
 Route Number(Route r){
  if(!r.Mini||r.Best.Count<2)return r;
  var choices=r.Best[0].Next.OrderBy(t=>t.Y).ToList();
  if(choices.Count!=r.Arrows.Count||!choices.Contains(r.Best[1])){
   r.Hint+="  ·  번호 확인 중";return r;
  }
  r.Number=choices.IndexOf(r.Best[1])+1;
  for(int i=0;i<choices.Count;i++){
   if(r.Top.Contains(choices[i]))r.FirstNumbers.Add(i+1);
   if(r.Second.Contains(choices[i]))r.SecondNumbers.Add(i+1);
  }
  r.Hint+="  ·  "+r.Number+"번 추천 "+r.Best[1].Label;
  if(r.FirstNumbers.Count>1)r.Hint+="  ·  "+String.Join("·",r.FirstNumbers.Where(n=>n!=r.Number))+"번 동점";
  if(r.SecondNumbers.Count>0)r.Hint+="  ·  차선 "+String.Join("·",r.SecondNumbers)+"번";
  return r;
 }
 public Route Push(Route r,int[] w,bool showSecond=true,int goals=0){
  r.Goals=goals;r.GoalText="";r.ClearRanks();r.ShowSecond=showSecond;
  r.Weight=(int[])w.Clone();r.Global=false;r.Number=0;
  r.StepBase=0;
  var pin=r.Nodes.FirstOrDefault(n=>n.Kind==0);
  if(!r.Mini){
   var resultFull=Extend(r);
   return pin==null&&Complete?Follow(resultFull):resultFull;
  }
  if(pin==null)return Follow(Notice(r,"현재 위치를 확인할 수 없습니다"));
  var visible=From(r,pin);
  if(visible.Count<2||visible.Sum(c=>c.Count)!=r.Nodes.Count||!Connected(visible))return Notice(r,"이동 가능 지점 확인 중  ·  추천 보류");
  var candidates=Candidates(visible,true);
  if(r.Fresh&&Count>0&&(!candidates.Contains(cols[0][0])||Position>0)){
   Clear();return Notice(r,"새 지도 감지  ·  M으로 확대 지도를 열어 주세요");
  }
  if(Count==0){
   if(visible.Count<3)return Notice(r,"다음 구간 확인 중");
   r.Solve();partial=r;r.Hint="보이는 구간만  ·  M으로 전체 지도 인식"+r.GoalText;return Number(r);
  }
  if(!Complete)return Notice(r,gap?"누락 구간이 있습니다. 확대 지도를 다시 열어 주세요":"지도 "+Count+"열 확인  ·  보스까지 스크롤해 주세요");
  // Direct badge evidence takes priority over the single orange fallback.
  if(candidates.Count==0&&!r.Fresh&&visible.Count>=3&&r.Nodes.Count>=5)
   candidates=Candidates(visible,true,null,true);
  Dictionary<Node,KeyValuePair<Node,int>> fixes=null;
  if(candidates.Count==0&&!r.Fresh&&visible.Count>=3&&r.Nodes.Count>=5){
   fixes=new Dictionary<Node,KeyValuePair<Node,int>>();
   candidates=Candidates(visible,true,fixes);
  }
  if(candidates.Count==0){
   pendingMini=visible;
   return Notice(r,"지도 불일치  ·  M으로 현재 위치를 열어 구간 복구");
  }
  var reachable=Reach(current);
  var possible=candidates.Where(reachable.Contains).ToList();
  if(possible.Count==0)return Notice(r,"이전 위치에서 연결되지 않음  ·  M으로 현재 위치를 확인하세요");
  if(possible.Count>1)return Notice(r,"같은 배치 "+possible.Count+"곳  ·  M으로 현재 위치를 확인하세요");
  var actual=possible[0];
  if(fixes!=null){var fix=fixes[actual];fix.Key.Kind=fix.Value;}
  bool off=actual!=current&&expected!=null&&!expected.Any(e=>e==actual||Reach(e).Contains(actual));
  var result=Project(r,visible,actual,off);
  if(fixes!=null&&result.Global)result.Hint+="  ·  주황 보정";
  return result;
 }
}

#endif
