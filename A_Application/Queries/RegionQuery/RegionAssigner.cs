using A_Infrastructure.DataPreperation.Region;
using D_Common.Helpers;

namespace A_Application.Queries.RegionQuery;

public class RegionAssigner
{
    public static void Run()
    {
        var region = new RegionBuilder(Vagnatverk_Quantity, TierpRefnatQuantityRegion_Ready);
        region.BuildRegions();
    }
    
    private static readonly string Vagnatverk_Quantity = FilePathHelper.GetPathFromProjectRoot(
        "A_Infrastructure/Files/TempFiles/Gpkg/TierpRefnatQuantity_Ready.gpkg"
    );
    
    private static readonly string TierpRefnatQuantityRegion_Ready = FilePathHelper.GetPathFromProjectRoot(
        "A_Infrastructure/Files/TempFiles/Gpkg/TierpRefnatQuantityRegion_Ready.gpkg"
    );
}