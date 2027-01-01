using System;
using System.Drawing;
using System.Collections.Generic;

sealed partial class Palette {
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
  {"B01",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFD8F4F0))},{"text",Color.FromArgb(unchecked((int)0xFF00584D))},{"edge",Color.FromArgb(unchecked((int)0xFF54A5A0))}},values={{"stroke",1},{"bold",1},{"pad",10},{"height",37}}}},
  {"B02",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"text",Color.FromArgb(unchecked((int)0xFF0B1927))},{"edge",Color.FromArgb(unchecked((int)0xFF9AAFC3))}},values={{"stroke",1},{"bold",0},{"pad",10},{"height",37}}}},
  {"B03",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF006F69))},{"off",Color.FromArgb(unchecked((int)0xFF657688))},{"knob",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"disabled",Color.FromArgb(unchecked((int)0xFF414F5F))},{"inactiveKnob",Color.FromArgb(unchecked((int)0xFF708090))},{"muted",Color.FromArgb(unchecked((int)0xFF8C9BAA))}},values={{"height",24}}}},
  {"B05",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF05192C))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"surface",Color.FromArgb(unchecked((int)0xFFEDF7FC))},{"status",Color.FromArgb(unchecked((int)0xFF006F69))}},values={{"offset",9},{"bold",1}}}},
  {"B06",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFC4F1E8))},{"text",Color.FromArgb(unchecked((int)0xFF00584D))},{"surface",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"alt",Color.FromArgb(unchecked((int)0xFFEAF5FB))},{"grid",Color.FromArgb(unchecked((int)0xFFBECFDD))},{"ink",Color.FromArgb(unchecked((int)0xFF05192C))}},values={{"pad",3},{"py",5},{"bold",1}}}},
  {"B07",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF304659))},{"text",Color.FromArgb(unchecked((int)0xFFE6F0FA))},{"disabled",Color.FromArgb(unchecked((int)0xFFD4D5D6))},{"muted",Color.FromArgb(unchecked((int)0xFFA8A9AA))}}}},
  {"B08",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"text",Color.FromArgb(unchecked((int)0xFF0B1927))},{"active",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"edge",Color.FromArgb(unchecked((int)0xFF9AAFC3))}}}},
  {"O01",new Palette{colors={{"refreshBg",Color.FromArgb(unchecked((int)0xFF05192C))},{"refreshInk",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"refreshOff",Color.FromArgb(unchecked((int)0xFF202E39))},{"refreshEdge",Color.FromArgb(unchecked((int)0xFF536371))},{"refreshDim",Color.FromArgb(unchecked((int)0xFF7E929E))},{"shadow",Color.FromArgb(unchecked((int)0xFF040C19))},{"on",Color.FromArgb(unchecked((int)0xFF005547))},{"off",Color.FromArgb(unchecked((int)0xFF102B2C))},{"active",Color.FromArgb(unchecked((int)0xFFEDFFF8))},{"normal",Color.FromArgb(unchecked((int)0xFF94A9A7))},{"lit",Color.FromArgb(unchecked((int)0xFF57E6BE))},{"edge",Color.FromArgb(unchecked((int)0xFF52766F))},{"glow",Color.FromArgb(unchecked((int)0xFF8FFFD9))},{"tick",Color.FromArgb(unchecked((int)0xFF053E36))}},values={{"transparency",6},{"stroke",1},{"font",100},{"bold",1},{"scale",100},{"widthScale",100},{"spacing",100}}}},
  {"O02",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFB41E2E))},{"edge",Color.FromArgb(unchecked((int)0xFFF65B68))},{"gear",Color.FromArgb(unchecked((int)0xFF005547))},{"rim",Color.FromArgb(unchecked((int)0xFF248F77))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",1},{"icon",100}}}},
  {"N01",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF003E50))},{"off",Color.FromArgb(unchecked((int)0xFF001622))},{"lit",Color.FromArgb(unchecked((int)0xFF00E8F3))},{"edge",Color.FromArgb(unchecked((int)0xFF005474))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"flame",Color.FromArgb(unchecked((int)0xFFD892FF))}},values={{"transparency",30},{"border",100},{"font",100},{"bold",0}}}},
  {"N02",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF003E50))},{"off",Color.FromArgb(unchecked((int)0xFF001622))},{"lit",Color.FromArgb(unchecked((int)0xFF00E8F3))},{"edge",Color.FromArgb(unchecked((int)0xFF005474))},{"active",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"normal",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"muted",Color.FromArgb(unchecked((int)0xFFADB6BF))}},values={{"transparency",30},{"border",100},{"font",100},{"bold",0},{"scale",100}}}},
  {"N03",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001622))},{"on",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"off",Color.FromArgb(unchecked((int)0xFFFF4D5C))},{"errorBg",Color.FromArgb(unchecked((int)0xFF350D18))},{"warn",Color.FromArgb(unchecked((int)0xFFFFDF62))},{"warnBg",Color.FromArgb(unchecked((int)0xFF322306))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"divider",Color.FromArgb(unchecked((int)0xFF18D6D5))},{"lit",Color.FromArgb(unchecked((int)0xFF00E8F3))},{"outline",Color.FromArgb(unchecked((int)0xFF020819))}},values={{"transparency",30},{"stroke",1},{"stripe",3},{"font",17},{"bold",0},{"pad",16},{"gap",22},{"height",36}}}},
  {"N04",new Palette{colors={{"warn",Color.FromArgb(unchecked((int)0xFFFFC35B))},{"unknown",Color.FromArgb(unchecked((int)0xFF28DAFF))},{"battle",Color.FromArgb(unchecked((int)0xFFFF5E6A))},{"elite",Color.FromArgb(unchecked((int)0xFFC47AFF))},{"keyhole",Color.FromArgb(unchecked((int)0xFF14232C))}}}},
  {"N05",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF0A0203))},{"tieBg",Color.FromArgb(unchecked((int)0xFF010907))},{"secondBg",Color.FromArgb(unchecked((int)0xFF0A0601))},{"first",Color.FromArgb(unchecked((int)0xFFFF4652))},{"tie",Color.FromArgb(unchecked((int)0xFF4AF6C7))},{"second",Color.FromArgb(unchecked((int)0xFFFFC357))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"outline",Color.FromArgb(unchecked((int)0xFF020819))}},values={{"transparency",30},{"stroke",2},{"stripe",3},{"font",17},{"bold",0},{"pad",18},{"gap",9},{"height",36}}}},
  {"N06",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001622))},{"first",Color.FromArgb(unchecked((int)0xFFFF5863))},{"tie",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"second",Color.FromArgb(unchecked((int)0xFFFFC357))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"divider",Color.FromArgb(unchecked((int)0xFF18D6D5))},{"outline",Color.FromArgb(unchecked((int)0xFF020819))}},values={{"transparency",30},{"stroke",1},{"stripe",3},{"font",14},{"bold",0},{"pad",9},{"gap",6},{"height",28}}}},
  {"N07",new Palette{colors={{"first",Color.FromArgb(unchecked((int)0xFFFF4652))},{"tie",Color.FromArgb(unchecked((int)0xFF4AF6C7))},{"second",Color.FromArgb(unchecked((int)0xFFFFC357))},{"shadow",Color.FromArgb(unchecked((int)0xFF030D1A))}},values={{"stroke",4},{"thin",3},{"arm",21}}}},
  {"N08",new Palette{colors={{"first",Color.FromArgb(unchecked((int)0xFF14E78F))},{"core",Color.FromArgb(unchecked((int)0xFF004D31))},{"second",Color.FromArgb(unchecked((int)0xFFFFAC45))},{"link",Color.FromArgb(unchecked((int)0xFF8FAABF))},{"shadow",Color.FromArgb(unchecked((int)0xFF020D0A))}},values={{"stroke",4},{"rail",2},{"thin",4},{"linkWidth",2},{"opacity",70},{"contact",15}}}},
  {"N09",new Palette{colors={{"edge",Color.FromArgb(unchecked((int)0xFF00F992))}},values={{"stroke",2},{"scale",100}}}},
  {"N10",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF542400))},{"edge",Color.FromArgb(unchecked((int)0xFFFFA33E))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"scale",100}}}},
  {"A01",new Palette{colors={{"shadow",Color.FromArgb(unchecked((int)0xFF000000))},{"bg",Color.FromArgb(unchecked((int)0xFF001622))},{"header",Color.FromArgb(unchecked((int)0xFF05293A))},{"finished",Color.FromArgb(unchecked((int)0xFF0F412B))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"accent",Color.FromArgb(unchecked((int)0xFF85FFE1))},{"done",Color.FromArgb(unchecked((int)0xFF74F891))},{"subdued",Color.FromArgb(unchecked((int)0xFFC1D9E6))},{"pending",Color.FromArgb(unchecked((int)0xFFFFD375))},{"edge",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"divider",Color.FromArgb(unchecked((int)0xFF005474))}},values={{"transparency",30},{"stripe",1},{"font",100},{"bold",0},{"bodyBold",0},{"scale",100}}}},
  {"A02",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF123040))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"on",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"done",Color.FromArgb(unchecked((int)0xFF74F891))},{"active",Color.FromArgb(unchecked((int)0xFF001622))},{"edge",Color.FromArgb(unchecked((int)0xFFC9E5EF))}},values={{"transparency",30},{"pad",100},{"gap",6}}}},
  {"A03",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001C2B))},{"done",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"no",Color.FromArgb(unchecked((int)0xFFFFA39A))},{"wait",Color.FromArgb(unchecked((int)0xFFFFDA7A))},{"active",Color.FromArgb(unchecked((int)0xFF081A28))},{"muted",Color.FromArgb(unchecked((int)0xFFADB6BF))},{"locked",Color.FromArgb(unchecked((int)0xFF1B2D39))},{"edge",Color.FromArgb(unchecked((int)0xFF70CDD8))}},values={{"lockedTransparency",0},{"transparency",30},{"gap",2}}}},
  {"A04",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001C2B))},{"idle",Color.FromArgb(unchecked((int)0xFF001622))},{"done",Color.FromArgb(unchecked((int)0xFF67FFD5))},{"wait",Color.FromArgb(unchecked((int)0xFFFFD778))},{"no",Color.FromArgb(unchecked((int)0xFFFF9790))},{"text",Color.FromArgb(unchecked((int)0xFFC3D8E9))}},values={{"transparency",30},{"gap",3}}}},
  {"A05",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF001622))},{"header",Color.FromArgb(unchecked((int)0xFF05293A))},{"selected",Color.FromArgb(unchecked((int)0xFF074342))},{"alert",Color.FromArgb(unchecked((int)0xFF362A1B))},{"accent",Color.FromArgb(unchecked((int)0xFF85FFE1))},{"warn",Color.FromArgb(unchecked((int)0xFFFFD764))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"button",Color.FromArgb(unchecked((int)0xFF123040))}},values={{"transparency",30},{"font",100},{"bold",0},{"scale",100}}}},
  {"A06",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF0D1C2D))},{"text",Color.FromArgb(unchecked((int)0xFFFFCF63))}},values={{"transparency",30},{"lower",30},{"stripe",5},{"font",100},{"bold",1},{"scale",100}}}},
  {"A07",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF032818))},{"edge",Color.FromArgb(unchecked((int)0xFF3AE479))},{"on",Color.FromArgb(unchecked((int)0xFF55EB96))},{"active",Color.FromArgb(unchecked((int)0xFF042717))},{"text",Color.FromArgb(unchecked((int)0xFF6CF89A))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"width",154},{"height",60},{"gap",14}}}},
  {"A08",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF241A04))},{"edge",Color.FromArgb(unchecked((int)0xFFFFD044))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"pad",16},{"height",60},{"gap",64}}}},
  {"A09",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF261B05))},{"edge",Color.FromArgb(unchecked((int)0xFFFFDA62))},{"on",Color.FromArgb(unchecked((int)0xFFFFDC66))},{"active",Color.FromArgb(unchecked((int)0xFF322100))},{"text",Color.FromArgb(unchecked((int)0xFFFFDE68))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",1},{"width",174},{"height",60},{"gap",14}}}},
  {"A10",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF021D17))},{"edge",Color.FromArgb(unchecked((int)0xFF67F499))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"transparency",30},{"stroke",2},{"font",100},{"bold",0},{"width",490},{"height",54},{"gap",14}}}},
  {"B09",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF006F69))},{"off",Color.FromArgb(unchecked((int)0xFF5D6F82))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"disabled",Color.FromArgb(unchecked((int)0xFF3B4B5B))},{"muted",Color.FromArgb(unchecked((int)0xFFD3D3D3))},{"hover",Color.FromArgb(unchecked((int)0xFFB0C4DE))}},values={{"height",42},{"bold",1}}}},
  {"B10",new Palette{colors={{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"build",Color.FromArgb(unchecked((int)0xFFA8B5C3))},{"divider",Color.FromArgb(unchecked((int)0xFF6E8FA1))},{"rim",Color.FromArgb(unchecked((int)0xFF85919C))}},values={{"row",32}}}},
  {"B11",new Palette{colors={{"text",Color.FromArgb(unchecked((int)0xFF000000))},{"bg",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"accent",Color.FromArgb(unchecked((int)0xFF006F69))}},values={{"pad",5},{"py",2}}}},
  {"B12",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"text",Color.FromArgb(unchecked((int)0xFF0B1927))},{"edge",Color.FromArgb(unchecked((int)0xFF9AAFC3))},{"focus",Color.FromArgb(unchecked((int)0xFF006F69))},{"selected",Color.FromArgb(unchecked((int)0xFFD8F4F0))},{"active",Color.FromArgb(unchecked((int)0xFF00584D))}}}},
  {"B13",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFD8F4F0))},{"text",Color.FromArgb(unchecked((int)0xFF00584D))},{"edge",Color.FromArgb(unchecked((int)0xFF9AAFC3))}},values={{"routeHeight",53},{"taskHeight",41}}}},
  {"B14",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFF6F6F6))},{"text",Color.FromArgb(unchecked((int)0xFF696969))},{"edge",Color.FromArgb(unchecked((int)0xFFB8B8B8))},{"header",Color.FromArgb(unchecked((int)0xFFE5E5E5))}}}},
  {"B15",new Palette{colors={{"noMatch",Color.FromArgb(unchecked((int)0xFFB22222))},{"bg",Color.FromArgb(unchecked((int)0xFFFFF3C2))},{"selected",Color.FromArgb(unchecked((int)0xFFFFE392))},{"grid",Color.FromArgb(unchecked((int)0xFFBACDD3))},{"active",Color.FromArgb(unchecked((int)0xFFD3EBF9))},{"editGrid",Color.FromArgb(unchecked((int)0xFFDCDCDC))}}}},
  {"B16",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"selected",Color.FromArgb(unchecked((int)0xFFEDFCF9))},{"diff",Color.FromArgb(unchecked((int)0xFFFFF5D1))},{"muted",Color.FromArgb(unchecked((int)0xFF465D71))},{"hint",Color.FromArgb(unchecked((int)0xFF556677))}}}},
  {"B17",new Palette{colors={{"text",Color.FromArgb(unchecked((int)0xFFFF6363))},{"dark",Color.FromArgb(unchecked((int)0xFFC22127))},{"muted",Color.FromArgb(unchecked((int)0xFF778899))}}}},
  {"B18",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"text",Color.FromArgb(unchecked((int)0xFF05192C))},{"edge",Color.FromArgb(unchecked((int)0xFF9AAFC3))},{"hover",Color.FromArgb(unchecked((int)0xFFDBF4EF))}},values={{"width",168},{"height",52},{"icon",26}}}},
  {"B19",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF1A3044))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"disabled",Color.FromArgb(unchecked((int)0xFFBCBEC0))}}}},
  {"B20",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF006F69))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"edge",Color.FromArgb(unchecked((int)0xFF006F69))},{"pressed",Color.FromArgb(unchecked((int)0xFF00584D))}}}},
  {"B21",new Palette{colors={{"hover",Color.FromArgb(unchecked((int)0xFFE3F6F5))},{"pressed",Color.FromArgb(unchecked((int)0xFFB7E4DC))},{"edge",Color.FromArgb(unchecked((int)0xFF006F69))}}}},
  {"B22",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF111F30))},{"selected",Color.FromArgb(unchecked((int)0xFFFFD700))},{"normal",Color.FromArgb(unchecked((int)0xFFFFFFFF))}}}},
  {"O03",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF272E38))},{"lowerBg",Color.FromArgb(unchecked((int)0xFF3A4049))},{"edge",Color.FromArgb(unchecked((int)0xFFB4BEC8))},{"text",Color.FromArgb(unchecked((int)0xFFD0D7E0))},{"on",Color.FromArgb(unchecked((int)0xFF613606))},{"lowerOn",Color.FromArgb(unchecked((int)0xFFAD6407))},{"lit",Color.FromArgb(unchecked((int)0xFFFFD871))},{"active",Color.FromArgb(unchecked((int)0xFFFFFFFF))},{"glow",Color.FromArgb(unchecked((int)0xFFFFBE1F))}}}},
  {"N11",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"active",Color.FromArgb(unchecked((int)0xFF00161F))},{"bg",Color.FromArgb(unchecked((int)0xFF2B1016))},{"rim",Color.FromArgb(unchecked((int)0xFFFF3740))}}}},
  {"N12",new Palette{colors={{"edge",Color.FromArgb(unchecked((int)0xFF30EFD2))},{"active",Color.FromArgb(unchecked((int)0xFFFFFFFF))}},values={{"stroke",9},{"scale",100},{"opacity",70}}}},
  {"A11",new Palette{colors={{"bg",Color.FromArgb(unchecked((int)0xFF091D2A))},{"fill",Color.FromArgb(unchecked((int)0xFF007675))},{"text",Color.FromArgb(unchecked((int)0xFFFFFFFF))}}}},
  {"A12",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF004D31))},{"off",Color.FromArgb(unchecked((int)0xFF801B23))},{"edge",Color.FromArgb(unchecked((int)0xFF14E78F))},{"rim",Color.FromArgb(unchecked((int)0xFFEF5658))},{"lit",Color.FromArgb(unchecked((int)0xFF90FFC9))},{"dim",Color.FromArgb(unchecked((int)0xFFFF9690))},{"pin",Color.FromArgb(unchecked((int)0xFFA8FFD4))},{"alert",Color.FromArgb(unchecked((int)0xFFFFB0A6))},{"shadow",Color.FromArgb(unchecked((int)0xFF011612))},{"dark",Color.FromArgb(unchecked((int)0xFF1E0509))}}}},
  {"A13",new Palette{colors={{"on",Color.FromArgb(unchecked((int)0xFF14E78F))},{"shadow",Color.FromArgb(unchecked((int)0xFF011612))},{"warn",Color.FromArgb(unchecked((int)0xFFFFD700))}}}},
  {"A14",new Palette{colors={{"header",Color.FromArgb(unchecked((int)0xFF51380E))}}}},
 };
 internal static Palette B01{get{return current["B01"];}}
 internal static Palette B02{get{return current["B02"];}}
 internal static Palette B03{get{return current["B03"];}}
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
 internal static Palette B09{get{return current["B09"];}}
 internal static Palette B10{get{return current["B10"];}}
 internal static Palette B11{get{return current["B11"];}}
 internal static Palette B12{get{return current["B12"];}}
 internal static Palette B13{get{return current["B13"];}}
 internal static Palette B14{get{return current["B14"];}}
 internal static Palette B15{get{return current["B15"];}}
 internal static Palette B16{get{return current["B16"];}}
 internal static Palette B17{get{return current["B17"];}}
 internal static Palette B18{get{return current["B18"];}}
 internal static Palette B19{get{return current["B19"];}}
 internal static Palette B20{get{return current["B20"];}}
 internal static Palette B21{get{return current["B21"];}}
 internal static Palette B22{get{return current["B22"];}}
 internal static Palette O03{get{return current["O03"];}}
 internal static Palette N11{get{return current["N11"];}}
 internal static Palette N12{get{return current["N12"];}}
 internal static Palette A11{get{return current["A11"];}}
 internal static Palette A12{get{return current["A12"];}}
 internal static Palette A13{get{return current["A13"];}}
 internal static Palette A14{get{return current["A14"];}}
}
