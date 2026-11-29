using System.Collections;

namespace Routeables.Abstraction;

/// <summary>The parameters of a view as a name and value bag. A property of this type on a view receives all of them (see property injection).</summary>
/// <remarks>A dictionary by its interfaces only: what it promises is <see cref="IDictionary{TKey, TValue}"/>, not the members of one implementation.</remarks>
public sealed class RouteableParameters : IDictionary<string, object?>, IReadOnlyDictionary<string, object?>
{
    private readonly Dictionary<string, object?> _values = [];

    /// <summary>The value of a name. Reading a name that is not there throws <see cref="KeyNotFoundException"/>; writing adds or replaces.</summary>
    /// <param name="key">The name of the parameter.</param>
    public object? this[string key]
    {
        get => _values[key];
        set => _values[key] = value;
    }

    /// <summary>The number of parameters.</summary>
    public int Count => _values.Count;

    /// <summary>The names.</summary>
    public ICollection<string> Keys => _values.Keys;

    /// <summary>The values.</summary>
    public ICollection<object?> Values => _values.Values;

    /// <summary>Adds a parameter; throws <see cref="ArgumentException"/> when the name is already there.</summary>
    /// <param name="key">The name of the parameter.</param>
    /// <param name="value">Its value.</param>
    public void Add(string key, object? value) => _values.Add(key, value);

    /// <summary>Whether a parameter has this name.</summary>
    /// <param name="key">The name of the parameter.</param>
    public bool ContainsKey(string key) => _values.ContainsKey(key);

    /// <summary>Removes a parameter; <see langword="false"/> when the name was not there.</summary>
    /// <param name="key">The name of the parameter.</param>
    public bool Remove(string key) => _values.Remove(key);

    /// <summary>Reads the value of a name without throwing.</summary>
    /// <param name="key">The name of the parameter.</param>
    /// <param name="value">The value, or <see langword="null"/> when the name is not there.</param>
    public bool TryGetValue(string key, out object? value) => _values.TryGetValue(key, out value);

    /// <summary>Removes every parameter.</summary>
    public void Clear() => _values.Clear();

    /// <summary>Enumerates the parameters.</summary>
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => _values.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    IEnumerable<string> IReadOnlyDictionary<string, object?>.Keys => _values.Keys;

    IEnumerable<object?> IReadOnlyDictionary<string, object?>.Values => _values.Values;

    bool ICollection<KeyValuePair<string, object?>>.IsReadOnly => false;

    void ICollection<KeyValuePair<string, object?>>.Add(KeyValuePair<string, object?> item) => _values.Add(item.Key, item.Value);

    bool ICollection<KeyValuePair<string, object?>>.Contains(KeyValuePair<string, object?> item) => ((ICollection<KeyValuePair<string, object?>>)_values).Contains(item);

    void ICollection<KeyValuePair<string, object?>>.CopyTo(KeyValuePair<string, object?>[] array, int arrayIndex) => ((ICollection<KeyValuePair<string, object?>>)_values).CopyTo(array, arrayIndex);

    bool ICollection<KeyValuePair<string, object?>>.Remove(KeyValuePair<string, object?> item) => ((ICollection<KeyValuePair<string, object?>>)_values).Remove(item);
}
