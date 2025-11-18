using OSGeo.OGR;

namespace A_Domain.Entities;

public class Link
{
    public string Id { get; set; } = "";
    public string? Adress { get; set; }
    public string? START_NODE_OID { get; set; }
    public string? END_NODE_OID { get; set; }
    public int Quantity { get; set; }
    public double? Hastighet { get; set; }
    public int? ClusterId { get; set; }
    public int? Subcluster { get; set; }
    public int? SopbilId { get; set; }
    public List<(double X, double Y)> Coordinates { get; set; } = new();
}