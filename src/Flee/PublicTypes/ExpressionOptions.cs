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
        public Type ResultType
        {
            get { return _myProperties.GetValue<Type>("ResultType"); }
            set
            {
                Utility.AssertNotNull(value, "value");
                _myProperties.SetValue("ResultType", value);
            }
        }

        public bool Checked
        {
            get { return _myProperties.GetValue<bool>("Checked"); }
            set { _myProperties.SetValue("Checked", value); }
        }

        public StringComparison StringComparison
        {
            get { return _myProperties.GetValue<StringComparison>("StringComparison"); }
            set { _myProperties.SetValue("StringComparison", value); }
        }

        public bool EmitToAssembly
        {
            get { return _myProperties.GetValue<bool>("EmitToAssembly"); }
            set { _myProperties.SetValue("EmitToAssembly", value); }
        }

        public BindingFlags OwnerMemberAccess
        {
            get { return _myProperties.GetValue<BindingFlags>("OwnerMemberAccess"); }
            set { _myProperties.SetValue("OwnerMemberAccess", value); }
        }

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

        public bool IntegersAsDoubles
        {
            get { return _myProperties.GetValue<bool>("IntegersAsDoubles"); }
            set { _myProperties.SetValue("IntegersAsDoubles", value); }
        }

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
