// Original Flee notice from Lib/CalcEngine/PublicTypes/CalculationEngine.vb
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

using System.Reflection.Emit;
using System.Reflection;
using Flee.CalcEngine.InternalTypes;
using Flee.InternalTypes;
using Flee.PublicTypes;

namespace Flee.CalcEngine.PublicTypes
{
    /// <summary>Compiles named expressions, tracks dependencies and caches evaluation results.</summary>
    /// <remarks>
    /// Expressions can refer to previously added expressions by name. After changing inputs, call
    /// <see cref="Recalculate"/> to refresh affected results.
    /// <para>
    /// The engine does not synchronize access to its dependency graph or cached results. Synchronize
    /// graph changes, event subscription changes, input updates and recalculation with all other
    /// access to the engine. This includes evaluating expressions returned by <see cref="GetExpression"/>
    /// or their clones when they read cached results.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// var context = new ExpressionContext();
    /// context.Variables["quantity"] = 2;
    /// var engine = new CalculationEngine();
    /// engine.Add("subtotal", "quantity * 10", context);
    /// engine.Add("total", "subtotal + 5", context);
    /// int first = engine.GetResult&lt;int&gt;("total"); // 25
    /// context.Variables["quantity"] = 3;
    /// engine.Recalculate("subtotal");
    /// int second = engine.GetResult&lt;int&gt;("total"); // 35
    /// </code>
    /// </example>
    public class CalculationEngine
    {
        #region "Fields"
        private readonly DependencyManager<ExpressionResultPair> _myDependencies;
        /// <summary>
        /// Map of name to node
        /// </summary>
        private readonly Dictionary<string, ExpressionResultPair> _myNameNodeMap;
        #endregion

        #region "Events"

        /// <summary>Occurs after <see cref="Recalculate"/> updates each expression's cached result.</summary>
        /// <remarks>The event data is reused. Copy any values you need before the handler returns.</remarks>
        public event EventHandler<NodeEventArgs> NodeRecalculated;
        #endregion

        #region "Constructor"

        /// <summary>Creates an empty calculation engine with case-insensitive expression names.</summary>
        public CalculationEngine()
        {
            _myDependencies = new DependencyManager<ExpressionResultPair>(new PairEqualityComparer());
            _myNameNodeMap = new Dictionary<string, ExpressionResultPair>(StringComparer.OrdinalIgnoreCase);
        }
        #endregion

        #region "Methods - Private"
        private void AddTemporaryHead(string headName)
        {
            GenericExpressionResultPair<int> pair = new GenericExpressionResultPair<int>();
            pair.SetName(headName);

            if (_myNameNodeMap.ContainsKey(headName) == false)
            {
                _myDependencies.AddTail(pair);
                _myNameNodeMap.Add(headName, pair);
            }
            else
            {
                throw new ArgumentException($"An expression already exists at '{headName}'");
            }
        }

        private void DoBatchLoadAdd(BatchLoadInfo info)
        {
            try
            {
                this.Add(info.Name, info.ExpressionText, info.Context);
            }
            catch (ExpressionCompileException ex)
            {
                this.Clear();
                throw new BatchLoadCompileException(info.Name, info.ExpressionText, ex);
            }
            catch
            {
                this.Clear();
                throw;
            }
        }

        private ExpressionResultPair GetTail(string tailName)
        {
            Utility.AssertNotNull(tailName, "name");
            ExpressionResultPair pair = null;
            _myNameNodeMap.TryGetValue(tailName, out pair);
            return pair;
        }

        private ExpressionResultPair GetTailWithValidate(string tailName)
        {
            Utility.AssertNotNull(tailName, "name");
            ExpressionResultPair pair = this.GetTail(tailName);

            if (pair == null)
            {
                throw new ArgumentException($"No expression is associated with the name '{tailName}'");
            }
            else
            {
                return pair;
            }
        }

        private string[] GetNames(IList<ExpressionResultPair> pairs)
        {
            string[] names = new string[pairs.Count];

            for (int i = 0; i <= names.Length - 1; i++)
            {
                names[i] = pairs[i].Name;
            }

            return names;
        }

