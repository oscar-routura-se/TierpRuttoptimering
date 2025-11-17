using A_Infrastructure.DataPreperation.Sopkarl;

namespace Application.Queries.SopkarlQuery;

public static class SopkarlDataPrep
{
    public static void Execute()
    {
        // <--- Skapar kopior utifrån Antal --->
        AntalCorrector.ExpandAntal();
            
        // <--- Uppdaterar frekvenskod H80 -> H800 --->
        FrekvenskodCorrector.UpdateDisposalFrequencyCode();

        // <--- Förbereder ServiceListan för klustring --->
        PreKlustringProcessor.ProcessCsv();
    }
}    