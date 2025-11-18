using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OSGeo.OGR;
using OSGeo.OSR;

namespace A_Infrastructure.DataPreperation.SopkarlToVagnatverk
{
    public class AssignQuantityToVagnatverk
    {
        private readonly string _rnGpkgPath;
        private readonly string _suGpkgPath;
        private readonly string _outputGpkgPath;

        private Dictionary<string, Node> _nodes;
        private List<Link> _links;
        private List<Feature> _suFeatures;

        public AssignQuantityToVagnatverk(string rnGpkgPath, string suGpkgPath, string outputGpkgPath)
        {
            _rnGpkgPath = rnGpkgPath ?? throw new ArgumentNullException(nameof(rnGpkgPath));
            _suGpkgPath = suGpkgPath ?? throw new ArgumentNullException(nameof(suGpkgPath));
            _outputGpkgPath = outputGpkgPath ?? throw new ArgumentNullException(nameof(outputGpkgPath));

            Ogr.RegisterAll();
        }

        public void Run()
        {
            LoadRN();
            LoadSU();
            ExpandLinksFromSuRows(_suFeatures);
            ComputeRelativeQuantities();   // NYTT
            WriteOutputGpkg();

            Console.WriteLine($"✅ Klart! {_nodes.Count} noder och {_links.Count} länkar sparade i {_outputGpkgPath}");
        }

        #region Load RN
        private void LoadRN()
        {
            using var ds = Ogr.Open(_rnGpkgPath, 0);
            if (ds == null) throw new Exception($"Kunde inte öppna RN GeoPackage: {_rnGpkgPath}");

            // Nodes
            var nodeLayer = ds.GetLayerByName("Nodes") ?? throw new Exception("Nodes-lager saknas i RN GPKG");
            _nodes = new Dictionary<string, Node>();
            nodeLayer.ResetReading();
            Feature nf;
            while ((nf = nodeLayer.GetNextFeature()) != null)
            {
                var id = nf.GetFieldAsString("OID")?.Trim();
                if (!string.IsNullOrEmpty(id))
                    _nodes[id] = new Node { Id = id, Geometry = nf.GetGeometryRef()?.Clone() };
                nf.Dispose();
            }

            // Links
            var linkLayer = ds.GetLayerByName("Links") ?? throw new Exception("Links-lager saknas i RN GPKG");
            _links = new List<Link>();
            linkLayer.ResetReading();

            var counters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            Feature f;
            while ((f = linkLayer.GetNextFeature()) != null)
            {
                var seq = f.GetFieldAsString("LINKSEQUENCE_OID")?.Trim();
                if (string.IsNullOrEmpty(seq)) { f.Dispose(); continue; }

                int speed = f.GetFieldAsInteger("Hastighet");

                double length = 0;
                var g = f.GetGeometryRef();
                int lengthIdx = f.GetFieldIndex("LENGTH");
                if (lengthIdx >= 0) length = f.GetFieldAsDouble(lengthIdx);
                else if (g != null) length = g.Length();

                string address = "";
                int addrIdx = f.GetFieldIndex("Address");
                if (addrIdx >= 0) address = f.GetFieldAsString(addrIdx)?.Trim();

                if (!counters.TryGetValue(seq, out var idx)) idx = 0;
                string individId = $"{seq}#{idx:00}";
                counters[seq] = idx + 1;

                _links.Add(new Link
                {
                    Id = seq,
                    IndividId = individId,
                    FromNodeId = f.GetFieldAsString("START_NODE_OID")?.Trim(),
                    ToNodeId = f.GetFieldAsString("END_NODE_OID")?.Trim(),
                    Quantity = 0,
                    Speed = speed,
                    Length = length,
                    Cost = length * speed,
                    Address = address,
                    Geometry = g?.Clone()
                });

                f.Dispose();
            }

            Console.WriteLine($"Antal nodes: {_nodes.Count}");
            Console.WriteLine($"Antal RN-segment (med IndividId): {_links.Count}");
        }
        #endregion

