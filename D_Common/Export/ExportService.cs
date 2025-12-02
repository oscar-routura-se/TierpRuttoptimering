
using D_Common.Entities;
using OSGeo.OGR;
using OSGeo.OSR;

namespace D_Common.Export
{
    public static class ExportService
    {
        // --- Hjälpare: delete lager om det redan finns (via namn) ---
        private static int FindLayerIndex(DataSource ds, string layerName)
        {
            for (int i = 0; i < ds.GetLayerCount(); i++)
            {
                var name = ds.GetLayerByIndex(i)?.GetName();
                if (string.Equals(name, layerName, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private static void CreateField(Layer layer, string name, FieldType type, int width = 0)
        {
            using var f = new FieldDefn(name, type);
            if (width > 0) f.SetWidth(width);
            var err = layer.CreateField(f, 1);
            if (err != 0) throw new Exception($"Kunde inte skapa fält {name} (err={err}).");
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var fi = new FileInfo(path);
                    if (fi.IsReadOnly) fi.IsReadOnly = false;
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️  Kunde inte radera fil {path}: {ex.Message}");
            }
        }

        // --- Nodes: skriv ENDAST OID (string) + geometri till ny GPKG ---
        public static void SaveNodesToGpkgMinimal(
            List<Sopkarl> nodes,
            string outputGpkgPath,
            string layerName = "Nodes",
            int epsg = 3011)
        {
            Ogr.RegisterAll();

            var dir = Path.GetDirectoryName(outputGpkgPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            // overwrite helt (Nodes skapar filen från scratch)
            TryDeleteFile(outputGpkgPath);

            var drv = Ogr.GetDriverByName("GPKG") ?? throw new Exception("GPKG-driver saknas.");
            using var ds = drv.CreateDataSource(outputGpkgPath, Array.Empty<string>());
            if (ds == null) throw new Exception($"Kunde inte skapa {outputGpkgPath}");

            var srs = new SpatialReference(string.Empty);
            srs.ImportFromEPSG(epsg);

            using var layer = ds.CreateLayer(layerName, srs, wkbGeometryType.wkbPoint, Array.Empty<string>());
            if (layer == null) throw new Exception($"Kunde inte skapa lager {layerName}.");

            // Endast OID (string)
            CreateField(layer, "OID", FieldType.OFTString, 64);

            // Skriv features
            foreach (var su in nodes)
            {
                using var defn = layer.GetLayerDefn();
                using var feat = new Feature(defn);

                var oid = su.OriginalOid ?? "";
                feat.SetField("OID", oid);

                var geom = new Geometry(wkbGeometryType.wkbPoint);
                geom.AddPoint_2D(su.XCoordinate, su.YCoordinate);
                feat.SetGeometry(geom);

                var err = layer.CreateFeature(feat);
                geom.Dispose();

                if (err != 0)
                    throw new ApplicationException($"failed to execute insert (Nodes): GDAL err={err}");
            }

            layer.SyncToDisk();
            ds.FlushCache();
            Console.WriteLine($"✅ GPKG export klar: {outputGpkgPath} ({layerName} – endast OID)");
        }

        // --- Links: skriv efter join mot CSV-attribut (Adress/Waste/Container) via LinkID ---
        public static void SaveLinksToGpkg(
            List<Link> links,
            List<Sopkarl> suAttributes,
            string outputGpkgPath,
            string layerName = "Links",
            int epsg = 3011)
        {
            Ogr.RegisterAll();
            var drv = Ogr.GetDriverByName("GPKG") ?? throw new Exception("GPKG-driver saknas.");

            using var ds = drv.Open(outputGpkgPath, 1) ??
                           throw new Exception($"Kunde inte öppna {outputGpkgPath} för skrivning.");

            var idx = FindLayerIndex(ds, layerName);
            if (idx >= 0) ds.DeleteLayer(idx);

            var srs = new SpatialReference(string.Empty);
            srs.ImportFromEPSG(epsg);

            using var layer = ds.CreateLayer(layerName, srs, wkbGeometryType.wkbLineString, Array.Empty<string>());
            if (layer == null) throw new Exception($"Kunde inte skapa lager {layerName}.");

            // === FÄLT ===
            CreateField(layer, "LINKSEQUENCE_OID", FieldType.OFTString, 64);
            CreateField(layer, "FROM_NODE_OID", FieldType.OFTString, 64);
            CreateField(layer, "TO_NODE_OID", FieldType.OFTString, 64);
            CreateField(layer, "ClusterID", FieldType.OFTInteger);
            CreateField(layer, "SubClusterId", FieldType.OFTInteger); // <-- exakt namn
            CreateField(layer, "Quantity", FieldType.OFTInteger);
            CreateField(layer, "Hastighet", FieldType.OFTReal);
            CreateField(layer, "Truck_id", FieldType.OFTInteger);
            CreateField(layer, "ServiceID", FieldType.OFTString, 128);
            CreateField(layer, "Address", FieldType.OFTString, 254); // <-- engelsk stavning
            CreateField(layer, "DisposalFrequencyCode", FieldType.OFTString, 32); // <-- originalfält
            // Vår beräknade
            CreateField(layer, "Frequency", FieldType.OFTString, 32);
            // (Ev. extra)
            CreateField(layer, "WasteType", FieldType.OFTString, 64);
            CreateField(layer, "Container", FieldType.OFTString, 64);

            // --- Index för CSV-enrichment via LinkID ---
            var byLinkId = suAttributes
                .Where(su => !string.IsNullOrWhiteSpace(su.LinkID))
                .GroupBy(su => su.LinkID!.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            int enrichHits = 0;

            foreach (var link in links)
            {
                using var defn = layer.GetLayerDefn();
                using var feat = new Feature(defn);

                feat.SetField("LINKSEQUENCE_OID", link.Id ?? "");
                feat.SetField("FROM_NODE_OID", link.FromNodeId ?? "");
                feat.SetField("TO_NODE_OID", link.ToNodeId ?? "");
                if (link.ClusterId.HasValue) feat.SetField("ClusterID", link.ClusterId.Value);
                if (link.Subcluster.HasValue) feat.SetField("SubClusterId", link.Subcluster.Value);
                feat.SetField("Quantity", link.Quantity);
                if (link.Speed.HasValue) feat.SetField("Hastighet", link.Speed.Value);
                if (link.AssignedTruckId.HasValue) feat.SetField("Truck_id", link.AssignedTruckId.Value);
                

                // ServiceID: FROM;TO
                feat.SetField("ServiceID", $"{link.FromNodeId ?? ""};{link.ToNodeId ?? ""}");

                // --- Address + enrichment fallback ---
                string outAddress = link.Address ?? "";
                string waste = "";
                string cont = "";

                if (!string.IsNullOrWhiteSpace(link.Id) &&
                    byLinkId.TryGetValue(link.Id.Trim(), out var suList) &&
                    suList.Count > 0)
                {
                    var rep = suList[0];
                    // Enrichment vinner, men om tomt i CSV – behåll link.Address
                    outAddress = !string.IsNullOrWhiteSpace(rep.Address) ? rep.Address! : outAddress;
                    waste = rep.WasteType ?? "";
                    cont = rep.ContainerType ?? "";
                    enrichHits++;
                }

                feat.SetField("Address", outAddress); // <-- skriv engelsk "Address"
                feat.SetField("WasteType", waste);
                feat.SetField("Container", cont);

                // --- Frekvensfält ---
                // 1) Original från käll-GPKG
                feat.SetField("DisposalFrequencyCode", link.SourceDisposalFrequencyCode ?? "");

                // 2) Vår beräknade (H8xx)
                feat.SetField("Frequency", link.Frequency ?? "");

                // Geometri (2D)
                var geom = new Geometry(wkbGeometryType.wkbLineString);
                foreach (var (x, y) in link.Coordinates)
                    geom.AddPoint_2D(x, y);

                feat.SetGeometry(geom);
                var err = layer.CreateFeature(feat);
                geom.Dispose();

                if (err != 0)
                    throw new ApplicationException($"failed to execute insert (Links): GDAL err={err}");
            }

            layer.SyncToDisk();
            ds.FlushCache();
            Console.WriteLine(
                $"✅ GPKG export klar: {outputGpkgPath} ({layerName}) – Enriched via CSV: {enrichHits}/{links.Count}");
        }
    }
}
