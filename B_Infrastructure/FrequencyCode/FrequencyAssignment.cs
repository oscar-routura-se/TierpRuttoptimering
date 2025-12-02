
using D_Common.Entities;

namespace B_Infrastructure.FrequencyCode
{
    public static class FrequencyAssignment
    {
        /*
         * Kluster 1–5
         *  H411 för subkluster 1 i huvudkluster 1
         *  H421 för subkluster 2 i huvudkluster 1
         *  H431 för subkluster 3 i huvudkluster 1
         *  H441 för subkluster 4 i huvudkluster 1
         *
         *  H412 för subkluster 1 i huvudkluster 2
         *  H422 för subkluster 2 i huvudkluster 2
         *  H432 för subkluster 3 i huvudkluster 2
         *  H442 för subkluster 4 i huvudkluster 2
         * ...
         * 
         * Kluster 6–10
         *  Får samma kodmönster som kluster 1–5:
         */

        public static void TilldelaFrekvenskoder(List<Link> länkar)
        {
            if (länkar == null || länkar.Count == 0)
                return;

            foreach (var länk in länkar)
            {
                // Säkerställ att vi alltid har giltiga värden
                int huvudklusterId = Math.Max(1, länk.ClusterId ?? 1);        // minst 1
                int subklusterId   = Math.Clamp(länk.Subcluster ?? 1, 1, 4);  // 1..4

                // Normalisera huvudkluster till intervall 1–5 (1–5, 6–10, 11–15, ...)
                int normaliseratHuvudkluster = ((huvudklusterId - 1) % 5) + 1; // 1..5

                // Bygg frekvenskod enligt H4{subkluster}{normaliseratHuvudkluster}
                string frekvenskod = $"H4{subklusterId}{normaliseratHuvudkluster}";

                länk.Frequency = frekvenskod;
            }
        }
    }
}