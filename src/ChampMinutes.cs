using System.Globalization;
using System.Windows.Forms;

namespace VeilleAuto
{
    /// <summary>
    /// Champ numérique qui revient à la dernière valeur enregistrée quand la saisie est invalide.
    /// Le champ standard ramènerait « 0 » à 1 : le PC s'endormirait après une minute, par surprise.
    /// </summary>
    public sealed class ChampMinutes : NumericUpDown
    {
        public ChampMinutes(int valeur)
        {
            Minimum = Preferences.DelaiMin;
            Maximum = Preferences.DelaiMax;
            Value = valeur;
            ValeurEnregistree = valeur;
        }

        public int ValeurEnregistree { get; set; }

        /// <summary>Lit le texte affiché, sans le modifier ni déplacer le curseur.</summary>
        public bool LireSaisie(out int minutes)
        {
            return int.TryParse(Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out minutes)
                && minutes >= Preferences.DelaiMin
                && minutes <= Preferences.DelaiMax;
        }

        protected override void ValidateEditText()
        {
            int minutes;
            if (LireSaisie(out minutes))
            {
                base.ValidateEditText();
                return;
            }
            UserEdit = false;
            Value = ValeurEnregistree;
            // Le champ standard laisse un texte vide tel quel : on réécrit toujours la valeur.
            ChangingText = true;
            Text = ValeurEnregistree.ToString(CultureInfo.CurrentCulture);
        }
    }
}
