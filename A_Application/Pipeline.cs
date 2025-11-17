using Application.Queries.SopkarlQuery;
using Application.Queries.VagnatverkQuery;

namespace Application;

public class Pipeline
{
    public void Run()
    {
        SopkarlDataPrep.Execute();
        SopkarlToGpkg.Execute();
        
        VagnatverkDataPrep.Execute();
        VagnatverkToGpkg.Execute();
    }
}