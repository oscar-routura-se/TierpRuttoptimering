using MaxRev.Gdal.Core;
using OSGeo.GDAL;
using OSGeo.OGR;

namespace D_Common.Helpers;

public static class GdalConfiguration
{
    private static bool configuredOgr = false;
    private static bool configuredGdal = false;

    public static void ConfigureOgr()
    {
        if (configuredOgr) return;
        Ogr.RegisterAll();
        configuredOgr = true;
    }

    public static void ConfigureGdal()
    {
        if (configuredGdal) return;
        Gdal.AllRegister();
        configuredGdal = true;
    }

    public static void ConfigureProj()
    {
        // Sätter upp PROJ-databasen och miljövägar
        GdalBase.ConfigureAll();
    }
    
    public static void ConfigureAll()
    {
        if (!configuredGdal)
        {
            Gdal.AllRegister();
            configuredGdal = true;
        }

        if (!configuredOgr)
        {
            Ogr.RegisterAll();
            configuredOgr = true;
        }

        // Detta är NYCKELN – PROJ initiering
        GdalBase.ConfigureAll();
    }
}