        #region Load SU
        private void LoadSU()
        {
            using var ds = Ogr.Open(_suGpkgPath, 0);
            if (ds == null) throw new Exception($"Kunde inte öppna SU GeoPackage: {_suGpkgPath}");

            Layer layer = ds.GetLayerByName("SU");

            if (layer == null)
            {
                Console.WriteLine("⚠️ SU-lager hittades inte. Försöker hitta första punktlager…");
                for (int i = 0; i < ds.GetLayerCount(); i++)
                {
                    var l = ds.GetLayerByIndex(i);
                    if (l.GetGeomType() == wkbGeometryType.wkbPoint)
                    {
                        layer = l;
                        break;
                    }
                }
            }

            if (layer == null) throw new Exception("Hittar inget punktlager i SU-GPKG.");

            _suFeatures = new List<Feature>();
            layer.ResetReading();

            Feature f;
            while ((f = layer.GetNextFeature()) != null)
            {
                _suFeatures.Add(f.Clone());
                f.Dispose();
            }

            Console.WriteLine($"Läste in {_suFeatures.Count} SU-punkter från {_suGpkgPath}");
        }
        #endregion

        #region Expand SU
        private void ExpandLinksFromSuRows(List<Feature> suFeatures)
        {
            var segmentsBySeq = _links
                .GroupBy(l => l.Id, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var result = new List<Link>();
            var usedIndividIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var su in suFeatures)
            {
                var seq = su.GetFieldAsString("LINKSEQUENCE_OID")?.Trim();
                if (string.IsNullOrEmpty(seq)) continue;
                if (!segmentsBySeq.TryGetValue(seq, out var segs) || segs.Count == 0) continue;

                var suGeom = su.GetGeometryRef();
                if (suGeom == null) continue;

                Link best = null;
                double bestDist = double.MaxValue;
                foreach (var seg in segs)
                {
                    var dist = seg.Geometry?.Distance(suGeom) ?? double.MaxValue;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = seg;
                    }
                }
                if (best == null) continue;

                int qty = (int)su.GetFieldAsDouble("Quantity");
                string suAdr = su.GetFieldAsString("Adress")?.Trim() ?? "";
                string disp = su.GetFieldAsString("Frekvenskod")?.Trim() ?? "";

                result.Add(new Link
                {
                    Id = best.Id,
                    IndividId = best.IndividId,
                    FromNodeId = best.FromNodeId,
                    ToNodeId = best.ToNodeId,
                    Speed = best.Speed,
                    Length = best.Length,
                    Cost = best.Cost,
                    Quantity = qty,
                    Address = suAdr,
                    DisposalFrequencyCode = disp,
                    Geometry = best.Geometry?.Clone()
                });

                usedIndividIds.Add(best.IndividId);
            }

            foreach (var seg in _links)
            {
                if (!usedIndividIds.Contains(seg.IndividId))
                {
                    result.Add(new Link
                    {
                        Id = seg.Id,
                        IndividId = seg.IndividId,
                        FromNodeId = seg.FromNodeId,
                        ToNodeId = seg.ToNodeId,
                        Speed = seg.Speed,
                        Length = seg.Length,
                        Cost = seg.Cost,
                        Quantity = 0,
                        Address = seg.Address,
                        DisposalFrequencyCode = "",
                        Geometry = seg.Geometry?.Clone()
                    });
                }
            }

            _links = result;
        }
        #endregion

        #region Relative Quantity (NYTT)
        private void ComputeRelativeQuantities()
        {
            var groups = _links
                .Where(l => l.Quantity > 0 &&
                            !string.IsNullOrEmpty(l.Address) &&
                            !string.IsNullOrEmpty(l.DisposalFrequencyCode))
                .GroupBy(l => new { l.Address, l.DisposalFrequencyCode });

            foreach (var grp in groups)
            {
                var links = grp.ToList();

                // Högsta mängden
                int maxQty = links.Max(l => l.Quantity);

                // Alla med max-värdet
                var maxLinks = links.Where(l => l.Quantity == maxQty).ToList();

                // FALL 1: Det finns variation (någon har mindre)
                if (maxLinks.Count < links.Count)
                {
                    foreach (var l in links)
                        l.RelativeQuantity = (l.Quantity == maxQty) ? l.Quantity : 0;

                    continue; // nästa (Adress + Frekvenskod)
                }

                // FALL 2: Alla lika -> behåll hälften (avrundat uppåt)
                int keepCount = (maxLinks.Count + 1) / 2; // alltid minst 1
                var keep = maxLinks.Take(keepCount).ToList();

                foreach (var l in links)
                {
                    if (keep.Contains(l))
                        l.RelativeQuantity = l.Quantity;
                    else
                        l.RelativeQuantity = 0;
                }
            }

            // Alla andra länkar (utan SU)
            foreach (var l in _links)
            {
                if (l.Quantity == 0)
                    l.RelativeQuantity = 0;
            }
        }



