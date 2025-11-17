using D_Common.Helpers;
using Infrastructure.Helpers;

namespace A_Infrastructure.DataPreperation.Sopkarl
{
    public static class FrekvenskodCorrector
    {
        private static readonly string OriginalCsvPath = FilePathHelper.GetPathFromProjectRoot("A_Infrastructure/Files/TempFiles/Csv/SUAmount.csv");
        private static readonly string CorrectedCsvPath = FilePathHelper.GetPathFromProjectRoot("A_Infrastructure/Files/TempFiles/Csv/SUFrequency.csv");

        /// <summary>
        /// Uppdaterar DisposalFrequencyCode i originalfilen baserat på en enkel logik:
        /// Behåller de första två tecknen och lägger till "00".
        /// Sparar resultatet till outputCsvPath.
        /// </summary>
        public static void UpdateDisposalFrequencyCode(
            string originalCsvPath = null,
            string outputCsvPath = null)
        {
            originalCsvPath ??= OriginalCsvPath;
            outputCsvPath ??= CorrectedCsvPath;

            if (!File.Exists(originalCsvPath))
            {
                Console.WriteLine($"File not found: {originalCsvPath}");
                return;
            }

            int codeIndex = 14; // <-- ÄNDRA DENNA TILL RÄTT KOLUMN

            var updatedLines = new List<string>();
            var lines = File.ReadAllLines(originalCsvPath);

            if (lines.Length == 0)
            {
                Console.WriteLine("Original CSV is empty.");
                return;
            }

            updatedLines.Add(lines[0]); // header

            foreach (var line in lines.Skip(1))
            {
                var parts = line.Split(';');

                if (parts.Length <= codeIndex)
                    continue;

                string originalCode = parts[codeIndex].Trim();

                string newCode = originalCode.Length >= 2
                    ? originalCode.Substring(0, 2) + "00"
                    : originalCode + "00";

                parts[codeIndex] = newCode; // <-- Skriv i samma kolumn

                updatedLines.Add(string.Join(";", parts));
            }

            File.WriteAllLines(outputCsvPath, updatedLines);
            Console.WriteLine($"Updated CSV saved to: {outputCsvPath}");
        }


    }
}