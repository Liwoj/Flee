// Original Flee notice from Lib/PublicTypes/ExpressionOptions.vb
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
using System.Globalization;
using System.Reflection;
using Flee.InternalTypes;

namespace Flee.PublicTypes;

/// <summary>Controls how an <see cref="ExpressionContext"/> compiles subsequent expressions.</summary>
public sealed class ExpressionOptions
{
    private readonly PropertyDictionary _properties;
    private Type? _ownerType;
    private readonly ExpressionContext _owner;
    internal event EventHandler? CaseSensitiveChanged;

    internal ExpressionOptions(ExpressionContext owner)
    {
        _owner = owner;
        _properties = new PropertyDictionary();

        InitializeProperties();
    }

    internal ExpressionOptions(ExpressionContext owner, ExpressionOptions source)
    {
        _owner = owner;
        _ownerType = source._ownerType;
        _properties = source._properties.Clone();
        if (!source.ParseCulture.IsReadOnly)
        {
            _properties.SetValue("ParseCulture", source.ParseCulture.Clone());
        }
    }

    private void InitializeProperties()
    {
        StringComparison = System.StringComparison.Ordinal;
        OwnerMemberAccess = BindingFlags.Public;

        _properties.SetToDefault<bool>("CaseSensitive");
        _properties.SetToDefault<bool>("Checked");
        _properties.SetToDefault<bool>("EmitToAssembly");
        _properties.SetToDefault<Type?>("ResultType");
        _properties.SetToDefault<bool>("IsGeneric");
        _properties.SetToDefault<bool>("IntegersAsDoubles");
        _properties.SetValue("ParseCulture", CultureInfo.CurrentCulture);
        SetParseCulture(ParseCulture);
        _properties.SetValue("RealLiteralDataType", RealLiteralDataType.Double);
    }

    private void SetParseCulture(CultureInfo ci)
    {
        char decimalSeparator = Convert.ToChar(ci.NumberFormat.NumberDecimalSeparator);
        char argumentSeparator = Convert.ToChar(ci.TextInfo.ListSeparator);
        string dateTimeFormat = ci.DateTimeFormat.ShortDatePattern;

        ExpressionParserOptions po = _owner.ParserOptions;
        po.DecimalSeparator = decimalSeparator;
        po.FunctionArgumentSeparator = argumentSeparator;
        po.DateTimeFormat = dateTimeFormat;
    }

    internal bool IsOwnerType(Type? t)
    {
        return OwnerType.IsAssignableFrom(t);
    }

    internal void SetOwnerType(Type ownerType)
    {
        _ownerType = ownerType;
    }

    /// <summary>
    /// Gets or sets the target type for dynamic compilation. By default, Flee infers the type from
    /// the expression.
    /// </summary>
    /// <remarks>
    /// The getter can return <see langword="null"/> when no target is set. Assign
    /// <see langword="null"/> to restore inference for future dynamic compilations.
    /// The result must be implicitly convertible to any specified target. Generic compilation uses its type
    /// argument instead. Read <see cref="ExpressionInfo.ResultType"/> to inspect the compiled type.
    /// </remarks>
    [AllowNull]
    public Type ResultType
    {
        get { return _properties.GetValue<Type?>("ResultType"); }
        set { _properties.SetValue("ResultType", value); }
    }

    /// <summary>
    /// Gets or sets whether to check for overflow in supported integer arithmetic and numeric
    /// conversions. Defaults to false.
    /// </summary>
    /// <remarks>A failed overflow check throws <see cref="OverflowException"/> during evaluation.</remarks>
    public bool Checked
    {
        get { return _properties.GetValue<bool>("Checked"); }
        set { _properties.SetValue("Checked", value); }
    }

    /// <summary>
    /// Gets or sets how expressions compare string values. Defaults to
    /// <see cref="System.StringComparison.Ordinal"/>.
    /// </summary>
    /// <remarks>Use <see cref="CaseSensitive"/> to control how Flee matches names.</remarks>
    public StringComparison StringComparison
    {
        get { return _properties.GetValue<StringComparison>("StringComparison"); }
        set { _properties.SetValue("StringComparison", value); }
    }

    /// <summary>
    /// Gets or sets whether compilation also emits the expression into a dynamic assembly in
    /// memory. Defaults to false.
    /// </summary>
    /// <remarks>
    /// The expression and its clones keep the diagnostic assembly alive. The runtime can
    /// unload it once they and any other references to the assembly are gone. No DLL is written to disk.
    /// </remarks>
    public bool EmitToAssembly
    {
        get { return _properties.GetValue<bool>("EmitToAssembly"); }
        set { _properties.SetValue("EmitToAssembly", value); }
    }

