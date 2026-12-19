using System;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("VSCTabs")]
[assembly: AssemblyProduct("VSCTabs")]
[assembly: AssemblyDescription("Group live Visual Studio Code project windows on Windows")]
[assembly: AssemblyVersion("0.2.11.0")]
[assembly: AssemblyFileVersion("0.2.11.0")]
[assembly: AssemblyInformationalVersion("0.2.11")]

namespace VSCTabs
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Run(args, new SingleInstanceSession(), RunPrimary);
        }

        internal static bool Run(string[] args, SingleInstanceSession instance,
            Action<string[], SingleInstanceSession> runPrimary)
        {
            if (instance == null) throw new ArgumentNullException("instance");
            using (instance)
            {
                if (runPrimary == null) throw new ArgumentNullException("runPrimary");
                if (!instance.ContinueAsPrimary(
                    StartupArguments.GetSingleInstanceCommand(args))) return false;
                runPrimary(args, instance);
                return true;
            }
        }

        private static void RunPrimary(string[] args, SingleInstanceSession instance)
        {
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
                using (IDisposable commands =
                    instance.Listen(strip.ReceiveSingleInstanceCommand))
                {
                    if (!strip.StartsInTray) strip.Show();
                    Application.Run(context);
                }
            }
        }
    }
}
