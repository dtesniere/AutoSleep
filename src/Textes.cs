using System;
using System.Globalization;

namespace VeilleAuto
{
    /// <summary>Mise en forme des durées et des heures affichées.</summary>
    public static class Textes
    {
        /// <summary>Limite imposée par Windows à NotifyIcon.Text.</summary>
        public const int LongueurMaxInfobulle = 63;

        private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

        /// <summary>Temps restant arrondi à la minute supérieure : « 3 h 12 » ou « 45 min ».</summary>
        public static string TempsRestant(TimeSpan restant)
        {
            int minutes = Math.Max(1, (int)Math.Ceiling(restant.TotalMinutes));
            if (minutes < 60)
            {
                return minutes + " min";
            }
            return (minutes / 60) + " h " + (minutes % 60).ToString("00");
        }

        /// <summary>« à 18 h 00 », « demain à 2 h 00 » ou « le 1er janvier à 18 h 00 ».</summary>
        public static string Echeance(DateTime finLocale, DateTime maintenantLocal)
        {
            string heure = "à " + finLocale.Hour + " h " + finLocale.Minute.ToString("00");
            int jours = (finLocale.Date - maintenantLocal.Date).Days;
            if (jours == 0)
            {
                return heure;
            }
            if (jours == 1)
            {
                return "demain " + heure;
            }
            string jour = finLocale.Day == 1 ? "1er" : finLocale.Day.ToString();
            return "le " + jour + " " + finLocale.ToString("MMMM", Francais) + " " + heure;
        }

        /// <summary>Délai de veille Windows, en secondes ; 0 signifie jamais.</summary>
        public static string Delai(long secondes)
        {
            if (secondes == 0)
            {
                return "jamais";
            }
            if (secondes % 60 == 0)
            {
                return (secondes / 60) + " min";
            }
            return secondes + " s";
        }

        public static string Infobulle(string texte)
        {
            if (texte.Length <= LongueurMaxInfobulle)
            {
                return texte;
            }
            return texte.Substring(0, LongueurMaxInfobulle - 1) + "…";
        }
    }
}
