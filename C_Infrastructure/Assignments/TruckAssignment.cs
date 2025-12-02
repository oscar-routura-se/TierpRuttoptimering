using C_Domain.Entities;
using C_Infrastructure.Helpers;

namespace C_Infrastructure.Assignments
{
    public static class TruckAssignment
    {
        public sealed class Options
        {
            public int TruckCapacity { get; set; } = 400;
            public int Tolerance { get; set; } = 20;
            public int MaxTrucksPerSubcluster { get; set; } = 8;

            // Snap-radie till närmaste nod (meter, EPSG:3011)
            public double MaxSnapDistanceMeters { get; set; } = 40;

            // Hur många noder BFS får ha i kö samtidigt (0 = oändligt)
            public int MaxFrontier { get; set; } = 0;
        }

        // ---------- Enkel rumsindex (grid) för "nearest node" ----------
        private sealed class NodeSpatialIndex
        {
            private readonly RoadNetwork _net;
            private readonly double _cell;
            private readonly Dictionary<(int, int), List<int>> _grid = new();

            public NodeSpatialIndex(RoadNetwork net, double cellSizeMeters)
            {
                _net = net;
                _cell = Math.Max(1.0, cellSizeMeters);
                for (int i = 0; i < net.Nodes.Count; i++)
                {
                    var n = net.Nodes[i];
                    var key = CellOf(n.X, n.Y);
                    if (!_grid.TryGetValue(key, out var list))
                    {
                        list = new List<int>();
                        _grid[key] = list;
                    }
                    list.Add(n.Id);
                }
            }

            private (int, int) CellOf(double x, double y)
                => ((int)Math.Floor(x / _cell), (int)Math.Floor(y / _cell));

            public int? Nearest(double x, double y, double maxDist)
            {
                if (_net.Nodes.Count == 0) return null;
                var c = CellOf(x, y);

                double bestD2 = maxDist * maxDist;
                int? bestId = null;

                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var key = (c.Item1 + dx, c.Item2 + dy);
                    if (!_grid.TryGetValue(key, out var ids)) continue;

                    foreach (var id in ids)
                    {
                        if (!_net.NodeIndexById.TryGetValue(id, out var idx)) continue;
                        var n = _net.Nodes[idx];
                        double dxm = n.X - x, dym = n.Y - y;
                        double d2 = dxm * dxm + dym * dym;
                        if (d2 < bestD2) { bestD2 = d2; bestId = id; }
                    }
                }
                return bestId;
            }
        }

