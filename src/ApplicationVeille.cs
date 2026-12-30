using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VeilleAuto
{
    /// <summary>Relie le comportement, la fenêtre, l'icône près de l'horloge et les événements Windows.</summary>
    public sealed class ApplicationVeille : ApplicationContext
    {
        private readonly ControleurVeille controleur;
        private readonly Fenetre fenetre;
        private readonly NotifyIcon icone = new NotifyIcon();
        private readonly Timer minuteur = new Timer();
        private readonly Icon iconeActive = Icones.Creer(true, SystemInformation.SmallIconSize.Width);
        private readonly Icon iconeSuspendue = Icones.Creer(false, SystemInformation.SmallIconSize.Width);
        private readonly ToolStripMenuItem menuSuspendre = new ToolStripMenuItem();
        private readonly ToolStripMenuItem menuProlonger = new ToolStripMenuItem("+1 h");
        private readonly ToolStripMenuItem menuReactiver = new ToolStripMenuItem("Réactiver la veille");
        private TypeNotification derniereNotification;
        private bool confirmationOuverte;
        private bool termine;

        /// <summary>Demande l'accord de l'utilisateur avant un arrêt qui met fin à une suspension.</summary>
        public Func<bool> ConfirmerArret = delegate
        {
            return MessageBox.Show(
                "La suspension en cours prendra fin : le PC pourra de nouveau se mettre en veille.\n\n"
                    + "Arrêter VeilleAuto ?",
                "VeilleAuto", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        };

        public ApplicationVeille(ControleurVeille controleur, bool afficherFenetre)
        {
            this.controleur = controleur;
            fenetre = new Fenetre(controleur);
            fenetre.ArretDemande += Arreter;
            // La croix masque la fenêtre sans la fermer. Une vraie fermeture (fin de tâche, fin de
            // session) la détruit : le logiciel doit alors s'arrêter avec elle.
            fenetre.FormClosed += delegate { ExitThread(); };
            // Crée la fenêtre Windows sans l'afficher : elle sert à revenir sur le thread d'interface.
            IntPtr poignee = fenetre.Handle;

            icone.ContextMenuStrip = ConstruireMenu();
            icone.MouseClick += delegate(object emetteur, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    fenetre.Montrer();
                }
            };
            icone.BalloonTipClicked += delegate { TraiterClicNotification(); };

            // Le minuteur ne sert qu'à comparer l'heure de fin à l'heure courante ; il est arrêté
            // hors suspension minutée, pour ne rien consommer.
            minuteur.Interval = 5000;
            minuteur.Tick += delegate { controleur.Evaluer(); };

            controleur.EtatChange += Actualiser;
            controleur.Notification += AfficherNotification;
            controleur.Erreur += AfficherErreur;
            SystemEvents.PowerModeChanged += AuChangementAlimentation;

            Actualiser();
            icone.Visible = true;
            controleur.Demarrer();
            if (afficherFenetre)
            {
                fenetre.Montrer();
            }
        }

        /// <summary>Ouvre la fenêtre depuis n'importe quel thread (second lancement du logiciel).</summary>
        public void DemanderOuverture()
        {
            SurThreadInterface(fenetre.Montrer);
        }

        private ContextMenuStrip ConstruireMenu()
        {
            ToolStripMenuItem ouvrir = new ToolStripMenuItem("Ouvrir VeilleAuto");
            ouvrir.Font = new Font(ouvrir.Font, FontStyle.Bold);
            ouvrir.Click += delegate { fenetre.Montrer(); };

            foreach (Duree duree in Duree.Toutes)
            {
                Duree choix = duree;
                ToolStripMenuItem element = new ToolStripMenuItem(choix.Libelle);
                element.Tag = choix;
                element.Click += delegate { controleur.Suspendre(choix); };
                menuSuspendre.DropDownItems.Add(element);
            }
            menuProlonger.Click += delegate { controleur.Prolonger(); };
            menuReactiver.Click += delegate { controleur.Reactiver(); };

            ToolStripMenuItem arreter = new ToolStripMenuItem("Arrêter VeilleAuto");
            arreter.Click += delegate { Arreter(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(ouvrir);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(menuSuspendre);
            menu.Items.Add(menuProlonger);
            menu.Items.Add(menuReactiver);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(arreter);
            return menu;
        }

        private void Actualiser()
        {
            EtatAffiche etat = controleur.LireEtat();
            Suspension suspension = controleur.Suspension;

            icone.Icon = etat.VeilleActive ? iconeActive : iconeSuspendue;
            icone.Text = etat.Infobulle;
            minuteur.Enabled = suspension.EstMinutee;

            menuSuspendre.Text = suspension.EstActive ? "Changer la durée de suspension" : "Suspendre la veille";
            foreach (ToolStripMenuItem element in menuSuspendre.DropDownItems)
            {
                element.Checked = element.Tag == controleur.Preferences.DerniereDuree;
            }
            menuProlonger.Enabled = suspension.EstMinutee;
            menuReactiver.Enabled = suspension.EstActive;
        }

        private void AfficherNotification(TypeNotification type, string titre, string texte)
        {
            derniereNotification = type;
            ToolTipIcon symbole = type == TypeNotification.Erreur ? ToolTipIcon.Warning : ToolTipIcon.Info;
            icone.ShowBalloonTip(10000, titre, texte, symbole);
        }

        private void TraiterClicNotification()
        {
            // Une ancienne notification peut rester dans le centre de notifications : on ne prolonge
            // que si l'avertissement est toujours d'actualité.
            if (derniereNotification == TypeNotification.Avertissement
                && controleur.Suspension.AvertissementEnCours)
            {
                controleur.Prolonger();
            }
            else
            {
                fenetre.Montrer();
            }
        }

        private void AfficherErreur(string message)
        {
            MessageBox.Show(message, "VeilleAuto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void AuChangementAlimentation(object emetteur, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                SurThreadInterface(controleur.Evaluer);
            }
        }

        private void SurThreadInterface(Action action)
        {
            try
            {
                fenetre.BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // Le logiciel est en train de se fermer.
            }
        }

        private void Arreter()
        {
            // La question peut déjà être posée : l'icône reste utilisable pendant ce temps.
            if (confirmationOuverte)
            {
                return;
            }
            confirmationOuverte = true;
            try
            {
                if (controleur.Suspension.EstActive && !ConfirmerArret())
                {
                    return;
                }
            }
            finally
            {
                confirmationOuverte = false;
            }
            fenetre.ValiderSaisie();
            ExitThread();
        }

        protected override void ExitThreadCore()
        {
            Terminer();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Terminer();
            }
            base.Dispose(disposing);
        }

        private void Terminer()
        {
            if (termine)
            {
                return;
            }
            termine = true;
            SystemEvents.PowerModeChanged -= AuChangementAlimentation;
            minuteur.Dispose();
            if (controleur.Suspension.EstActive)
            {
                controleur.Reactiver();
            }
            icone.Visible = false;
            icone.Dispose();
            fenetre.Dispose();
            iconeActive.Dispose();
            iconeSuspendue.Dispose();
        }
    }
}
