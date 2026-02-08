using System;
using System.Collections.Generic;

public static class EnumerableExtensions
{
    public static HashSet<T> ToHashSet<T>(
        this IEnumerable<T> source)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        return new HashSet<T>(source);
    }

    public static HashSet<T> ToHashSet<T>(
        this IEnumerable<T> source,
        IEqualityComparer<T> comparer)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        return new HashSet<T>(source, comparer);
    }
}