// Original Flee notice from Lib/CalcEngine/InternalTypes/DependencyManager.vb
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public License
// as published by the Free Software Foundation; either version 2.1
// of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free
// Software Foundation, Inc., 59 Temple Place, Suite 330, Boston,
// MA 02111-1307, USA.
//
// Flee - Fast Lightweight Expression Evaluator
// Copyright © 2007 Eugene Ciloci

// C# port in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

using Flee.CalcEngine.PublicTypes;

namespace Flee.CalcEngine.InternalTypes;

/// <summary>
/// Keeps track of our dependencies
/// </summary>
/// <typeparam name="T"></typeparam>
internal class DependencyManager<T>
    where T : notnull
{
    /// <summary>
    /// Map of a node and the nodes that depend on it
    /// </summary>
    private readonly Dictionary<T, Dictionary<T, object?>> _dependentsMap;

    private readonly IEqualityComparer<T> _equalityComparer;

    /// <summary>
    /// Map of a node and the number of nodes that point to it
    /// </summary>
    private readonly Dictionary<T, int> _precedentsMap;

    public DependencyManager(IEqualityComparer<T> comparer)
    {
        _equalityComparer = comparer;
        _dependentsMap = new Dictionary<T, Dictionary<T, object?>>(_equalityComparer);
        _precedentsMap = new Dictionary<T, int>(_equalityComparer);
    }

    private Dictionary<T, object?> CreateInnerDictionary()
    {
        return new Dictionary<T, object?>(_equalityComparer);
    }

    private Dictionary<T, object?>? GetInnerDictionary(T tail)
    {
        _dependentsMap.TryGetValue(tail, out Dictionary<T, object?>? value);
        return value;
    }

    // Mutations and direct queries require a tail registered by AddTail.
    // Keep the original lookup so a missing tail still fails on dereference.
    private Dictionary<T, object?> GetRegisteredDependents(T tail) => GetInnerDictionary(tail)!;

    // Create a dependency list with only the dependents of the given tails
    public DependencyManager<T> CloneDependents(T[] tails)
    {
        IDictionary<T, object?> seenNodes = CreateInnerDictionary();
        var copy = new DependencyManager<T>(_equalityComparer);
        var stack = new Stack<T>();

        foreach (T tail in tails)
        {
            stack.Push(tail);
        }

        while (stack.Count > 0)
        {
            T current = stack.Pop();
            if (seenNodes.ContainsKey(current))
            {
                continue;
            }

            seenNodes.Add(current, null);
            copy.AddTail(current);

            IDictionary<T, object?>? innerDict = GetInnerDictionary(current);
            if (innerDict == null)
            {
                continue;
            }

            foreach (T head in innerDict.Keys)
            {
                copy.AddDepedency(current, head);
                if (!seenNodes.ContainsKey(head))
                {
                    stack.Push(head);
                }
            }
        }

        return copy;
    }

    public bool HasDependency(T tail, T head)
    {
        IDictionary<T, object?>? innerDict = GetInnerDictionary(tail);
        return innerDict != null && innerDict.ContainsKey(head);
    }

    public T[] GetTails()
    {
        var arr = new T[_dependentsMap.Keys.Count];
        _dependentsMap.Keys.CopyTo(arr, 0);
        return arr;
    }

    public void Clear()
    {
        _dependentsMap.Clear();
        _precedentsMap.Clear();
    }

    public void ReplaceDependency(T old, T replaceWith)
    {
        Dictionary<T, object?> value = _dependentsMap[old];

        _dependentsMap.Remove(old);
        _dependentsMap.Add(replaceWith, value);

        foreach (Dictionary<T, object?> innerDict in _dependentsMap.Values)
        {
            if (innerDict.ContainsKey(old) == true)
            {
                innerDict.Remove(old);
                innerDict.Add(replaceWith, null);
            }
        }
    }

    public void AddTail(T tail)
    {
        if (_dependentsMap.ContainsKey(tail) == false)
        {
            _dependentsMap.Add(tail, CreateInnerDictionary());
        }
    }

    public void AddDepedency(T tail, T head)
    {
        IDictionary<T, object?> innerDict = GetRegisteredDependents(tail);

        if (innerDict.ContainsKey(head) == false)
        {
            innerDict.Add(head, head);
            AddPrecedent(head);
        }
    }

    public void RemoveDependency(T tail, T head)
    {
        IDictionary<T, object?> innerDict = GetRegisteredDependents(tail);
        RemoveHead(head, innerDict);
    }

    private void RemoveHead(T head, IDictionary<T, object?> dict)
    {
        if (dict.Remove(head) == true)
        {
            RemovePrecedent(head);
        }
    }

    public void Remove(T[] tails)
    {
        foreach (Dictionary<T, object?> innerDict in _dependentsMap.Values)
        {
            foreach (T tail in tails)
            {
                RemoveHead(tail, innerDict);
            }
        }

        foreach (T tail in tails)
        {
            _dependentsMap.Remove(tail);
        }
    }

    public void GetDirectDependents(T tail, List<T> dest)
    {
        Dictionary<T, object?> innerDict = GetRegisteredDependents(tail);
        dest.AddRange(innerDict.Keys);
    }

    public T[] GetDependents(T tail)
    {
        Dictionary<T, object?> dependents = CreateInnerDictionary();
        var stack = new Stack<T>();
        stack.Push(tail);

        while (stack.Count > 0)
        {
            T current = stack.Pop();
            if (dependents.ContainsKey(current))
            {
                continue;
            }

            dependents.Add(current, null);
            Dictionary<T, object?>? directDependents = GetInnerDictionary(current);
            if (directDependents == null)
            {
                continue;
            }

            foreach (T pair in directDependents.Keys)
            {
                if (!dependents.ContainsKey(pair))
                {
                    stack.Push(pair);
                }
            }
        }

        var arr = new T[dependents.Count];
        dependents.Keys.CopyTo(arr, 0);
        return arr;
    }

    public void GetDirectPrecedents(T head, IList<T> dest)
    {
        foreach (T tail in _dependentsMap.Keys)
        {
            Dictionary<T, object?> innerDict = GetRegisteredDependents(tail);
            if (innerDict.ContainsKey(head) == true)
            {
                dest.Add(tail);
            }
        }
    }

    private void AddPrecedent(T head)
    {
        int count = 0;
        _precedentsMap.TryGetValue(head, out count);
        _precedentsMap[head] = count + 1;
    }

    private void RemovePrecedent(T head)
    {
        int count = _precedentsMap[head] - 1;

        if (count == 0)
        {
            _precedentsMap.Remove(head);
        }
        else
        {
            _precedentsMap[head] = count;
        }
    }

    public bool HasPrecedents(T head)
    {
        return _precedentsMap.ContainsKey(head);
    }

    public bool HasDependents(T tail)
    {
        Dictionary<T, object?> innerDict = GetRegisteredDependents(tail);
        return innerDict.Count > 0;
    }

    private string FormatValues(ICollection<T> values)
    {
        string?[] strings = new string?[values.Count];
        var keys = new T[values.Count];
        values.CopyTo(keys, 0);

        for (int i = 0; i <= keys.Length - 1; i++)
        {
            strings[i] = keys[i].ToString();
        }

        if (strings.Length == 0)
        {
            return "<empty>";
        }
        else
        {
            return string.Join(",", strings);
        }
    }

    /// <summary>
    ///  Add all nodes that don't have any incoming edges into a queue
    /// </summary>
    /// <param name="rootTails"></param>
    /// <returns></returns>
    public Queue<T> GetSources(T[] rootTails)
    {
        var q = new Queue<T>();
        var seen = new HashSet<T>(_equalityComparer);

        foreach (T rootTail in rootTails)
        {
            if (HasPrecedents(rootTail) == false && seen.Add(rootTail))
            {
                q.Enqueue(rootTail);
            }
        }

        return q;
    }

    public IList<T> TopologicalSort(Queue<T> sources)
    {
        IList<T> output = new List<T>();
        var directDependents = new List<T>();

        while (sources.Count > 0)
        {
            T n = sources.Dequeue();
            output.Add(n);

            directDependents.Clear();
            GetDirectDependents(n, directDependents);

            foreach (T m in directDependents)
            {
                RemoveDependency(n, m);

                if (HasPrecedents(m) == false)
                {
                    sources.Enqueue(m);
                }
            }
        }

        if (output.Count != Count)
        {
            throw new CircularReferenceException();
        }

        return output;
    }

#if DEBUG
    public string Precedents
    {
        get
        {
            var list = new List<string>();

            foreach (KeyValuePair<T, int> pair in _precedentsMap)
            {
                list.Add(pair.ToString());
            }

            return string.Join(System.Environment.NewLine, list.ToArray());
        }
    }
#endif

    public string DependencyGraph
    {
        get
        {
            string[] lines = new string[_dependentsMap.Count];
            int index = 0;

            foreach (KeyValuePair<T, Dictionary<T, object?>> pair in _dependentsMap)
            {
                T key = pair.Key;
                string s = FormatValues(pair.Value.Keys);
                lines[index] = $"{key} -> {s}";
                index += 1;
            }

            return string.Join(System.Environment.NewLine, lines);
        }
    }

    public int Count => _dependentsMap.Count;
}
