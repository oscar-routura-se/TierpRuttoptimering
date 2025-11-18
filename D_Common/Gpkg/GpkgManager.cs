using OSGeo.OGR;
using OSGeo.OSR;
using System;
using System.Collections.Generic;
using D_Common.Helpers;

namespace D_Common.Gpkg
{
    public class GpkgManager : IDisposable
    {
        private readonly Driver _driver;
        private readonly DataSource _dataSource;

        public GpkgManager(string gpkgPath, bool overwrite = true)
        {
            GdalConfiguration.ConfigureGdal();
            GdalConfiguration.ConfigureOgr();
            
            if (overwrite && File.Exists(gpkgPath))
                File.Delete(gpkgPath);

            _driver = Ogr.GetDriverByName("GPKG")
                      ?? throw new Exception("GPKG-driver saknas.");

            _dataSource = _driver.CreateDataSource(gpkgPath, null)
                          ?? throw new Exception("Kunde inte skapa GeoPackage.");

            Layers = new GpkgLayerBuilder(_dataSource);
        }

        public GpkgLayerBuilder Layers { get; }

        public void Save() => _dataSource.SyncToDisk();

        public void Dispose() => _dataSource.Dispose();
    }
}