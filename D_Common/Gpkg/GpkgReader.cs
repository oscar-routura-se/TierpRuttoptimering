// Infrastructure/Helpers/GpkgReader.cs

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using D_Common.Helpers;
using OSGeo.OGR;
using OSGeo.OSR;
using D_Common.Entities;

namespace D_Common.Gpkg
{
    public static class GpkgReader
    {
        static GpkgReader()
        {
            GdalConfiguration.ConfigureAll();
        }
        // ---------------------------------------------------------
        // Läs Nodes: OID + geometri -> ServiceUnit (OriginalOid, X,Y)
        // ---------------------------------------------------------
        public static List<Sopkarl> ReadNodes(string gpkgPath, string layerName, int targetEpsg)
        {
            var result = new List<Sopkarl>();

            using var ds = Ogr.Open(gpkgPath, 0);
            if (ds == null) throw new Exception($"Kunde inte öppna {gpkgPath}");

            var layer = ds.GetLayerByName(layerName);
            if (layer == null) throw new Exception($"Kunde inte hitta Nodes-lagret '{layerName}' i {gpkgPath}");

            var layerSrs = layer.GetSpatialRef();
            
            var targetSrs = new SpatialReference(string.Empty);
            targetSrs.ImportFromEPSG(targetEpsg);

            bool needTransform = !IsSameSrs(layerSrs, targetSrs);
            CoordinateTransformation? ct = null;
            if (needTransform && layerSrs != null)
                ct = new CoordinateTransformation(layerSrs, targetSrs);

            // Hitta fältnamn "OID"
            int iOid = layer.GetLayerDefn().GetFieldIndex("OID");
            if (iOid < 0)
                iOid = FindFieldIndexCaseInsensitive(layer, "OID");

            if (iOid < 0)
                Console.WriteLine("⚠️  OID-fält saknas i Nodes – sätter tomt OID.");

            layer.ResetReading();
            Feature feat;
            while ((feat = layer.GetNextFeature()) != null)
            {
                try
                {
                    string oid = iOid >= 0 ? feat.GetFieldAsString(iOid) ?? "" : "";

                    var geom = feat.GetGeometryRef();
                    if (geom == null)
                    {
                        feat.Dispose();
                        continue;
                    }

                    // Flatten till 2D (om t.ex. POINT ZM)
                    geom.FlattenTo2D();

                    if (needTransform && ct != null) geom.Transform(ct);

                    // Läs punktens koordinat via GetX/GetY
                    double x = geom.GetX(0);
                    double y = geom.GetY(0);

                    result.Add(new Sopkarl()
                    {
                        OriginalOid = oid, 
                        XCoordinate = x,
                        YCoordinate = y
                    });
                }
                finally
                {
                    feat.Dispose();
                }
            }

            Console.WriteLine($"✅ Läste in {result.Count} noder från {gpkgPath} / {layerName}");
            return result;
        }

