// Original Flee notice from Lib/PublicTypes/ExpressionContext.vb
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
using System.Runtime.CompilerServices;
using Flee.CalcEngine.InternalTypes;
using Flee.CalcEngine.PublicTypes;
using Flee.ExpressionElements.Base;
using Flee.InternalTypes;
using Flee.Parsing;
using Flee.Resources;

namespace Flee.PublicTypes;

/// <summary>Provides the variables, imports and settings used to compile expressions.</summary>
/// <remarks>
/// Compiling an expression copies the options and imports but shares the variable collection.
/// <para>
/// Multiple threads can compile expressions using the same context or its clones. Keep settings,
/// imports, variables and event subscriptions unchanged during compilation. Shared callbacks must
/// be safe for concurrent use.
/// </para>
/// <para>
/// A context and its clones may serialize parsing. Create independent contexts to allow parsing
/// to run in parallel.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var context = new ExpressionContext();
/// context.Variables["price"] = 10;
/// var total = context.CompileGeneric&lt;int&gt;("price * 2");
/// int first = total.Evaluate(); // 20
/// context.Variables["price"] = 15;
/// int second = total.Evaluate(); // 30
/// </code>
/// </example>
public sealed class ExpressionContext
{
    private PropertyDictionary _properties;

    private readonly object _syncRoot = new object();

    private VariableCollection _variables;

    /// <summary>
    /// Creates a context with the default expression owner and no user-defined variables or
    /// imports.
    /// </summary>
    public ExpressionContext()
        : this(DefaultExpressionOwner.Instance)
    {
    }

    /// <summary>
    /// Creates a context whose expressions can reference members of the supplied owner by name.
    /// </summary>
    /// <param name="expressionOwner">The instance that supplies fields, properties and methods.</param>
    /// <exception cref="ArgumentNullException"><paramref name="expressionOwner"/> is null.</exception>
    public ExpressionContext(object expressionOwner)
    {
        Utility.AssertNotNull(expressionOwner, nameof(expressionOwner));
        _properties = new PropertyDictionary();

        _properties.SetValue("CalculationEngine", null);
        _properties.SetValue("CalcEngineExpressionName", null);

        _properties.SetValue("ExpressionOwner", expressionOwner);

        _properties.SetValue("ParserOptions", new ExpressionParserOptions(this));

        _properties.SetValue("Options", new ExpressionOptions(this));
        _properties.SetValue("Imports", new ExpressionImports(this));
        Imports.AttachImports();
        _variables = new VariableCollection(this);

        _properties.SetToDefault<bool>("NoClone");

        RecreateParser();
    }

