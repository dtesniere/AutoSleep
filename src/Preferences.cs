using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VeilleAuto
{
    /// <summary>
    /// Préférences conservées d'un démarrage à l'autre. L'état de suspension n'y figure jamais :
    /// la veille automatique est toujours active après un démarrage.
    /// </summary>
    public sealed class Preferences
    {
        public const int DelaiMin = 1;
        public const int DelaiMax = 240;
        public const int DelaiParDefaut = 10;

        private readonly string fichier;

        public int DelaiSecteur = DelaiParDefaut;
        public int DelaiBatterie = DelaiParDefaut;
        public Duree DerniereDuree = Duree.ParDefaut;
        public bool DemarrageAuto = true;
        /// <summary>L'explication sur l'icône cachée derrière « ^ » a déjà été montrée.</summary>
        public bool AstuceIconeVue;

        public Preferences(string fichier)
        {
            this.fichier = fichier;
        }

        public static string FichierParDefaut
        {
            get
            {
                string dossier = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(dossier, "VeilleAuto"), "preferences.ini");
            }
        }

        public int Delai(Source source)
        {
            return source == Source.Secteur ? DelaiSecteur : DelaiBatterie;
        }

        public void DefinirDelai(Source source, int minutes)
        {
            int borne = Math.Max(DelaiMin, Math.Min(DelaiMax, minutes));
            if (source == Source.Secteur)
            {
                DelaiSecteur = borne;
            }
            else
            {
                DelaiBatterie = borne;
            }
        }

        /// <summary>Lit le fichier. Une valeur absente ou invalide garde sa valeur par défaut.</summary>
        public static Preferences Charger(string fichier)
        {
            Preferences preferences = new Preferences(fichier);
            string[] lignes;
            try
            {
                if (!File.Exists(fichier))
                {
                    return preferences;
                }
                lignes = File.ReadAllLines(fichier, Encoding.UTF8);
            }
            catch (IOException)
            {
                return preferences;
            }
            catch (UnauthorizedAccessException)
            {
                return preferences;
            }

            Dictionary<string, string> valeurs =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string ligne in lignes)
            {
                int egal = ligne.IndexOf('=');
                if (egal > 0)
                {
                    valeurs[ligne.Substring(0, egal).Trim()] = ligne.Substring(egal + 1).Trim();
                }
            }

            preferences.DelaiSecteur = LireDelai(valeurs, "delai_secteur");
            preferences.DelaiBatterie = LireDelai(valeurs, "delai_batterie");
            string texte;
            if (valeurs.TryGetValue("derniere_duree", out texte))
            {
                preferences.DerniereDuree = Duree.DepuisCode(texte);
            }
            if (valeurs.TryGetValue("demarrage_auto", out texte))
            {
                preferences.DemarrageAuto = texte != "0";
            }
            if (valeurs.TryGetValue("astuce_icone_vue", out texte))
            {
                preferences.AstuceIconeVue = texte == "1";
            }
            return preferences;
        }

        /// <summary>Écrit le fichier. Renvoie faux si le disque ou les droits l'empêchent.</summary>
        public bool Enregistrer()
        {
            string[] lignes =
            {
                "delai_secteur=" + DelaiSecteur.ToString(CultureInfo.InvariantCulture),
                "delai_batterie=" + DelaiBatterie.ToString(CultureInfo.InvariantCulture),
                "derniere_duree=" + DerniereDuree.Code,
                "demarrage_auto=" + (DemarrageAuto ? "1" : "0"),
                "astuce_icone_vue=" + (AstuceIconeVue ? "1" : "0")
            };
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fichier));
                // Passage par un fichier temporaire : une coupure ne laisse pas un fichier à moitié écrit.
                string temporaire = fichier + ".tmp";
                File.WriteAllLines(temporaire, lignes, Encoding.UTF8);
                if (File.Exists(fichier))
                {
                    File.Replace(temporaire, fichier, null);
                }
                else
                {
                    File.Move(temporaire, fichier);
                }
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static int LireDelai(Dictionary<string, string> valeurs, string cle)
        {
            string texte;
            int minutes;
            if (valeurs.TryGetValue(cle, out texte)
                && int.TryParse(texte, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes)
                && minutes >= DelaiMin
                && minutes <= DelaiMax)
            {
                return minutes;
            }
            return DelaiParDefaut;
        }
    }
}
