using OSGeo.OGR;
using OSGeo.OSR;

namespace C_Infrastructure.Helpers
{
    // ---------------- RoadNetwork ----------------

    public sealed class RoadNetwork
    {
        public List<RoadNode> Nodes { get; } = new();
        public Dictionary<int, int> NodeIndexById { get; } = new(); // id -> index

        // NYTT: kartläggning från externa NODE_OID (string) -> interna nodeId (int)
        public Dictionary<string, int> SidToNodeId { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class RoadNode
    {
        public int Id { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public List<RoadEdge> Out { get; } = new();
    }

    public sealed class RoadEdge
    {
        public int To { get; set; }       // NodeId (INT)
        public double Cost { get; set; }  // sekunder

        public static class GraphShortestPath
        {
            public static Dictionary<int, double> Dijkstra(
                RoadNetwork net,
                int srcNodeId,
                HashSet<int>? limitToNodeIds = null,
                double maxDist = double.PositiveInfinity)
            {
                var dist = new Dictionary<int, double>();
                var visited = new HashSet<int>();
                var pq = new PriorityQueue<(int nodeId, double d), double>();

                dist[srcNodeId] = 0;
                pq.Enqueue((srcNodeId, 0), 0);

                while (pq.Count > 0)
                {
                    var (uId, du) = pq.Dequeue();
                    if (visited.Contains(uId)) continue;
                    visited.Add(uId);

                    if (du > maxDist) break;
                    if (limitToNodeIds != null && !limitToNodeIds.Contains(uId)) continue;

                    if (!net.NodeIndexById.TryGetValue(uId, out var uIdx)) continue;
                    var node = net.Nodes[uIdx];

                    foreach (var e in node.Out)
                    {
                        var vId = e.To;
                        var alt = du + e.Cost;
                        if (alt < (dist.TryGetValue(vId, out var dv) ? dv : double.PositiveInfinity))
                        {
                            dist[vId] = alt;
                            pq.Enqueue((vId, alt), alt);
                        }
                    }
                }
                return dist;
            }
        }
    }

    // ---------------- Reader ----------------

    public static class RoadGraphReader
    {
        public static RoadNetwork ReadAsRoadNetwork(
    string gpkgPath,
    string? linksLayerName = "Net_VAG_Link",
    int targetEpsg = 3011)
{
    Ogr.RegisterAll();
    using var ds = Ogr.Open(gpkgPath, 0) ?? throw new Exception($"Kunde inte öppna {gpkgPath}");

    // hitta länklager
    Layer? layer = null;
    if (!string.IsNullOrWhiteSpace(linksLayerName))
        layer = ds.GetLayerByName(linksLayerName);

    if (layer == null) throw new Exception($"Lager {linksLayerName} saknas i {gpkgPath}");

    // SRS
    var targetSrs = new SpatialReference(null);
    targetSrs.ImportFromEPSG(targetEpsg);
    var layerSrs = layer.GetSpatialRef();

    CoordinateTransformation? toTarget = null;
    if (layerSrs != null && !AreEquivalentSrs(layerSrs, targetSrs))
        toTarget = new CoordinateTransformation(layerSrs, targetSrs);

    // Fältalias
    string? fldFrom = FirstExistingField(layer, "FROM_NODE_OID", "START_NODE_OID");
    string? fldTo   = FirstExistingField(layer, "TO_NODE_OID", "END_NODE_OID");
    string? fldSpd  = FirstExistingField(layer, "Hastighet", "speed");

    var net = new RoadNetwork();

    var sid2id = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    int nextNodeId = 0;
    int skippedFake = 0;
    int total = 0;

    layer.ResetReading();
    Feature f;
    while ((f = layer.GetNextFeature()) != null)
    {
        try
        {
            total++;

            var geom = f.GetGeometryRef();
            if (geom == null) continue;

            var line = geom.Clone();
            line.FlattenTo2D();
            if (toTarget != null) line.Transform(toTarget);

            int n = line.GetPointCount();
            if (n < 2) { line.Dispose(); continue; }
            double x0 = line.GetX(0), y0 = line.GetY(0);
            double x1 = line.GetX(n - 1), y1 = line.GetY(n - 1);

            string uSid = GetStr(f, fldFrom);
            string vSid = GetStr(f, fldTo);
            if (string.IsNullOrWhiteSpace(uSid)) uSid = CoordKey(x0, y0);
            if (string.IsNullOrWhiteSpace(vSid)) vSid = CoordKey(x1, y1);

            // --- Hämta hastighet i km/h ---
            double spdKmh = GetDouble(f, fldSpd) ?? 50.0;

            // --- Hoppa över "falska" länkar (Hastighet == 1) ---
            // (om du vill vara strikt: == 1; annars <= 1.0 för att fånga floatavrundningar)
            // hoppa över falska/okörbara länkar
            if (spdKmh <= 1.0) { skippedFake++; line.Dispose(); continue; }

            // Konvertera till m/s utan klamp till 1.0
            double spdMs = spdKmh * 1000.0 / 3600.0;
            // Undvik 0 (om data har spd=0): sätt ett mycket litet värde i så fall
            if (spdMs <= 0) spdMs = 0.1;

            double length = line.Length();
            double timeSec = length / spdMs;

            int uId = EnsureNode(net, sid2id, uSid, ref nextNodeId, x0, y0);
            int vId = EnsureNode(net, sid2id, vSid, ref nextNodeId, x1, y1);

            AddEdge(net, uId, vId, timeSec);
            AddEdge(net, vId, uId, timeSec);

            line.Dispose();
        }
        finally { f.Dispose(); }
    }

    foreach (var kv in sid2id)
        net.SidToNodeId[kv.Key] = kv.Value;

    Console.WriteLine($"🧭 RoadNetwork: nodes={net.Nodes.Count} (från {gpkgPath})");
    Console.WriteLine($"   · Länkar lästa: {total}, av dem hoppade (Hastighet==1): {skippedFake}");
    return net;
}

        private static int EnsureNode(RoadNetwork net, Dictionary<string, int> sid2id,
            string sid, ref int nextNodeId, double x, double y)
        {
            if (sid2id.TryGetValue(sid, out var id)) return id;

            int newId = nextNodeId++;
            var rn = new RoadNode { Id = newId, X = x, Y = y };
            net.NodeIndexById[newId] = net.Nodes.Count;
            net.Nodes.Add(rn);

            sid2id[sid] = newId;
            return newId;
        }

        private static void AddEdge(RoadNetwork net, int fromId, int toId, double cost)
        {
            if (!net.NodeIndexById.TryGetValue(fromId, out var uIdx)) return;
            net.Nodes[uIdx].Out.Add(new RoadEdge { To = toId, Cost = cost });
        }

        private static string CoordKey(double x, double y) => $"{x:0.###}_{y:0.###}";

        private static bool AreEquivalentSrs(SpatialReference a, SpatialReference b)
        {
            static string? GetAuthCode(SpatialReference srs)
            {
                try { srs.AutoIdentifyEPSG(); } catch { }
                var code = srs.GetAuthorityCode(null);
                return code;
            }
            var ac = GetAuthCode(a);
            var bc = GetAuthCode(b);
            return ac != null && bc != null && ac == bc;
        }

        private static string? FirstExistingField(Layer layer, params string[] aliases)
        {
            var defn = layer.GetLayerDefn();
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < defn.GetFieldCount(); i++)
                existing.Add(defn.GetFieldDefn(i).GetName());
            foreach (var a in aliases)
                if (existing.Contains(a)) return a;
            return null;
        }

        private static string GetStr(Feature f, string? fld)
            => (!string.IsNullOrEmpty(fld) && f.IsFieldSet(fld)) ? f.GetFieldAsString(fld) ?? "" : "";
        private static double? GetDouble(Feature f, string? fld)
            => (!string.IsNullOrEmpty(fld) && f.IsFieldSet(fld)) ? f.GetFieldAsDouble(fld) : (double?)null;
    }
}