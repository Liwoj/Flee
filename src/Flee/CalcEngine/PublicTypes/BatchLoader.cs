// Original Flee notice from Lib/CalcEngine/PublicTypes/BatchLoader.vb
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

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Flee.CalcEngine.InternalTypes;
using Flee.ExpressionElements.Base;
using Flee.InternalTypes;
using Flee.PublicTypes;

namespace Flee.CalcEngine.PublicTypes;

/// <summary>Collects expressions in any order for <see cref="CalculationEngine.BatchLoad"/>.</summary>
/// <remarks>
/// Synchronize access to the batch loader. It retains the contexts passed to <see cref="Add"/>,
/// so keep them unchanged until <see cref="CalculationEngine.BatchLoad"/> completes.
/// </remarks>
public sealed class BatchLoader
{
    private readonly IDictionary<string, BatchLoadInfo> _nameInfoMap;

    private readonly DependencyManager<string> _dependencies;

    internal BatchLoader()
    {
        _nameInfoMap = new Dictionary<string, BatchLoadInfo>(StringComparer.OrdinalIgnoreCase);
        _dependencies = new DependencyManager<string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Parses an expression to discover dependencies and queues it for later compilation.</summary>
    /// <param name="atomName">A unique, case-insensitive name for the expression.</param>
    /// <param name="expression">The expression text, which may reference names added later.</param>
    /// <param name="context">The context used for dependency discovery and subsequent compilation.</param>
    /// <exception cref="ArgumentException">The batch already contains this name.</exception>
    /// <exception cref="ExpressionCompileException">The expression could not be parsed.</exception>
    /// <remarks>When trimming, preserve owner and imported fields and properties used during dependency discovery.</remarks>
    [RequiresUnreferencedCode(CompilationRequirements.Dependencies)]
    public void Add(string atomName, string expression, ExpressionContext context)
    {
        Utility.AssertNotNull(atomName, nameof(atomName));
        Utility.AssertNotNull(expression, nameof(expression));
        Utility.AssertNotNull(context, nameof(context));

        if (_nameInfoMap.ContainsKey(atomName))
        {
            throw new ArgumentException($"An expression already exists at '{atomName}'", nameof(atomName));
        }

        ICollection<string> references = GetReferences(expression, context);

        var info = new BatchLoadInfo(atomName, expression, context);
        _nameInfoMap.Add(atomName, info);
        _dependencies.AddTail(atomName);

        foreach (string reference in references)
        {
            _dependencies.AddTail(reference);
            _dependencies.AddDepedency(reference, atomName);
        }
    }

    /// <summary>Checks whether the batch includes an expression with the given name.</summary>
    /// <param name="atomName">The name to look up, ignoring case.</param>
    /// <returns>True if an expression was added under that name.</returns>
    public bool Contains(string atomName)
    {
        return _nameInfoMap.ContainsKey(atomName);
    }

    internal BatchLoadInfo[] GetBachInfos()
    {
        string[] tails = _dependencies.GetTails();
        DependencyManager<string> dependencies = _dependencies.CloneDependents(tails);
        Queue<string> sources = dependencies.GetSources(tails);

        IList<string> result = dependencies.TopologicalSort(sources);

        var infos = new List<BatchLoadInfo>(result.Count);

        for (int i = 0; i <= result.Count - 1; i++)
        {
            if (_nameInfoMap.TryGetValue(result[i], out BatchLoadInfo? info))
            {
                infos.Add(info);
            }
        }

        return infos.ToArray();
    }

    [RequiresUnreferencedCode(CompilationRequirements.Dependencies)]
    private ICollection<string> GetReferences(string expression, ExpressionContext context)
    {
        ICollection<string> identifiers = context.ParseIdentifiers(expression, context);
        var references = new List<string>(identifiers.Count);
        Type ownerType = context.ExpressionOwner.GetType();

        foreach (string identifier in identifiers)
        {
            if (IsResolvableIdentifier(identifier, context, ownerType))
            {
                continue;
            }

            references.Add(identifier);
        }

        return references;
    }

    [RequiresUnreferencedCode(CompilationRequirements.Dependencies)]
    private static bool IsResolvableIdentifier(string identifier, ExpressionContext context, Type ownerType)
    {
        MemberInfo[] ownerMembers = ownerType.FindMembers(
            MemberTypes.Field | MemberTypes.Property,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static,
            context.Options.MemberFilter,
            identifier);
        foreach (MemberInfo member in ownerMembers)
        {
            if (MemberElement.IsMemberAccessible(member, context.Options, ownerType))
            {
                return true;
            }
        }

        MemberInfo[] rootMembers = context.Imports.RootImport.FindMembers(
            identifier,
            MemberTypes.Field | MemberTypes.Property);
        foreach (MemberInfo member in rootMembers)
        {
            if (MemberElement.IsMemberAccessible(member, context.Options, ownerType))
            {
                return true;
            }
        }

        return context.Variables.TryResolveDynamicVariableType(identifier, out _);
    }
}
