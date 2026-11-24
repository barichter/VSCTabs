using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Code Window Tabs")]
[assembly: AssemblyDescription("Group Visual Studio Code windows and view two side by side on Windows")]
[assembly: AssemblyVersion("0.2.10.0")]
[assembly: AssemblyFileVersion("0.2.10.0")]
[assembly: AssemblyInformationalVersion("0.2.10")]

namespace CodeWindowTabs
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\CodeWindowTabs-9AC3910A", out first))
            {
                if (!first) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                VsCodeLauncher launcher = VsCodeLauncher.CreateDefault();
                using (var strip = new TabStrip(delegate
                {
                    return Native.Windows(Native.CodePids(launcher.CustomExecutablePaths()));
                }, launcher))
                    Application.Run(strip);
            }
        }
    }
}
