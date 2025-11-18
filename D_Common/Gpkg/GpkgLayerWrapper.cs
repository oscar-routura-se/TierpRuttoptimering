using OSGeo.OGR;
using System;

namespace D_Common.Gpkg
{
    public class GpkgLayerWrapper
    {
        public Layer Layer { get; }
        public GpkgFieldBuilder Fields { get; }
        public GpkgFeatureWriter Features { get; }

        public GpkgLayerWrapper(Layer layer)
        {
            Layer = layer;
            Fields = new GpkgFieldBuilder(layer);
            Features = new GpkgFeatureWriter(layer);
        }
    }
}