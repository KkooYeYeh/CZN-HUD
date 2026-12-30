using System;
using System.Drawing;
using System.Collections.Generic;

sealed class Palette {
 readonly Dictionary<string,Color> colors=new Dictionary<string,Color>();
 readonly Dictionary<string,int> values=new Dictionary<string,int>();
 internal Color C(string key){return colors[key];}
 internal int I(string key){return values[key];}
 internal float K(string key){return values[key]/100f;}
 internal int Scale(int value){return (int)Math.Round(value*K("scale"));}
 internal FontStyle Weight{get{return I("bold")==1?FontStyle.Bold:FontStyle.Regular;}}
 internal Color Fill(Color color,string key="transparency"){
  return Color.FromArgb((255*(100-I(key))+50)/100,color);
 }
 static readonly Dictionary<string,Palette> current=new Dictionary<string,Palette>{
  {"B01",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF006F69))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"edge",Color.FromArgb(unchecked((int)0xFF006F69))}},values={{"stroke",1},{"font",100},{"bold",0},{"pad",8},{"py",3},{"gap",3},{"width",0},{"height",34}}}},
  {"B02",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"text",Color.FromArgb(unchecked((int)0xFF142439))},{"edge",Color.FromArgb(unchecked((int)0xFFC6D3DE))}},values={{"stroke",1},{"font",100},{"bold",0},{"pad",8},{"py",3},{"gap",3},{"width",0},{"height",34}}}},
  {"B03",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF006F69))},{"off",Color.FromArgb(unchecked((int)0xFF546373))},{"knob",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"scale",100}}}},
  {"B04",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF006F69))},{"bg",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"edge",Color.FromArgb(unchecked((int)0xFF647788))},{"tick",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"scale",100}}}},
  {"B05",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF142439))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"surface",Color.FromArgb(unchecked((int)0xFFEDF3F7))},{"status",Color.FromArgb(unchecked((int)0xFF006F69))}},values={{"offset",4},{"bold",1}}}},
  {"B06",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF142439))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"surface",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"alt",Color.FromArgb(unchecked((int)0xFFEDF3F7))},{"grid",Color.FromArgb(unchecked((int)0xFFDCDCDC))}},values={{"pad",3},{"py",5},{"bold",1}}}},
  {"B07",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF0F1826))},{"text",Color.FromArgb(unchecked((int)0xFFB0C4DE))}}}},
  {"B08",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFFFF4DA))},{"text",Color.FromArgb(unchecked((int)0xFF6F3D07))}}}},
  {"O01",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFFA134FF))},{"off",Color.FromArgb(unchecked((int)0xFF005547))},{"active",Color.FromArgb(unchecked((int)0xFFF0DAFF))},{"normal",Color.FromArgb(unchecked((int)0xFF84CDB6))},{"lit",Color.FromArgb(unchecked((int)0xFFD392FF))},{"edge",Color.FromArgb(unchecked((int)0xFF248F77))}},values={{"transparency",30},{"stroke",1},{"font",100},{"bold",1},{"scale",100},{"widthScale",100},{"spacing",100}}}},
  {"O02",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFB41E2E))},{"edge",Color.FromArgb(unchecked((int)0xFFF65B68))},{"gear",Color.FromArgb(unchecked((int)0xFF005547))},{"rim",Color.FromArgb(unchecked((int)0xFF248F77))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",1},{"icon",100}}}},
  {"N01",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF003E50))},{"off",Color.FromArgb(unchecked((int)0xFF001622))},{"lit",Color.FromArgb(unchecked((int)0xFF00E8F3))},{"edge",Color.FromArgb(unchecked((int)0xFF005474))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"flame",Color.FromArgb(unchecked((int)0xFFD892FF))}},values={{"lockedTransparency",7},{"transparency",30},{"border",100},{"font",100},{"bold",0}}}},
  {"N02",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF003E50))},{"off",Color.FromArgb(unchecked((int)0xFF001622))},{"lit",Color.FromArgb(unchecked((int)0xFF00E8F3))},{"edge",Color.FromArgb(unchecked((int)0xFF005474))},{"active",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"normal",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"muted",Color.FromArgb(unchecked((int)0xFFADB6BF))}},values={{"transparency",30},{"border",100},{"font",100},{"bold",0},{"scale",100}}}},
  {"N03",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001622))},{"on",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"off",Color.FromArgb(unchecked((int)0xFFFF4D5C))},{"errorBg",Color.FromArgb(unchecked((int)0xFF350D18))},{"warn",Color.FromArgb(unchecked((int)0xFFFFDF62))},{"warnBg",Color.FromArgb(unchecked((int)0xFF322306))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"divider",Color.FromArgb(unchecked((int)0xFF18D6D5))},{"lit",Color.FromArgb(unchecked((int)0xFF00E8F3))},{"outline",Color.FromArgb(unchecked((int)0xFF020819))}},values={{"transparency",30},{"stroke",1},{"stripe",3},{"font",17},{"bold",0},{"pad",16},{"gap",22},{"height",36}}}},
  {"N04",new Palette{colors={{"text",Color.FromArgb(unchecked((int)0xFFE9D1FF))},{"flame",Color.FromArgb(unchecked((int)0xFFD892FF))},{"done",Color.FromArgb(unchecked((int)0xFF7DFFDC))},{"warn",Color.FromArgb(unchecked((int)0xFFFFD57E))}},values={{"icon",100}}}},
  {"N05",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF0A0203))},{"tieBg",Color.FromArgb(unchecked((int)0xFF010907))},{"secondBg",Color.FromArgb(unchecked((int)0xFF0A0601))},{"first",Color.FromArgb(unchecked((int)0xFFFF4652))},{"tie",Color.FromArgb(unchecked((int)0xFF4AF6C7))},{"second",Color.FromArgb(unchecked((int)0xFFFFC357))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"outline",Color.FromArgb(unchecked((int)0xFF020819))}},values={{"transparency",30},{"stroke",2},{"stripe",3},{"font",17},{"bold",0},{"pad",18},{"gap",9},{"height",36}}}},
  {"N06",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001622))},{"first",Color.FromArgb(unchecked((int)0xFFFF5863))},{"tie",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"second",Color.FromArgb(unchecked((int)0xFFFFC357))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"divider",Color.FromArgb(unchecked((int)0xFF18D6D5))},{"outline",Color.FromArgb(unchecked((int)0xFF020819))}},values={{"transparency",30},{"stroke",1},{"stripe",3},{"font",14},{"bold",0},{"pad",9},{"gap",6},{"height",28}}}},
  {"N07",new Palette{colors={{"first",Color.FromArgb(unchecked((int)0xFFFF4652))},{"tie",Color.FromArgb(unchecked((int)0xFF4AF6C7))},{"second",Color.FromArgb(unchecked((int)0xFFFFC357))},{"shadow",Color.FromArgb(unchecked((int)0xFF030D1A))}},values={{"stroke",4},{"thin",3},{"arm",21}}}},
  {"N08",new Palette{colors={{"first",Color.FromArgb(unchecked((int)0xFF14E78F))},{"core",Color.FromArgb(unchecked((int)0xFF004D31))},{"second",Color.FromArgb(unchecked((int)0xFFFFAC45))},{"link",Color.FromArgb(unchecked((int)0xFF8FAABF))},{"shadow",Color.FromArgb(unchecked((int)0xFF020D0A))}},values={{"stroke",4},{"rail",2},{"thin",4},{"linkWidth",2},{"opacity",70},{"contact",15}}}},
  {"N09",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF03221F))},{"edge",Color.FromArgb(unchecked((int)0xFF50F2CE))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"scale",100}}}},
  {"N10",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF542400))},{"edge",Color.FromArgb(unchecked((int)0xFFFFA33E))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"scale",100}}}},
  {"A01",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001622))},{"header",Color.FromArgb(unchecked((int)0xFF05293A))},{"finished",Color.FromArgb(unchecked((int)0xFF0F412B))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"accent",Color.FromArgb(unchecked((int)0xFF85FFE1))},{"done",Color.FromArgb(unchecked((int)0xFF74F891))},{"subdued",Color.FromArgb(unchecked((int)0xFFC1D9E6))},{"pending",Color.FromArgb(unchecked((int)0xFFFFD375))},{"edge",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"divider",Color.FromArgb(unchecked((int)0xFF005474))}},values={{"transparency",30},{"stripe",1},{"font",100},{"bold",0},{"bodyBold",0},{"scale",100}}}},
  {"A02",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF123040))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"on",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"done",Color.FromArgb(unchecked((int)0xFF74F891))},{"active",Color.FromArgb(unchecked((int)0xFF001622))},{"edge",Color.FromArgb(unchecked((int)0xFFC9E5EF))}},values={{"transparency",30},{"pad",100},{"gap",6}}}},
  {"A03",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001C2B))},{"done",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"no",Color.FromArgb(unchecked((int)0xFFFFA39A))},{"wait",Color.FromArgb(unchecked((int)0xFFFFDA7A))},{"active",Color.FromArgb(unchecked((int)0xFF081A28))},{"muted",Color.FromArgb(unchecked((int)0xFFADB6BF))},{"locked",Color.FromArgb(unchecked((int)0xFF1B2D39))},{"edge",Color.FromArgb(unchecked((int)0xFF70CDD8))}},values={{"lockedTransparency",0},{"transparency",30},{"gap",2}}}},
  {"A04",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001C2B))},{"idle",Color.FromArgb(unchecked((int)0xFF001622))},{"done",Color.FromArgb(unchecked((int)0xFF67FFD5))},{"wait",Color.FromArgb(unchecked((int)0xFFFFD778))},{"no",Color.FromArgb(unchecked((int)0xFFFF9790))},{"text",Color.FromArgb(unchecked((int)0xFFC3D8E9))}},values={{"transparency",30},{"gap",3}}}},
  {"A05",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001622))},{"header",Color.FromArgb(unchecked((int)0xFF05293A))},{"selected",Color.FromArgb(unchecked((int)0xFF074342))},{"alert",Color.FromArgb(unchecked((int)0xFF362A1B))},{"accent",Color.FromArgb(unchecked((int)0xFF85FFE1))},{"warn",Color.FromArgb(unchecked((int)0xFFFFD764))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"button",Color.FromArgb(unchecked((int)0xFF123040))}},values={{"transparency",30},{"font",100},{"bold",0},{"scale",100}}}},
  {"A06",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF0D1C2D))},{"text",Color.FromArgb(unchecked((int)0xFFFFCF63))}},values={{"transparency",30},{"lower",30},{"stripe",5},{"font",100},{"bold",1},{"scale",100}}}},
  {"A07",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF032818))},{"edge",Color.FromArgb(unchecked((int)0xFF3AE479))},{"on",Color.FromArgb(unchecked((int)0xFF55EB96))},{"active",Color.FromArgb(unchecked((int)0xFF042717))},{"text",Color.FromArgb(unchecked((int)0xFF6CF89A))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"width",154},{"height",60},{"gap",14}}}},
  {"A08",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF241A04))},{"edge",Color.FromArgb(unchecked((int)0xFFFFD044))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"pad",16},{"height",60},{"gap",64}}}},
  {"A09",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF261B05))},{"edge",Color.FromArgb(unchecked((int)0xFFFFDA62))},{"on",Color.FromArgb(unchecked((int)0xFFFFDC66))},{"active",Color.FromArgb(unchecked((int)0xFF322100))},{"text",Color.FromArgb(unchecked((int)0xFFFFDE68))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",1},{"width",174},{"height",60},{"gap",14}}}},
  {"A10",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF021D17))},{"edge",Color.FromArgb(unchecked((int)0xFF67F499))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"width",490},{"height",54},{"gap",14}}}},
 };
 internal static Palette B01{get{return current["B01"];}}
 internal static Palette B02{get{return current["B02"];}}
 internal static Palette B03{get{return current["B03"];}}
 internal static Palette B04{get{return current["B04"];}}
 internal static Palette B05{get{return current["B05"];}}
 internal static Palette B06{get{return current["B06"];}}
 internal static Palette B07{get{return current["B07"];}}
 internal static Palette B08{get{return current["B08"];}}
 internal static Palette O01{get{return current["O01"];}}
 internal static Palette O02{get{return current["O02"];}}
 internal static Palette N01{get{return current["N01"];}}
 internal static Palette N02{get{return current["N02"];}}
 internal static Palette N03{get{return current["N03"];}}
 internal static Palette N04{get{return current["N04"];}}
 internal static Palette N05{get{return current["N05"];}}
 internal static Palette N06{get{return current["N06"];}}
 internal static Palette N07{get{return current["N07"];}}
 internal static Palette N08{get{return current["N08"];}}
 internal static Palette N09{get{return current["N09"];}}
 internal static Palette N10{get{return current["N10"];}}
 internal static Palette A01{get{return current["A01"];}}
 internal static Palette A02{get{return current["A02"];}}
 internal static Palette A03{get{return current["A03"];}}
 internal static Palette A04{get{return current["A04"];}}
 internal static Palette A05{get{return current["A05"];}}
 internal static Palette A06{get{return current["A06"];}}
 internal static Palette A07{get{return current["A07"];}}
 internal static Palette A08{get{return current["A08"];}}
 internal static Palette A09{get{return current["A09"];}}
 internal static Palette A10{get{return current["A10"];}}
}