        // ---------------------------------------------------------
        // Läs Links: Address + ev. DisposalFrequencyCode + övriga fält
        // ---------------------------------------------------------
        public static List<Link> ReadLinks(string gpkgPath, string layerName, int targetEpsg)
        {
            var result = new List<Link>();

            using var ds = Ogr.Open(gpkgPath, 0);
            if (ds == null) throw new Exception($"Kunde inte öppna {gpkgPath}");

            var layer = ds.GetLayerByName(layerName);
            if (layer == null) throw new Exception($"Kunde inte hitta Links-lagret '{layerName}' i {gpkgPath}");

            var defn = layer.GetLayerDefn();

            // Fältindex (tolerant mot case)
            int iLinkSeq   = FindFieldIndexRelaxed(defn, new[] { "LINKSEQUENCE_OID", "LinkSequence", "LinkSeq", "Link_Seq" });
            int iFrom      = FindFieldIndexRelaxed(defn, new[] { "FROM_NODE_OID", "From", "START_NODE_OID" });
            int iTo        = FindFieldIndexRelaxed(defn, new[] { "TO_NODE_OID", "To", "END_NODE_OID" });
            int iCluster   = FindFieldIndexRelaxed(defn, new[] { "ClusterID", "ClusterId" });
            int iSub       = FindFieldIndexRelaxed(defn, new[] { "SubClusterId", "Subcluster", "SubclusterId" });
            int iQty       = FindFieldIndexRelaxed(defn, new[] { "Quantity", "Qty" });
            int iSpeed     = FindFieldIndexRelaxed(defn, new[] { "Hastighet", "Speed" });
            int iAddr      = FindFieldIndexRelaxed(defn, new[] { "Address", "Adress" });
            int iDispos    = FindFieldIndexRelaxed(defn, new[] { "DisposalFrequencyCode", "Frekvenskod" });
            
            Console.WriteLine(
                $"[ReadLinks] Fields -> ID:{iLinkSeq} FROM:{iFrom} TO:{iTo} " +
                $"Cluster:{iCluster} Sub:{iSub} Qty:{iQty} Speed:{iSpeed} " +
                $"Addr:{iAddr} DispFreq:{iDispos}");

            // Koordinatsystem/transform
            var layerSrs = layer.GetSpatialRef();
            var targetSrs = new SpatialReference(string.Empty);
            targetSrs.ImportFromEPSG(targetEpsg);

            bool needTransform = !IsSameSrs(layerSrs, targetSrs);
            CoordinateTransformation? ct = null;
            if (needTransform && layerSrs != null)
                ct = new CoordinateTransformation(layerSrs, targetSrs);

            layer.ResetReading();
            Feature feat;
            int count = 0;
            while ((feat = layer.GetNextFeature()) != null)
            {
                try
                {
                    string id    = SafeString(feat, iLinkSeq);
                    string from  = SafeString(feat, iFrom);
                    string to    = SafeString(feat, iTo);
                    int? cluster = SafeInt(feat, iCluster);
                    int? sub     = SafeInt(feat, iSub);
                    int qty      = SafeInt(feat, iQty) ?? 0;
                    double? spd  = SafeDouble(feat, iSpeed);
                    string addr  = SafeString(feat, iAddr);
                    string sourceFreq = SafeString(feat, iDispos);
                    
                    int nullFrom = result.Count(x => string.IsNullOrWhiteSpace(x.FromNodeId));
                    int nullTo   = result.Count(x => string.IsNullOrWhiteSpace(x.ToNodeId));

                    
                    // Geometri -> coords (LineString/25D/M/ZM -> flatten 2D)
                    var coords = new List<(double X, double Y)>();
                    var geom = feat.GetGeometryRef();
                    if (geom != null && IsLineStringLike(geom))
                    {
                        geom.FlattenTo2D();
                        if (needTransform && ct != null) geom.Transform(ct);
                        int n = geom.GetPointCount();
                        for (int i = 0; i < n; i++)
                            coords.Add((geom.GetX(i), geom.GetY(i)));
                    }

                    result.Add(new Link
                    {
                        Id = id,
                        FromNodeId = from,
                        ToNodeId = to,
                        ClusterId = cluster,
                        Subcluster = sub,
                        Quantity = qty,
                        Speed = spd,
                        Address = addr,
                        SourceDisposalFrequencyCode = string.IsNullOrWhiteSpace(sourceFreq) ? null : sourceFreq,
                        // Frequency lämnar vi tom här – sätts av FrequencyAssignment senare
                        Coordinates = coords
                    });

                    count++;
                }
                finally
                {
                    feat.Dispose();
                }
            }

            Console.WriteLine($"✅ Läste in {count} länkar från {gpkgPath} / {layerName}");
            return result;
        }

        // -------- Hjälpare --------

        // Tillåt LineString / LineString25D / LineStringM / LineStringZM
        private static bool IsLineStringLike(Geometry g)
        {
            var name = (g.GetGeometryName() ?? "").ToUpperInvariant();
            return name.StartsWith("LINESTRING");
        }

