// namespace Infrastructure.Helpers;
//
// public static class GdalConfiguration
// {
//     private static bool configuredOgr = false;
//     private static bool configuredGdal = false;
//
//     public static void ConfigureOgr()
//     {
//         if (configuredOgr) return;
//         Ogr.RegisterAll();
//         configuredOgr = true;
//     }
//
//     public static void ConfigureGdal()
//     {
//         if (configuredGdal) return;
//         Gdal.AllRegister();
//         configuredGdal = true;
//     }
// }