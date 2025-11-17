using Application.Queries.SopkarlQuery;
using Application.Queries.VagnatverkQuery;

namespace Application;

public class Pipeline
{
    public void Run()
    {
        Console.WriteLine("hej");
        //SopkarlDataPrep.Execute();
        // SopkarlToGpkg.Execute();
        //
        // VagnatverkDataPrep.Execute();
        // VagnatverkToGpkg.Execute();
    }
}