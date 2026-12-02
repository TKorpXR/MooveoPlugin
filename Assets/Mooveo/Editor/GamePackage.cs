using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Mooveo.Editor
{
    /// <summary>
    /// Paquet d'un jeu tel que le launcher Mooveo l'installe dans <c>Games/&lt;id&gt;/</c>.
    ///
    /// Le jeu est rangé dans un sous-dossier <c>build/</c>. ⚠ Indispensable : le SDK range
    /// <c>GlobalSettings.json</c>, <c>Import/</c> et <c>Export/</c> UN NIVEAU AU-DESSUS du dossier de
    /// l'exécutable (<c>GlobalSettings.AppRoot</c>). Avec l'exécutable à la racine du paquet, ce niveau
    /// est <c>Games/</c>, commun à tous les jeux : chacun y écrase les réglages des autres.
    ///
    /// Sans dépendance à Unity, pour pouvoir être testé seul.
    /// </summary>
    public sealed class GamePackage
    {
        public const string BuildFolder = "build";

        /// <summary>Un fichier du paquet : chemin relatif avec des « / », empreinte et taille.</summary>
        public struct Entry
        {
            public string Path;
            public string Sha256;
            public long Size;
        }

        /// <summary>Exécutable, relatif à la racine du paquet (« build/jeu.exe »).</summary>
        public string LaunchExe { get; private set; }

        /// <summary>SHA-256 du ZIP, en hexadécimal SANS préfixe : le launcher 1.1.7 le compare tel quel.</summary>
        public string Checksum { get; private set; }

        public List<Entry> Files { get; } = new List<Entry>();

        /// <summary>
        /// Crée <paramref name="zipPath"/> à partir du dossier de build. Un dossier qui contient déjà
        /// <c>build/</c> et dont l'exécutable s'y trouve (package GraffWall) est repris tel quel.
        /// </summary>
        /// <param name="onProgress">Avancement de 0 à 1 et nom du fichier traité.</param>
        public static GamePackage Create(string buildDir, string launchExe, string zipPath,
            Action<float, string> onProgress = null)
        {
            string root = Path.GetFullPath(buildDir).TrimEnd('\\', '/');
            string exe = launchExe.Replace('\\', '/').TrimStart('/');
            if (!File.Exists(Path.Combine(root, exe)))
                throw new FileNotFoundException($"Exécutable « {exe} » introuvable dans {root}");

            bool alreadyNested = exe.StartsWith(BuildFolder + "/", StringComparison.OrdinalIgnoreCase);
            string prefix = alreadyNested ? "" : BuildFolder + "/";

            var package = new GamePackage { LaunchExe = prefix + exe };
            string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);

            if (File.Exists(zipPath)) File.Delete(zipPath);
            using (var stream = new FileStream(zipPath, FileMode.CreateNew))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string path = prefix + files[i].Substring(root.Length + 1).Replace('\\', '/');
                    ZipArchiveEntry entry = zip.CreateEntry(path, CompressionLevel.Optimal);
                    entry.LastWriteTime = File.GetLastWriteTime(files[i]);
                    using (Stream target = entry.Open())
                    using (FileStream source = File.OpenRead(files[i]))
                        source.CopyTo(target);

                    package.Files.Add(new Entry
                    {
                        Path = path,
                        Sha256 = Sha256OfFile(files[i]),
                        Size = new FileInfo(files[i]).Length
                    });
                    onProgress?.Invoke((i + 1f) / files.Length, path);
                }
            }

            package.Checksum = Sha256OfFile(zipPath);
            return package;
        }

        public static string Sha256OfFile(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
