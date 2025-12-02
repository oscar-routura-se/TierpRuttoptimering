namespace D_Common.Entities
{
    public class Link
    {
        public string Id { get; set; } = "";
        public string? FromNodeId { get; set; }
        public string? ToNodeId { get; set; }

        // Interna node-id (används i tidigare sopbilsfördelare när vi bygger nytt vägnätverk)
        public int? InternalFromNodeId { get; set; }
        public int? InternalToNodeId { get; set; }

        public int? ClusterId { get; set; }
        public int Quantity { get; set; }
        public double? Speed { get; set; }
        public int? AssignedTruckId { get; set; }

        public List<(double X, double Y)> Coordinates { get; set; } = new();
        
        public int? Subcluster { get; set; }
        public string? SourceDisposalFrequencyCode { get; set; }
        public string? Frequency { get; set; }
        public string? Address { get; set; }
        public string? WasteType { get; set; }
        public string? Container { get; set; }
    }
}