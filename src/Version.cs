// The one place for the app version. The release workflow checks that the git tag matches it.
using System.Reflection;

[assembly: AssemblyTitle("DCS Loadout Manager")]
[assembly: AssemblyProduct("DCS Loadout Manager")]
[assembly: AssemblyCompany("blitzkneisser")]
[assembly: AssemblyCopyright("Copyright (c) 2026 blitzkneisser, MIT License")]
[assembly: AssemblyVersion(LoadoutManager.AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(LoadoutManager.AppInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(LoadoutManager.AppInfo.Version)]

namespace LoadoutManager
{
    public static class AppInfo
    {
        public const string Version = "1.1.0";
        public const string Repo = "blitzkneisser/dcs-loadout-manager";
        public const string ManifestUrl = "https://github.com/" + Repo + "/releases/latest/download/manifest.json";
    }
}
