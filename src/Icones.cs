using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace VeilleAuto
{
    /// <summary>
    /// Icônes dessinées à la taille voulue : lune sur fond bleu (veille active),
    /// barres de pause sur fond orange (veille suspendue).
    /// </summary>
    public static class Icones
    {
        public static readonly Color Bleu = Color.FromArgb(0, 103, 192);
        public static readonly Color Orange = Color.FromArgb(217, 95, 2);

        public static Icon Creer(bool veilleActive, int taille)
        {
            using (Bitmap image = Dessiner(veilleActive, taille))
            {
                IntPtr poignee = image.GetHicon();
                try
                {
                    using (Icon temporaire = Icon.FromHandle(poignee))
                    {
                        return (Icon)temporaire.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(poignee);
                }
            }
        }

        public static Bitmap Dessiner(bool veilleActive, int taille)
        {
            Bitmap image = new Bitmap(taille, taille, PixelFormat.Format32bppArgb);
            using (Graphics dessin = Graphics.FromImage(image))
            using (Brush fond = new SolidBrush(veilleActive ? Bleu : Orange))
            {
                dessin.SmoothingMode = SmoothingMode.AntiAlias;
                dessin.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float t = taille;
                dessin.FillEllipse(fond, 0, 0, t, t);
                if (veilleActive)
                {
                    dessin.FillEllipse(Brushes.White, t * 0.20f, t * 0.20f, t * 0.60f, t * 0.60f);
                    dessin.FillEllipse(fond, t * 0.38f, t * 0.13f, t * 0.52f, t * 0.52f);
                }
                else
                {
                    dessin.FillRectangle(Brushes.White, t * 0.30f, t * 0.27f, t * 0.14f, t * 0.46f);
                    dessin.FillRectangle(Brushes.White, t * 0.56f, t * 0.27f, t * 0.14f, t * 0.46f);
                }
            }
            return image;
        }

        /// <summary>Écrit l'icône du fichier .exe (outil de développement, voir compiler.cmd).</summary>
        public static void EcrireFichierIco(string fichier)
        {
            int[] tailles = { 16, 20, 24, 32, 40, 48, 64, 256 };
            List<byte[]> images = new List<byte[]>();
            foreach (int taille in tailles)
            {
                using (Bitmap image = Dessiner(true, taille))
                using (MemoryStream flux = new MemoryStream())
                {
                    image.Save(flux, ImageFormat.Png);
                    images.Add(flux.ToArray());
                }
            }

            using (BinaryWriter sortie = new BinaryWriter(File.Create(fichier)))
            {
                sortie.Write((short)0);
                sortie.Write((short)1);
                sortie.Write((short)tailles.Length);
                int position = 6 + 16 * tailles.Length;
                for (int i = 0; i < tailles.Length; i++)
                {
                    byte cote = (byte)(tailles[i] == 256 ? 0 : tailles[i]);
                    sortie.Write(cote);
                    sortie.Write(cote);
                    sortie.Write((short)0);
                    sortie.Write((short)1);
                    sortie.Write((short)32);
                    sortie.Write(images[i].Length);
                    sortie.Write(position);
                    position += images[i].Length;
                }
                foreach (byte[] image in images)
                {
                    sortie.Write(image);
                }
            }
        }

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr poignee);
    }
}
