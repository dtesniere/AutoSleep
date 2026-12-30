using System;

namespace VeilleAuto
{
    /// <summary>Durée de suspension proposée à l'utilisateur.</summary>
    public sealed class Duree
    {
        /// <summary>Identifiant stable, écrit dans les préférences.</summary>
        public readonly string Code;
        public readonly string Libelle;
        /// <summary>Nombre d'heures ; 0 signifie « jusqu'au prochain démarrage ».</summary>
        public readonly int Heures;

        private Duree(string code, string libelle, int heures)
        {
            Code = code;
            Libelle = libelle;
            Heures = heures;
        }

        public static readonly Duree JusquAuDemarrage =
            new Duree("demarrage", "Jusqu'au prochain démarrage", 0);

        public static readonly Duree ParDefaut = new Duree("4h", "4 heures", 4);

        public static readonly Duree[] Toutes =
        {
            new Duree("1h", "1 heure", 1),
            new Duree("2h", "2 heures", 2),
            ParDefaut,
            new Duree("8h", "8 heures", 8),
            new Duree("24h", "24 heures", 24),
            JusquAuDemarrage
        };

        public bool EstMinutee
        {
            get { return Heures > 0; }
        }

        /// <summary>Retrouve une durée par son code ; la durée par défaut si le code est inconnu.</summary>
        public static Duree DepuisCode(string code)
        {
            foreach (Duree duree in Toutes)
            {
                if (string.Equals(duree.Code, code, StringComparison.OrdinalIgnoreCase))
                {
                    return duree;
                }
            }
            return ParDefaut;
        }

        public override string ToString()
        {
            return Libelle;
        }
    }

    public enum EvenementSuspension
    {
        Aucun,
        Avertissement,
        Fin
    }

    /// <summary>
    /// Logique d'échéance, sans aucun accès à Windows ni à l'horloge : l'heure courante est
    /// toujours fournie par l'appelant, ce qui permet de tester des heures en quelques millisecondes.
    /// L'heure de fin est fixe et en UTC : le temps passé en veille compte donc dans la suspension.
    /// </summary>
    public sealed class Suspension
    {
        public static readonly TimeSpan DelaiAvertissement = TimeSpan.FromMinutes(5);
        public static readonly TimeSpan PasProlongation = TimeSpan.FromHours(1);

        private bool active;
        private DateTime? finUtc;
        private bool avertie;

        public bool EstActive
        {
            get { return active; }
        }

        /// <summary>Vrai si la suspension a une heure de fin.</summary>
        public bool EstMinutee
        {
            get { return active && finUtc.HasValue; }
        }

        /// <summary>Heure de fin en UTC. À ne lire que si <see cref="EstMinutee"/>.</summary>
        public DateTime FinUtc
        {
            get { return finUtc.Value; }
        }

        /// <summary>Vrai entre l'avertissement et la fin ; une prolongation le remet à faux.</summary>
        public bool AvertissementEnCours
        {
            get { return EstMinutee && avertie; }
        }

        public TimeSpan Restant(DateTime maintenantUtc)
        {
            if (!EstMinutee || maintenantUtc >= finUtc.Value)
            {
                return TimeSpan.Zero;
            }
            return finUtc.Value - maintenantUtc;
        }

        /// <summary>Démarre une suspension, ou relance le décompte si elle est déjà en cours.</summary>
        public void Demarrer(Duree duree, DateTime maintenantUtc)
        {
            active = true;
            avertie = false;
            finUtc = duree.EstMinutee
                ? (DateTime?)maintenantUtc.AddHours(duree.Heures)
                : null;
        }

        /// <summary>Repousse la fin d'une heure. Sans effet hors d'une suspension minutée en cours.</summary>
        public bool Prolonger(DateTime maintenantUtc)
        {
            if (!EstMinutee || maintenantUtc >= finUtc.Value)
            {
                return false;
            }
            finUtc = finUtc.Value + PasProlongation;
            avertie = false;
            return true;
        }

        public void Annuler()
        {
            active = false;
            finUtc = null;
            avertie = false;
        }

        /// <summary>
        /// Compare l'heure de fin à l'heure courante. Chaque événement n'est renvoyé qu'une fois.
        /// Si la fin est déjà passée (réveil tardif), l'avertissement est sauté.
        /// </summary>
        public EvenementSuspension Evaluer(DateTime maintenantUtc)
        {
            if (!EstMinutee)
            {
                return EvenementSuspension.Aucun;
            }
            if (maintenantUtc >= finUtc.Value)
            {
                Annuler();
                return EvenementSuspension.Fin;
            }
            if (!avertie && finUtc.Value - maintenantUtc <= DelaiAvertissement)
            {
                avertie = true;
                return EvenementSuspension.Avertissement;
            }
            return EvenementSuspension.Aucun;
        }
    }
}
