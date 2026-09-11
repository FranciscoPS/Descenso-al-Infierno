// Copy into Assets/Editor of an isolated project, then execute PackageValidation.Run in batch mode.
using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using DescensoCartas3D.EditorTools;
using UnityEditor;
using UnityEngine;

public static class PackageValidation
{
    public static void Run()
    {
        try
        {
            string folder = Path.GetFullPath("Logs/MacPackageValidation-" + Guid.NewGuid().ToString("N"));
            string app = Path.Combine(folder, "Prueba con ñ.app");
            Directory.CreateDirectory(Path.Combine(app, "Contents", "MacOS"));
            Directory.CreateDirectory(Path.Combine(app, "Contents", "Resources", "Vacía"));
            string plist = "<?xml version=\"1.0\"?><plist><dict><key>CFBundleExecutable</key><string>Prueba</string></dict></plist>";
            File.WriteAllText(Path.Combine(app, "Contents", "Info.plist"), plist);
            File.WriteAllBytes(Path.Combine(app, "Contents", "MacOS", "Prueba"), new byte[] { 0xCF, 0xFA, 0xED, 0xFE, 1, 2, 3, 4 });
            File.WriteAllText(Path.Combine(app, "Contents", "Resources", "datos.txt"), "Datos intactos: ñ");
            string zip = MacBuildPackaging.Package(app);
            using (var archive = ZipFile.OpenRead(zip))
            {
                Require(archive.GetEntry("Prueba con ñ.app/Contents/Resources/Vacía/") != null, "Empty Unicode directory lost");
                Require(Mode(archive.GetEntry("Prueba con ñ.app/Contents/MacOS/Prueba")) == 0x81ED, "Executable must be 0100755");
                Require(Mode(archive.GetEntry("Prueba con ñ.app/Contents/Info.plist")) == 0x81A4, "Data must be 0100644");
                using (var text = new StreamReader(archive.GetEntry("Prueba con ñ.app/Contents/Resources/datos.txt").Open()))
                    Require(text.ReadToEnd() == "Datos intactos: ñ", "Content changed");
            }

            // More than 65535 entries exercises the ZIP64 directory path using .NET's writer/reader.
            string zip64Path = Path.Combine(folder, "many-entries.zip");
            using (var stream = new FileStream(zip64Path, FileMode.CreateNew, FileAccess.ReadWrite))
            {
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
                    for (int i = 0; i < 65536; i++) archive.CreateEntry(i + "/").ExternalAttributes = (0x41ED << 16) | 0x10;
                typeof(MacBuildPackaging).GetMethod("MarkUnixCreator", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { stream });
            }
            using (var archive = ZipFile.OpenRead(zip64Path))
                Require(archive.Entries.Count == 65536, "ZIP64 cannot be read after patching");
            VerifyCreatorBytes(zip64Path, 65536);
            VerifyCreatorBytes(zip, 8);
            if (Directory.Exists("Build/Mac/Descenso al Infierno.app"))
                MacBuildPackaging.Package("Build/Mac/Descenso al Infierno.app");
            Debug.Log("[PackageValidation] PASS: Unicode, empty directories, execute/data permissions, content preservation, Unix creator ID and ZIP64");
            EditorApplication.Exit(0);
        }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    private static uint Mode(ZipArchiveEntry entry) => unchecked((uint)entry.ExternalAttributes) >> 16;

    private static void VerifyCreatorBytes(string path, int expected)
    {
        // Independent check: these small archives have a 32-bit offset even when the entry count is ZIP64.
        using (var stream = File.OpenRead(path))
        using (var reader = new BinaryReader(stream, Encoding.UTF8))
        {
            stream.Position = stream.Length - 6;
            uint start = reader.ReadUInt32();
            Require(start != uint.MaxValue, "Fixture unexpectedly exceeds 4 GiB");
            stream.Position = start;
            for (int i = 0; i < expected; i++)
            {
                long position = stream.Position;
                Require(reader.ReadUInt32() == 0x02014B50, "Invalid central entry");
                reader.ReadByte();
                Require(reader.ReadByte() == 3, "ZIP creator must be Unix, including in ZIP64");
                stream.Position = position + 28;
                int length = reader.ReadUInt16() + reader.ReadUInt16() + reader.ReadUInt16();
                stream.Position = position + 46 + length;
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
