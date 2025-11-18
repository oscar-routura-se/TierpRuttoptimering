using D_Common.Helpers;
using System;
using System.Collections.Generic;
using Infrastructure.Helpers;
using MaxRev.Gdal.Core;
using OSGeo.GDAL;
using OSGeo.OGR;

namespace A_Infrastructure.DataPreperation.SopkarlToVagnatverk
{
    
    public class AssignLinkToSopkarl
    {
        private readonly string _suGpkgPath = FilePathHelper.GetPathFromProjectRoot(
            "A_Infrastructure/Files/TempFiles/Gpkg/Sopkarl.gpkg"
        );

        private readonly string _rnGpkgPath = FilePathHelper.GetPathFromProjectRoot(
            "A_Infrastructure/Files/TempFiles/Gpkg/TierpRefnat_Ready.gpkg"
        );

        // Buffer i meter runt punkten för snabb filtrering
        private readonly double _bufferRadius = 100.0;

        public void Join()
        {
            // Öppna SU GeoPackage
            using var suDs = Ogr.Open(_suGpkgPath, 1); // 1 = read/write
            if (suDs == null)
                throw new Exception($"Kunde inte öppna SU GeoPackage: {_suGpkgPath}");

            var suLayer = suDs.GetLayerByIndex(0);
            if (suLayer == null)
                throw new Exception("SU-lager saknas i GeoPackage.");

            // Lägg till LinkID-fält om det saknas
            if (suLayer.GetLayerDefn().GetFieldIndex("LINKSEQUENCE_OID") == -1)
            {
                var field = new FieldDefn("LINKSEQUENCE_OID", FieldType.OFTString);
                field.SetWidth(20);
                suLayer.CreateField(field, 1);
            }

            // Öppna RN GeoPackage
            using var rnDs = Ogr.Open(_rnGpkgPath, 0); // read-only
            if (rnDs == null)
                throw new Exception($"Kunde inte öppna RN GeoPackage: {_rnGpkgPath}");

            var rnLayer = rnDs.GetLayerByName("Links");
            if (rnLayer == null)
                throw new Exception("RN-lager 'Links' saknas i GeoPackage.");

            // Läs in RN-länkar
            var rnFeatures = new List<(Geometry geom, string linkId, int hastighet)>();
            rnLayer.ResetReading();
            Feature rnFeat;
            while ((rnFeat = rnLayer.GetNextFeature()) != null)
            {
                var geom = rnFeat.GetGeometryRef();
                if (geom != null)
                {
                    string linkId = rnFeat.GetFieldAsString("LINKSEQUENCE_OID");
                    int hastighet = rnFeat.GetFieldAsInteger("Hastighet");

                    rnFeatures.Add((geom.Clone(), linkId, hastighet));
                }
                rnFeat.Dispose();
            }

            // Gå igenom SU-features
            suLayer.ResetReading();
            Feature suFeat;
            int counter = 0;

            while ((suFeat = suLayer.GetNextFeature()) != null)
            {
                var suGeom = suFeat.GetGeometryRef();
                if (suGeom == null)
                {
                    suFeat.Dispose();
                    continue;
                }

                // Skapa buffer runt punkten
                var bufferGeom = suGeom.Buffer(_bufferRadius, 8);

                string nearestLinkId = "-1";
                double minDist = double.MaxValue;

                // Försök hitta närmaste tillåtna länk inom bufferten
                foreach (var (rnGeom, linkId, hastighet) in rnFeatures)
                {
                    if (hastighet == 1 || hastighet == 100 || hastighet == 110 || hastighet == 120)
                        continue;

                    if (!bufferGeom.Intersects(rnGeom))
                        continue;

                    double dist = suGeom.Distance(rnGeom);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        nearestLinkId = linkId;
                    }
                }

                bufferGeom.Dispose();

                // Om vi inte hittade någon inom bufferten → välj närmaste tillåtna i hela nätet
                if (nearestLinkId == "-1")
                {
                    minDist = double.MaxValue;
                    foreach (var (rnGeom, linkId, hastighet) in rnFeatures)
                    {
                        if (hastighet == 1 || hastighet == 100 || hastighet == 110 || hastighet == 120)
                            continue;

                        double dist = suGeom.Distance(rnGeom);
                        if (dist < minDist)
                        {
                            minDist = dist;
                            nearestLinkId = linkId;
                        }
                    }
                }

                suFeat.SetField("LINKSEQUENCE_OID", nearestLinkId);
                suLayer.SetFeature(suFeat);
                suFeat.Dispose();

                counter++;
                if (counter % 1000 == 0)
                    Console.WriteLine($"✅ Processat {counter} SU-punkter...");
            }

            // Rensa RN-geometrier
            foreach (var (geom, _, _) in rnFeatures)
                geom.Dispose();

            suDs.Dispose();
            rnDs.Dispose();

            Console.WriteLine("✅ Sopkarl har nu LINKSEQUENCE_OID kopplat till närmaste tillåtna RN-linje.");
        }
    }
}