        private ExpressionResultPair[] GetRootTails(string[] roots)
        {
            Utility.AssertNotNull(roots, "roots");

            // No roots supplied so get everything
            if (roots.Length == 0)
            {
                return _myDependencies.GetTails();
            }

            // Get the tail for each name
            ExpressionResultPair[] arr = new ExpressionResultPair[roots.Length];

            for (int i = 0; i <= arr.Length - 1; i++)
            {
                arr[i] = this.GetTailWithValidate(roots[i]);
            }

            return arr;
        }

        #endregion

        #region "Methods - Internal"

        internal void FixTemporaryHead(IDynamicExpression expression, ExpressionContext context, Type resultType)
        {
            Type pairType = typeof(GenericExpressionResultPair<>);
            pairType = pairType.MakeGenericType(resultType);

            ExpressionResultPair pair = (ExpressionResultPair)Activator.CreateInstance(pairType);
            string headName = context.CalcEngineExpressionName;
            pair.SetName(headName);
            pair.SetExpression(expression);

            ExpressionResultPair oldPair = _myNameNodeMap[headName];
            _myDependencies.ReplaceDependency(oldPair, pair);
            _myNameNodeMap[headName] = pair;

            if (!object.ReferenceEquals(resultType, typeof(int)) && _myDependencies.HasDependency(pair, pair))
            {
                throw new CircularReferenceException(headName);
            }

            // Let the pair store the result of its expression
            pair.Recalculate();
        }

        /// <summary>
        /// Called by an expression when it references another expression in the engine
        /// </summary>
        /// <param name="tailName"></param>
        /// <param name="context"></param>
        internal void AddDependency(string tailName, ExpressionContext context)
        {
            ExpressionResultPair actualTail = this.GetTail(tailName);
            string headName = context.CalcEngineExpressionName;
            ExpressionResultPair actualHead = this.GetTail(headName);

            // An expression could depend on the same reference more than once (ie: "a + a * a")
            _myDependencies.AddDepedency(actualTail, actualHead);
        }

        internal Type ResolveTailType(string tailName)
        {
            ExpressionResultPair actualTail = this.GetTail(tailName);
            return actualTail.ResultType;
        }

        internal bool HasTail(string tailName)
        {
            return _myNameNodeMap.ContainsKey(tailName);
        }

        internal void EmitLoad(string tailName, FleeILGenerator ilg)
        {
            PropertyInfo pi = typeof(ExpressionContext).GetProperty("CalculationEngine");
            ilg.Emit(OpCodes.Callvirt, pi.GetGetMethod());

            // Load the tail
            MemberInfo[] methods = typeof(CalculationEngine).FindMembers(MemberTypes.Method, BindingFlags.Instance | BindingFlags.Public, Type.FilterNameIgnoreCase, "GetResult");
            MethodInfo mi = null;

            foreach (MethodInfo method in methods)
            {
                if (method.IsGenericMethod == true)
                {
                    mi = method;
                    break; // TODO: might not be correct. Was : Exit For
                }
            }

            Type resultType = this.ResolveTailType(tailName);

            mi = mi.MakeGenericMethod(resultType);

            ilg.Emit(OpCodes.Ldstr, tailName);
            ilg.Emit(OpCodes.Call, mi);
        }

        #endregion

        #region "Methods - Public"

        /// <summary>
        /// Compiles and immediately evaluates an expression, caching its result under the given name.
        /// </summary>
        /// <param name="atomName">A unique name that other expressions can reference.</param>
        /// <param name="expression">The expression text. Add its dependencies first or use <see cref="BatchLoad"/>.</param>
        /// <param name="context">The context supplying settings, imports and shared variables.</param>
        /// <exception cref="ArgumentException">The name already exists.</exception>
        /// <exception cref="ExpressionCompileException">The expression could not be compiled.</exception>
        /// <exception cref="CircularReferenceException">
        /// The expression references itself and its result type is not <see cref="int"/>.
        /// </exception>
        public void Add(string atomName, string expression, ExpressionContext context)
        {
            Utility.AssertNotNull(atomName, "atomName");
            Utility.AssertNotNull(expression, "expression");
            Utility.AssertNotNull(context, "context");

            this.AddTemporaryHead(atomName);

            try
            {
                ExpressionContext compileContext = context.CloneInternal(false);
                compileContext.NoClone = true;
                compileContext.SetCalcEngine(this, atomName);
                compileContext.CompileDynamic(expression);
            }
            catch
            {
                // Compilation can register edges (including a self-reference) before it fails.
                // Initial evaluation can also fail after the temporary node has been replaced.
                _myDependencies.Remove(new[] { _myNameNodeMap[atomName] });
                _myNameNodeMap.Remove(atomName);
                throw;
            }
        }

