using System;
using System.Collections.Generic;

namespace VeilleAuto
{
    public enum TypeNotification
    {
        Reglage,
        Avertissement,
        Fin,
        Astuce,
        Erreur
    }

    /// <summary>Texte d'état prêt à afficher.</summary>
    public sealed class EtatAffiche
    {
        public string Titre;
        public string Detail = "";
        public string Infobulle;
        /// <summary>Vrai si Windows mettra effectivement le PC en veille.</summary>
        public bool VeilleActive;
    }

    /// <summary>
    /// Comportement du logiciel, sans interface ni horloge réelle. Toutes les méthodes sont à appeler
    /// depuis le thread d'interface (voir <see cref="IAlimentation.EmpecherVeilleAutomatique"/>).
    /// </summary>
    public sealed class ControleurVeille
    {
        private readonly IAlimentation alimentation;
        private readonly IDemarrageAuto demarrageAuto;
        private readonly Preferences preferences;
        private readonly Func<DateTime> horlogeUtc;
        private readonly Suspension suspension = new Suspension();
        private readonly Source[] sources;
        private readonly Dictionary<Source, long> delaisWindows = new Dictionary<Source, long>();

        public ControleurVeille(
            IAlimentation alimentation,
            IDemarrageAuto demarrageAuto,
            Preferences preferences,
            Func<DateTime> horlogeUtc)
        {
            this.alimentation = alimentation;
            this.demarrageAuto = demarrageAuto;
            this.preferences = preferences;
            this.horlogeUtc = horlogeUtc;
            sources = alimentation.BatteriePresente
                ? new[] { Source.Secteur, Source.Batterie }
                : new[] { Source.Secteur };
        }

        public event Action EtatChange;
        public event Action<TypeNotification, string, string> Notification;
        /// <summary>Échec d'une action demandée par l'utilisateur.</summary>
        public event Action<string> Erreur;

        public Preferences Preferences
        {
            get { return preferences; }
        }

        public Suspension Suspension
        {
            get { return suspension; }
        }

        public bool AvecBatterie
        {
            get { return sources.Length > 1; }
        }

        /// <summary>À appeler une fois, au lancement : garantit le délai de veille.</summary>
        public void Demarrer()
        {
            try
            {
                List<string> corrections = new List<string>();
                foreach (Source source in sources)
                {
                    long voulu = DelaiVoulu(source);
                    long ancien = alimentation.LireDelai(source);
                    if (ancien != voulu)
                    {
                        alimentation.EcrireDelai(source, voulu);
                        corrections.Add(Prefixe(source) + Textes.Delai(voulu)
                            + " (avant : " + Textes.Delai(ancien) + ").");
                    }
                }
                if (corrections.Count > 0)
                {
                    Notifier(TypeNotification.Reglage, "Veille automatique réglée",
                        string.Join("\n", corrections.ToArray()));
                }
            }
            catch (ErreurAlimentation erreur)
            {
                Notifier(TypeNotification.Erreur, "Veille automatique non réglée", erreur.Message);
            }

            if (preferences.DemarrageAuto)
            {
                demarrageAuto.Inscrire();
            }
            ActualiserReglage();
        }

        /// <summary>Relit le réglage de Windows, qui a pu être modifié par un autre moyen.</summary>
        public void ActualiserReglage()
        {
            delaisWindows.Clear();
            try
            {
                foreach (Source source in sources)
                {
                    delaisWindows[source] = alimentation.LireDelai(source);
                }
            }
            catch (ErreurAlimentation)
            {
                // L'état affiché indiquera que le réglage est illisible.
                delaisWindows.Clear();
            }
            SignalerChangement();
        }

        /// <summary>Applique et mémorise le délai. Renvoie faux si l'un des deux a échoué.</summary>
        public bool ChangerDelai(Source source, int minutes)
        {
            preferences.DefinirDelai(source, minutes);
            bool reussi = EnregistrerPreferences();
            try
            {
                alimentation.EcrireDelai(source, DelaiVoulu(source));
            }
            catch (ErreurAlimentation erreur)
            {
                SignalerErreur(erreur.Message);
                reussi = false;
            }
            ActualiserReglage();
            return reussi;
        }

        /// <summary>Mémorise la durée proposée, sans lancer de suspension.</summary>
        public void ChoisirDuree(Duree duree)
        {
            if (preferences.DerniereDuree != duree)
            {
                preferences.DerniereDuree = duree;
                EnregistrerPreferences();
                SignalerChangement();
            }
        }

        /// <summary>Suspend la veille. Si une suspension est en cours, relance son décompte.</summary>
        public void Suspendre(Duree duree)
        {
            ChoisirDuree(duree);
            try
            {
                alimentation.EmpecherVeilleAutomatique(true);
                suspension.Demarrer(duree, horlogeUtc());
            }
            catch (ErreurAlimentation erreur)
            {
                SignalerErreur(erreur.Message);
            }
            SignalerChangement();
        }

        public void Reactiver()
        {
            suspension.Annuler();
            AutoriserVeille();
            SignalerChangement();
        }

        /// <summary>Ajoute une heure à une suspension minutée encore en cours.</summary>
        public void Prolonger()
        {
            suspension.Prolonger(horlogeUtc());
            Evaluer();
        }

