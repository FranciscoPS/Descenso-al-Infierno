// Catálogo de todas las texturas pintadas por código: nombre de archivo, carpeta y la función que la pinta.
using System;
using System.Collections.Generic;
using System.IO;

namespace DescensoCartas3D.Arte
{
    public static class Catalogo
    {
        public sealed class Entrada
        {
            public string Nombre;
            public string Carpeta;
            public Func<Lienzo> Pintar;
            public Entrada(string carpeta, string nombre, Func<Lienzo> pintar) { Carpeta = carpeta; Nombre = nombre; Pintar = pintar; }
        }

        public static IEnumerable<Entrada> Entradas()
        {
            yield return new Entrada("Entorno", "T_Losa", () => Losa.Color(2048));
            yield return new Entrada("Entorno", "T_Losa_Emision", () => Losa.Emision(1024));
            yield return new Entrada("Entorno", "T_Casilla", () => Mobiliario.Casilla(512));
            yield return new Entrada("Entorno", "T_Altar", () => Mobiliario.Altar(512, 704));
            yield return new Entrada("Vfx", "T_Vfx_Atlas", () => Vfx.Atlas(2048));
            yield return new Entrada("Entorno", "T_Sillares", () => Piedra.Sillares(512));
            yield return new Entrada("Entorno", "T_Roca", () => Piedra.Roca(512));
            yield return new Entrada("Entorno", "T_Cadena", () => Piedra.Cadena(256, 64));
            yield return new Entrada("Entorno", "T_Ruido", () => Piedra.RuidoBase(256));
            yield return new Entrada("Vfx", "T_Guion", () => Piedra.Guion(128, 32));
        }

        /// <summary>
        /// Pinta y guarda las texturas en <paramref name="outDir"/>/Carpeta/Nombre.png. Si <paramref name="only"/> no es
        /// nulo solo se pintan las que contienen ese texto. Devuelve cuántas se escribieron.
        /// </summary>
        public static int Generar(string outDir, string only, Action<string> log, bool overwrite = true)
        {
            int count = 0;
            foreach (Entrada entrada in Entradas())
            {
                if (!string.IsNullOrEmpty(only) && entrada.Nombre.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string path = Path.Combine(outDir, entrada.Carpeta, entrada.Nombre + ".png");
                if (!overwrite && File.Exists(path)) continue;
                entrada.Pintar().Save(path);
                count++;
                log?.Invoke(entrada.Carpeta + "/" + entrada.Nombre);
            }
            return count;
        }
    }
}