        /// <summary>Removes an expression and all expressions that depend on it, directly or indirectly.</summary>
        /// <param name="name">The expression to remove.</param>
        /// <returns>True if the named expression existed.</returns>
        public bool Remove(string name)
        {
            ExpressionResultPair tail = this.GetTail(name);

            if (tail == null)
            {
                return false;
            }

            ExpressionResultPair[] dependents = _myDependencies.GetDependents(tail);
            _myDependencies.Remove(dependents);

            foreach (ExpressionResultPair pair in dependents)
            {
                _myNameNodeMap.Remove(pair.Name);
            }

            return true;
        }

        /// <summary>Creates an empty batch for loading expressions in dependency order.</summary>
        /// <returns>A loader to populate and pass to <see cref="BatchLoad"/>.</returns>
        public BatchLoader CreateBatchLoader()
        {
            BatchLoader loader = new BatchLoader();
            return loader;
        }

        /// <summary>Replaces the engine's contents with the supplied expressions in dependency order.</summary>
        /// <param name="loader">The populated batch.</param>
        /// <remarks>
        /// The engine checks dependency order before clearing its previous contents. If adding a batch
        /// entry fails, the engine is left empty.
        /// </remarks>
        /// <exception cref="CircularReferenceException">The batch contains a dependency cycle.</exception>
        /// <exception cref="BatchLoadCompileException">An expression failed to compile. Inspect the inner exception for details.</exception>
        public void BatchLoad(BatchLoader loader)
        {
            Utility.AssertNotNull(loader, "loader");

            BatchLoadInfo[] infos = loader.GetBachInfos();
            this.Clear();

            foreach (BatchLoadInfo info in infos)
            {
                this.DoBatchLoadAdd(info);
            }
        }

        /// <summary>Reads the cached result of a named expression without reevaluating it.</summary>
        /// <typeparam name="T">The exact result type. For a null literal, use a reference type or nullable value type.</typeparam>
        /// <param name="name">The expression name.</param>
        /// <returns>The most recently computed result.</returns>
        /// <exception cref="ArgumentException">The name is unknown or the requested type does not match.</exception>
        public T GetResult<T>(string name)
        {
            ExpressionResultPair tail = this.GetTailWithValidate(name);

            if (object.ReferenceEquals(tail.ResultType, typeof(Null)) &&
                (!typeof(T).IsValueType || Nullable.GetUnderlyingType(typeof(T)) != null))
            {
                return default(T);
            }

            if ((!object.ReferenceEquals(typeof(T), tail.ResultType)))
            {
                string msg = $"The result type of '{name}' ('{tail.ResultType.Name}') does not match the supplied type argument ('{typeof(T).Name}')";
                throw new ArgumentException(msg);
            }

            GenericExpressionResultPair<T> actualTail = (GenericExpressionResultPair<T>)tail;
            return actualTail.Result;
        }

        /// <summary>Reads the cached result as an object without reevaluating the expression.</summary>
        /// <param name="name">The expression name.</param>
        /// <returns>The most recently computed result.</returns>
        /// <exception cref="ArgumentException">The name is unknown.</exception>
        public object GetResult(string name)
        {
            ExpressionResultPair tail = this.GetTailWithValidate(name);
            return tail.ResultAsObject;
        }

        /// <summary>Gets a compiled expression by name.</summary>
        /// <param name="name">The expression name.</param>
        /// <returns>The expression held by the engine.</returns>
        /// <exception cref="ArgumentException">The name is unknown.</exception>
        public IExpression GetExpression(string name)
        {
            ExpressionResultPair tail = this.GetTailWithValidate(name);
            return tail.Expression;
        }

