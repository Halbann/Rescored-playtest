using System.Reflection;

namespace Rescored
{
    public static class Meta
    {
        public const string name = "Rescored";
        private static string versionString;

        public static string Version
        {
            get => string.IsNullOrWhiteSpace(versionString) ? (versionString = Assembly.GetExecutingAssembly().GetName().Version.ToString()) : versionString;
        }
    }
}