        // --------------- BFS-baserad tilldelning ---------------
        public static void AssignSequentialByRoadNet(
            List<Link> links,
            RoadNetwork net,
            Options? options = null)
        {
            var opt = options ?? new Options();
            int capMin = Math.Max(1, opt.TruckCapacity - opt.Tolerance);
            int capMax = opt.TruckCapacity + opt.Tolerance;

            // Rensa tidigare tilldelning
            foreach (var l in links)
                if (l.Quantity > 0)
                    l.AssignedTruckId = null;

            var nsi = new NodeSpatialIndex(net, Math.Max(1.0, opt.MaxSnapDistanceMeters));

            // Grupp per (ClusterId, Subcluster)
            var byCluster = links
                .Where(l => l.ClusterId.HasValue)
                .GroupBy(l => l.ClusterId!.Value)
                .OrderBy(g => g.Key);

            foreach (var clusterGp in byCluster)
            {
                int clusterId = clusterGp.Key;

                var groupedBySub = clusterGp
                    .GroupBy(l => l.Subcluster ?? 0)
                    .OrderBy(g => g.Key);

                foreach (var subGp in groupedBySub)
                {
                    int subId = subGp.Key;

                    var posLinks = subGp
                        .Where(l => l.Quantity > 0 && (l.Speed ?? 999) > 1.0)
                        .ToList();
                    if (posLinks.Count == 0)
                    {
                        Console.WriteLine($"ℹ️  Cluster {clusterId}, Subcluster {subId}: Inga länkar med Quantity>0.");
                        continue;
                    }

                    // ---- 1) Snap ändpunkter + incident-index ----
                    int viaSid = 0, viaKey = 0, viaNearest = 0, miss = 0;
                    string CoordKey(double x, double y) => $"{x:0.###}_{y:0.###}";

                    int? ResolveNode(Link l, bool useFrom)
                    {
                        string? sid = (useFrom ? l.FromNodeId : l.ToNodeId)?.Trim();
                        if (!string.IsNullOrWhiteSpace(sid) && net.SidToNodeId.TryGetValue(sid, out var id))
                        {
                            viaSid++;
                            return id;
                        }

                        if (l.Coordinates is { Count: > 0 })
                        {
                            var pt = useFrom ? l.Coordinates.First() : l.Coordinates.Last();
                            var key = CoordKey(pt.X, pt.Y);
                            if (net.SidToNodeId.TryGetValue(key, out var id2))
                            {
                                viaKey++;
                                return id2;
                            }

                            var nn = nsi.Nearest(pt.X, pt.Y, opt.MaxSnapDistanceMeters);
                            if (nn.HasValue)
                            {
                                viaNearest++;
                                return nn;
                            }
                        }
                        miss++;
                        return null;
                    }

                    var endpoints = new List<(Link Lnk, int? U, int? V)>(posLinks.Count);
                    foreach (var l in posLinks)
                    {
                        var u = ResolveNode(l, true);
                        var v = ResolveNode(l, false);
                        endpoints.Add((l, u, v));

                        // Spara interna nod-ID:n utan att röra original
                        l.InternalFromNodeId = u;
                        l.InternalToNodeId   = v;
                    }

                    Console.WriteLine($"   ↳ Snap: viaSID={viaSid}, viaCoordKey={viaKey}, viaNearest={viaNearest}, miss={miss}");

                    var withBoth = links.Count(l =>
                        !string.IsNullOrWhiteSpace(l.FromNodeId) &&
                        !string.IsNullOrWhiteSpace(l.ToNodeId));
                    Console.WriteLine($"Links med FROM/TO satta: {withBoth}/{links.Count}");

                    // Node -> incident-länkar
                    var nodeToLinks = new Dictionary<int, List<Link>>();
                    void AddIncident(int? nodeId, Link l)
                    {
                        if (!nodeId.HasValue) return;
                        if (!nodeToLinks.TryGetValue(nodeId.Value, out var list))
                        {
                            list = new List<Link>();
                            nodeToLinks[nodeId.Value] = list;
                        }
                        list.Add(l);
                    }
                    foreach (var (lnk, u, v) in endpoints)
                    {
                        AddIncident(u, lnk);
                        AddIncident(v, lnk);
                    }

                    // Unassigned set
                    var unassigned = new HashSet<Link>(posLinks);

                    // Hjälpare: välj seed node
                    int? PickSeedNode(int? preferNearNodeId = null)
                    {
                        if (unassigned.Count == 0) return null;

                        // Ta ett oassignat links endpoints som seed
                        (Link L, int? U, int? V)? cand = endpoints.FirstOrDefault(t => unassigned.Contains(t.Lnk));
                        if (cand is null) return null;

                        if (preferNearNodeId.HasValue)
                        {
                            double best = double.PositiveInfinity;
                            int? bestNode = null;

                            void Try(int? nId)
                            {
                                if (!nId.HasValue) return;
                                if (!net.NodeIndexById.TryGetValue(nId.Value, out var idx)) return;
                                if (!net.NodeIndexById.TryGetValue(preferNearNodeId.Value, out var pidx)) return;
                                var a = net.Nodes[idx];
                                var b = net.Nodes[pidx];
                                double d2 = (a.X - b.X) * (a.X - b.X) +
                                            (a.Y - b.Y) * (a.Y - b.Y);
                                if (d2 < best)
                                {
                                    best = d2;
                                    bestNode = nId;
                                }
                            }

                            Try(cand.Value.U);
                            Try(cand.Value.V);
                            if (bestNode.HasValue)
                                return bestNode;
                        }

                        return cand.Value.U ?? cand.Value.V;
                    }

                    int teleports = 0;
                    int? lastNodeForNextSeed = null;

                    // ---- 2) BFS-region per truck ----
                    for (int truckIdx = 1; truckIdx <= opt.MaxTrucksPerSubcluster; truckIdx++)
                    {
                        int truckId = truckIdx;
                        int load = 0;

                        // seed
                        int? seed = PickSeedNode(lastNodeForNextSeed);
                        if (seed == null) break; // inget kvar

                        var q = new Queue<int>();
                        var visited = new HashSet<int>();
                        q.Enqueue(seed.Value);
                        visited.Add(seed.Value);

                        while (q.Count > 0 && unassigned.Count > 0)
                        {
                            if (opt.MaxFrontier > 0 && q.Count > opt.MaxFrontier)
                            {
                                // trimma fronten lite (heuristik)
                                q.Dequeue();
                                continue;
                            }

                            int u = q.Dequeue();

                            // 2.1: Assign incident links först (kontiguitet)
                            if (nodeToLinks.TryGetValue(u, out var inc))
                            {
                                foreach (var lnk in inc)
                                {
                                    if (!unassigned.Contains(lnk)) continue;

                                    var tuple = endpoints.First(t => ReferenceEquals(t.Lnk, lnk));
                                    int? other = (tuple.U == u) ? tuple.V : tuple.U;

                                    int qnty = lnk.Quantity;

                                    // HÅRD kapacitet: aldrig över capMax
                                    if (load + qnty > capMax)
                                        continue; // hoppa över denna länk för denna truck

                                    lnk.AssignedTruckId = truckId;
                                    load += qnty;
                                    unassigned.Remove(lnk);

                                    // väx vidare genom "andra" änden
                                    if (other.HasValue && visited.Add(other.Value))
                                        q.Enqueue(other.Value);

                                    lastNodeForNextSeed = other ?? u;

                                    // Om vi nått "rimlig" last, gå vidare till nästa truck
                                    if (load >= capMin && (truckIdx < opt.MaxTrucksPerSubcluster))
                                        break;
                                }
                            }

                            if (load >= capMin && (truckIdx < opt.MaxTrucksPerSubcluster))
                                break;

                            // 2.2: Expandera BFS till grannnoder via vägnätet
                            if (!net.NodeIndexById.TryGetValue(u, out var uIdx)) continue;
                            foreach (var e in net.Nodes[uIdx].Out)
                            {
                                if (visited.Add(e.To))
                                    q.Enqueue(e.To);
                            }
                        } // while BFS

                        // Om BFS dog innan capMin och vi har oassignat kvar -> teleport/ny seed
                        while (load < capMin && unassigned.Count > 0 && truckIdx < opt.MaxTrucksPerSubcluster)
                        {
                            teleports++;
                            seed = PickSeedNode(lastNodeForNextSeed);
                            if (seed == null) break;

                            var q2 = new Queue<int>();
                            var vis2 = new HashSet<int>();
                            q2.Enqueue(seed.Value);
                            vis2.Add(seed.Value);

                            while (q2.Count > 0 && unassigned.Count > 0)
                            {
                                int u = q2.Dequeue();

                                if (nodeToLinks.TryGetValue(u, out var inc))
                                {
                                    foreach (var lnk in inc)
                                    {
                                        if (!unassigned.Contains(lnk)) continue;

                                        var tuple = endpoints.First(t => ReferenceEquals(t.Lnk, lnk));
                                        int? other = (tuple.U == u) ? tuple.V : tuple.U;

                                        int qnty = lnk.Quantity;

                                        // HÅRD kapacitet även här
                                        if (load + qnty > capMax)
                                            continue;

                                        lnk.AssignedTruckId = truckId;
                                        load += qnty;
                                        unassigned.Remove(lnk);

                                        if (other.HasValue && vis2.Add(other.Value))
                                            q2.Enqueue(other.Value);

                                        lastNodeForNextSeed = other ?? u;

                                        if (load >= capMin)
                                            break;
                                    }
                                }

                                if (!net.NodeIndexById.TryGetValue(u, out var uIdx2)) continue;
                                foreach (var e in net.Nodes[uIdx2].Out)
                                {
                                    if (vis2.Add(e.To))
                                        q2.Enqueue(e.To);
                                }
                                if (load >= capMin)
                                    break;
                            }
                        }

                        Console.WriteLine($"   · Truck {truckId} @ Cluster {clusterId}/Sub {subId}: load={load}");

                        if (unassigned.Count == 0)
                            break;

                        // Sista trucken försöker ta rester INOM kapacitet
                        if (truckIdx == opt.MaxTrucksPerSubcluster)
                        {
                            foreach (var rest in unassigned.ToList())
                            {
                                int qnty = rest.Quantity;
                                if (load + qnty > capMax)
                                    continue;

                                rest.AssignedTruckId = truckId;
                                load += qnty;
                                unassigned.Remove(rest);
                            }
                            Console.WriteLine($"   · Truck {truckId} (sista) tog rester inom kapacitet. Kvar oassignade länkar: {unassigned.Count}");
                            break;
                        }
                    } // trucks

                    var byTruck = posLinks
                        .Where(l => (l.AssignedTruckId ?? 0) > 0)
                        .GroupBy(l => l.AssignedTruckId!.Value)
                        .OrderBy(gp => gp.Key)
                        .Select(gp => (Truck: gp.Key, Stops: gp.Sum(l => l.Quantity)))
                        .ToList();

                    Console.WriteLine(
                        $"✅ Cluster {clusterId}/Sub {subId}: trucks used = {byTruck.Count}  |  {string.Join("  ", byTruck.Select(x => $"T{x.Truck}:{x.Stops}"))}");
                    Console.WriteLine($"   ↳ Teleports (extra seeds): {teleports}");

                    if (byTruck.Count > 0 && byTruck.Max(x => x.Stops) > capMax)
                    {
                        Console.WriteLine($"⚠️ Varning: någon truck överstiger capMax={capMax} i Cluster {clusterId}/Sub {subId} (borde inte ske med nuvarande logik).");
                    }

                    if (unassigned.Count > 0)
                    {
                        Console.WriteLine($"⚠️ {unassigned.Count} länkar kunde inte tilldelas inom kapacitetsgränserna i Cluster {clusterId}/Sub {subId}.");
                    }
                }
            }

            int withTruck = links.Count(l => l.Quantity > 0 && (l.AssignedTruckId ?? 0) > 0);
            int withQty = links.Count(l => l.Quantity > 0);
            Console.WriteLine($"✅ BFS-tilldelning klar. Links med Quantity>0 & truck: {withTruck}/{withQty}");
        }
        
    }
}