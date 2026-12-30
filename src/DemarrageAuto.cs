using System;
using System.IO;
using System.Reflection;
using System.Security;
using Microsoft.Win32;

namespace VeilleAuto
{
    /// <summary>Lancement à l'ouverture de session, isolé pour pouvoir être simulé dans les tests.</summary>
    public interface IDemarrageAuto
    {
        /// <summary>
        /// Vrai si l'utilisateur a désactivé VeilleAuto dans le Gestionnaire des tâches ou les
        /// Paramètres de Windows. L'inscription existe alors toujours, mais Windows l'ignore.
        /// </summary>
        bool DesactiveDansWindows { get; }

        /// <summary>Inscrit le logiciel, ou corrige son chemin s'il a été déplacé.</summary>
        bool Inscrire();

        bool Desinscrire();

        /// <summary>Annule une désactivation faite dans Windows.</summary>
        bool ReautoriserDansWindows();
    }

    public sealed class DemarrageAutoWindows : IDemarrageAuto
    {
        /// <summary>Argument qui distingue un lancement par Windows d'un lancement manuel.</summary>
        public const string Argument = "/demarrage";

        private const string Nom = "VeilleAuto";
        private const string CleRun = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string CleApprobation =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        private static string Commande
        {
            get { return "\"" + Assembly.GetExecutingAssembly().Location + "\" " + Argument; }
        }

        public bool DesactiveDansWindows
        {
            get
            {
                bool desactive = false;
                Essayer(delegate
                {
                    using (RegistryKey cle = Registry.CurrentUser.OpenSubKey(CleApprobation))
                    {
                        byte[] etat = cle == null ? null : cle.GetValue(Nom) as byte[];
                        // Premier octet impair : désactivé par l'utilisateur.
                        desactive = etat != null && etat.Length > 0 && (etat[0] & 1) == 1;
                    }
                });
                return desactive;
            }
        }

        public bool Inscrire()
        {
            return Essayer(delegate
            {
                using (RegistryKey cle = Registry.CurrentUser.CreateSubKey(CleRun))
                {
                    if (!string.Equals(cle.GetValue(Nom) as string, Commande, StringComparison.OrdinalIgnoreCase))
                    {
                        cle.SetValue(Nom, Commande);
                    }
                }
            });
        }

        public bool Desinscrire()
        {
            return Essayer(delegate
            {
                using (RegistryKey cle = Registry.CurrentUser.OpenSubKey(CleRun, true))
                {
                    if (cle != null)
                    {
                        cle.DeleteValue(Nom, false);
                    }
                }
            });
        }

        public bool ReautoriserDansWindows()
        {
            return Essayer(delegate
            {
                using (RegistryKey cle = Registry.CurrentUser.OpenSubKey(CleApprobation, true))
                {
                    if (cle != null)
                    {
                        cle.DeleteValue(Nom, false);
                    }
                }
            });
        }

        private static bool Essayer(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (SecurityException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
}
