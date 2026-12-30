using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VeilleAuto.Tests
{
    /// <summary>
    /// Tests sans dépendance. Ils utilisent une alimentation et une horloge simulées :
    /// aucun réglage du PC n'est modifié et aucune attente n'est nécessaire.
    /// </summary>
    public static class ProgrammeTests
    {
        private static int reussis;
        private static readonly List<string> echecs = new List<string>();

        [STAThread]
        public static int Main(string[] arguments)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (arguments.Length == 2 && arguments[0] == "--icone")
            {
                Icones.EcrireFichierIco(arguments[1]);
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (arguments.Length == 2 && arguments[0] == "--captures")
            {
                Captures.Produire(arguments[1]);
                return 0;
            }

            Tester("4.1 délai différent : corrigé et notifié", DelaiCorrige);
            Tester("4.1 délai identique : rien", DelaiIdentique);
            Tester("4.1 aucune suspension reprise après un démarrage", AucuneReprise);
            Tester("4.1 écriture refusée : message, pas de plantage", EcritureRefusee);
            Tester("4.2 délai choisi appliqué, mémorisé et remis", DelaiMemorise);
            Tester("4.2 PC fixe : réglage batterie intact", FixeSansBatterie);
            Tester("4.2 portable : deux réglages", PortableDeuxReglages);
            Tester("4.3 suspension : réglage Windows inchangé", SuspensionSansEcriture);
            Tester("4.3 toutes les durées", ToutesDurees);
            Tester("4.3 autre durée : décompte relancé", ChangementDeDuree);
            Tester("4.3 durée choisie sans suspension : mémorisée seulement", DureeSansSuspension);
            Tester("4.3 suspension refusée par Windows : reste active", SuspensionRefusee);
            Tester("4.4 avertissement puis fin, une fois chacun", AvertissementPuisFin);
            Tester("4.4 +1 h : nouvel avertissement", ProlongationNouvelAvertissement);
            Tester("4.4 +1 h sans plafond", ProlongationSansPlafond);
            Tester("4.4 +1 h sans objet", ProlongationSansObjet);
            Tester("4.4 +1 h après l'échéance : n'ajoute rien", ProlongationTropTard);
            Tester("4.5 réveil à 16 h : il reste 2 h", ReveilAvantFin);
            Tester("4.5 réveil à 20 h : terminée, sans avertissement", ReveilApresFin);
            Tester("4.5 jusqu'au prochain démarrage : continue", JusquAuDemarrageContinue);
            Tester("5. textes des durées et échéances", TextesAffiches);
            Tester("5. infobulles de 63 caractères au plus", Infobulles);
            Tester("5. réglage Windows modifié ailleurs : affiché tel quel", ReglageModifieAilleurs);
            Tester("5. menu de l'icône", MenuIcone);
            Tester("5. arrêt pendant une suspension : confirmation", ArretConfirme);
            Tester("5. cadre : durée et « Suspendre », puis suivi", CadreSuspension);
            Tester("5. délai modifié : « Enregistré », puis effacé", DelaiConfirme);
            Tester("5. délai invalide : expliqué, puis annulé", DelaiInvalide);
            Tester("5. délai refusé par Windows : pas de confirmation", DelaiRefuse);
            Tester("5. lancement au démarrage : « Enregistré »", DemarrageConfirme);
            Tester("4.4 clic sur l'avertissement : +1 h, une seule fois", ClicAvertissement);
            Tester("4.5 sortie de veille : échéance réévaluée tout de suite", SortieDeVeille);
            Tester("Lancement au démarrage", LancementAuDemarrage);
            Tester("Préférences : aller-retour", PreferencesAllerRetour);
            Tester("Préférences : fichier abîmé", PreferencesAbimees);
            Tester("Windows réel : lecture du délai et demande d'éveil", WindowsReel);

            if (Directory.Exists(Banc.DossierTemporaire))
            {
                Directory.Delete(Banc.DossierTemporaire, true);
            }
            Console.WriteLine();
            Console.WriteLine(reussis + " réussis, " + echecs.Count + " en échec");
            return echecs.Count == 0 ? 0 : 1;
        }

        // ---- 4.1 Démarrage

        private static void DelaiCorrige()
        {
            Banc banc = new Banc(false);
            banc.Alimentation.Delais[Source.Secteur] = 0;
            banc.Controleur.Demarrer();
            Egal(600L, banc.Alimentation.Delais[Source.Secteur]);
            Egal("Reglage", banc.TypesNotifies());
            Vrai(banc.Notifications[0].Contains("10 min") && banc.Notifications[0].Contains("jamais"));
        }

        private static void DelaiIdentique()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Demarrer();
            Egal(0, banc.Alimentation.Ecritures);
            Egal("", banc.TypesNotifies());
        }

        private static void AucuneReprise()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Suspendre(Duree.DepuisCode("24h"));
            Banc suivant = new Banc(false, banc.Fichier);
            suivant.Controleur.Demarrer();
            Vrai(!suivant.Controleur.Suspension.EstActive);
            Vrai(!suivant.Alimentation.Bloquee);
            Egal("24h", suivant.Controleur.Preferences.DerniereDuree.Code);
        }

        private static void EcritureRefusee()
        {
            Banc banc = new Banc(false);
            banc.Alimentation.Delais[Source.Secteur] = 0;
            banc.Alimentation.RefuserEcriture = true;
            banc.Controleur.Demarrer();
            Egal("Erreur", banc.TypesNotifies());
            Vrai(!banc.Controleur.LireEtat().VeilleActive);
            Egal("Veille automatique INACTIVE : jamais", banc.Controleur.LireEtat().Titre);

            banc.Controleur.ChangerDelai(Source.Secteur, 20);
            Egal(1, banc.Erreurs.Count);
        }

        // ---- 4.2 Délai

        private static void DelaiMemorise()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Demarrer();
            banc.Controleur.ChangerDelai(Source.Secteur, 20);
            Egal(1200L, banc.Alimentation.Delais[Source.Secteur]);

            Banc suivant = new Banc(false, banc.Fichier);
            suivant.Alimentation.Delais[Source.Secteur] = 600;
            suivant.Controleur.Demarrer();
            Egal(1200L, suivant.Alimentation.Delais[Source.Secteur]);
        }

        private static void FixeSansBatterie()
        {
            Banc banc = new Banc(false);
            banc.Alimentation.Delais[Source.Secteur] = 0;
            banc.Alimentation.Delais[Source.Batterie] = 77;
            banc.Controleur.Demarrer();
            Egal(77L, banc.Alimentation.Delais[Source.Batterie]);
        }

        private static void PortableDeuxReglages()
        {
            Banc banc = new Banc(true);
            banc.Alimentation.Delais[Source.Secteur] = 0;
            banc.Alimentation.Delais[Source.Batterie] = 180;
            banc.Controleur.Demarrer();
            Egal(600L, banc.Alimentation.Delais[Source.Secteur]);
            Egal(600L, banc.Alimentation.Delais[Source.Batterie]);
            Egal("Reglage", banc.TypesNotifies());
            Egal("Veille automatique ACTIVE : 10 min", banc.Controleur.LireEtat().Titre);

            banc.Controleur.ChangerDelai(Source.Batterie, 5);
            Egal(600L, banc.Alimentation.Delais[Source.Secteur]);
            Egal(300L, banc.Alimentation.Delais[Source.Batterie]);
            Egal("Veille automatique ACTIVE : 10 min (secteur), 5 min (batterie)",
                banc.Controleur.LireEtat().Titre);
        }

        // ---- 4.3 Suspension

        private static void SuspensionSansEcriture()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Demarrer();
            banc.Controleur.Suspendre(Duree.ParDefaut);
            Vrai(banc.Alimentation.Bloquee);
            Egal(0, banc.Alimentation.Ecritures);
            banc.Controleur.Reactiver();
            Vrai(!banc.Alimentation.Bloquee);
            Egal(0, banc.Alimentation.Ecritures);
        }

        private static void ToutesDurees()
        {
            foreach (Duree duree in Duree.Toutes)
            {
                Banc banc = new Banc(false);
                banc.Controleur.Suspendre(duree);
                Egal(duree.EstMinutee, banc.Controleur.Suspension.EstMinutee);
                if (duree.EstMinutee)
                {
                    banc.Avancer(TimeSpan.FromHours(duree.Heures) - TimeSpan.FromSeconds(1));
                    Vrai(banc.Alimentation.Bloquee);
                    banc.Avancer(TimeSpan.FromSeconds(1));
                    Vrai(!banc.Alimentation.Bloquee);
                }
            }
            Egal("4h", Duree.ParDefaut.Code);
        }

        private static void ChangementDeDuree()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Suspendre(Duree.DepuisCode("4h"));
            banc.Avancer(TimeSpan.FromHours(3));
            banc.Controleur.Suspendre(Duree.DepuisCode("2h"));
            Egal(TimeSpan.FromHours(2), banc.Restant());
            banc.Controleur.Suspendre(Duree.JusquAuDemarrage);
            Vrai(banc.Controleur.Suspension.EstActive && !banc.Controleur.Suspension.EstMinutee);
        }

        private static void DureeSansSuspension()
        {
            Banc banc = new Banc(false);
            banc.Controleur.ChoisirDuree(Duree.DepuisCode("8h"));
            Vrai(!banc.Controleur.Suspension.EstActive);
            Vrai(!banc.Alimentation.Bloquee);
            Egal("8h", Preferences.Charger(banc.Fichier).DerniereDuree.Code);
        }

        private static void SuspensionRefusee()
        {
            Banc banc = new Banc(false);
            banc.Alimentation.RefuserBlocage = true;
            banc.Controleur.Suspendre(Duree.ParDefaut);
            Vrai(!banc.Controleur.Suspension.EstActive);
            Egal(1, banc.Erreurs.Count);
        }

        // ---- 4.4 Minuterie

        private static void AvertissementPuisFin()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Demarrer();
            banc.Controleur.Suspendre(Duree.DepuisCode("1h"));
            banc.Avancer(TimeSpan.FromMinutes(54.9));
            Egal("", banc.TypesNotifies());
            banc.Avancer(TimeSpan.FromMinutes(0.1));
            banc.Avancer(TimeSpan.FromMinutes(1));
            Egal("Avertissement", banc.TypesNotifies());
            Vrai(banc.Notifications[0].Contains("5 min"));
            banc.Avancer(TimeSpan.FromMinutes(4));
            banc.Avancer(TimeSpan.FromMinutes(1));
            Egal("Avertissement,Fin", banc.TypesNotifies());
            Vrai(!banc.Alimentation.Bloquee);
        }

        private static void ProlongationNouvelAvertissement()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Suspendre(Duree.DepuisCode("1h"));
            banc.Avancer(TimeSpan.FromMinutes(56));
            Vrai(banc.Controleur.Suspension.AvertissementEnCours);
            banc.Controleur.Prolonger();
            Vrai(!banc.Controleur.Suspension.AvertissementEnCours);
            Egal(TimeSpan.FromMinutes(64), banc.Restant());
            banc.Avancer(TimeSpan.FromMinutes(59));
            Egal("Avertissement,Avertissement", banc.TypesNotifies());
            banc.Avancer(TimeSpan.FromMinutes(5));
            Egal("Avertissement,Avertissement,Fin", banc.TypesNotifies());
        }

        private static void ProlongationSansPlafond()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Suspendre(Duree.DepuisCode("24h"));
            for (int i = 0; i < 30; i++)
            {
                banc.Controleur.Prolonger();
            }
            Egal(TimeSpan.FromHours(54), banc.Restant());
        }

        private static void ProlongationSansObjet()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Prolonger();
            Vrai(!banc.Controleur.Suspension.EstActive);
            banc.Controleur.Suspendre(Duree.JusquAuDemarrage);
            banc.Controleur.Prolonger();
            Vrai(banc.Controleur.Suspension.EstActive && !banc.Controleur.Suspension.EstMinutee);
        }

        private static void ProlongationTropTard()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Suspendre(Duree.DepuisCode("1h"));
            banc.Maintenant = banc.Maintenant.AddHours(2);
            banc.Controleur.Prolonger();
            Vrai(!banc.Controleur.Suspension.EstActive);
            Vrai(!banc.Alimentation.Bloquee);
            Egal("Fin", banc.TypesNotifies());
        }

        // ---- 4.5 Veille manuelle : suspension de 4 h lancée à 14 h

        private static void ReveilAvantFin()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Suspendre(Duree.DepuisCode("4h"));
            banc.Avancer(TimeSpan.FromHours(1));
            banc.Avancer(TimeSpan.FromHours(1));
            Egal(TimeSpan.FromHours(2), banc.Restant());
            Vrai(banc.Alimentation.Bloquee);
            Egal("", banc.TypesNotifies());
        }

        private static void ReveilApresFin()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Demarrer();
            banc.Controleur.Suspendre(Duree.DepuisCode("4h"));
            banc.Avancer(TimeSpan.FromHours(1));
            banc.Avancer(TimeSpan.FromHours(5));
            Vrai(!banc.Alimentation.Bloquee);
            Egal("Fin", banc.TypesNotifies());
            Egal("Veille automatique ACTIVE : 10 min", banc.Controleur.LireEtat().Titre);
        }

        private static void JusquAuDemarrageContinue()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Suspendre(Duree.JusquAuDemarrage);
            banc.Avancer(TimeSpan.FromDays(30));
            Vrai(banc.Alimentation.Bloquee);
            Egal("", banc.TypesNotifies());
        }

        // ---- 5. Interface

        private static void TextesAffiches()
        {
            Egal("3 h 12", Textes.TempsRestant(new TimeSpan(3, 11, 1)));
            Egal("4 h 00", Textes.TempsRestant(new TimeSpan(3, 59, 59)));
            Egal("1 h 00", Textes.TempsRestant(new TimeSpan(0, 59, 1)));
            Egal("59 min", Textes.TempsRestant(new TimeSpan(0, 59, 0)));
            Egal("1 min", Textes.TempsRestant(TimeSpan.FromSeconds(3)));

            DateTime jour = new DateTime(2026, 12, 30, 14, 0, 0);
            Egal("à 18 h 00", Textes.Echeance(jour.AddHours(4), jour));
            Egal("demain à 2 h 05", Textes.Echeance(jour.AddHours(12).AddMinutes(5), jour));
            Egal("le 1er janvier à 14 h 00", Textes.Echeance(jour.AddDays(2), jour));
            Egal("le 2 janvier à 14 h 00", Textes.Echeance(jour.AddDays(3), jour));

            Egal("jamais", Textes.Delai(0));
            Egal("10 min", Textes.Delai(600));
            Egal("90 s", Textes.Delai(90));
        }

        private static void Infobulles()
        {
            Banc banc = new Banc(true);
            banc.Controleur.Demarrer();
            banc.Controleur.ChangerDelai(Source.Secteur, 240);
            banc.Controleur.ChangerDelai(Source.Batterie, 239);
            VerifierInfobulle(banc);
            banc.Controleur.Suspendre(Duree.JusquAuDemarrage);
            VerifierInfobulle(banc);
            banc.Controleur.Suspendre(Duree.DepuisCode("24h"));
            for (int i = 0; i < 24 * 120; i++)
            {
                VerifierInfobulle(banc);
                banc.Controleur.Prolonger();
            }
        }

        private static void VerifierInfobulle(Banc banc)
        {
            string texte = banc.Controleur.LireEtat().Infobulle;
            Vrai(texte.Length > 0 && texte.Length <= Textes.LongueurMaxInfobulle);
        }

        private static void ReglageModifieAilleurs()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Demarrer();
            banc.Alimentation.Delais[Source.Secteur] = 1800;
            banc.Controleur.ActualiserReglage();
            Egal("Veille automatique ACTIVE : 30 min", banc.Controleur.LireEtat().Titre);
            Vrai(banc.Controleur.LireEtat().Detail.Length > 0);
        }

        // ---- Icône près de l'horloge : véritable ApplicationVeille, alimentation simulée

        private static void MenuIcone()
        {
            Banc banc = new Banc(false);
            using (ApplicationVeille application = OuvrirApplication(banc))
            {
                ToolStripItemCollection menu = Champ<NotifyIcon>(application, "icone").ContextMenuStrip.Items;
                ToolStripMenuItem suspendre = (ToolStripMenuItem)menu[2];
                Vrai(!menu[3].Enabled && !menu[4].Enabled);

                Cliquer(suspendre.DropDownItems[1]);
                Egal(TimeSpan.FromHours(2), banc.Restant());
                Vrai(menu[3].Enabled && menu[4].Enabled);
                Vrai(((ToolStripMenuItem)suspendre.DropDownItems[1]).Checked);
                Cliquer(menu[3]);
                Egal(TimeSpan.FromHours(3), banc.Restant());

                Cliquer(suspendre.DropDownItems[5]);
                Vrai(!menu[3].Enabled && menu[4].Enabled);
                Cliquer(menu[4]);
                Vrai(!banc.Alimentation.Bloquee && !menu[4].Enabled);

                Cliquer(suspendre.DropDownItems[0]);
                Vrai(banc.Alimentation.Bloquee);
            }
        }

        private static void ArretConfirme()
        {
            Banc banc = new Banc(false);
            using (ApplicationVeille application = OuvrirApplication(banc))
            {
                bool accord = false;
                int questions = 0;
                application.ConfirmerArret = delegate { questions++; return accord; };
                ToolStripItem arreter = Champ<NotifyIcon>(application, "icone").ContextMenuStrip.Items[6];

                banc.Controleur.Suspendre(Duree.ParDefaut);
                Cliquer(arreter);
                Egal(1, questions);
                Vrai(banc.Alimentation.Bloquee && !Champ<bool>(application, "termine"));

                accord = true;
                Cliquer(arreter);
                Egal(2, questions);
                Vrai(!banc.Alimentation.Bloquee && Champ<bool>(application, "termine"));
            }

            Banc sansSuspension = new Banc(false);
            using (ApplicationVeille application = OuvrirApplication(sansSuspension))
            {
                application.ConfirmerArret = delegate { throw new Exception("question inutile"); };
                Appeler(application, "Arreter");
                Vrai(Champ<bool>(application, "termine"));
            }
        }

        // ---- Fenêtre réelle, affichée hors de l'écran

        private static void CadreSuspension()
        {
            Banc banc = new Banc(false);
            using (Fenetre fenetre = Captures.Ouvrir(banc))
            {
                Button suspendre = Champ<Button>(fenetre, "boutonSuspendre");
                Button reactiver = Champ<Button>(fenetre, "boutonReactiver");
                Button prolonger = Champ<Button>(fenetre, "boutonProlonger");
                ComboBox durees = Champ<ComboBox>(fenetre, "listeDurees");
                Size taille = fenetre.Size;
                Vrai(suspendre.Visible && durees.Visible && !reactiver.Visible);

                durees.SelectedItem = Duree.DepuisCode("2h");
                Vrai(!banc.Controleur.Suspension.EstActive);
                suspendre.PerformClick();
                Egal(TimeSpan.FromHours(2), banc.Restant());
                Vrai(!suspendre.Visible && !durees.Visible && reactiver.Visible && prolonger.Visible);
                Egal("Suspension en cours", Champ<GroupBox>(fenetre, "cadreSuspension").Text);
                Egal("Encore 2 h 00, réactivation à 16 h 00", Champ<Label>(fenetre, "echeance").Text);
                Egal(taille, fenetre.Size);

                prolonger.PerformClick();
                Egal(TimeSpan.FromHours(3), banc.Restant());
                reactiver.PerformClick();
                Vrai(suspendre.Visible && !banc.Alimentation.Bloquee);

                durees.SelectedItem = Duree.JusquAuDemarrage;
                suspendre.PerformClick();
                Vrai(reactiver.Visible && !prolonger.Visible);
            }
        }

        private static void DelaiConfirme()
        {
            Banc banc = new Banc(false);
            using (Fenetre fenetre = Captures.Ouvrir(banc))
            {
                ChampMinutes champ = Champ<Dictionary<Source, ChampMinutes>>(fenetre, "champsDelai")[Source.Secteur];
                Label message = Champ<Dictionary<Source, Label>>(fenetre, "messagesDelai")[Source.Secteur];
                Egal("", message.Text);
                Captures.Taper(champ, "20");
                Egal("", message.Text);
                Appeler(fenetre, "AppliquerDelais");
                Egal(1200L, banc.Alimentation.Delais[Source.Secteur]);
                Egal("✓ Enregistré", message.Text);
                Egal("Veille automatique ACTIVE : 20 min", Champ<Label>(fenetre, "titre").Text);
                Appeler(fenetre, "EffacerConfirmations");
                Egal("", message.Text);

                champ.UpButton();
                Appeler(fenetre, "AppliquerDelais");
                Egal(1260L, banc.Alimentation.Delais[Source.Secteur]);
                Egal("✓ Enregistré", message.Text);
            }
        }

        private static void DelaiInvalide()
        {
            Banc banc = new Banc(false);
            using (Fenetre fenetre = Captures.Ouvrir(banc))
            {
                ChampMinutes champ = Champ<Dictionary<Source, ChampMinutes>>(fenetre, "champsDelai")[Source.Secteur];
                Label message = Champ<Dictionary<Source, Label>>(fenetre, "messagesDelai")[Source.Secteur];
                Captures.Taper(champ, "20");
                Appeler(fenetre, "AppliquerDelais");
                int ecritures = banc.Alimentation.Ecritures;
                foreach (string saisie in new[] { "0", "", "241", "10,5", "99999999999", "-5" })
                {
                    Captures.Taper(champ, saisie);
                    Appeler(fenetre, "AppliquerDelais");
                    Egal(saisie + " : Entre 1 et 240", champ.Text + " : " + message.Text);
                    fenetre.ValiderSaisie();
                    Egal("20", champ.Text);
                    Egal(20m, champ.Value);
                    Egal("", message.Text);
                }
                Egal(ecritures, banc.Alimentation.Ecritures);
                Egal(20, banc.Controleur.Preferences.DelaiSecteur);
            }
        }

        private static void DelaiRefuse()
        {
            Banc banc = new Banc(false);
            banc.Alimentation.RefuserEcriture = true;
            using (Fenetre fenetre = Captures.Ouvrir(banc))
            {
                Captures.Taper(
                    Champ<Dictionary<Source, ChampMinutes>>(fenetre, "champsDelai")[Source.Secteur], "20");
                Appeler(fenetre, "AppliquerDelais");
                Egal(1, banc.Erreurs.Count);
                Egal("", Champ<Dictionary<Source, Label>>(fenetre, "messagesDelai")[Source.Secteur].Text);
                Vrai(Champ<Label>(fenetre, "alerte").Visible);
            }
        }

        private static void DemarrageConfirme()
        {
            Banc banc = new Banc(false);
            using (Fenetre fenetre = Captures.Ouvrir(banc))
            {
                CheckBox demarrage = Champ<CheckBox>(fenetre, "caseDemarrage");
                Label message = Champ<Label>(fenetre, "messageDemarrage");
                Vrai(demarrage.Checked);
                Egal("", message.Text);
                demarrage.Checked = false;
                Vrai(!banc.Demarrage.Inscrit);
                Egal("✓ Enregistré", message.Text);
            }
        }

        private static void ClicAvertissement()
        {
            Banc banc = new Banc(false);
            using (ApplicationVeille application = OuvrirApplication(banc))
            {
                banc.Controleur.Suspendre(Duree.DepuisCode("1h"));
                banc.Avancer(TimeSpan.FromMinutes(56));
                Egal("Avertissement", banc.TypesNotifies());
                Appeler(application, "TraiterClicNotification");
                Egal(TimeSpan.FromMinutes(64), banc.Restant());
                // Second clic sur la même notification, devenue périmée : la fenêtre s'ouvre, sans prolonger.
                Fenetre fenetre = Champ<Fenetre>(application, "fenetre");
                fenetre.StartPosition = FormStartPosition.Manual;
                fenetre.Location = new Point(-5000, -5000);
                Appeler(application, "TraiterClicNotification");
                Egal(TimeSpan.FromMinutes(64), banc.Restant());
                Vrai(fenetre.Visible);
            }
        }

        private static void SortieDeVeille()
        {
            Banc banc = new Banc(false);
            using (ApplicationVeille application = OuvrirApplication(banc))
            {
                banc.Controleur.Suspendre(Duree.ParDefaut);
                banc.Maintenant = banc.Maintenant.AddHours(6);
                // Windows envoie cet événement depuis un autre thread.
                System.Threading.Thread autre = new System.Threading.Thread(delegate()
                {
                    Appeler(application, "AuChangementAlimentation", null,
                        new Microsoft.Win32.PowerModeChangedEventArgs(Microsoft.Win32.PowerModes.Resume));
                });
                autre.Start();
                autre.Join();
                Vrai(banc.Alimentation.Bloquee);
                Application.DoEvents();
                Vrai(!banc.Alimentation.Bloquee);
                Egal("Fin", banc.TypesNotifies());
            }
        }

        private static ApplicationVeille OuvrirApplication(Banc banc)
        {
            ApplicationVeille application = new ApplicationVeille(banc.Controleur, false);
            // Icône masquée : Windows n'affiche alors aucune notification pendant les tests.
            Champ<NotifyIcon>(application, "icone").Visible = false;
            return application;
        }

        private static void Cliquer(ToolStripItem element)
        {
            element.PerformClick();
        }

        private static T Champ<T>(object objet, string nom)
        {
            return (T)objet.GetType().GetField(nom, Prive).GetValue(objet);
        }

        private static void Appeler(object objet, string methode, params object[] arguments)
        {
            objet.GetType().GetMethod(methode, Prive).Invoke(objet, arguments);
        }

        private const BindingFlags Prive = BindingFlags.Instance | BindingFlags.NonPublic;

        // ---- Démarrage automatique et préférences

        private static void LancementAuDemarrage()
        {
            Banc banc = new Banc(false);
            banc.Controleur.Demarrer();
            Vrai(banc.Demarrage.Inscrit && banc.Controleur.DemarrageAutoActif);

            banc.Demarrage.Desactive = true;
            Vrai(!banc.Controleur.DemarrageAutoActif);
            banc.Controleur.ChangerDemarrageAuto(true);
            Vrai(banc.Controleur.DemarrageAutoActif);

            banc.Controleur.ChangerDemarrageAuto(false);
            Vrai(!banc.Demarrage.Inscrit);
            Banc suivant = new Banc(false, banc.Fichier);
            suivant.Controleur.Demarrer();
            Vrai(!suivant.Demarrage.Inscrit);
        }

        private static void PreferencesAllerRetour()
        {
            string fichier = Banc.NouveauFichier();
            Preferences ecrites = new Preferences(fichier);
            ecrites.DelaiSecteur = 25;
            ecrites.DelaiBatterie = 3;
            ecrites.DerniereDuree = Duree.JusquAuDemarrage;
            ecrites.DemarrageAuto = false;
            ecrites.AstuceIconeVue = true;
            Vrai(ecrites.Enregistrer());
            Vrai(ecrites.Enregistrer());
            Preferences lues = Preferences.Charger(fichier);
            Egal(25, lues.DelaiSecteur);
            Egal(3, lues.DelaiBatterie);
            Egal(Duree.JusquAuDemarrage, lues.DerniereDuree);
            Vrai(!lues.DemarrageAuto && lues.AstuceIconeVue);
        }

        private static void PreferencesAbimees()
        {
            string fichier = Banc.NouveauFichier();
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, "delai_secteur=0\ndelai_batterie=abc\n=\nderniere_duree=99h\n\u0000\u0001");
            Preferences lues = Preferences.Charger(fichier);
            Egal(10, lues.DelaiSecteur);
            Egal(10, lues.DelaiBatterie);
            Egal(Duree.ParDefaut, lues.DerniereDuree);
            Vrai(lues.DemarrageAuto);
        }

        // ---- Windows réel : lecture seule, plus une demande d'éveil aussitôt annulée

        private static void WindowsReel()
        {
            const uint continu = 0x80000000;
            const uint systeme = 0x00000001;
            AlimentationWindows windows = new AlimentationWindows();
            Vrai(windows.LireDelai(Source.Secteur) >= 0);
            Vrai(windows.LireDelai(Source.Batterie) >= 0);

            // SetThreadExecutionState renvoie l'état précédent du thread.
            windows.EmpecherVeilleAutomatique(true);
            Egal(continu | systeme, SetThreadExecutionState(continu | systeme));
            windows.EmpecherVeilleAutomatique(false);
            Egal(continu, SetThreadExecutionState(continu));
        }

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint etat);

        // ---- Outils

        private static void Tester(string nom, Action test)
        {
            try
            {
                test();
                reussis++;
                Console.WriteLine("OK     " + nom);
            }
            catch (Exception erreur)
            {
                echecs.Add(nom);
                Console.WriteLine("ÉCHEC  " + nom + " : " + erreur);
            }
        }

        private static void Vrai(bool condition)
        {
            if (!condition)
            {
                throw new Exception("condition fausse");
            }
        }

        private static void Egal(object attendu, object obtenu)
        {
            if (!object.Equals(attendu, obtenu))
            {
                throw new Exception("attendu <" + attendu + ">, obtenu <" + obtenu + ">");
            }
        }
    }

    public sealed class AlimentationSimulee : IAlimentation
    {
        public readonly Dictionary<Source, long> Delais = new Dictionary<Source, long>();
        public bool Bloquee;
        public int Ecritures;
        public bool RefuserEcriture;
        public bool RefuserBlocage;
        private readonly bool batterie;

        public AlimentationSimulee(bool batterie)
        {
            this.batterie = batterie;
            Delais[Source.Secteur] = 600;
            Delais[Source.Batterie] = 600;
        }

        public bool BatteriePresente
        {
            get { return batterie; }
        }

        public long LireDelai(Source source)
        {
            return Delais[source];
        }

        public void EcrireDelai(Source source, long secondes)
        {
            if (RefuserEcriture)
            {
                throw new ErreurAlimentation("refus simulé");
            }
            Ecritures++;
            Delais[source] = secondes;
        }

        public void EmpecherVeilleAutomatique(bool empecher)
        {
            if (RefuserBlocage)
            {
                throw new ErreurAlimentation("refus simulé");
            }
            Bloquee = empecher;
        }
    }

    public sealed class DemarrageSimule : IDemarrageAuto
    {
        public bool Inscrit;
        public bool Desactive;

        public bool DesactiveDansWindows
        {
            get { return Desactive; }
        }

        public bool Inscrire()
        {
            Inscrit = true;
            return true;
        }

        public bool Desinscrire()
        {
            Inscrit = false;
            return true;
        }

        public bool ReautoriserDansWindows()
        {
            Desactive = false;
            return true;
        }
    }

    /// <summary>Un contrôleur complet avec horloge, alimentation et préférences simulées.</summary>
    public sealed class Banc
    {
        public readonly AlimentationSimulee Alimentation;
        public readonly DemarrageSimule Demarrage = new DemarrageSimule();
        public readonly ControleurVeille Controleur;
        public readonly string Fichier;
        public readonly List<string> Notifications = new List<string>();
        public readonly List<string> Erreurs = new List<string>();
        public DateTime Maintenant =
            new DateTime(2026, 12, 30, 14, 0, 0, DateTimeKind.Local).ToUniversalTime();
        private readonly List<string> types = new List<string>();

        public Banc(bool batterie) : this(batterie, NouveauFichier())
        {
        }

        public Banc(bool batterie, string fichier)
        {
            Fichier = fichier;
            Alimentation = new AlimentationSimulee(batterie);
            Controleur = new ControleurVeille(
                Alimentation, Demarrage, Preferences.Charger(fichier), delegate { return Maintenant; });
            Controleur.Notification += delegate(TypeNotification type, string titre, string texte)
            {
                types.Add(type.ToString());
                Notifications.Add(titre + " | " + texte);
            };
            Controleur.Erreur += delegate(string message) { Erreurs.Add(message); };
        }

        public static readonly string DossierTemporaire =
            Path.Combine(Path.GetTempPath(), "VeilleAuto-tests");

        public static string NouveauFichier()
        {
            return Path.Combine(
                DossierTemporaire,
                Path.Combine(Guid.NewGuid().ToString("N"), "preferences.ini"));
        }

        public string TypesNotifies()
        {
            return string.Join(",", types.ToArray());
        }

        public TimeSpan Restant()
        {
            return Controleur.Suspension.Restant(Maintenant);
        }

        public void Avancer(TimeSpan duree)
        {
            Maintenant += duree;
            Controleur.Evaluer();
        }
    }

    /// <summary>Images de la fenêtre dans ses différents états, pour contrôle visuel.</summary>
    public static class Captures
    {
        public static void Produire(string dossier)
        {
            Directory.CreateDirectory(dossier);

            Banc active = new Banc(false);
            Capturer(active, dossier, "1-active");

            Banc minutee = new Banc(false);
            minutee.Controleur.Suspendre(Duree.ParDefaut);
            minutee.Avancer(TimeSpan.FromMinutes(48));
            Capturer(minutee, dossier, "2-suspendue");

            Banc demarrage = new Banc(false);
            demarrage.Controleur.Suspendre(Duree.JusquAuDemarrage);
            Capturer(demarrage, dossier, "3-jusqu-au-demarrage");

            Banc portable = new Banc(true);
            portable.Controleur.Demarrer();
            portable.Controleur.ChangerDelai(Source.Secteur, 120);
            portable.Controleur.ChangerDelai(Source.Batterie, 5);
            Capturer(portable, dossier, "4-portable");

            Banc refus = new Banc(false);
            refus.Alimentation.Delais[Source.Secteur] = 0;
            refus.Alimentation.RefuserEcriture = true;
            Capturer(refus, dossier, "5-refus");

            Capturer(new Banc(false), dossier, "6-enregistre", "20");
            Capturer(new Banc(true), dossier, "7-invalide", "0");

            using (Bitmap planche = new Bitmap(320, 80))
            using (Graphics dessin = Graphics.FromImage(planche))
            {
                dessin.Clear(Color.FromArgb(32, 32, 32));
                int x = 8;
                foreach (int taille in new[] { 16, 20, 24, 32, 48 })
                {
                    using (Icon bleue = Icones.Creer(true, taille))
                    using (Icon orange = Icones.Creer(false, taille))
                    {
                        dessin.DrawIcon(bleue, x, 8);
                        dessin.DrawIcon(orange, x + taille + 4, 8);
                    }
                    x += taille * 2 + 12;
                }
                planche.Save(Path.Combine(dossier, "icones.png"));
            }
        }

        /// <summary>Ouvre la fenêtre hors de l'écran, pour ne pas déranger l'utilisateur.</summary>
        public static Fenetre Ouvrir(Banc banc)
        {
            banc.Controleur.Demarrer();
            Fenetre fenetre = new Fenetre(banc.Controleur);
            fenetre.StartPosition = FormStartPosition.Manual;
            fenetre.Location = new Point(-5000, -5000);
            fenetre.ShowInTaskbar = false;
            fenetre.Show();
            Application.DoEvents();
            return fenetre;
        }

        /// <summary>
        /// Écrit dans la zone de texte interne, comme le clavier. La propriété Text du champ,
        /// elle, validerait aussitôt la saisie.
        /// </summary>
        public static void Taper(ChampMinutes champ, string texte)
        {
            foreach (Control interne in champ.Controls)
            {
                if (interne is TextBox)
                {
                    interne.Text = texte;
                }
            }
        }

        private static void Capturer(Banc banc, string dossier, string nom)
        {
            Capturer(banc, dossier, nom, null);
        }

        /// <param name="saisie">Texte tapé dans le délai sur secteur avant la capture, ou null.</param>
        private static void Capturer(Banc banc, string dossier, string nom, string saisie)
        {
            using (Fenetre fenetre = Ouvrir(banc))
            {
                if (saisie != null)
                {
                    BindingFlags prive = BindingFlags.Instance | BindingFlags.NonPublic;
                    Taper(((Dictionary<Source, ChampMinutes>)typeof(Fenetre).GetField("champsDelai", prive)
                        .GetValue(fenetre))[Source.Secteur], saisie);
                    typeof(Fenetre).GetMethod("AppliquerDelais", prive).Invoke(fenetre, null);
                    Application.DoEvents();
                }
                using (Bitmap image = new Bitmap(fenetre.Width, fenetre.Height))
                {
                    fenetre.DrawToBitmap(image, new Rectangle(Point.Empty, fenetre.Size));
                    image.Save(Path.Combine(dossier, nom + ".png"));
                }
            }
        }
    }
}
