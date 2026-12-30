using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VeilleAuto
{
    public sealed class Fenetre : Form
    {
        private const int LargeurContenu = 410;
        private const string Enregistre = "✓ Enregistré";
        private static readonly Color Vert = Color.FromArgb(16, 124, 16);
        private static readonly Color Rouge = Color.FromArgb(196, 43, 28);

        private readonly ControleurVeille controleur;
        private readonly Label pastille = new Label();
        private readonly Label titre = new Label();
        private readonly Label alerte = new Label();

        private readonly GroupBox cadreSuspension = new GroupBox();
        private readonly TableLayoutPanel choixSuspension = NouvelleGrille(3);
        private readonly ComboBox listeDurees = new ComboBox();
        private readonly Button boutonSuspendre = new Button();
        private readonly TableLayoutPanel suspensionEnCours = NouvelleGrille(2);
        private readonly Label echeance = new Label();
        private readonly Button boutonReactiver = new Button();
        private readonly Button boutonProlonger = new Button();

        private readonly Dictionary<Source, ChampMinutes> champsDelai = new Dictionary<Source, ChampMinutes>();
        private readonly Dictionary<Source, Label> messagesDelai = new Dictionary<Source, Label>();
        private readonly CheckBox caseDemarrage = new CheckBox();
        private readonly Label messageDemarrage = NouveauMessage();

        private readonly Timer attenteSaisie = new Timer();
        private readonly Timer effacement = new Timer();
        private bool miseAJour;

        public Fenetre(ControleurVeille controleur)
        {
            this.controleur = controleur;
            Construire();
            controleur.EtatChange += Actualiser;
            Actualiser();
        }

        public event Action ArretDemande;

        /// <summary>Affiche la fenêtre au premier plan avec l'état réel de Windows.</summary>
        public void Montrer()
        {
            controleur.ActualiserReglage();
            Show();
            Activate();
            SetForegroundWindow(Handle);
        }

        /// <summary>Applique tout de suite un délai en cours de saisie ; annule une saisie invalide.</summary>
        public void ValiderSaisie()
        {
            foreach (ChampMinutes champ in champsDelai.Values)
            {
                // Lire Value force la validation du texte tapé.
                decimal ignore = champ.Value;
            }
            AppliquerDelais();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            controleur.ActualiserReglage();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // La croix masque la fenêtre. Une fermeture de session Windows n'est jamais bloquée.
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                ValiderSaisie();
                Hide();
                controleur.SignalerFenetreMasquee();
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                attenteSaisie.Dispose();
                effacement.Dispose();
            }
            base.Dispose(disposing);
        }

        private void Construire()
        {
            SuspendLayout();
            Text = "VeilleAuto";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Icon = Icones.Creer(true, 32);

            TableLayoutPanel contenu = NouvelleGrille(1);
            contenu.Dock = DockStyle.None;
            contenu.Padding = new Padding(16, 14, 16, 14);
            contenu.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LargeurContenu));
            contenu.Controls.Add(ConstruireEtat());
            contenu.Controls.Add(ConstruireSuspension());
            contenu.Controls.Add(ConstruireReglages());
            contenu.Controls.Add(ConstruirePied());
            Controls.Add(contenu);

            attenteSaisie.Interval = 700;
            attenteSaisie.Tick += delegate { AppliquerDelais(); };
            effacement.Interval = 3000;
            effacement.Tick += delegate { EffacerConfirmations(); };

            ResumeLayout(false);
            PerformLayout();
        }

        private Control ConstruireEtat()
        {
            TableLayoutPanel bloc = NouvelleGrille(2);
            bloc.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bloc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bloc.Margin = new Padding(0, 0, 0, 12);

            pastille.Text = "●";
            pastille.AutoSize = true;
            pastille.Font = new Font(Font.FontFamily, 11F);
            pastille.Margin = new Padding(0, 0, 4, 0);

            titre.AutoSize = true;
            titre.Font = new Font(Font.FontFamily, 10.5F, FontStyle.Bold);
            titre.MaximumSize = new Size(LargeurContenu - 30, 0);
            titre.Margin = new Padding(0, 1, 0, 0);

            alerte.AutoSize = true;
            alerte.Margin = new Padding(0, 4, 0, 0);

            bloc.Controls.Add(pastille, 0, 0);
            bloc.Controls.Add(titre, 1, 0);
            bloc.Controls.Add(alerte, 1, 1);
            return bloc;
        }

        /// <summary>Un seul cadre pour les deux situations : choisir une durée, ou suivre la suspension.</summary>
        private Control ConstruireSuspension()
        {
            listeDurees.DropDownStyle = ComboBoxStyle.DropDownList;
            listeDurees.Width = 200;
            listeDurees.Anchor = AnchorStyles.Left;
            listeDurees.Margin = new Padding(0, 0, 8, 0);
            listeDurees.AccessibleName = "Durée de suspension";
            listeDurees.Items.AddRange(Duree.Toutes);
            listeDurees.SelectedIndexChanged += delegate
            {
                if (!miseAJour)
                {
                    controleur.ChoisirDuree((Duree)listeDurees.SelectedItem);
                }
            };
            // Sans cela, la molette changerait la durée par accident.
            listeDurees.MouseWheel += delegate(object emetteur, MouseEventArgs e)
            {
                ((HandledMouseEventArgs)e).Handled = !listeDurees.DroppedDown;
            };
            PreparerBouton(boutonSuspendre, "Suspendre", 100);
            boutonSuspendre.Click += delegate
            {
                controleur.Suspendre((Duree)listeDurees.SelectedItem);
                boutonReactiver.Focus();
            };
            choixSuspension.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            choixSuspension.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            choixSuspension.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            choixSuspension.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            choixSuspension.Controls.Add(Etiquette("Pendant"), 0, 0);
            choixSuspension.Controls.Add(listeDurees, 1, 0);
            choixSuspension.Controls.Add(boutonSuspendre, 2, 0);

            echeance.AutoSize = true;
            echeance.Margin = new Padding(0, 2, 0, 8);
            PreparerBouton(boutonReactiver, "Réactiver la veille", 150);
            boutonReactiver.Margin = new Padding(0, 0, 8, 0);
            boutonReactiver.Click += delegate
            {
                controleur.Reactiver();
                boutonSuspendre.Focus();
            };
            // « +1 h » n'est pas à l'emplacement de « Suspendre » : un double-clic n'ajoute pas une heure.
            PreparerBouton(boutonProlonger, "+1 h", 70);
            boutonProlonger.Click += delegate { controleur.Prolonger(); };
            suspensionEnCours.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            suspensionEnCours.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            suspensionEnCours.Controls.Add(echeance, 0, 0);
            suspensionEnCours.SetColumnSpan(echeance, 2);
            suspensionEnCours.Controls.Add(boutonReactiver, 0, 1);
            suspensionEnCours.Controls.Add(boutonProlonger, 1, 1);

            // Les deux contenus occupent la même place, un seul est visible : la fenêtre garde sa taille.
            cadreSuspension.Dock = DockStyle.Fill;
            cadreSuspension.Height = 94;
            cadreSuspension.Padding = new Padding(12, 6, 12, 8);
            cadreSuspension.Margin = new Padding(0, 0, 0, 12);
            cadreSuspension.Controls.Add(choixSuspension);
            cadreSuspension.Controls.Add(suspensionEnCours);
            return cadreSuspension;
        }

        private Control ConstruireReglages()
        {
            TableLayoutPanel bloc = NouvelleGrille(4);
            bloc.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bloc.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bloc.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bloc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            if (controleur.AvecBatterie)
            {
                AjouterDelai(bloc, 0, Source.Secteur, "Veille sur secteur après");
                AjouterDelai(bloc, 1, Source.Batterie, "Veille sur batterie après");
            }
            else
            {
                AjouterDelai(bloc, 0, Source.Secteur, "Mise en veille après");
            }

            caseDemarrage.Text = "Lancer au démarrage de Windows";
            caseDemarrage.AutoSize = true;
            caseDemarrage.Anchor = AnchorStyles.Left;
            caseDemarrage.Margin = new Padding(3, 6, 0, 2);
            caseDemarrage.CheckedChanged += delegate
            {
                if (!miseAJour)
                {
                    bool reussi = controleur.ChangerDemarrageAuto(caseDemarrage.Checked);
                    Actualiser();
                    AfficherResultat(messageDemarrage, reussi);
                }
            };
            bloc.Controls.Add(caseDemarrage, 0, 2);
            bloc.SetColumnSpan(caseDemarrage, 3);
            bloc.Controls.Add(messageDemarrage, 3, 2);

            GroupBox cadre = new GroupBox();
            cadre.Text = "Réglages";
            cadre.Dock = DockStyle.Fill;
            cadre.AutoSize = true;
            cadre.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            cadre.Padding = new Padding(12, 6, 12, 8);
            cadre.Margin = Padding.Empty;
            cadre.Controls.Add(bloc);
            return cadre;
        }

        private void AjouterDelai(TableLayoutPanel bloc, int ligne, Source source, string libelle)
        {
            ChampMinutes champ = new ChampMinutes(controleur.Preferences.Delai(source));
            champ.Width = 64;
            champ.TextAlign = HorizontalAlignment.Right;
            champ.Anchor = AnchorStyles.Left;
            champ.Margin = new Padding(0, 3, 4, 3);
            champ.AccessibleName = libelle;
            Label message = NouveauMessage();
            champsDelai[source] = champ;
            messagesDelai[source] = message;
            champ.ValueChanged += delegate { AttendreFinSaisie(message); };
            champ.TextChanged += delegate { AttendreFinSaisie(message); };

            bloc.Controls.Add(Etiquette(libelle), 0, ligne);
            bloc.Controls.Add(champ, 1, ligne);
            bloc.Controls.Add(Etiquette("minutes"), 2, ligne);
            bloc.Controls.Add(message, 3, ligne);
        }

        private Control ConstruirePied()
        {
            TableLayoutPanel bloc = NouvelleGrille(2);
            bloc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bloc.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bloc.Margin = new Padding(0, 14, 0, 0);

            Label explication = Etiquette("Fermer cette fenêtre laisse VeilleAuto\nactif près de l'horloge.");
            Button arreter = new Button();
            PreparerBouton(arreter, "Arrêter VeilleAuto", 140);
            arreter.Click += delegate
            {
                if (ArretDemande != null)
                {
                    ArretDemande();
                }
            };
            bloc.Controls.Add(explication, 0, 0);
            bloc.Controls.Add(arreter, 1, 0);
            return bloc;
        }

        private void Actualiser()
        {
            EtatAffiche etat = controleur.LireEtat();
            Suspension suspension = controleur.Suspension;
            miseAJour = true;
            try
            {
                Definir(titre, etat.Titre);
                pastille.ForeColor = etat.VeilleActive ? Icones.Bleu : Icones.Orange;
                Definir(alerte, suspension.EstActive ? "" : etat.Detail);
                alerte.Visible = alerte.Text.Length > 0;

                Definir(cadreSuspension, suspension.EstActive ? "Suspension en cours" : "Suspendre la veille");
                Definir(echeance, suspension.EstActive ? etat.Detail : "");
                choixSuspension.Visible = !suspension.EstActive;
                suspensionEnCours.Visible = suspension.EstActive;
                boutonProlonger.Visible = suspension.EstMinutee;
                if (!listeDurees.DroppedDown)
                {
                    listeDurees.SelectedItem = controleur.Preferences.DerniereDuree;
                }
                caseDemarrage.Checked = controleur.DemarrageAutoActif;
            }
            finally
            {
                miseAJour = false;
            }
        }

        /// <summary>Attendre une courte pause évite d'appliquer chaque chiffre tapé.</summary>
        private void AttendreFinSaisie(Label message)
        {
            Definir(message, "");
            attenteSaisie.Stop();
            attenteSaisie.Start();
        }

        private void AppliquerDelais()
        {
            attenteSaisie.Stop();
            foreach (KeyValuePair<Source, ChampMinutes> champ in champsDelai)
            {
                Label message = messagesDelai[champ.Key];
                int minutes;
                if (!champ.Value.LireSaisie(out minutes))
                {
                    // La saisie n'est peut-être pas finie : on explique, sans toucher au texte.
                    AfficherMessage(message,
                        "Entre " + Preferences.DelaiMin + " et " + Preferences.DelaiMax, Rouge);
                }
                else if (minutes != controleur.Preferences.Delai(champ.Key))
                {
                    champ.Value.ValeurEnregistree = minutes;
                    AfficherResultat(message, controleur.ChangerDelai(champ.Key, minutes));
                }
            }
        }

        /// <summary>Confirme un réglage appliqué. En cas d'échec, un message a déjà été affiché.</summary>
        private void AfficherResultat(Label message, bool reussi)
        {
            AfficherMessage(message, reussi ? Enregistre : "", Vert);
            effacement.Stop();
            effacement.Start();
        }

        private static void AfficherMessage(Label message, string texte, Color couleur)
        {
            message.ForeColor = couleur;
            Definir(message, texte);
        }

        private void EffacerConfirmations()
        {
            effacement.Stop();
            List<Label> messages = new List<Label>(messagesDelai.Values);
            messages.Add(messageDemarrage);
            foreach (Label message in messages)
            {
                if (message.Text == Enregistre)
                {
                    message.Text = "";
                }
            }
        }

        private static void Definir(Control controle, string texte)
        {
            if (controle.Text != texte)
            {
                controle.Text = texte;
            }
        }

        private static TableLayoutPanel NouvelleGrille(int colonnes)
        {
            TableLayoutPanel grille = new TableLayoutPanel();
            grille.ColumnCount = colonnes;
            grille.AutoSize = true;
            grille.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grille.Dock = DockStyle.Fill;
            grille.Margin = Padding.Empty;
            return grille;
        }

        private static Label Etiquette(string texte)
        {
            Label etiquette = new Label();
            etiquette.Text = texte;
            etiquette.AutoSize = true;
            etiquette.Anchor = AnchorStyles.Left;
            etiquette.Margin = new Padding(0, 0, 8, 0);
            return etiquette;
        }

        private static Label NouveauMessage()
        {
            Label message = Etiquette("");
            message.Margin = Padding.Empty;
            return message;
        }

        private static void PreparerBouton(Button bouton, string texte, int largeur)
        {
            bouton.Text = texte;
            bouton.Size = new Size(largeur, 30);
            bouton.Anchor = AnchorStyles.Left;
            bouton.Margin = Padding.Empty;
            bouton.UseVisualStyleBackColor = true;
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr fenetre);
    }
}
