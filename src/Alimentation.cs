using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VeilleAuto
{
    public enum Source
    {
        Secteur,
        Batterie
    }

    public sealed class ErreurAlimentation : Exception
    {
        public ErreurAlimentation(string message) : base(message)
        {
        }
    }

    /// <summary>Accès aux réglages de veille, isolé pour pouvoir être simulé dans les tests.</summary>
    public interface IAlimentation
    {
        bool BatteriePresente { get; }

        /// <summary>Délai de veille du mode d'alimentation actif, en secondes (0 = jamais).</summary>
        long LireDelai(Source source);

        void EcrireDelai(Source source, long secondes);

        /// <summary>
        /// Demande à Windows de rester éveillé, ou annule la demande. Ne touche pas aux réglages.
        /// Toujours appeler depuis le même thread : Windows rattache la demande au thread appelant.
        /// </summary>
        void EmpecherVeilleAutomatique(bool empecher);
    }

    public sealed class AlimentationWindows : IAlimentation
    {
        private static Guid sousGroupeVeille = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        private static Guid veilleApres = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");

        private const uint EsSystemRequired = 0x00000001;
        private const uint EsContinuous = 0x80000000;

        public bool BatteriePresente
        {
            get
            {
                BatteryChargeStatus etat = SystemInformation.PowerStatus.BatteryChargeStatus;
                // Unknown (255) contient aussi le bit NoSystemBattery : dans le doute, on suppose
                // une batterie, pour ne pas cacher son réglage sur un portable.
                return etat == BatteryChargeStatus.Unknown
                    || (etat & BatteryChargeStatus.NoSystemBattery) == 0;
            }
        }

        public long LireDelai(Source source)
        {
            Guid mode = LireModeActif();
            uint valeur;
            uint code = source == Source.Secteur
                ? PowerReadACValueIndex(IntPtr.Zero, ref mode, ref sousGroupeVeille, ref veilleApres, out valeur)
                : PowerReadDCValueIndex(IntPtr.Zero, ref mode, ref sousGroupeVeille, ref veilleApres, out valeur);
            Verifier(code, "Impossible de lire le délai de veille de Windows.");
            return valeur;
        }

        public void EcrireDelai(Source source, long secondes)
        {
            const string refus = "Windows a refusé de modifier le délai de veille. "
                + "Ce réglage est peut-être verrouillé par une entreprise ou un administrateur.";

            Guid mode = LireModeActif();
            uint code = source == Source.Secteur
                ? PowerWriteACValueIndex(IntPtr.Zero, ref mode, ref sousGroupeVeille, ref veilleApres, (uint)secondes)
                : PowerWriteDCValueIndex(IntPtr.Zero, ref mode, ref sousGroupeVeille, ref veilleApres, (uint)secondes);
            Verifier(code, refus);
            Verifier(PowerSetActiveScheme(IntPtr.Zero, ref mode), refus);

            // Une stratégie d'entreprise peut ignorer l'écriture sans renvoyer d'erreur.
            if (LireDelai(source) != secondes)
            {
                throw new ErreurAlimentation(refus);
            }
        }

        public void EmpecherVeilleAutomatique(bool empecher)
        {
            uint etat = empecher ? EsContinuous | EsSystemRequired : EsContinuous;
            if (SetThreadExecutionState(etat) == 0)
            {
                throw new ErreurAlimentation(empecher
                    ? "Windows a refusé de suspendre la veille automatique."
                    : "Windows a refusé de réactiver la veille automatique. Arrêtez VeilleAuto pour la rétablir.");
            }
        }

        private static Guid LireModeActif()
        {
            IntPtr pointeur;
            Verifier(PowerGetActiveScheme(IntPtr.Zero, out pointeur),
                "Impossible de lire le mode d'alimentation de Windows.");
            try
            {
                return (Guid)Marshal.PtrToStructure(pointeur, typeof(Guid));
            }
            finally
            {
                LocalFree(pointeur);
            }
        }

        private static void Verifier(uint code, string message)
        {
            if (code != 0)
            {
                string detail = new Win32Exception((int)code).Message;
                throw new ErreurAlimentation(message + "\n\nDétail : " + detail + " (code " + code + ")");
            }
        }

        [DllImport("PowrProf.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr racine, out IntPtr mode);

        [DllImport("PowrProf.dll")]
        private static extern uint PowerSetActiveScheme(IntPtr racine, ref Guid mode);

        [DllImport("PowrProf.dll")]
        private static extern uint PowerReadACValueIndex(
            IntPtr racine, ref Guid mode, ref Guid sousGroupe, ref Guid reglage, out uint valeur);

        [DllImport("PowrProf.dll")]
        private static extern uint PowerReadDCValueIndex(
            IntPtr racine, ref Guid mode, ref Guid sousGroupe, ref Guid reglage, out uint valeur);

        [DllImport("PowrProf.dll")]
        private static extern uint PowerWriteACValueIndex(
            IntPtr racine, ref Guid mode, ref Guid sousGroupe, ref Guid reglage, uint valeur);

        [DllImport("PowrProf.dll")]
        private static extern uint PowerWriteDCValueIndex(
            IntPtr racine, ref Guid mode, ref Guid sousGroupe, ref Guid reglage, uint valeur);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr pointeur);

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint etat);
    }
}
