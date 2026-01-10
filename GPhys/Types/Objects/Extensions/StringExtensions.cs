using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Objects.Extensions
{
    public static class StringExtensions
    {
        public static bool isCloseTo(this string str, string other, int maxDistance)
        {
            if (str == null || other == null) return false;
            return ComputeLevenshteinDistance(str, other) <= maxDistance;
        }

        public static int ComputeDistance(this string str, string other)
        {
            if (str == null || other == null) return int.MaxValue;
            return ComputeLevenshteinDistance(str, other);
        }

        private static int ComputeLevenshteinDistance(string s, string t)
        {
            int n = s.Length;
            int m = t.Length;
            int[,] d = new int[n + 1, m + 1];
            if (n == 0) return m;
            if (m == 0) return n;
            for (int i = 0; i <= n; d[i, 0] = i++) ;
            for (int j = 0; j <= m; d[0, j] = j++) ;
            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= m; j++)
                {
                    int cost = (t[j - 1] == s[i - 1]) ? 0 : 1;
                    d[i, j] = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + cost);
                }
            }
            return d[n, m];
        }
    }
}