        /// <summary>Gets the expressions that directly reference the named expression.</summary>
        /// <param name="name">The expression name.</param>
        /// <returns>The dependent names, or an empty array if none exist or the name is unknown.</returns>
        public string[] GetDependents(string name)
        {
            ExpressionResultPair pair = this.GetTail(name);
            List<ExpressionResultPair> dependents = new List<ExpressionResultPair>();

            if ((pair != null))
            {
                _myDependencies.GetDirectDependents(pair, dependents);
            }

            return this.GetNames(dependents);
        }

        /// <summary>Gets the expressions directly referenced by the named expression.</summary>
        /// <param name="name">The expression name.</param>
        /// <returns>The referenced names, or an empty array if none exist or the name is unknown.</returns>
        public string[] GetPrecedents(string name)
        {
            ExpressionResultPair pair = this.GetTail(name);
            List<ExpressionResultPair> dependents = new List<ExpressionResultPair>();

            if ((pair != null))
            {
                _myDependencies.GetDirectPrecedents(pair, dependents);
            }

            return this.GetNames(dependents);
        }

        /// <summary>Checks whether any expression directly references the named expression.</summary>
        /// <param name="name">The expression name.</param>
        /// <returns>True if the expression exists and has dependents.</returns>
        public bool HasDependents(string name)
        {
            ExpressionResultPair pair = this.GetTail(name);
            return (pair != null) && _myDependencies.HasDependents(pair);
        }

        /// <summary>Checks whether the named expression directly references another expression.</summary>
        /// <param name="name">The expression name.</param>
        /// <returns>True if the expression exists and has precedents.</returns>
        public bool HasPrecedents(string name)
        {
            ExpressionResultPair pair = this.GetTail(name);
            return (pair != null) && _myDependencies.HasPrecedents(pair);
        }

        /// <summary>Checks whether the engine contains a named expression.</summary>
        /// <param name="name">The expression name, ignoring case.</param>
        /// <returns>True if the name is registered.</returns>
        public bool Contains(string name)
        {
            Utility.AssertNotNull(name, "name");
            return _myNameNodeMap.ContainsKey(name);
        }

        /// <summary>
        /// Updates the specified expressions and their direct and indirect dependents in dependency
        /// order.
        /// </summary>
        /// <param name="roots">The expression names to start from. Omit all arguments to recalculate the entire engine.</param>
        /// <remarks>
        /// Dependencies outside the selected set retain their cached values.
        /// <para>
        /// Recalculation updates cached results one expression at a time and is not atomic.
        /// Synchronize input updates and recalculation with all other access to the engine,
        /// including reads of cached results.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentException">A starting name is unknown.</exception>
        /// <exception cref="CircularReferenceException">The selected expressions contain a dependency cycle.</exception>
        public void Recalculate(params string[] roots)
        {
            // Get the tails corresponding to the names
            ExpressionResultPair[] rootTails = this.GetRootTails(roots);
            // Create a dependency list based on the tails
            DependencyManager<ExpressionResultPair> tempDependents = _myDependencies.CloneDependents(rootTails);
            // Get the sources (ie: nodes with no incoming edges) since that's what the sort requires
            Queue<ExpressionResultPair> sources = tempDependents.GetSources(rootTails);
            // Do the topological sort
            IList<ExpressionResultPair> calcList = tempDependents.TopologicalSort(sources);

            NodeEventArgs args = new NodeEventArgs();

            // Recalculate the sorted expressions
            foreach (ExpressionResultPair pair in calcList)
            {
                pair.Recalculate();
                args.SetData(pair.Name, pair.ResultAsObject);
                if (NodeRecalculated != null)
                {
                    NodeRecalculated(this, args);
                }
            }
        }

        /// <summary>Removes all expressions, cached results and dependencies.</summary>
        public void Clear()
        {
            _myDependencies.Clear();
            _myNameNodeMap.Clear();
        }

        #endregion

        #region "Properties - Public"

        /// <summary>Gets the number of expressions in the engine.</summary>
        public int Count
        {
            get { return _myDependencies.Count; }
        }

        /// <summary>
        /// Gets a text representation with one line per expression listing its direct dependents.
        /// </summary>
        public string DependencyGraph
        {
            get { return _myDependencies.DependencyGraph; }
        }
        #endregion
    }

}
