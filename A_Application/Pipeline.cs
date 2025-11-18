using A_Application.Queries.RegionQuery;
using A_Application.Queries.SopkarlToVagnatverkQuery;
using Application.Queries.SopkarlQuery;
using Application.Queries.VagnatverkQuery;
using D_Common.Helpers;

namespace A_Application;

public class Pipeline
{
    public void Run()
    {
        // <--- Gdalconfiguration --->
        GdalConfiguration.ConfigureAll();

        // <--- Preprocess SopkarlsCSV--->
        // SopkarlDataPrep.Execute();
        // Console.WriteLine("Sopkarl Data Prepared");
        
        // <--- Gör Gpkg av SopkarlsCSV--->
        // SopkarlToGpkg.Execute();
        // Console.WriteLine("Sopkarl.gpkg har skapats");
        
        // <--- Lagar Vägnätverket --->
        // VagnatverkDataPrep.Execute();
        // VagnatverkToGpkg.Execute();
        
        // <--- -->
        // SopkarlToVagnatverkAssigner.Execute();
        //QuantityToVagnatverkAssigner.Execute();
        
        RegionAssigner.Run();
    }
}