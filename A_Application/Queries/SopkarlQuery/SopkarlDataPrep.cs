namespace Application.Queries.SopkarlQuery;

public static class SUDataPreperation
{
    public static void Prepare()
    {
        // <--- Skapar kopior utifrån Antal --->
        SUAmoutCorrector.ExpandAntal();
            
        // <--- Uppdaterar frekvenskod H80 -> H800 --->
        SUFrequencyCorrector.UpdateDisposalFrequencyCode();

        // <--- Förbereder ServiceListan för klustring --->
        SUDataProcessor.ProcessCsv();
    }
}    