    /// <summary>
    /// Gets or sets which members of the expression owner are accessible. Defaults to
    /// <see cref="BindingFlags.Public"/>.
    /// </summary>
    /// <remarks>
    /// Combine <see cref="BindingFlags.Public"/> and <see cref="BindingFlags.NonPublic"/> to allow
    /// both. <see cref="ExpressionOwnerMemberAccessAttribute"/> overrides this setting for an
    /// individual member.
    /// </remarks>
    public BindingFlags OwnerMemberAccess
    {
        get { return _properties.GetValue<BindingFlags>("OwnerMemberAccess"); }
        set { _properties.SetValue("OwnerMemberAccess", value); }
    }

    /// <summary>
    /// Gets or sets whether case matters when matching variable and member names. Defaults to
    /// false.
    /// </summary>
    /// <remarks>
    /// Set this before defining variables. Changing it on the context that owns a variable
    /// collection clears that collection.
    /// </remarks>
    public bool CaseSensitive
    {
        get { return _properties.GetValue<bool>("CaseSensitive"); }
        set
        {
            if (CaseSensitive != value)
            {
                _properties.SetValue("CaseSensitive", value);
                if (CaseSensitiveChanged != null)
                {
                    CaseSensitiveChanged(this, EventArgs.Empty);
                }
            }
        }
    }

    /// <summary>
    /// Gets or sets whether to treat unsuffixed base-10 integer literals as <see cref="double"/>.
    /// Defaults to false.
    /// </summary>
    public bool IntegersAsDoubles
    {
        get { return _properties.GetValue<bool>("IntegersAsDoubles"); }
        set { _properties.SetValue("IntegersAsDoubles", value); }
    }

    /// <summary>
    /// Gets or sets the culture used to configure the parser. Defaults to the current culture.
    /// </summary>
    /// <remarks>
    /// Assigning a culture resets the decimal separator, argument separator and date format from
    /// the culture and rebuilds the parser. Apply custom parser settings afterwards.
    /// </remarks>
    /// <exception cref="FormatException">The decimal or list separator is not a single character.</exception>
    public CultureInfo ParseCulture
    {
        get { return _properties.GetValue<CultureInfo>("ParseCulture"); }
        set
        {
            Utility.AssertNotNull(value, "ParseCulture");

            char decimalSeparator = Convert.ToChar(value.NumberFormat.NumberDecimalSeparator);
            char argumentSeparator = Convert.ToChar(value.TextInfo.ListSeparator);
            string dateTimeFormat = value.DateTimeFormat.ShortDatePattern;

            ExpressionParserOptions po = _owner.ParserOptions;
            _properties.SetValue("ParseCulture", value);
            po.DecimalSeparator = decimalSeparator;
            po.FunctionArgumentSeparator = argumentSeparator;
            po.DateTimeFormat = dateTimeFormat;
            po.RecreateParser();
        }
    }

    /// <summary>
    /// Gets or sets the type of real literals without an explicit type suffix. Defaults to
    /// <see cref="RealLiteralDataType.Double"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The assigned value is not a member of <see cref="Flee.PublicTypes.RealLiteralDataType"/>.
    /// The previous setting is preserved.
    /// </exception>
    public RealLiteralDataType RealLiteralDataType
    {
        get { return _properties.GetValue<RealLiteralDataType>("RealLiteralDataType"); }
        set
        {
            if (value is not (RealLiteralDataType.Single or RealLiteralDataType.Double or RealLiteralDataType.Decimal))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Expected Single, Double or Decimal.");
            }

            _properties.SetValue("RealLiteralDataType", value);
        }
    }

    internal IEqualityComparer<string> StringComparer
    {
        get
        {
            if (CaseSensitive == true)
            {
                return System.StringComparer.Ordinal;
            }
            else
            {
                return System.StringComparer.OrdinalIgnoreCase;
            }
        }
    }

    internal MemberFilter MemberFilter
    {
        get
        {
            if (CaseSensitive == true)
            {
                return Type.FilterName;
            }
            else
            {
                return Type.FilterNameIgnoreCase;
            }
        }
    }

    internal StringComparison MemberStringComparison
    {
        get
        {
            if (CaseSensitive == true)
            {
                return System.StringComparison.Ordinal;
            }
            else
            {
                return System.StringComparison.OrdinalIgnoreCase;
            }
        }
    }

    // SetupOptions and SimpleCalcEngine.ParseAndLink set the owner type before member resolution.
    internal Type OwnerType => _ownerType!;

    internal bool IsGeneric
    {
        get { return _properties.GetValue<bool>("IsGeneric"); }
        set { _properties.SetValue("IsGeneric", value); }
    }
}
