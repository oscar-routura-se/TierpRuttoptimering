using OSGeo.OGR;
using OSGeo.OSR;
using System;

namespace D_Common.Gpkg
{
    public class GpkgLayerBuilder
    {
        private readonly DataSource _dataSource;

        public GpkgLayerBuilder(DataSource ds) => _dataSource = ds;

        public GpkgLayerWrapper CreatePointLayer(string name, int epsg)
        {
            var srs = new SpatialReference(null);
            srs.ImportFromEPSG(epsg);

            var layer = _dataSource.CreateLayer(name, srs, wkbGeometryType.wkbPoint, null)
                        ?? throw new Exception("Kunde inte skapa lager.");

            return new GpkgLayerWrapper(layer);
        }
        
        public GpkgLayerWrapper CreateLineLayer(string name, int epsg)
        {
            var srs = new SpatialReference(null);
            srs.ImportFromEPSG(epsg);

            var layer = _dataSource.CreateLayer(name, srs, wkbGeometryType.wkbLineString, null)
                        ?? throw new Exception("Kunde inte skapa line-lager.");

            return new GpkgLayerWrapper(layer);
        }

    }
}