    private void AssertTypeIsAccessibleInternal(Type t)
    {
        bool isPublic = t.IsPublic;

        if (t.IsNested == true)
        {
            isPublic = t.IsNestedPublic;
        }

        bool isSameModuleAsOwner = object.ReferenceEquals(t.Module, ExpressionOwner.GetType().Module);

        // Public types are always accessible.  Otherwise they have to be in the same module as the owner
        bool isAccessible = isPublic || isSameModuleAsOwner;

        if (isAccessible == false)
        {
            string msg = Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.TypeNotAccessibleToExpression, t.Name);
            throw new ArgumentException(msg);
        }
    }

    private void AssertNestedTypeIsAccessible(Type t)
    {
        for (Type? current = t; current != null; current = current.DeclaringType)
        {
            AssertTypeIsAccessibleInternal(current);
        }
    }

    internal ExpressionContext CloneInternal(bool cloneVariables, bool preserveCalcEngine = false)
    {
        var context = (ExpressionContext)MemberwiseClone();
        context._properties = _properties.Clone();
        context._properties.SetValue("Options", new ExpressionOptions(context, Options));
        context._properties.SetValue("ParserOptions", new ExpressionParserOptions(context, ParserOptions));
        // Identifier analysis has mutable state and is created lazily for each context.
        context._properties.SetToDefault<ExpressionParser?>("IdentifierParser");
        context._properties.SetToDefault<bool>("NoClone");
        context._properties.SetValue("CalcEngineExpressionName", null);
        if (preserveCalcEngine == false)
        {
            context._properties.SetValue("CalculationEngine", null);
        }

        context._properties.SetValue("Imports", context.Imports.Clone(context));
        context.Imports.AttachImports();

        if (cloneVariables == true)
        {
            context._variables = new VariableCollection(context);
            Variables.Copy(context._variables);
            Variables.CopyHandlers(context._variables);
        }

        return context;
    }

    internal void AssertTypeIsAccessible(Type t)
    {
        if (t.IsNested == true)
        {
            AssertNestedTypeIsAccessible(t);
        }
        else
        {
            AssertTypeIsAccessibleInternal(t);
        }
    }

    [RequiresUnreferencedCode(CompilationRequirements.ExpressionMembers)]
    internal ExpressionElement Parse(string expression, IServiceProvider services)
    {
        lock (_syncRoot)
        {
            var reader = new StringReader(expression);
            ExpressionParser parser = Parser;
            // The lock is reentrant. A resolver can compile again through this context or a clone.
            if (parser.IsParsing)
            {
                parser = new ExpressionParser(reader, new FleeExpressionAnalyzer(), parser.TokenizerOptions);
            }
            else
            {
                parser.Reset(reader);
            }

            var analyzer = (FleeExpressionAnalyzer)parser.Analyzer;
            analyzer.SetServices(services);
            parser.IsParsing = true;
            try
            {
                Node rootNode = DoParse(parser);
                // ExitExpression stores the first child element via AddValue, which skips null.
                // The null literal is represented by a NullLiteralElement.
                var topElement = (ExpressionElement)rootNode.Values[0]!;
                return topElement;
            }
            finally
            {
                analyzer.Reset();
                parser.IsParsing = false;
            }
        }
    }

    internal void RecreateParser()
    {
        lock (_syncRoot)
        {
            var analyzer = new FleeExpressionAnalyzer();
            var parser = new ExpressionParser(TextReader.Null, analyzer, new ExpressionTokenizerOptions(ParserOptions));
            _properties.SetValue("ExpressionParser", parser);
            _properties.SetToDefault<ExpressionParser?>("IdentifierParser");
        }
    }

    private static Node DoParse(ExpressionParser parser)
    {
        try
        {
            return parser.Parse();
        }
        catch (ParserLogException ex)
        {
            // Syntax error; wrap it in our exception and rethrow
            throw new ExpressionCompileException(ex);
        }
    }

    internal void SetCalcEngine(CalculationEngine engine, string calcEngineExpressionName)
    {
        _properties.SetValue("CalculationEngine", engine);
        _properties.SetValue("CalcEngineExpressionName", calcEngineExpressionName);
    }

    internal void ClearCalcEngineExpressionName()
    {
        _properties.SetValue("CalcEngineExpressionName", null);
    }

    internal ICollection<string> ParseIdentifiers(string expression, ExpressionContext identifierContext)
    {
        lock (_syncRoot)
        {
            ExpressionParser parser = IdentifierParser;
            var sr = new StringReader(expression);
            parser.Reset(sr);

            var analyzer = (IdentifierAnalyzer)parser.Analyzer;

            try
            {
                parser.Parse();
                return analyzer.GetIdentifiers(identifierContext);
            }
            catch (ParserLogException ex)
            {
                throw new ExpressionCompileException(ex);
            }
            finally
            {
                analyzer.Reset();
            }
        }
    }

    /// <summary>
    /// Copies the context, including its settings, imports, variables and event subscriptions.
    /// </summary>
    /// <returns>A context with its own variable collection and no calculation engine.</returns>
    /// <remarks>
    /// The copy retains the same owner and references to objects stored in variables. Assigning a
    /// new value in the copy leaves the original variable unchanged.
    /// <para>
    /// The copy can share parser resources with the original context. Create a separate
    /// context if the two must be able to parse expressions in parallel.
    /// </para>
    /// </remarks>
    public ExpressionContext Clone()
    {
        return CloneInternal(true);
    }

    /// <summary>Compiles an expression for evaluation as an <see cref="object"/>.</summary>
    /// <param name="expression">The expression text.</param>
    /// <returns>A compiled expression that reads the current values in <see cref="Variables"/>.</returns>
    /// <remarks>
    /// Compilation emits IL at runtime and requires dynamic code support.
    /// When trimming, preserve application members used by expressions, including members on returned objects.
    /// Flee infers the result type unless you set <see cref="ExpressionOptions.ResultType"/>.
    /// </remarks>
    /// <exception cref="ExpressionCompileException">The expression is invalid or its result cannot be converted to the requested type.</exception>
    [RequiresDynamicCode(CompilationRequirements.DynamicCode)]
    [RequiresUnreferencedCode(CompilationRequirements.ExpressionMembers)]
    public IDynamicExpression CompileDynamic(string expression)
    {
        return new Flee.InternalTypes.Expression<object>(expression, this, false);
    }

    /// <summary>Compiles an expression for evaluation as <typeparamref name="TResultType"/>.</summary>
    /// <typeparam name="TResultType">The required result type, overriding <see cref="ExpressionOptions.ResultType"/>.</typeparam>
    /// <param name="expression">The expression text.</param>
    /// <returns>A compiled expression that reads the current values in <see cref="Variables"/>.</returns>
    /// <exception cref="ExpressionCompileException">The expression is invalid or its result cannot be implicitly converted to <typeparamref name="TResultType"/>.</exception>
    /// <remarks>
    /// Compilation emits IL at runtime and requires dynamic code support.
    /// When trimming, preserve application members used by expressions, including members on returned objects.
    /// </remarks>
    [RequiresDynamicCode(CompilationRequirements.DynamicCode)]
    [RequiresUnreferencedCode(CompilationRequirements.ExpressionMembers)]
    public IGenericExpression<TResultType> CompileGeneric<TResultType>(string expression)
    {
        return new Flee.InternalTypes.Expression<TResultType>(expression, this, true);
    }

    private ExpressionParser IdentifierParser
    {
        get
        {
            ExpressionParser? parser = _properties.GetValue<ExpressionParser?>("IdentifierParser");

            if (parser == null)
            {
                var analyzer = new IdentifierAnalyzer();
                parser = new ExpressionParser(
                    System.IO.TextReader.Null,
                    analyzer,
                    new ExpressionTokenizerOptions(ParserOptions));
                _properties.SetValue("IdentifierParser", parser);
            }

            return parser;
        }
    }

    internal bool NoClone
    {
        get { return _properties.GetValue<bool>("NoClone"); }
        set { _properties.SetValue("NoClone", value); }
    }

    internal object ExpressionOwner => _properties.GetValue<object>("ExpressionOwner");

    internal string? CalcEngineExpressionName => _properties.GetValue<string?>("CalcEngineExpressionName");

    internal ExpressionParser Parser => _properties.GetValue<ExpressionParser>("ExpressionParser");

    /// <summary>Gets the settings for name resolution, literal types and code generation.</summary>
    public ExpressionOptions Options => _properties.GetValue<ExpressionOptions>("Options");

    /// <summary>Gets the types, methods and namespaces available to expressions.</summary>
    public ExpressionImports Imports => _properties.GetValue<ExpressionImports>("Imports");

    /// <summary>
    /// Gets the variables and event handlers shared by expressions compiled from this context.
    /// </summary>
    public VariableCollection Variables => _variables;

    /// <summary>
    /// Gets the engine used to resolve references to other expressions, or null for a standalone
    /// context.
    /// </summary>
    public CalculationEngine CalculationEngine
    {
        // Avoid JIT-compiling the property lookup into every expression that references an atom.
        [MethodImpl(MethodImplOptions.NoInlining)]
        get => _properties.GetValue<CalculationEngine?>("CalculationEngine");
    }

    /// <summary>Gets the syntax settings for numeric literals, dates and argument lists.</summary>
    public ExpressionParserOptions ParserOptions => _properties.GetValue<ExpressionParserOptions>("ParserOptions");
}