        // Robust SRS-jämförelse mellan två SpatialReference – utan ExportToWkt
        private static bool IsSameSrs(SpatialReference? a, SpatialReference? b)
        {
            if (a == null || b == null) return false;

            try
            {
                // Returnerar 1 om lika
                if (a.IsSame(b, null) == 1)                    
                    return true;
            }
            catch
            {
                // Ignorera, försök med authority-jämförelse
            }

            try
            {
                // Jämför EPSG authority code
                a.AutoIdentifyEPSG();
                b.AutoIdentifyEPSG();
                var aAuth = a.GetAuthorityName(null);
                var aCode = a.GetAuthorityCode(null);
                var bAuth = b.GetAuthorityName(null);
                var bCode = b.GetAuthorityCode(null);

                if (!string.IsNullOrWhiteSpace(aAuth) &&
                    !string.IsNullOrWhiteSpace(bAuth) &&
                    !string.IsNullOrWhiteSpace(aCode) &&
                    !string.IsNullOrWhiteSpace(bCode))
                {
                    if (string.Equals(aAuth, bAuth, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(aCode, bCode, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // fall back
            }

            // Om inget fungerade: anta att de inte är samma
            return false;
        }

        private static string NormalizeWkt(string wkt)
        {
            if (string.IsNullOrWhiteSpace(wkt)) return "";
            // Ta bort extra whitespace
            var s = Regex.Replace(wkt, @"\s+", " ").Trim();
            return s;
        }

        private static int FindFieldIndexRelaxed(FeatureDefn defn, IEnumerable<string> candidates)
        {
            // exakt
            foreach (var c in candidates)
            {
                int idx = defn.GetFieldIndex(c);
                if (idx >= 0) return idx;
            }
            // case-insensitive
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < defn.GetFieldCount(); i++)
            {
                var n = defn.GetFieldDefn(i).GetName();
                map[n] = i;
            }
            foreach (var c in candidates)
            {
                if (map.TryGetValue(c, out var idx)) return idx;
            }
            return -1;
        }

        private static int FindFieldIndexCaseInsensitive(Layer layer, string name)
        {
            var defn = layer.GetLayerDefn();
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < defn.GetFieldCount(); i++)
            {
                map[defn.GetFieldDefn(i).GetName()] = i;
            }
            return map.TryGetValue(name, out var idx) ? idx : -1;
        }

        private static int? SafeInt(Feature f, int idx)
        {
            if (idx < 0) return null;
            return f.IsFieldSet(idx) ? f.GetFieldAsInteger(idx) : (int?)null;
        }
        private static double? SafeDouble(Feature f, int idx)
        {
            if (idx < 0) return null;
            return f.IsFieldSet(idx) ? f.GetFieldAsDouble(idx) : (double?)null;
        }
        private static string SafeString(Feature f, int idx)
        {
            if (idx < 0) return "";
            return f.IsFieldSet(idx) ? (f.GetFieldAsString(idx)?.Trim() ?? "") : "";
        }
        public static List<Feature> ReadFeatures(string gpkgPath, string layerName)
        {
            Ogr.RegisterAll();
            var result = new List<Feature>();

            using var ds = Ogr.Open(gpkgPath, 0);
            if (ds == null) throw new Exception($"Kunde inte öppna {gpkgPath}");
            var layer = ds.GetLayerByName(layerName);
            if (layer == null) throw new Exception($"Kunde inte hitta lagret '{layerName}' i {gpkgPath}");

            layer.ResetReading();
            Feature feat;
            while ((feat = layer.GetNextFeature()) != null)
            {
                result.Add(feat.Clone()); // klona eftersom GDAL annars rensar objektet
                feat.Dispose();
            }

            Console.WriteLine($"✅ Läste in {result.Count} features från {gpkgPath} / {layerName}");
            return result;
        }
    }
}