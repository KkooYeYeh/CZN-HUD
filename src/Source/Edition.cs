using System.Reflection;
[assembly: AssemblyTitle(Edition.Name)]
[assembly: AssemblyProduct(Edition.Name)]
[assembly: AssemblyFileVersion(Edition.Number)]
[assembly: AssemblyVersion(Edition.Number)]
[assembly: AssemblyInformationalVersion(Edition.Label)]
static class Edition {
 internal const string Build="2000.1.1.1";
#if Navi
 internal const string Key="Navi";
#elif Achv
 internal const string Key="Achv";
#elif HUD
 internal const string Key="HUD";
#else
#error Specify HUD, Navi or Achv
#endif
 internal const string Number=Build,Name="CZN "+Key,Label=Name+" Dev "+Build;
 internal static string Info{get{return Updater.ProgramInfo();}}
 internal static readonly bool Full=Key=="HUD",Maps=Key!="Achv",Tasks=Key!="Navi";
}