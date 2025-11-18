using System;
using System.Collections.Generic;
using OSGeo.GDAL;
using OSGeo.OGR;
using OSGeo.OSR;

namespace A_Infrastructure.DataPreperation.Region;

public class RegionBuilder
{
    private readonly HashSet<int> _boundarySpeeds = new() {1, 10};
    private readonly string _inputFile;
    private readonly string _outputFile;

    public RegionBuilder(string inputFile, string outputFile)
    {
        _inputFile = inputFile;
        _outputFile = outputFile;

        Gdal.AllRegister();
        Ogr.RegisterAll();
    }

    public void BuildRegions()
    {
        var ds = Ogr.Open(_inputFile, 0);
        if (ds == null)
            throw new Exception($"Kunde inte öppna {_inputFile}");

        var links = ds.GetLayerByName("Links");
        var nodes = ds.GetLayerByName("Nodes");
        if (links == null || nodes == null)
            throw new Exception("Hittar inte lager 'Links' eller 'Nodes'");

        var srs = links.GetSpatialRef();

        // 1️⃣ Läs in alla noder
        var nodeCoords = new Dictionary<string, (double X, double Y)>();
        Feature nf;
        while ((nf = nodes.GetNextFeature()) != null)
        {
            var oid = nf.GetFieldAsString("OID");
            var g = nf.GetGeometryRef();
            if (!string.IsNullOrEmpty(oid) && g != null)
                nodeCoords[oid] = (g.GetX(0), g.GetY(0));
            nf.Dispose();
        }
        Console.WriteLine($"Totalt {nodeCoords.Count} noder inlästa.");

        // 🧹 Snäpp ihop noder som ligger nära varandra (<2 m)
        Console.WriteLine("🧹 Snäpper ihop noder som ligger nära varandra...");
        double tolerance = 2.0;
        var keys = new List<string>(nodeCoords.Keys);
        for (int i = 0; i < keys.Count; i++)
        {
            var a = nodeCoords[keys[i]];
            for (int j = i + 1; j < keys.Count; j++)
            {
                var b = nodeCoords[keys[j]];
                double dx = a.X - b.X;
                double dy = a.Y - b.Y;
                if (dx * dx + dy * dy < tolerance * tolerance)
                    nodeCoords[keys[j]] = a; // flytta ihop b till samma punkt som a
            }
        }

        // 2️⃣ Rita nya linjer mellan noderna (ta bort gamla och rita rena)
        var geomColl = new Geometry(wkbGeometryType.wkbGeometryCollection);
        var addedEdges = new HashSet<string>();
        Feature lf;
        links.ResetReading();
        int countLinks = 0;

        while ((lf = links.GetNextFeature()) != null)
        {
            int speed = lf.GetFieldAsInteger("Hastighet");
            string oid = lf.GetFieldAsString("LINKSEQUENCE_OID");
            string from = lf.GetFieldAsString("START_NODE_OID");
            string to = lf.GetFieldAsString("END_NODE_OID");

            if ((_boundarySpeeds.Contains(speed) || (!string.IsNullOrEmpty(oid) && oid.StartsWith("1000"))) &&
                nodeCoords.ContainsKey(from) && nodeCoords.ContainsKey(to))
            {
                string edgeKey = from.CompareTo(to) < 0 ? $"{from}-{to}" : $"{to}-{from}";
                if (addedEdges.Contains(edgeKey))
                    continue;

                addedEdges.Add(edgeKey);

                var (x1, y1) = nodeCoords[from];
                var (x2, y2) = nodeCoords[to];

                var line = new Geometry(wkbGeometryType.wkbLineString);
                line.AddPoint_2D(x1, y1);
                line.AddPoint_2D(x2, y2);
                geomColl.AddGeometry(line);
                countLinks++;
            }
            lf.Dispose();
        }

        Console.WriteLine($"✏️ {countLinks} nya gränslinjer ritade via noder (efter dubblettfilter).");

        // 3️⃣ Polygonisera
        Console.WriteLine("⏳ Polygoniserar nätverket...");
        var polyResult = geomColl.Polygonize();

        var polygons = new List<Geometry>();
        for (int i = 0; i < polyResult.GetGeometryCount(); i++)
        {
            var poly = polyResult.GetGeometryRef(i);
            if (poly != null)
            {
                var clean = poly.Buffer(0.0, 0);
                if (clean.IsValid() && clean.Area() > 1.0)
                    polygons.Add(clean.Clone());
            }
        }

        Console.WriteLine($"✅ {polygons.Count} giltiga regionpolygoner genererade.");

        // 4️⃣ Ny GPKG
        var drv = Ogr.GetDriverByName("GPKG");
        drv.DeleteDataSource(_outputFile);
        var outDs = drv.CreateDataSource(_outputFile, null);

        // 5️⃣ Fördela länkar till regioner
        Console.WriteLine("🧭 Fördelar länkar till regioner...");

        var linkLayer = outDs.CreateLayer("Links", srs, wkbGeometryType.wkbLineString, null);
        linkLayer.CreateField(new FieldDefn("LINKSEQUENCE_OID", FieldType.OFTString), 1);
        linkLayer.CreateField(new FieldDefn("START_NODE_OID", FieldType.OFTString), 1);
        linkLayer.CreateField(new FieldDefn("END_NODE_OID", FieldType.OFTString), 1);
        linkLayer.CreateField(new FieldDefn("Quantity", FieldType.OFTInteger), 1);
        linkLayer.CreateField(new FieldDefn("Hastighet", FieldType.OFTInteger), 1);
        linkLayer.CreateField(new FieldDefn("Adress", FieldType.OFTString), 1);
        linkLayer.CreateField(new FieldDefn("FrekvensKod", FieldType.OFTString), 1);
        linkLayer.CreateField(new FieldDefn("Cost", FieldType.OFTReal), 1);
        linkLayer.CreateField(new FieldDefn("RelativeQty", FieldType.OFTReal), 1);   // ⭐ NYTT
        linkLayer.CreateField(new FieldDefn("RegionId", FieldType.OFTInteger), 1);
        linkLayer.CreateField(new FieldDefn("Length", FieldType.OFTReal), 1);

        var regionBySeq = new Dictionary<string, int>();

        links.ResetReading();
        Feature lf2;
        int assignedCount = 0;

        while ((lf2 = links.GetNextFeature()) != null)
        {
            var geom = lf2.GetGeometryRef();
            if (geom == null)
            {
                lf2.Dispose();
                continue;
            }

            geom.FlattenTo2D();

            string seqId = lf2.GetFieldAsString("LINKSEQUENCE_OID");
            int regionId;

            if (regionBySeq.ContainsKey(seqId))
            {
                regionId = regionBySeq[seqId];
            }
            else
            {
                double bestOverlap = 0.0;
                int bestRegionId = -1;

                for (int i = 0; i < polygons.Count; i++)
                {
                    var poly = polygons[i];
                    if (!geom.Intersects(poly))
                        continue;

                    var inter = geom.Intersection(poly);
                    if (inter == null || inter.IsEmpty())
                        continue;

                    double overlap = inter.Length();
                    if (overlap > bestOverlap)
                    {
                        bestOverlap = overlap;
                        bestRegionId = i + 1;
                    }

                    inter.Dispose();
                }

                regionId = bestRegionId;
                regionBySeq[seqId] = regionId;
            }

            var fOut = new Feature(linkLayer.GetLayerDefn());
            fOut.SetField("LINKSEQUENCE_OID", seqId);
            fOut.SetField("START_NODE_OID", lf2.GetFieldAsString("START_NODE_OID"));
            fOut.SetField("END_NODE_OID", lf2.GetFieldAsString("END_NODE_OID"));
            fOut.SetField("Quantity", lf2.GetFieldAsInteger("Quantity"));
            fOut.SetField("Hastighet", lf2.GetFieldAsInteger("Hastighet"));
            fOut.SetField("Adress", lf2.GetFieldAsString("Address"));
            fOut.SetField("FrekvensKod", lf2.GetFieldAsString("FrekvensKod"));
            fOut.SetField("Cost", lf2.GetFieldAsDouble("Cost"));
            fOut.SetField("RelativeQty", lf2.GetFieldAsDouble("RelativeQty"));   // ⭐ viktigt

            if (regionId > 0)
                fOut.SetField("RegionId", regionId);
            fOut.SetField("Length", geom.Length());
            fOut.SetGeometry(geom.Clone());
            linkLayer.CreateFeature(fOut);
            fOut.Dispose();

            assignedCount++;
            lf2.Dispose();
        }

        Console.WriteLine($"✅ {assignedCount} länkar tilldelades RegionId (inkl. alla attribut).");

        // 🧩 Nodes-lagret (endast OID)
        var nodeLayer = outDs.CreateLayer("Nodes", srs, wkbGeometryType.wkbPoint, null);
        nodeLayer.CreateField(new FieldDefn("OID", FieldType.OFTString), 1);

        foreach (var kvp in nodeCoords)
        {
            var (x, y) = kvp.Value;
            var point = new Geometry(wkbGeometryType.wkbPoint);
            point.AddPoint_2D(x, y);

            var nfOut = new Feature(nodeLayer.GetLayerDefn());
            nfOut.SetField("OID", kvp.Key);
            nfOut.SetGeometry(point);
            nodeLayer.CreateFeature(nfOut);
            nfOut.Dispose();
        }
        Console.WriteLine($"📍 {nodeCoords.Count} noder skrivna till Nodes-lagret.");

        // 💾 Gränslinjer
        var boundaryLayer = outDs.CreateLayer("BoundaryLinks", srs, wkbGeometryType.wkbLineString, null);
        boundaryLayer.CreateField(new FieldDefn("FROM_NODE", FieldType.OFTString), 1);
        boundaryLayer.CreateField(new FieldDefn("TO_NODE", FieldType.OFTString), 1);

        int featureId = 1;
        foreach (var edge in addedEdges)
        {
            var nodesPair = edge.Split('-');
            var from = nodesPair[0];
            var to = nodesPair[1];

            if (!nodeCoords.ContainsKey(from) || !nodeCoords.ContainsKey(to))
                continue;

            var (x1, y1) = nodeCoords[from];
            var (x2, y2) = nodeCoords[to];

            var line = new Geometry(wkbGeometryType.wkbLineString);
            line.AddPoint_2D(x1, y1);
            line.AddPoint_2D(x2, y2);

            var f = new Feature(boundaryLayer.GetLayerDefn());
            f.SetField("FROM_NODE", from);
            f.SetField("TO_NODE", to);
            f.SetGeometry(line);
            boundaryLayer.CreateFeature(f);
            f.Dispose();
            featureId++;
        }
        Console.WriteLine($"💾 {featureId - 1} nya linjer skrivna till BoundaryLinks-lagret.");
        
        // 🧮 Summera Quantity per RegionId
        Console.WriteLine("🧮 Summerar Quantity per RegionId...");
        var quantityByRegion = new Dictionary<int, double>();
        linkLayer.ResetReading();
        Feature qf;
        while ((qf = linkLayer.GetNextFeature()) != null)
        {
            int rid = qf.GetFieldAsInteger("RegionId");
            if (rid <= 0)
            {
                qf.Dispose();
                continue;
            }
            double relativeQty = qf.GetFieldAsDouble("RelativeQty");
            if (!quantityByRegion.ContainsKey(rid)) quantityByRegion[rid] = 0.0;
            quantityByRegion[rid] += relativeQty;
            qf.Dispose();
        }
        Console.WriteLine($"✅ Summerat Quantity för {quantityByRegion.Count} regioner.");


        // 🗺 Regionpolygoner
        var regionLayer = outDs.CreateLayer("RegionPolygons", srs, wkbGeometryType.wkbPolygon, null);
        regionLayer.CreateField(new FieldDefn("RegionId", FieldType.OFTInteger), 1);
        regionLayer.CreateField(new FieldDefn("TotalQuantity", FieldType.OFTReal), 1);

        for (int i = 0; i < polygons.Count; i++)
        {
            var f = new Feature(regionLayer.GetLayerDefn());
            int regionId = i + 1;
            f.SetField("RegionId", regionId);
            f.SetField("TotalQuantity", quantityByRegion.TryGetValue(regionId, out var q) ? q : 0.0);
            f.SetGeometry(polygons[i]);
            regionLayer.CreateFeature(f);
            f.Dispose();
        }

        outDs.Dispose();
        ds.Dispose();

        Console.WriteLine($"🏁 Klart! Sparat i {_outputFile}");
    }
}