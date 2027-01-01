using System.Reflection;
[assembly: AssemblyTitle(Edition.Name)]
[assembly: AssemblyProduct(Edition.Name)]
[assembly: AssemblyFileVersion(Edition.Number)]
[assembly: AssemblyVersion(Edition.Number)]
[assembly: AssemblyInformationalVersion(Edition.Label)]
static class Edition {
 internal const string Build="2000.1.1.1";
 internal const string Key="HUD";
 internal const string Number=Build,Name="CZN "+Key,Label=Name+" Dev "+Build;
 internal static string DisplayBuild(string value){
  var v=new System.Version(value);
  return string.Format(System.Globalization.CultureInfo.InvariantCulture,"Dev{0:00}.{1:00}.{2:00}.{3}",v.Major%100,v.Minor,v.Build,v.Revision);
 }
}