        #endregion

        #region Write output
        private void WriteOutputGpkg()
        {
            var driver = Ogr.GetDriverByName("GPKG") ?? throw new Exception("GPKG-driver saknas.");
            if (File.Exists(_outputGpkgPath)) File.Delete(_outputGpkgPath);

            using var ds = driver.CreateDataSource(_outputGpkgPath, null);
            var srs = new SpatialReference(""); srs.ImportFromEPSG(3011);

            // Nodes
            var nodeLayer = ds.CreateLayer("Nodes", srs, wkbGeometryType.wkbPoint, null);
            nodeLayer.CreateField(new FieldDefn("OID", FieldType.OFTString), 1);
            foreach (var node in _nodes.Values)
            {
                var feat = new Feature(nodeLayer.GetLayerDefn());
                feat.SetField("OID", node.Id);
                feat.SetGeometry(node.Geometry);
                nodeLayer.CreateFeature(feat);
                feat.Dispose();
            }

            // Links
            var linkLayer = ds.CreateLayer("Links", srs, wkbGeometryType.wkbLineString, null);
            linkLayer.CreateField(new FieldDefn("LINKSEQUENCE_OID", FieldType.OFTString), 1);
            linkLayer.CreateField(new FieldDefn("IndividID", FieldType.OFTString), 1);
            linkLayer.CreateField(new FieldDefn("Quantity", FieldType.OFTInteger), 1);
            linkLayer.CreateField(new FieldDefn("RelativeQty", FieldType.OFTInteger), 1); // NYTT
            linkLayer.CreateField(new FieldDefn("START_NODE_OID", FieldType.OFTString), 1);
            linkLayer.CreateField(new FieldDefn("END_NODE_OID", FieldType.OFTString), 1);
            linkLayer.CreateField(new FieldDefn("Hastighet", FieldType.OFTInteger), 1);
            linkLayer.CreateField(new FieldDefn("Address", FieldType.OFTString), 1);
            linkLayer.CreateField(new FieldDefn("Frekvenskod", FieldType.OFTString), 1);

            var costDef = new FieldDefn("Cost", FieldType.OFTReal);
            costDef.SetWidth(24); costDef.SetPrecision(6);
            linkLayer.CreateField(costDef, 1);

            foreach (var l in _links)
            {
                var feat = new Feature(linkLayer.GetLayerDefn());
                feat.SetField("LINKSEQUENCE_OID", l.Id);
                feat.SetField("IndividID", l.IndividId);
                feat.SetField("Quantity", l.Quantity);
                feat.SetField("RelativeQty", l.RelativeQuantity);
                feat.SetField("START_NODE_OID", l.FromNodeId ?? "");
                feat.SetField("END_NODE_OID", l.ToNodeId ?? "");
                feat.SetField("Hastighet", l.Speed);
                feat.SetField("Address", l.Address ?? "");
                feat.SetField("Frekvenskod", l.DisposalFrequencyCode ?? "");
                feat.SetField("Cost", l.Cost);
                feat.SetGeometry(l.Geometry);
                linkLayer.CreateFeature(feat);
                feat.Dispose();
            }

            nodeLayer.SyncToDisk();
            linkLayer.SyncToDisk();
        }
        #endregion

        #region Helpers
        private class Node
        {
            public string Id;
            public Geometry Geometry;
        }

        private class Link
        {
            public string Id;
            public string IndividId;
            public string FromNodeId;
            public string ToNodeId;
            public int Quantity;
            public int RelativeQuantity; // NYTT
            public int Speed;
            public double Length;
            public double Cost;
            public string Address;
            public string DisposalFrequencyCode;
            public Geometry Geometry;
        }
        #endregion
    }
}