        /// <summary>Compare l'échéance à l'heure courante. À appeler régulièrement et à la sortie de veille.</summary>
        public void Evaluer()
        {
            DateTime maintenant = horlogeUtc();
            switch (suspension.Evaluer(maintenant))
            {
                case EvenementSuspension.Avertissement:
                    Notifier(TypeNotification.Avertissement,
                        "Veille réactivée dans " + Textes.TempsRestant(suspension.Restant(maintenant)),
                        "Cliquez ici pour prolonger la suspension d'une heure.");
                    break;
                case EvenementSuspension.Fin:
                    AutoriserVeille();
                    ActualiserReglage();
                    Notifier(TypeNotification.Fin, "Suspension terminée", LireEtat().Titre + ".");
                    break;
            }
            SignalerChangement();
        }

        /// <summary>Vrai si le logiciel se lancera réellement à l'ouverture de session.</summary>
        public bool DemarrageAutoActif
        {
            get { return preferences.DemarrageAuto && !demarrageAuto.DesactiveDansWindows; }
        }

        /// <summary>Renvoie faux si le choix n'a pas pu être appliqué ou mémorisé.</summary>
        public bool ChangerDemarrageAuto(bool actif)
        {
            bool reussi = actif
                ? demarrageAuto.Inscrire() && demarrageAuto.ReautoriserDansWindows()
                : demarrageAuto.Desinscrire();
            if (!reussi)
            {
                SignalerErreur("Windows a refusé de modifier le lancement au démarrage.");
                return false;
            }
            preferences.DemarrageAuto = actif;
            return EnregistrerPreferences();
        }

        /// <summary>Explique une seule fois où se trouve l'icône quand la fenêtre est masquée.</summary>
        public void SignalerFenetreMasquee()
        {
            if (preferences.AstuceIconeVue)
            {
                return;
            }
            preferences.AstuceIconeVue = true;
            preferences.Enregistrer();
            Notifier(TypeNotification.Astuce, "VeilleAuto reste actif",
                "Son icône est près de l'horloge, parfois cachée derrière la flèche « ^ ». "
                + "Vous pouvez la glisser sur la barre des tâches.");
        }

        public EtatAffiche LireEtat()
        {
            return suspension.EstActive ? EtatSuspendu() : EtatNonSuspendu();
        }

        private EtatAffiche EtatSuspendu()
        {
            if (!suspension.EstMinutee)
            {
                return new EtatAffiche
                {
                    Titre = "Veille automatique SUSPENDUE",
                    Detail = "Jusqu'au prochain démarrage de Windows",
                    Infobulle = "VeilleAuto : veille suspendue jusqu'au prochain démarrage"
                };
            }

            DateTime maintenant = horlogeUtc();
            string restant = Textes.TempsRestant(suspension.Restant(maintenant));
            string echeance = Textes.Echeance(suspension.FinUtc.ToLocalTime(), maintenant.ToLocalTime());
            string infobulle = "VeilleAuto : suspendue, encore " + restant;
            string complete = infobulle + " (" + echeance + ")";
            return new EtatAffiche
            {
                Titre = "Veille automatique SUSPENDUE",
                Detail = "Encore " + restant + ", réactivation " + echeance,
                Infobulle = complete.Length <= Textes.LongueurMaxInfobulle ? complete : infobulle
            };
        }

        private EtatAffiche EtatNonSuspendu()
        {
            if (delaisWindows.Count == 0)
            {
                return new EtatAffiche
                {
                    Titre = "Réglage de veille de Windows illisible",
                    Infobulle = "VeilleAuto : réglage de veille illisible"
                };
            }

            bool conforme = true;
            bool jamais = false;
            foreach (Source source in sources)
            {
                conforme &= delaisWindows[source] == DelaiVoulu(source);
                jamais |= delaisWindows[source] == 0;
            }

            string delais = DecrireDelais(delaisWindows);
            EtatAffiche etat = new EtatAffiche
            {
                VeilleActive = !jamais,
                Titre = (jamais ? "Veille automatique INACTIVE : " : "Veille automatique ACTIVE : ") + delais,
                Infobulle = Textes.Infobulle(
                    (jamais ? "VeilleAuto : veille inactive, " : "VeilleAuto : veille active, ") + delais)
            };
            if (!conforme)
            {
                etat.Detail = "Réglage de Windows différent de celui choisi ici.";
            }
            return etat;
        }

        private string DecrireDelais(Dictionary<Source, long> delais)
        {
            string secteur = Textes.Delai(delais[Source.Secteur]);
            if (!AvecBatterie || delais[Source.Secteur] == delais[Source.Batterie])
            {
                return secteur;
            }
            return secteur + " (secteur), " + Textes.Delai(delais[Source.Batterie]) + " (batterie)";
        }

        private long DelaiVoulu(Source source)
        {
            return preferences.Delai(source) * 60L;
        }

        private string Prefixe(Source source)
        {
            if (!AvecBatterie)
            {
                return "Mise en veille après ";
            }
            return source == Source.Secteur ? "Sur secteur : " : "Sur batterie : ";
        }

        private void AutoriserVeille()
        {
            try
            {
                alimentation.EmpecherVeilleAutomatique(false);
            }
            catch (ErreurAlimentation erreur)
            {
                SignalerErreur(erreur.Message);
            }
        }

        private bool EnregistrerPreferences()
        {
            if (preferences.Enregistrer())
            {
                return true;
            }
            SignalerErreur("Le choix n'a pas pu être mémorisé pour le prochain démarrage.");
            return false;
        }

        private void SignalerChangement()
        {
            if (EtatChange != null)
            {
                EtatChange();
            }
        }

        private void SignalerErreur(string message)
        {
            if (Erreur != null)
            {
                Erreur(message);
            }
        }

        private void Notifier(TypeNotification type, string titre, string texte)
        {
            if (Notification != null)
            {
                Notification(type, titre, texte);
            }
        }
    }
}
