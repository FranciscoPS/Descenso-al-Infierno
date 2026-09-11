using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using CompressionLevel = System.IO.Compression.CompressionLevel;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Windows does not supply Unix execute bits. Store them, and the Unix creator ID,
    /// in the ZIP so macOS can restore executable files without a recipient-side chmod.
    /// Only ZIP metadata changes; the signed app contents are copied byte for byte.
    /// </summary>
    public sealed class MacBuildPackaging : IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor
                || report.summary.platform != BuildTarget.StandaloneOSX) return;
            string app = report.summary.outputPath;
            if (!app.EndsWith(".app", StringComparison.OrdinalIgnoreCase)) return; // Xcode project export.
            Package(app);
        }

        [MenuItem("Tools/Descenso al Infierno/Build/Empaquetar app macOS para enviar")]
        public static void PackageExistingApp()
        {
            string app = EditorUtility.OpenFolderPanel("Selecciona la carpeta .app del build", "Builds", "");
            if (string.IsNullOrEmpty(app)) return;
            try { EditorUtility.RevealInFinder(Package(app)); }
            catch (Exception exception) { Debug.LogException(exception); }
        }

        public static string Package(string appPath)
        {
            string app = Path.GetFullPath(appPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!Directory.Exists(app) || !app.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Selecciona la carpeta .app completa del build de macOS.");

            string plist = Path.Combine(app, "Contents", "Info.plist");
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(plist, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null }))
                document.Load(reader);
            string executable = document.SelectSingleNode("/plist/dict/key[.='CFBundleExecutable']/following-sibling::*[1][self::string]")?.InnerText;
            if (string.IsNullOrEmpty(executable) || executable == "." || executable == ".."
                || executable.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
                throw new BuildFailedException("Info.plist no identifica un ejecutable válido.");
            string mainBinary = Path.Combine(app, "Contents", "MacOS", executable);
            if (!File.Exists(mainBinary) || !IsExecutable(mainBinary))
                throw new BuildFailedException("La app no contiene su ejecutable macOS: " + mainBinary);

            string zipPath = Path.Combine(Path.GetDirectoryName(app), Path.GetFileNameWithoutExtension(app)
                + "-macOS-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".zip");
            string partial = Path.Combine(Path.GetDirectoryName(app), ".mac-" + Guid.NewGuid().ToString("N") + ".partial");
            try
            {
                using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true, Encoding.UTF8))
                        AddDirectory(archive, app, Path.GetFileName(app) + "/");
                    MarkUnixCreator(output);
                }
                File.Move(partial, zipPath);
            }
            finally
            {
                if (File.Exists(partial)) File.Delete(partial);
            }
            Debug.Log("[MacBuildPackaging] ZIP con permisos Unix listo: " + zipPath
                + ". Envía este archivo directamente. El empaquetado no añade una firma Developer ID ni notarización.");
            return zipPath;
        }

        private static void AddDirectory(ZipArchive archive, string path, string name)
        {
            RejectLink(path);
            var directory = archive.CreateEntry(name);
            directory.ExternalAttributes = (0x41ED << 16) | 0x10; // directory 0755 + DOS directory flag.
            foreach (string child in Directory.GetDirectories(path))
                AddDirectory(archive, child, name + Path.GetFileName(child) + "/");
            foreach (string file in Directory.GetFiles(path))
            {
                RejectLink(file);
                var entry = archive.CreateEntry(name + Path.GetFileName(file), CompressionLevel.Optimal);
                entry.ExternalAttributes = unchecked((int)((IsExecutable(file) ? 0x81EDu : 0x81A4u) << 16)); // regular 0755/0644.
                using (var input = File.OpenRead(file))
                using (var destination = entry.Open()) input.CopyTo(destination);
            }
        }

        private static void RejectLink(string path)
        {
            // Never silently dereference framework symlinks or pull files from outside the bundle.
            // This packager targets Unity apps built on Windows, which contain ordinary files.
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new BuildFailedException("La app contiene un enlace. Empaquétala conservando enlaces desde macOS: " + path);
        }

        private static bool IsExecutable(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length < 4) return false;
                using (var reader = new BinaryReader(stream))
                {
                    uint magic = reader.ReadUInt32();
                    return magic == 0xFEEDFACE || magic == 0xCEFAEDFE || magic == 0xFEEDFACF || magic == 0xCFFAEDFE
                        || magic == 0xCAFEBABE || magic == 0xBEBAFECA || magic == 0xCAFEBABF || magic == 0xBFBAFECA
                        || (magic & 0xFFFF) == 0x2123; // Mach-O, universal Mach-O, or script with a shebang.
                }
            }
        }

        private static void MarkUnixCreator(FileStream stream)
        {
            // ZipArchive on Windows writes a DOS creator ID even with Unix ExternalAttributes.
            // PKWARE APPNOTE 4.3.12/4.4.2: creator OS is byte 5 of each central-directory entry.
            // Read the directory location from the EOCD (our new archives have no ZIP comment).
            using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
            {
                long end = stream.Length - 22;
                stream.Position = end;
                if (reader.ReadUInt32() != 0x06054B50) throw new InvalidDataException("No se encontró el directorio ZIP.");
                stream.Position = end + 10;
                ulong count = reader.ReadUInt16();
                uint size = reader.ReadUInt32();
                ulong offset = reader.ReadUInt32();
                if (count == ushort.MaxValue || size == uint.MaxValue || offset == uint.MaxValue)
                {
                    stream.Position = end - 20;
                    if (reader.ReadUInt32() != 0x07064B50) throw new InvalidDataException("Falta el directorio ZIP64.");
                    reader.ReadUInt32();
                    long zip64 = checked((long)reader.ReadUInt64());
                    stream.Position = zip64;
                    if (reader.ReadUInt32() != 0x06064B50) throw new InvalidDataException("Directorio ZIP64 inválido.");
                    stream.Position = zip64 + 32;
                    count = reader.ReadUInt64();
                    reader.ReadUInt64();
                    offset = reader.ReadUInt64();
                }
                stream.Position = checked((long)offset);
                for (ulong i = 0; i < count; i++)
                {
                    long header = stream.Position;
                    if (reader.ReadUInt32() != 0x02014B50) throw new InvalidDataException("Entrada ZIP inválida.");
                    stream.Position = header + 28;
                    int variableLength = reader.ReadUInt16() + reader.ReadUInt16() + reader.ReadUInt16();
                    stream.Position = header + 5;
                    stream.WriteByte(3); // Unix: high 16 attribute bits carry type and permissions.
                    stream.Position = header + 46 + variableLength;
                }
            }
        }
    }
}
