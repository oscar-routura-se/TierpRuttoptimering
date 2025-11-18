using A_Infrastructure.DataPreperation.SopkarlToVagnatverk;
using D_Common.Helpers;
using OSGeo.OGR;

namespace A_Application.Queries.SopkarlToVagnatverkQuery;

public class QuantityToVagnatverkAssigner
{
    public static void Execute()
    {
        

        var quantity = new AssignQuantityToVagnatverk(Vagnatverk, Sopkarl, Vagnatverk_Quantity);
        quantity.Run();
    }

    private static readonly string Sopkarl = FilePathHelper.GetPathFromProjectRoot(
        "A_Infrastructure/Files/TempFiles/Gpkg/SopKarl.gpkg"
    );

    private static readonly string Vagnatverk = FilePathHelper.GetPathFromProjectRoot(
        "A_Infrastructure/Files/TempFiles/Gpkg/TierpRefnat_Ready.gpkg"
    );
    
    private static readonly string Vagnatverk_Quantity = FilePathHelper.GetPathFromProjectRoot(
        "A_Infrastructure/Files/TempFiles/Gpkg/TierpRefnatQuantity_Ready.gpkg"
    );
    
    
}