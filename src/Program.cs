using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("VSCTabs")]
[assembly: AssemblyProduct("VSCTabs")]
[assembly: AssemblyDescription("Group live Visual Studio Code project windows on Windows")]
[assembly: AssemblyVersion("0.2.10.0")]
[assembly: AssemblyFileVersion("0.2.10.0")]
[assembly: AssemblyInformationalVersion("0.2.10")]

namespace VSCTabs
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool first;
            bool legacyFirst;
            using (var legacyInstance = new Mutex(true,
                @"Local\CodeWindowTabs-9AC3910A", out legacyFirst))
            using (var instance = new Mutex(true, @"Local\VSCTabs-9AC3910A", out first))
            {
                if (!first || !legacyFirst) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                VsCodeLauncher launcher = VsCodeLauncher.CreateDefault();
                bool startInTray = StartupArguments.RequestsTrayMode(args);
                var startup = new StartupRegistration(
                    new CurrentUserStartupRegistrationStore(), Application.ExecutablePath);
                using (var strip = new TabStrip(delegate
                {
                    return Native.Windows(Native.CodePids(launcher.CustomExecutablePaths()));
                }, launcher, null, startup, new CurrentUserTraySettingsStore(),
                    null, startInTray))
                using (var context = new ApplicationContext(strip))
                {
                    strip.CreateControl();
                    if (!strip.StartsInTray) strip.Show();
                    Application.Run(context);
                }
            }
        }
    }
}
