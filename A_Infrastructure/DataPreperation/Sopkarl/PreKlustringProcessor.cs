
using System.Globalization;
using System.Text.RegularExpressions;
using D_Common.Helpers;
using A_Domain.Entities;

namespace A_Infrastructure.DataPreperation.Sopkarl
{
    public static class PreKlustringProcessor
    {
        private static readonly string CsvInputPath = FilePathHelper.GetPathFromProjectRoot("A_Infrastructure/Files/Tempfiles/Csv/SUFrequency.csv");
        private static readonly string CsvOutputPath = FilePathHelper.GetPathFromProjectRoot("A_Infrastructure/Files/Tempfiles/Csv/SUListReady.csv");

        public static List<A_Domain.Entities.Sopkarl> ProcessCsv()
        {
            var units = LoadServiceUnitsFromCsv(CsvInputPath);

            // 1. Gruppera och summera Quantity först
            var groupedUnits = GroupAndSumByStreet(units);

            // 2. Skapa kopior efter gruppering
            var processedUnits = ProcessServiceUnits(groupedUnits);

            // 3. Spara till CSV
            SaveServiceUnitsToCsv(processedUnits, CsvOutputPath);

            return processedUnits;
        }

        private static List<A_Domain.Entities.Sopkarl> LoadServiceUnitsFromCsv(string csvPath)
        {
            var units = new List<A_Domain.Entities.Sopkarl>();
            var svCulture = new CultureInfo("sv-SE");

            if (!File.Exists(csvPath))
                throw new FileNotFoundException($"Filen kunde inte hittas: {csvPath}");

            var lines = File.ReadAllLines(csvPath);
            foreach (var line in lines.Skip(1)) // Hoppa header
            {
                var parts = line.Split(';');
                if (parts.Length < 10)
                    continue; // ignorera ogiltiga rader

                // IGNORERA rader där X/Y saknas
                if (string.IsNullOrWhiteSpace(parts[16]) || string.IsNullOrWhiteSpace(parts[17]))
                    continue;
                
                string xStr = parts[16].Replace(".", ",");
                string yStr = parts[17].Replace(".", ",");

                try
                {
                    var unit = new A_Domain.Entities.Sopkarl
                    {
                        Address = parts[0].Trim(),
                        Quantity = int.Parse(parts[2].Trim()),
                        WasteType = parts[3].Trim(),
                        ContainerType = parts[4].Trim(),
                        TariffCode = parts[10].Trim(),
                        ServiceNumber = parts[12].Trim(),
                        DisposalFrequency = parts[13].Trim(),
                        DisposalFrequencyCode = parts[14].Trim(),
                        CollectionsPerYear = int.Parse(parts[15].Trim()),
                        XCoordinate = double.Parse(xStr, svCulture),
                        YCoordinate = double.Parse(yStr, svCulture)

                    };
                    units.Add(unit);
                }
                catch
                {
                    continue;
                }
            }


            return units;
        }

        private static List<A_Domain.Entities.Sopkarl> ProcessServiceUnits(List<A_Domain.Entities.Sopkarl> originalUnits)
        {
            var processed = new List<A_Domain.Entities.Sopkarl>();

            foreach (var unit in originalUnits)
            {
                int copies = unit.DisposalFrequencyCode switch
                {
                    "H100" => 4,
                    "S100" => 4,
                    "H200" => 2,
                    "S200" => 2,
                    "H400" => 1,
                    "S400" => 1,
                    _ => 1000000
                };

                for (int i = 0; i < copies; i++)
                {
                    var copy = new A_Domain.Entities.Sopkarl
                    {
                        Address = unit.Address,
                        Quantity = unit.Quantity,
                        WasteType = unit.WasteType,
                        ContainerType = unit.ContainerType,
                        TariffCode = unit.TariffCode,
                        ServiceNumber = unit.ServiceNumber,
                        DisposalFrequency = unit.DisposalFrequency,
                        DisposalFrequencyCode = unit.DisposalFrequencyCode,
                        CollectionsPerYear = unit.CollectionsPerYear,
                        XCoordinate = unit.XCoordinate,
                        YCoordinate = unit.YCoordinate
                    };
                    processed.Add(copy);
                }
            }

            return processed;
        }

        private static List<A_Domain.Entities.Sopkarl> GroupAndSumByStreet(List<A_Domain.Entities.Sopkarl> units)
        {
            static string CleanStreetName(string address)
            {
                if (string.IsNullOrWhiteSpace(address))
                    return "";

                var match = Regex.Match(address, @"^[^\d]+");
                return match.Success ? match.Value.Trim() : address.Trim();
            }

            var grouped = units
                .GroupBy(u => (
                    Street: CleanStreetName(u.Address),
                    WasteType: u.WasteType,
                    ContainerType: u.ContainerType,
                    FrequencyCode: u.DisposalFrequencyCode
                ))
                .Select(g =>
                {
                    var first = g.First();
                    return new A_Domain.Entities.Sopkarl
                    {
                        Address = CleanStreetName(first.Address),
                        Quantity = g.Sum(x => x.Quantity),
                        WasteType = first.WasteType,
                        ContainerType = first.ContainerType,
                        TariffCode = first.TariffCode,
                        ServiceNumber = first.ServiceNumber,
                        DisposalFrequency = first.DisposalFrequency,
                        DisposalFrequencyCode = first.DisposalFrequencyCode,
                        CollectionsPerYear = first.CollectionsPerYear,
                        XCoordinate = first.XCoordinate, // tar första punkten
                        YCoordinate = first.YCoordinate, // tar första punkten
                        LinkID = first.LinkID // om LinkID ska behållas
                    };
                })
                .ToList();

            return grouped;
        }

        private static void SaveServiceUnitsToCsv(List<A_Domain.Entities.Sopkarl> units, string outputPath)
        {
            var svCulture = new CultureInfo("sv-SE");

            var lines = new List<string>
            {
                "Address;Quantity;WasteType;ContainerType;TariffCode;ServiceNumber;DisposalFrequency;DisposalFrequencyCode;CollectionsPerYear;XCoordinate;YCoordinate;LinkID"
            };

            foreach (var unit in units)
            {
                var line = string.Join(";",
                    unit.Address,
                    unit.Quantity,
                    unit.WasteType,
                    unit.ContainerType,
                    unit.TariffCode,
                    unit.ServiceNumber,
                    unit.DisposalFrequency,
                    unit.DisposalFrequencyCode,
                    unit.CollectionsPerYear,
                    unit.XCoordinate.ToString(svCulture),
                    unit.YCoordinate.ToString(svCulture),
                    unit.LinkID
                );

                lines.Add(line);
            }

            File.WriteAllLines(outputPath, lines);
            Console.WriteLine($"✅ Sparade processade ServiceUnits till fil: {outputPath}");
        }
        
        
    }
}