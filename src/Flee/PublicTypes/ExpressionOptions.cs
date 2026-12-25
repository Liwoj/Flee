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

using System.Reflection;
using System.Globalization;
using Flee.InternalTypes;


namespace Flee.PublicTypes
{
    /// <summary>Controls how an <see cref="ExpressionContext"/> compiles subsequent expressions.</summary>
    public sealed class ExpressionOptions
    {

        private readonly PropertyDictionary _myProperties;
        private Type _myOwnerType;
        private readonly ExpressionContext _myOwner;
        internal event EventHandler? CaseSensitiveChanged;

        internal ExpressionOptions(ExpressionContext owner)
        {
            _myOwner = owner;
            _myProperties = new PropertyDictionary();

            this.InitializeProperties();
        }

        internal ExpressionOptions(ExpressionContext owner, ExpressionOptions source)
        {
            _myOwner = owner;
            _myOwnerType = source._myOwnerType;
            _myProperties = source._myProperties.Clone();
            if (!source.ParseCulture.IsReadOnly)
            {
                _myProperties.SetValue("ParseCulture", source.ParseCulture.Clone());
            }
        }

        #region "Methods - Private"

        private void InitializeProperties()
        {
            this.StringComparison = System.StringComparison.Ordinal;
            this.OwnerMemberAccess = BindingFlags.Public;

            _myProperties.SetToDefault<bool>("CaseSensitive");
            _myProperties.SetToDefault<bool>("Checked");
            _myProperties.SetToDefault<bool>("EmitToAssembly");
            _myProperties.SetToDefault<Type>("ResultType");
            _myProperties.SetToDefault<bool>("IsGeneric");
            _myProperties.SetToDefault<bool>("IntegersAsDoubles");
            _myProperties.SetValue("ParseCulture", CultureInfo.CurrentCulture);
            this.SetParseCulture(this.ParseCulture);
            _myProperties.SetValue("RealLiteralDataType", RealLiteralDataType.Double);
        }

        private void SetParseCulture(CultureInfo ci)
        {
            char decimalSeparator = Convert.ToChar(ci.NumberFormat.NumberDecimalSeparator);
            char argumentSeparator = Convert.ToChar(ci.TextInfo.ListSeparator);
            string dateTimeFormat = ci.DateTimeFormat.ShortDatePattern;

            ExpressionParserOptions po = _myOwner.ParserOptions;
            po.DecimalSeparator = decimalSeparator;
            po.FunctionArgumentSeparator = argumentSeparator;
            po.DateTimeFormat = dateTimeFormat;
        }

        #endregion

        #region "Methods - Internal"

        internal bool IsOwnerType(Type t)
        {
            return this._myOwnerType.IsAssignableFrom(t);
        }

        internal void SetOwnerType(Type ownerType)
        {
            _myOwnerType = ownerType;
        }

        #endregion

        #region "Properties - Public"

        /// <summary>
        /// Gets or sets the target type for dynamic compilation. By default, Flee infers the type from
        /// the expression.
        /// </summary>
        /// <remarks>
        /// The result must be implicitly convertible to this type. Generic compilation uses its type
        /// argument instead.
        /// </remarks>
        public Type ResultType
        {
            get { return _myProperties.GetValue<Type>("ResultType"); }
            set
            {
                Utility.AssertNotNull(value, "value");
                _myProperties.SetValue("ResultType", value);
            }
        }

        /// <summary>
        /// Gets or sets whether to check for overflow in supported integer arithmetic and numeric
        /// conversions. Defaults to false.
        /// </summary>
        /// <remarks>A failed overflow check throws <see cref="OverflowException"/> during evaluation.</remarks>
        public bool Checked
        {
            get { return _myProperties.GetValue<bool>("Checked"); }
            set { _myProperties.SetValue("Checked", value); }
        }

        /// <summary>
        /// Gets or sets how expressions compare string values. Defaults to
        /// <see cref="System.StringComparison.Ordinal"/>.
        /// </summary>
        /// <remarks>Use <see cref="CaseSensitive"/> to control how Flee matches names.</remarks>
        public StringComparison StringComparison
        {
            get { return _myProperties.GetValue<StringComparison>("StringComparison"); }
            set { _myProperties.SetValue("StringComparison", value); }
        }

        /// <summary>
        /// Gets or sets whether compilation also emits the expression into a dynamic assembly in
        /// memory. Defaults to false.
        /// </summary>
        /// <remarks>This option does not write a DLL to disk.</remarks>
        public bool EmitToAssembly
        {
            get { return _myProperties.GetValue<bool>("EmitToAssembly"); }
            set { _myProperties.SetValue("EmitToAssembly", value); }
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
            get { return _myProperties.GetValue<BindingFlags>("OwnerMemberAccess"); }
            set { _myProperties.SetValue("OwnerMemberAccess", value); }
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
            get { return _myProperties.GetValue<bool>("CaseSensitive"); }
            set
            {
                if (this.CaseSensitive != value)
                {
                    _myProperties.SetValue("CaseSensitive", value);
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
            get { return _myProperties.GetValue<bool>("IntegersAsDoubles"); }
            set { _myProperties.SetValue("IntegersAsDoubles", value); }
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
            get { return _myProperties.GetValue<CultureInfo>("ParseCulture"); }
            set
            {
                Utility.AssertNotNull(value, "ParseCulture");

                char decimalSeparator = Convert.ToChar(value.NumberFormat.NumberDecimalSeparator);
                char argumentSeparator = Convert.ToChar(value.TextInfo.ListSeparator);
                string dateTimeFormat = value.DateTimeFormat.ShortDatePattern;

                ExpressionParserOptions po = _myOwner.ParserOptions;
                _myProperties.SetValue("ParseCulture", value);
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
        public RealLiteralDataType RealLiteralDataType
        {
            get { return _myProperties.GetValue<RealLiteralDataType>("RealLiteralDataType"); }
            set { _myProperties.SetValue("RealLiteralDataType", value); }
        }
        #endregion

        #region "Properties - Non Public"
        internal IEqualityComparer<string> StringComparer
        {
            get
            {
                if (this.CaseSensitive == true)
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
                if (this.CaseSensitive == true)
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
                if (this.CaseSensitive == true)
                {
                    return System.StringComparison.Ordinal;
                }
                else
                {
                    return System.StringComparison.OrdinalIgnoreCase;
                }
            }
        }

        internal Type OwnerType => _myOwnerType;

        internal bool IsGeneric
        {
            get { return _myProperties.GetValue<bool>("IsGeneric"); }
            set { _myProperties.SetValue("IsGeneric", value); }
        }
        #endregion
    }
}
