using D_Common.Csv;
using D_Common.Gpkg;
using D_Common.Helpers;
using D_Common.Refrences.Projection;

namespace Application.Queries.SopkarlQuery;

public static class SopkarlToGpkg
{
    public static void Execute()
    {
        
        var Tierp = ProjectionCodes.Get("Tierp");
        
        using var gpkg = new GpkgManager(OutputGpkgPath);
        var layer = gpkg.Layers.CreatePointLayer("ServiceUnits", Tierp);

        layer.Fields.AddInt("Id");
        layer.Fields.AddText("Adress");
        layer.Fields.AddInt("Quantity");
        layer.Fields.AddText("Frekvens");
        layer.Fields.AddText("Frekvenskod");
        layer.Fields.AddInt("CollectionsPerYear");
        layer.Fields.AddInt("ClusterId");
        layer.Fields.AddInt("SubClusterId");
        layer.Fields.AddText("LINKSEQUENCE_OID");
        
        int autoId = 1;
        
        foreach (var row in CsvHelper.Read(CsvPath))
        {
            double? x = CsvHelper.GetDouble(row, "YCoordinate");
            double? y = CsvHelper.GetDouble(row, "XCoordinate");

            if (x == null || y == null)
                continue;

            layer.Features.AddPoint(
                x.Value,
                y.Value,
                new
                {
                    Id = autoId++,
                    Adress = CsvHelper.GetString(row, "Adress"),
                    Quantity = CsvHelper.GetInt(row, "Antal"),
                    CollectionsPerYear = CsvHelper.GetInt(row, "CollectionsPerYear"),
                    Frekvens = CsvHelper.GetString(row, "DisposalFrequency"),
                    Frekvenskod = CsvHelper.GetString(row, "DisposalFrequencyCode"),
                    ClusterId = -1,
                    SubClusterId = -1,
                    LINKSEQUENCE_OID = "-1"
                }
            );
        }

        gpkg.Save();
    }
    
    private static readonly string OutputGpkgPath = FilePathHelper.GetPathFromProjectRoot(
        "A_Infrastructure/Files/TempFiles/Gpkg/SopKarl.gpkg"
    );
    
    private static readonly string CsvPath = FilePathHelper.GetPathFromProjectRoot(
        "A_Infrastructure/Files/TempFiles/Csv/SUListReady.csv"
    );
}

