using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CherryPie.Models;

namespace CherryPie.Helpers
{
    internal static class ImportExportHelper
    {
        public static string CompressAndBase64Encode(string jsonString)
        {
            using MemoryStream output = new();

            using (DeflateStream gzip = new(output, CompressionLevel.Optimal))
            {
                using StreamWriter writer = new(gzip, Encoding.UTF8);
                writer.Write(jsonString);
            }

            return Convert.ToBase64String(output.ToArray());
        }

        public static string Base64DecodeAndDecompress(string base64String)
        {
            var base64EncodedBytes = Convert.FromBase64String(base64String);

            using MemoryStream inputStream = new(base64EncodedBytes);
            using DeflateStream gzip = new(inputStream, CompressionMode.Decompress);
            using StreamReader reader = new(gzip, Encoding.UTF8);
            var decodedString = reader.ReadToEnd();

            return decodedString;
        }

        public static string GenerateExportString(Ring ring)
        {
            return GenerateExportString(new Ring[] { ring });
        }
        public static string GenerateExportString(ICollection<Ring> rings)
        {
            JsonSerializerSettings settings = new JsonSerializerSettings
            {
                TypeNameAssemblyFormatHandling = TypeNameAssemblyFormatHandling.Simple,
                TypeNameHandling = TypeNameHandling.Objects
            };

            string result = "";

            foreach (Ring ring in rings)
            {
                string jsonString = JsonConvert.SerializeObject(ring, Formatting.Indented, settings);
                result += "|" + CompressAndBase64Encode(jsonString);
            }

            return result;
        }

        public static Ring? CloneRing(Ring source)
        {
            string exported = GenerateExportString(source);
            List<Ring> imported = ImportRings(exported);
            if (imported.Count == 0) return null;

            Ring copy = imported[0];
            copy.Name = $"{source.Name} (Copy)";
            copy.KeyBind.Reset();
            return copy;
        }

        public static List<Ring> ImportRings(string importString)
        {
            List<Ring> result = new List<Ring>();

            string[] importStrings = importString.Trim().Split(new string[] { "|" }, StringSplitOptions.RemoveEmptyEntries);
            if (importStrings.Length == 0)
            {
                return result;
            }

            foreach (string str in importStrings)
            {
                try
                {
                    string jsonString = Base64DecodeAndDecompress(str);

                    var typeString = (string?)JObject.Parse(jsonString)["$type"];
                    if (typeString == null) continue;

                    bool isRingType =
                        typeString.StartsWith("TPie.Models.Ring", StringComparison.Ordinal) ||
                        typeString.StartsWith("CherryPie.Models.Ring", StringComparison.Ordinal);
                    if (!isRingType) continue;

                    Ring? ring = JsonConvert.DeserializeObject<Ring>(jsonString);
                    if (ring == null) continue;

                    result.Add(ring);
                }
                catch { }
            }

            return result;
        }
    }
}
