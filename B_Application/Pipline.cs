using D_Common.Gpkg;
using B_Infrastructure.FrequencyCode;
using D_Common.Entities;
using D_Common.Export;
using D_Common.Helpers;

namespace B_Application;

public class Pipline
{
    public void Run()
    {
        Console.WriteLine("Welcome to the Pipline!");
        GdalConfiguration.ConfigureAll();
        
        var inputGpkg  = FilePathHelper.GetPathFromProjectRoot("D_Common/Files/B_TO_C_Files/KlusterKvarterSubluster_Ready.gpkg");
        var outputGpkg = FilePathHelper.GetPathFromProjectRoot("D_Common/Files/B_TO_C_Files/KlusterKvarterSubluster_WithFrequency.gpkg");
        var layerName  = "Links";

        // 1. Läs länkar
        var links = GpkgReader.ReadLinks(inputGpkg, layerName,3011);

        // 2. Tilldela frekvenskoder
        FrequencyAssignment.TilldelaFrekvenskoder(links);

        // 3. Skapa output-GPKG (tomt Nodes-lager räcker för att skapa filen)
        ExportService.SaveNodesToGpkgMinimal(
            nodes: new List<Sopkarl>(),
            outputGpkgPath: outputGpkg,
            layerName: "Nodes",
            epsg: 3011);

        // 4. Skriv Links-lager med Frequency (ingen CSV-join än)
        ExportService.SaveLinksToGpkg(
            links: links,
            suAttributes: new List<Sopkarl>(),
            outputGpkgPath: outputGpkg,
            layerName: "Links",
            epsg: 3011);

        Console.WriteLine($"✅ Klar. Skrev {links.Count} länkar till {outputGpkg}");
    }
}