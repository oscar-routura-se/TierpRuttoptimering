
namespace D_Common.Entities;

public class Sopkarl
{
    public int Id { get; set; }  // Kan komma från CSV eller genereras
    public string? Address { get; set; }
    public int Quantity { get; set; }
    public string? WasteType { get; set; }
    public string? ContainerType { get; set; }
    public string TariffCode { get; set; }
    public string? ServiceNumber { get; set; }   // <-- Tjanstnr (string)
    public string DisposalFrequency { get; set; }
    public string? DisposalFrequencyCode { get; set; } // <-- TomningsFrekvenskod
    public string? Karltyp { get; set; }
    
    public string? OriginalOid { get; set; }  
    public int CollectionsPerYear { get; set; }
    public double XCoordinate { get; set; }
    public double YCoordinate { get; set; }
    public string? LinkID { get; set; }
    
    public int? ClusterId { get; set; }
    public int? SubclusterId { get; set; }
    public int? AssignedTruckId { get; set; }
}