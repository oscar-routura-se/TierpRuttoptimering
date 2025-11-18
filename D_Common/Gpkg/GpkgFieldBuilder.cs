using OSGeo.OGR;

namespace D_Common.Gpkg
{
    public class GpkgFieldBuilder
    {
        private readonly Layer _layer;

        public GpkgFieldBuilder(Layer layer) => _layer = layer;

        public void AddInt(string name) =>
            _layer.CreateField(new FieldDefn(name, FieldType.OFTInteger), 1);

        public void AddText(string name) =>
            _layer.CreateField(new FieldDefn(name, FieldType.OFTString), 1);

        public void AddReal(string name) =>
            _layer.CreateField(new FieldDefn(name, FieldType.OFTReal), 1);
    }
}