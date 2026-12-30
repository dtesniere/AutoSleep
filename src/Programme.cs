using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("VeilleAuto")]
[assembly: AssemblyProduct("VeilleAuto")]
[assembly: AssemblyDescription("Garantit la mise en veille automatique du PC et permet de la suspendre.")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
// csc.exe n'ajoute pas cette information seul ; sans elle, .NET imite le comportement de la version 4.0.
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace VeilleAuto
{
    public static class Programme
    {
        private const int ToutProcessus = -1;

        [STAThread]
        public static void Main(string[] arguments)
        {
            bool lanceParWindows = Array.Exists(arguments, delegate(string argument)
            {
                return string.Equals(argument, DemarrageAutoWindows.Argument, StringComparison.OrdinalIgnoreCase);
            });

            // Le signal est créé avant le verrou : un second lancement trouve toujours les deux.
            using (EventWaitHandle ouverture =
                new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VeilleAuto.Ouverture"))
            using (Mutex instance = new Mutex(false, @"Local\VeilleAuto.Instance"))
            {
                if (!Prendre(instance))
                {
                    if (!lanceParWindows)
                    {
                        AllowSetForegroundWindow(ToutProcessus);
                        ouverture.Set();
                    }
                    return;
                }
                try
                {
                    Executer(ouverture, !lanceParWindows);
                }
                finally
                {
                    instance.ReleaseMutex();
                }
            }
        }

        private static void Executer(EventWaitHandle ouverture, bool afficherFenetre)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            ControleurVeille controleur = new ControleurVeille(
                new AlimentationWindows(),
                new DemarrageAutoWindows(),
                Preferences.Charger(Preferences.FichierParDefaut),
                delegate { return DateTime.UtcNow; });

            using (ApplicationVeille application = new ApplicationVeille(controleur, afficherFenetre))
            {
                RegisteredWaitHandle attente = ThreadPool.RegisterWaitForSingleObject(
                    ouverture,
                    delegate { application.DemanderOuverture(); },
                    null,
                    Timeout.Infinite,
                    false);
                try
                {
                    Application.Run(application);
                }
                finally
                {
                    attente.Unregister(null);
                }
            }
        }

        private static bool Prendre(Mutex instance)
        {
            try
            {
                return instance.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                // L'instance précédente a planté : le verrou nous revient.
                return true;
            }
        }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processus);
    }
}
