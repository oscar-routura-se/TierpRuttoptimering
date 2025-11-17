using Application.Queries.SopkarlQuery;
using Application.Queries.VagnatverkQuery;

namespace A_Application;

public class Pipeline
{
    public void Run()
    {
        SopkarlDataPrep.Execute();
        Console.WriteLine("Sopkarl Data Prepared");
        //SopkarlToGpkg.Execute();
        //
        // VagnatverkDataPrep.Execute();
        // VagnatverkToGpkg.Execute();
    }
}