using System.Reflection;

namespace TrainCrewMonitor.Common
{
    /// <summary>
    /// ソフトウェア情報クラス (名称はcsprojで設定)
    /// </summary>
    public static class AppInfo
    {
        private static readonly Assembly assembly = typeof(AppInfo).Assembly;

        /// <summary>
        /// ソフトウェア名 (csprojのAssemblyName)
        /// </summary>
        public static string Name
        {
            get { return assembly.GetName().Name; }
        }
    }
}
