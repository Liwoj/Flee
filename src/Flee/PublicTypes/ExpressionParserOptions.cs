// Original Flee notice from Lib/PublicTypes/ExpressionParserOptions.vb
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

using System.Globalization;
using Flee.InternalTypes;

namespace Flee.PublicTypes;

/// <summary>Controls the syntax of literals and function calls.</summary>
/// <remarks>
/// Set <see cref="ExpressionOptions.ParseCulture"/> first, then customize these settings and call
/// <see cref="RecreateParser"/>.
/// </remarks>
public class ExpressionParserOptions
{
    private static readonly NumberFormatInfo s_commaFormat = CreateNumberFormat(',');
    private readonly PropertyDictionary _myProperties;
    private readonly ExpressionContext _myOwner;
    private NumberFormatInfo _numberFormat;
    private char _decimalSeparator;

    private NumberStyles NumberStyles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent | NumberStyles.None;

    internal ExpressionParserOptions(ExpressionContext owner)
    {
        _myOwner = owner;
        _myProperties = new PropertyDictionary();
        _numberFormat = NumberFormatInfo.InvariantInfo;
        _decimalSeparator = '.';
        InitializeProperties();
    }

    internal ExpressionParserOptions(ExpressionContext owner, ExpressionParserOptions source)
    {
        _myOwner = owner;
        _myProperties = source._myProperties.Clone();
        _numberFormat = source._numberFormat;
        _decimalSeparator = source._decimalSeparator;
    }

    /// <summary>
    /// Rebuilds the expression parser and resets identifier analysis to use the current syntax
    /// settings.
    /// </summary>
    public void RecreateParser()
    {
        _myOwner.RecreateParser();
    }

    internal double ParseDouble(string image)
    {
        return double.Parse(image, NumberStyles, _numberFormat);
    }

    internal float ParseSingle(string image)
    {
        return float.Parse(image, NumberStyles, _numberFormat);
    }

    internal decimal ParseDecimal(string image)
    {
        return decimal.Parse(image, NumberStyles, _numberFormat);
    }

    private static NumberFormatInfo CreateNumberFormat(char separator)
    {
        var format = (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
        format.NumberDecimalSeparator = separator.ToString();
        return NumberFormatInfo.ReadOnly(format);
    }

    private void InitializeProperties()
    {
        DateTimeFormat = "dd/MM/yyyy";
        RequireDigitsBeforeDecimalPoint = false;
        FunctionArgumentSeparator = ',';
    }

    /// <summary>
    /// Gets or sets the exact format for date literals enclosed in <c>#</c>. Flee parses the text
    /// using the invariant culture.
    /// </summary>
    public string DateTimeFormat
    {
        get { return _myProperties.GetValue<string>("DateTimeFormat"); }
        set { _myProperties.SetValue("DateTimeFormat", value); }
    }

    /// <summary>
    /// Gets or sets whether a real literal must have a digit before its decimal separator. Defaults
    /// to false.
    /// </summary>
    /// <remarks>
    /// For example, when enabled with a period as the separator, write <c>0.5</c> instead of
    /// <c>.5</c>.
    /// </remarks>
    public bool RequireDigitsBeforeDecimalPoint
    {
        get { return _myProperties.GetValue<bool>("RequireDigitsBeforeDecimalPoint"); }
        set { _myProperties.SetValue("RequireDigitsBeforeDecimalPoint", value); }
    }

    /// <summary>
    /// Gets or sets the character separating the integer and fractional parts of a real literal.
    /// </summary>
    public char DecimalSeparator
    {
        get => _decimalSeparator;
        set
        {
            if (_decimalSeparator == value)
            {
                return;
            }

            // Clones share read-only formats. Changing syntax replaces only this context's format.
            _numberFormat = value switch
            {
                '.' => NumberFormatInfo.InvariantInfo,
                ',' => s_commaFormat,
                _ => CreateNumberFormat(value),
            };
            _decimalSeparator = value;
        }
    }

    /// <summary>
    /// Gets or sets the character that separates arguments in function calls and indexers.
    /// It also separates the arguments of <c>if</c> and <c>cast</c> and the items in an <c>in</c> list.
    /// </summary>
    public char FunctionArgumentSeparator
    {
        get { return _myProperties.GetValue<char>("FunctionArgumentSeparator"); }
        set { _myProperties.SetValue("FunctionArgumentSeparator", value); }
    }
}
