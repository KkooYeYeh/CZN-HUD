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
[assembly:System.Reflection.AssemblyVersion(Edition.Achv+".0")]
class Line {
 public string Text; public Rectangle Box;
 public Line(string t,Rectangle b){Text=t;Box=b;}
}
class OcrReadException:Exception {
 public OcrReadException(Exception cause):base(cause.Message,cause){}
}
static partial class Recognizer {
 // A horizontal rule below the check name and the target value under
 // it identify the roll panel. The die face is animated, never score it.
 internal static bool DicePanel(Bitmap b){
  if(b.Width<480||b.Height<270)return false;
  int mid=b.Width/2,y=(int)Math.Round(b.Height*260.5/1440);
  int delta=Math.Max(2,b.Height/240),span=Math.Max(1,b.Height/480);
  int bright=0;
  for(int i=-8;i<=8;i++){
   int x=mid+i*b.Width/120;
   int bg=Math.Max(b.GetPixel(x,y-delta).G,b.GetPixel(x,y+delta).G);
   for(int j=y-span;j<=y+span;j++)
    if(b.GetPixel(x,j).G>=bg+24){bright++;break;}
  }
  if(bright<13)return false;
  // Require both light strokes and dark gaps where the target is drawn.
  int ink=0,space=0;
  for(int i=-64;i<=64;i+=4)for(int j=290;j<=346;j+=4){
   Color c=b.GetPixel(mid+i*b.Width/2560,j*b.Height/1440);
   if(c.R>178&&c.G>178&&c.B>178)ink++;
   if(c.G<128)space++;
  }
  return ink>=6&&space>=90;
 }
 internal static int DiceWord(string text){
  switch(Key(text)){
   case "성공":case "대성공":case "판정성공":case "굴림성공":case "주사위성공":
   case "주사위판정성공":case "주사위굴림성공":case "success":case "greatsuccess":return 1;
   case "실패":case "대실패":case "판정실패":case "굴림실패":case "주사위실패":
   case "주사위판정실패":case "주사위굴림실패":case "failure":case "fail":return 2;
   default:return 0;
  }
 }
 // The two circles in 성공 often get split off by Korean OCR. Check
 // the actual lettering inside the gold ribbon, never just its color.
 static readonly string[] successInk={
  ".....##......#.....###########...",
  ".....##......#..............##...",
  ".....##...####..............##...",
  "....###...####.........#....#....",
  "....####.....#.........##...#....",
  "...##..##....#.........##........",
  "..##....##...#...###############.",
  "..#..........#....#############..",
  ".................................",
  ".....########........#######.....",
  "....##......##.....##########....",
  "....##.......#.....##.......##...",
  "....##.......#.....#........##...",
  "....###....###.....###.....###...",
  ".....########.......#########...."
 };
 static bool SuccessRibbon(Bitmap b){
  int w=b.Width,h=b.Height;
  foreach(int x in new[]{1180,1380}){
   var c=b.GetPixel(x*w/2560,976*h/1440);
   if(c.R<175||c.G<145||c.R-c.B<42)return false;
  }
  int ink=0,extra=0,total=0;
  for(int y=0;y<successInk.Length;y++){
   var line=successInk[y];
   for(int x=0;x<line.Length;x++){
    bool dark=b.GetPixel((1234+x*3)*w/2560,(955+y*3)*h/1440).G<146;
    if(line[x]=='#'){total++;if(dark)ink++;}
    else if(dark)extra++;
   }
  }
  return ink*100>=total*72&&extra*100<=total*35;
 }
 internal static int DiceResult(Bitmap b){
  // Outcome ribbon below the die, not its rolling number, reward text
  // or the pre-roll TOUCH prompt. Korean OCR can split large syllables.
  if(SuccessRibbon(b))return 1;
  foreach(int scale in new[]{1,2,3}){
   using(var region=new Bitmap(104*scale+60,26*scale+40,PixelFormat.Format32bppArgb)){
    using(var g=Graphics.FromImage(region)){
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     g.Clear(b.GetPixel(b.Width*1160/2560,b.Height*976/1440));
     g.DrawImage(b,new Rectangle(30,20,104*scale,26*scale),1124f*b.Width/2560,937f*b.Height/1440,
      312f*b.Width/2560,78f*b.Height/1440,GraphicsUnit.Pixel);
    }
    var lines=ReadRaw(region);
    if(lines.Count!=1)continue;
    var box=lines[0].Box;
    if(box.Height<7*scale||Math.Abs(box.Left+box.Width/2-region.Width/2)>region.Width/9)continue;
    int found=DiceWord(lines[0].Text);
    if(found!=0)return found;
   }
  }
  return 0;
 }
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
 // Only identical input pixels may share an OCR result. Never cache a visit,
 // an achievement decision, or caller-adjusted coordinates.
 sealed class OcrEntry {
  internal Size Size;
  internal byte[] Pixels;
  internal Line[] Lines;
 }
 const int CacheBytes=8*1024*1024;
 static readonly LinkedList<OcrEntry> recent=new LinkedList<OcrEntry>();
 static int cachedBytes;
 [DllImport("msvcrt.dll",CallingConvention=CallingConvention.Cdecl)]
 static extern int memcmp(IntPtr input,byte[] saved,UIntPtr bytes);
 internal static void ClearOcr(){lock(recent){recent.Clear();cachedBytes=0;}}
 static List<Line> ReadRaw(Bitmap source){
  var size=source.Size;
  long len=(long)size.Width*size.Height*4;
  if(len>CacheBytes/2||source.PixelFormat!=PixelFormat.Format32bppArgb)return RunOcr(source);
  byte[] pixels;
  var bits=source.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.ReadOnly,source.PixelFormat);
  try{
   pixels=null;
   if(bits.Stride==size.Width*4){
    lock(recent){
     for(var node=recent.First;node!=null;node=node.Next){
      var item=node.Value;
      if(item.Size!=size||memcmp(bits.Scan0,item.Pixels,(UIntPtr)(uint)len)!=0)continue;
      recent.Remove(node);recent.AddFirst(node);
      return item.Lines.Select(l=>new Line(l.Text,l.Box)).ToList();
     }
    }
    pixels=new byte[(int)len];Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);
   }
  }finally{source.UnlockBits(bits);}
  var lines=RunOcr(source);
  if(pixels!=null){
   var entry=new OcrEntry{Size=size,Pixels=pixels,Lines=lines.Select(l=>new Line(l.Text,l.Box)).ToArray()};
   lock(recent){
    while(recent.Count>=16||cachedBytes+len>CacheBytes){
     cachedBytes-=recent.Last.Value.Pixels.Length;recent.RemoveLast();
    }
    recent.AddFirst(entry);cachedBytes+=pixels.Length;
   }
  }
  return lines;
 }
 static List<Line> RunOcr(Bitmap source){
  try{return ReadKorean(source);}catch(Exception ex){throw new OcrReadException(ex);}
 }
 static List<Line> ReadKorean(Bitmap source){
  var engine=OcrEngine.TryCreateFromLanguage(new Language("ko"));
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
 public static List<Line> Header(Bitmap b,List<string[]> rules=null){return Header(b,rules,null);}
 internal static List<Line> Header(Bitmap b,List<string[]> rules,bool? cards){
  var first=ReadBand(b);
  if(rules==null||rules.Count==0||Excluded(first)||Region(first,b.Size,rules,false)!="")return first;
  bool hasHeader=first.Any(l=>l.Box.X<b.Width*.25&&Key(l.Text).Length>=2);
  if(!hasHeader){
   if(!cards.HasValue)cards=Cards(b);
   if(!cards.Value&&!first.Any(l=>l.Box.X>=b.Width*.25&&Key(l.Text).Length>=10))return first;
  }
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
  if(scope||(cards??Cards(b))){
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
  return ReadChoices(b,capture,out names,mark,count);
 }
 internal static string[] ReadChoices(Bitmap b,bool capture,out string[] names,int mark,int count,Point[] tops=null){
  var centers=count==2?new[]{946,1614}:count==3?new[]{612,1280,1948}:Centers(b);
  bool located=tops!=null&&tops.Length>0&&(count==0||count==tops.Length);
  if(located&&count==0)centers=tops.Select(p=>p.X*2560/b.Width).ToArray();
  var keys=new string[centers.Length];names=capture?new string[keys.Length]:null;
  for(int i=0;i<keys.Length;i++){
   int x=(centers[i]-280)*b.Width/2560,dy=i==mark?88:0;
   if(located){
    int measured=(int)Math.Round(tops[i].Y*1440.0/b.Height);
    if(Math.Abs(1080-dy-measured)>4)dy=1080-measured;
   }
   if(capture){
    var title=new Rectangle(x,(1120-dy)*b.Height/1440,586*b.Width/2560,56*b.Height/1440);
    // Keep edge strokes out of the text segmentation without including adjoining controls.
    int pad=Math.Max(2,b.Width*12/2560);
    using(var part=new Bitmap(title.Width+2*pad,title.Height,PixelFormat.Format32bppArgb)){
     using(var g=Graphics.FromImage(part)){
      g.Clear(Color.Black);
      g.DrawImage(b,new Rectangle(pad,0,title.Width,title.Height),title,GraphicsUnit.Pixel);
     }
     names[i]=String.Join(" ",ReadRaw(part).Select(l=>l.Text.Trim())).Trim();
    }
   }
   int effectHeight=160+Math.Max(0,dy-(i==mark?88:0));
   var rect=Rectangle.Intersect(new Rectangle(0,0,b.Width,b.Height),new Rectangle(x,(1176-dy)*b.Height/1440,
    588*b.Width/2560,effectHeight*b.Height/1440));
   using(var part=b.Clone(rect,PixelFormat.Format32bppArgb))
    keys[i]=Key(String.Join("",ReadRaw(part).Select(l=>l.Text)));
  }
  return keys;
 }
 // Read the outlined number tabs, which stay attached to the cards even when expanded.
 // Coordinates returned here are in the source bitmap's client pixels.
 internal static Point[] CardTops(Bitmap image,int slots){
  int w=image.Width,h=image.Height;
  if(w<320||h<200)return new Point[0];
  var found=new List<Point>();
  // A bright lower outline is split by a notch directly below each number tab.
  // Locate those centers first; don't infer a missing card from its neighbors.
  var centers=new List<int>();
  if(slots==0)foreach(int edge in new[]{1380,1292}){
   for(int dy=-4;dy<=4;dy++){
    int y=(edge+dy)*h/1440,start=-1,previous=-1;
    for(int x=0;x<2560;x+=5){
     Color p=image.GetPixel(x*w/2560,y);
     if(p.R>165&&p.G>165&&p.B>165){if(start<0)start=x;continue;}
     if(start<0)continue;
     if(x-start>=170&&x-start<=315){
      int mid=(x+start)/2;
      if(previous>=0&&Math.Abs(mid-previous-320)<36){
       int cx=(mid+previous)/2;
       if(cx>=280&&cx<=2280&&!centers.Any(k=>Math.Abs(k-cx)<120))centers.Add(cx);
       previous=-1;
      }else previous=mid;
     }
     start=-1;
    }
   }
  }
  if(slots>0){
   centers.Clear();
   for(int i=0;i<slots;i++)centers.Add(1280+(2*i-slots+1)*334);
  }
  if(centers.Count==0)return new Point[0];
  var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{
   double sx=w/2560.0,sy=h/1440.0;
   var row=new byte[w*4];
   int half=Math.Max(2,(int)(sx*10)),span=(int)Math.Round(34*sy);
   int tolerance=Math.Max(1,(int)Math.Ceiling(1.5*sy));
   Func<int,int,int> green=(x,y)=>Marshal.ReadByte(data.Scan0,y*data.Stride+4*x+1);
   for(int y=(int)(h*.77);y>h*.33&&found.Count<centers.Count;y--){
    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
    foreach(int center in centers)for(int x=(int)((center-32)*sx);x<=(center+26)*sx;x+=half){
     if(row[x*4+1]<90||row[(x+half)*4+1]<90||row[x*4]<88)continue;
     if(green(x,y+3*tolerance)>100)continue;
     int best=0,bx=0;
     for(int cx=x;cx<=x+half;cx+=Math.Max(1,half/4)){
      int dark=0,top=0,bottom=0;
      for(int j=-1;j<=1;j+=2){
       int side=cx+j*(int)Math.Round(14*sx);
       for(int k=1;k<=3;k++)if(green(side,y-span*k/4)<102)dark++;
      }
      if(dark<5)continue;
      int body=0;
      for(int k=-4;k<=4;k++)if(green(cx+k*(int)(sx*52),y+(int)(sy*14))<110)body++;
      if(body<7)continue;
      for(int j=-2;j<=2;j++){
       int px=cx+j*half/2;
       if(row[px*4+1]>=90)bottom++;
       for(int d=-tolerance;d<=tolerance;d++)if(green(px,y-span+d)>115){top++;break;}
      }
      if(bottom<4||top<4)continue;
      int sides=0;
      for(int j=-1;j<=1;j+=2)for(int d=-tolerance*2;d<=tolerance*2;d++)
       if(green(cx+j*(int)Math.Round(26*sx)+d,y-span/2)>117){sides++;break;}
      if(sides!=2)continue;
      int score=dark+top+bottom;
      if(score>best){best=score;bx=cx;}
     }
     if(best==0||found.Any(p=>Math.Abs(p.X-bx)<w*.13))continue;
     int at=slots>0?(int)Math.Round(center*sx):bx+(int)Math.Round(4*sx);
     found.Add(new Point(at,y-span/2));break;
    }
   }
  }finally{image.UnlockBits(data);}
  return found.OrderBy(p=>p.X).ToArray();
 }
 // The room name retracts, but the left end of its icon plate stays in place.
 // Sample the two horizontal edges and the dark insets, outside the animated icon.
 internal static bool RoomBadge(Bitmap frame){
  int matches=0;
  for(int x=12;x<=92;x+=20){
   int px=x*frame.Width/2560;
   int edges=0;
   for(int edge=0;edge<2;edge++){
    int y=edge==0?249:414;
    int inset=(edge==0?270:393)*frame.Height/1440;
    var dark=frame.GetPixel(px,inset);
    if(Math.Max(dark.R,Math.Max(dark.G,dark.B))>72)continue;
    int center=y*frame.Height/1440,range=Math.Max(2,frame.Height/300);
    for(int i=center-range;i<=center+range;i++){
     Color c=frame.GetPixel(px,i);
     if(c.R+c.G+c.B>255&&c.R+c.G+c.B>dark.R+dark.G+dark.B+120){edges++;break;}
    }
   }
   if(edges==2&&++matches>=3)return true;
  }
  return false;
 }
 // A choice may move or change entirely within the current encounter.
 // Equipment also has a side badge, but its orange confirm button is not Continue.
 internal static bool RoomScreen(Bitmap frame,bool cards,bool button){
  if(cards)return true;
  if(!RoomBadge(frame))return false;
  // White text on the equipment confirmation covers more of the orange samples.
  return button||!OrangeSurface(frame,frame.Height,20)||ContinueButton(frame,frame.Height);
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
  {"연구자의 야영지","연구자+야영지|야영지+오염측정기|연구자+떠날+남을|오염측정기+기록|에테아+정화장치|정화효율+기록표"},
  {"자연의 선택","대리자+불씨|대리자+굴레|불씨+계승+미숙"},
  {"작은 나무","어린숲지기+새싹+밀렵꾼|숲의길라잡이+가리키|숲의길라잡이+길만가리킨|길라잡이+작은나무|서툰+대리자+오염|대리자+오염+걷어내"},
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
  if(Slots.Any(Locked))lines.Add("\r\n미공개 일수는 촬영 당시 기준입니다.");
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
 // Extract the actual reward from the condition. Achievement titles can be unrelated.
 static readonly Regex Gain=new Regex(@"(?:^|\s)(?:획득|얻기)(?=$|[\s,.(])");
 static readonly Regex Category=new Regex(@"(?:^|\s)(장비|카드|아이템|유물|재료|소모품|보상|장신구|무기|방어구|자원|재화|식재료|요리|기억|토큰|보석)\s+(.+)$");
 static readonly Regex Quantity=new Regex(@"\s*[\d,]+\s*(?:개|장|회|번|TB|점|종)\s*$",RegexOptions.IgnoreCase);
 static bool Target(string condition,out string kind,out string item){
  kind=item="";
  var m=Gain.Match(condition);
  if(!m.Success)return false;
  string subject=condition.Substring(0,m.Index).Trim();
  if(Regex.IsMatch(subject,@"무작위|모든|모두|전부|전체|아무거나|임의의"))return false;
  subject=Quantity.Replace(subject,"").Trim();
  var cat=Category.Match(subject);
  if(cat.Success){kind=cat.Groups[1].Value;subject=cat.Groups[2].Value.Trim();}
  else subject=Regex.Replace(subject,@"^(?:일반|고급|희귀|영웅|전설|신화)\s+","");
  var bracket=Regex.Match(subject,@"[\[「‘<]([^\]」’>]+)[\]」’>](?:을|를)?$");
  item=bracket.Success?bracket.Groups[1].Value.Trim():subject;
  return Recognizer.Key(item).Length>=2&&!Regex.IsMatch(item,@"^(?:(?:일반|고급|희귀|영웅|전설|신화|시즌|랜덤)\s*)*(?:장비|카드|보상|아이템|재료|유물|자원|재화|무기|방어구|요리|소모품|장신구)$");
 }
 static bool NamedEffect(string effect,string key){
  // Require a named gain on this option, never a matching title, rarity or inventory cost.
  if(String.IsNullOrEmpty(effect)||!effect.Contains(key))return false;
  return Regex.IsMatch(effect,Regex.Escape(key)+@"(?:을|를)?(?:[0-9]+(?:개|장|회|점|종)?)?(?:획득|얻기|얻는다|받는다)");
 }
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
  return r[4].Contains("획득")||r[4].Contains("얻기");
 }
 public static List<RewardHint> Match(string[] choices,List<string[]> rules,string scope,bool rewards,bool related){
  var hits=new List<RewardHint>();
  if(choices==null)return hits;
  bool ambiguous=scope==""&&rules.Where(r=>r[1]!="").Select(r=>r[1]).Distinct().Skip(1).Any();
  var bundles=related?Bundle.Read(rules):new List<Bundle>();
  var sets=new List<string[]>();
  foreach(var row in rules){
   if(ambiguous&&row[1]!=""||scope!=""&&row[1]!=""&&scope!=row[1]||Deferred(row))continue;
   bool shared=Shared(row);
   if(shared&&related&&row[0]=="0"&&!Bundle.Has(row))sets.Add(row);
   string kind,item;
   if(!Target(row[4],out kind,out item))continue;
   string key=Recognizer.Key(item);
   for(int i=0;i<choices.Length;i++){
    if(!NamedEffect(choices[i],key))continue;
    var hit=new RewardHint{Choice=i+1,Kind=kind,Item=item,Name=row[3]};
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
   for(int i=0;i<choices.Length;i++){
    if(!Effect(row[5],choices[i])||row[4].Contains("획득")||row[4].Contains("얻기"))continue;
    hits.Add(new RewardHint{Choice=i+1,Group=row[2],Name=row[3],Detail=row[4]});
   }
  }
  return hits.OrderBy(h=>h.Group=="공통"?0:h.Group=="묶음"?1:2).ThenBy(h=>h.Choice)
   .GroupBy(h=>new{h.Choice,h.Item,h.Name,h.Group}).Select(g=>g.First()).ToList();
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
 public void ClearMenu(){Scene=null;Scan=new MenuScan();Review=new ChoiceReview();GoalName="";Picking=-1;Roll=0;}
 public readonly HashSet<string> Suggested=new HashSet<string>(),Inferred=new HashSet<string>(),Touched=new HashSet<string>();
 public void ClearSuggestions(){Suggested.Clear();Inferred.Clear();}
 public void OverrideSuggestion(string name){Touched.Add(name);Suggested.Remove(name);Inferred.Remove(name);}
 // Keep a completed notice across OCR dropouts until a map or another room is identified.
 public void Clear(){ClearMenu();ClearSuggestions();Touched.Clear();Name="";Seen=Ask=Closed=AtMap=CompletedOnly=OpenedManually=false;}
 public void SampleChoice(int mark,int count,DateTime time){
  if(Suggested.Count>0)return;
  if(!Scan.Unsure)Review.Sample(Scene,mark,count,time);
  else if(Scene!=null&&count>0&&(count!=Scene.Names.Length||mark!=Review.Index)){
   // A different highlight or explicit deselection invalidates the old slot.
   // Do not transfer it to a new menu until its titles have settled.
   Review.Sample(Scene,-1,count,time);
  }
 }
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
  get{return !Closed&&!OpenedManually&&!Review.Manual&&Touched.Count==0&&Suggested.Count==0;}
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
