using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.VisualBasic.FileIO; // Kräver referens till Microsoft.VisualBasic
using D_Common.Helpers;
using Infrastructure.Helpers;

namespace A_Infrastructure.DataPreperation.Sopkarl
{
    
    
    public static class AntalCorrector
    {
        private static readonly string OriginalCsvPath = GetKorlistaFromKommun.GetFullPath(); 

        private static readonly string ExpandedCsvPath =
            FilePathHelper.GetPathFromProjectRoot(
                "A_Infrastructure/Files/TempFiles/Csv/SUAmount.csv");

        public static void ExpandAntal()
        {
            var outputLines = new List<string>();

            using (var parser = new TextFieldParser(OriginalCsvPath))
            {
                parser.SetDelimiters(";");
                parser.HasFieldsEnclosedInQuotes = true;

                // Läs header
                if (!parser.EndOfData)
                {
                    var headerFields = parser.ReadFields();
                    outputLines.Add(string.Join(";", headerFields));
                }

                // Läs rader
                while (!parser.EndOfData)
                {
                    var fields = parser.ReadFields();
                    if (fields == null || fields.Length < 2)
                        continue;

                    if (!int.TryParse(fields[2], NumberStyles.Any, CultureInfo.InvariantCulture, out int antal))
                    {
                        outputLines.Add(string.Join(";", fields));
                        continue;
                    }

                    if (antal > 1)
                    {
                        for (int j = 0; j < antal; j++)
                        {
                            var newFields = (string[])fields.Clone();
                            newFields[2] = "1";
                            outputLines.Add(string.Join(";", newFields));
                        }
                    }
                    else
                    {
                        outputLines.Add(string.Join(";", fields));
                    }
                }
            }

            File.WriteAllLines(ExpandedCsvPath, outputLines);
            Console.WriteLine($"Expansion klar! Fil sparad: {ExpandedCsvPath}");
        }
    }
}