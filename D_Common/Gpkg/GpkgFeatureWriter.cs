using OSGeo.OGR;

namespace D_Common.Gpkg
{
    public class GpkgFeatureWriter
    {
        private readonly Layer _layer;
        private readonly FeatureDefn _def;

        public GpkgFeatureWriter(Layer layer)
        {
            _layer = layer;
            _def = layer.GetLayerDefn();
        }

        public void AddPoint(double x, double y, object attributes)
        {
            using var feat = new Feature(_def);

            // Attribut från anonym / DTO / record
            foreach (var prop in attributes.GetType().GetProperties())
            {
                var name = prop.Name;
                var val = prop.GetValue(attributes);

                if (val is int i) feat.SetField(name, i);
                else if (val is double d) feat.SetField(name, d);
                else feat.SetField(name, val?.ToString());
            }

            using var geom = new Geometry(wkbGeometryType.wkbPoint);
            geom.AddPoint_2D(x, y);

            feat.SetGeometry(geom);

            if (_layer.CreateFeature(feat) != 0)
                throw new Exception("Misslyckades skapa feature.");
        }
        
        public void AddLine(List<(double X, double Y)> coords, object attributes)
        {
            using var feat = new Feature(_def);

            // Attribut från anonym typ / DTO
            foreach (var prop in attributes.GetType().GetProperties())
            {
                var name = prop.Name;
                var val = prop.GetValue(attributes);

                if (val is int i) feat.SetField(name, i);
                else if (val is double d) feat.SetField(name, d);
                else feat.SetField(name, val?.ToString());
            }

            using var geom = new Geometry(wkbGeometryType.wkbLineString);
            foreach (var (x, y) in coords)
                geom.AddPoint_2D(x, y);

            feat.SetGeometry(geom);

            if (_layer.CreateFeature(feat) != 0)
                throw new Exception("Misslyckades skapa feature.");
        }

    }
}