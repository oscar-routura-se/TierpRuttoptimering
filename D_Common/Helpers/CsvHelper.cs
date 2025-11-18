using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace D_Common.Csv
{
    public static class CsvHelper
    {
        /// <summary>
        /// Läser CSV med semikolon och returnerar dictionary per rad:
        /// Key = kolumnnamn från header, Value = cellvärde.
        /// </summary>
        public static IEnumerable<Dictionary<string, string>> Read(string path, bool skipEmpty = true)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"CSV-filen hittades inte: {path}");

            using var reader = new StreamReader(path);

            string? headerLine = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(headerLine))
                yield break;

            var headers = headerLine.Split(';');

            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (skipEmpty && string.IsNullOrWhiteSpace(line))
                    continue;

                var cols = line.Split(';');
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < headers.Length && i < cols.Length; i++)
                {
                    dict[headers[i].Trim()] = cols[i].Trim();
                }

                yield return dict;
            }
        }

        /// <summary>
        /// Försöker läsa ett fält som int eller returnerar defaultValue.
        ///</summary>
        public static int GetInt(Dictionary<string, string> row, string key, int defaultValue = 0)
        {
            if (row.TryGetValue(key, out var raw))
            {
                if (int.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var iv))
                    return iv;
                if (int.TryParse(raw, NumberStyles.Any, new CultureInfo("sv-SE"), out iv))
                    return iv;
            }
            return defaultValue;
        }

        /// <summary>
        /// Försöker läsa ett fält som double.
        /// </summary>
        public static double? GetDouble(Dictionary<string, string> row, string column)
        {
            if (!row.TryGetValue(column, out var value) || string.IsNullOrWhiteSpace(value))
                return null;

            value = value.Trim();

            // Byt komma → punkt om det behövs
            value = value.Replace(",", ".");

            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double result))
                return result;

            return null;
        }


        /// <summary>
        /// Hämtar textvärde. Returnerar null om kolumnen saknas.
        /// </summary>
        public static string? GetString(Dictionary<string, string> row, string key)
        {
            return row.TryGetValue(key, out var raw) ? raw : null;
        }
    }
}
