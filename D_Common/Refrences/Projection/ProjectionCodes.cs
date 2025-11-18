namespace D_Common.Refrences.Projection
{
    public static class ProjectionCodes
    {
        private static readonly Dictionary<string, int> _lookup =
            new(StringComparer.OrdinalIgnoreCase)
            {
                { "Tierp", 3011 },
            };

        /// <summary>
        /// Hämtar EPSG-kod som int.
        /// Kastar exception om den inte finns.
        /// </summary>
        public static int Get(string name)
        {
            if (_lookup.TryGetValue(name, out var epsg))
                return epsg;

            throw new KeyNotFoundException($"Ingen projektion definierad för: {name}");
        }

        /// <summary>
        /// Försöker hämta EPSG-kod som int utan att kasta exception.
        /// </summary>
        public static bool TryGet(string name, out int epsg) =>
            _lookup.TryGetValue(name, out epsg);
    }
}