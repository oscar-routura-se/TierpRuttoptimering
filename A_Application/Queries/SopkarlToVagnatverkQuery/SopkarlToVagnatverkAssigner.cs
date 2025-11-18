using A_Infrastructure.DataPreperation.SopkarlToVagnatverk;

namespace A_Application.Queries.SopkarlToVagnatverkQuery;

public class SopkarlToVagnatverkAssigner
{
    public static void Execute()
    {
        var linkToSopkarl = new AssignLinkToSopkarl();
        linkToSopkarl.Join();
    }
}