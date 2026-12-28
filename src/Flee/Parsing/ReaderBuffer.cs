// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * ReaderBuffer.cs
 *
 * This library is free software; you can redistribute it and/or
 * modify it under the terms of the GNU Lesser General Public License
 * as published by the Free Software Foundation; either version 3
 * of the License, or (at your option) any later version.
 *
 * This library is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
 * Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public
 * License along with this library; if not, write to the Free
 * Software Foundation, Inc., 59 Temple Place, Suite 330, Boston,
 * MA 02111-1307, USA.
 *
 * Copyright (c) 2004-2009 Per Cederberg. All rights reserved.
 */

// Corresponding BSD edition (see LICENSES/Grammatica.txt).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved.

// Adapted in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

namespace Flee.Parsing;

/// <summary>
/// Buffers a text reader on demand. Look-ahead can grow the buffer and compact previously consumed text, so
/// buffer indices are transient.
/// </summary>
internal class ReaderBuffer
{
    public const int BlockSize = 1024;
    private char[] _buffer = new char[BlockSize * 4];
    private int _pos = 0;
    private int _length = 0;
    private TextReader? _input;
    private int _line = 1;
    private int _column = 1;

    public ReaderBuffer(TextReader input)
    {
        _input = input;
    }

    /// <summary>Discards buffered text and attempts to close the underlying reader.</summary>
    public void Dispose()
    {
        _buffer = null;
        _pos = 0;
        _length = 0;
        if (_input != null)
        {
            try
            {
                _input.Close();
            }
            catch (Exception)
            {
                // Do nothing
            }

            _input = null;
        }
    }

    /// <summary>
    /// Gets the current index within the retained buffer. Compaction can change it even during a peek.
    /// </summary>
    public int Position => _pos;
    /// <summary>Gets the one-based input line of the next character.</summary>
    public int LineNumber => _line;
    /// <summary>Gets the one-based input column of the next character.</summary>
    public int ColumnNumber => _column;
    /// <summary>
    /// Gets the number of buffered characters, including the retained prefix before the current position.
    /// </summary>
    public int Length => _length;

    /// <summary>
    /// Copies text already in the buffer. The index is relative to the buffer start, independent of the
    /// current read position.
    /// </summary>
    public string Substring(int index, int length)
    {
        return new string(_buffer, index, length);
    }

    public override string ToString()
    {
        return _buffer == null ? string.Empty : new string(_buffer, 0, _length);
    }

    /// <summary>Inspects a character without advancing the logical input position.</summary>
    /// <param name="offset">The zero-based distance from the next unread character.</param>
    /// <returns>The character code, or -1 at or beyond the end of input.</returns>
    /// <exception cref="IOException">Reading more input failed.</exception>
    public int Peek(int offset)
    {
        int index = _pos + offset;

        // Avoid most calls to EnsureBuffered(), since we are in a
        // performance hotspot here. This check is not exhaustive,
        // but only present here to speed things up.
        if (index >= _length)
        {
            EnsureBuffered(offset + 1);
            index = _pos + offset;
        }

        return (index >= _length) ? -1 : _buffer[index];
    }

    /// <summary>Consumes up to the requested character count and updates the source position.</summary>
    /// <param name="offset">The maximum number of characters to consume.</param>
    /// <returns>The consumed text, or <see langword="null"/> when no input remains.</returns>
    /// <exception cref="IOException">Reading more input failed.</exception>
    public string? Read(int offset)
    {
        EnsureBuffered(offset + 1);
        if (_pos >= _length)
        {
            return null;
        }
        else
        {
            int count = _length - _pos;
            if (count > offset)
            {
                count = offset;
            }

            UpdateLineColumnNumbers(count);
            string result = new string(_buffer, _pos, count);
            _pos += count;
            if (_input == null && _pos >= _length)
            {
                Dispose();
            }

            return result;
        }
    }

    /// <summary>
    /// Advances the line at each line feed and resets the column to one. Other characters advance the column.
    /// </summary>
    private void UpdateLineColumnNumbers(int offset)
    {
        for (int i = 0; i < offset; i++)
        {
            if (_buffer[_pos + i] == '\n')
            {
                _line++;
                _column = 1;
            }
            else
            {
                _column++;
            }
        }
    }

    /// <summary>
    /// Reads whole blocks as needed. Compaction retains 16 characters for boundary checks. End of input
    /// closes the reader, while a read failure detaches it before propagating the exception.
    /// </summary>
    private void EnsureBuffered(int offset)
    {
        // Check for end of stream or already read characters
        if (_input == null || _pos + offset < _length)
        {
            return;
        }

        // Remove (almost all) old characters from buffer
        if (_pos > BlockSize)
        {
            _length -= (_pos - 16);
            Array.Copy(
                _buffer,
                _pos - 16,
                _buffer,
                0,
                _length);
            _pos = 16;
        }

        // Calculate number of characters to read
        int size = _pos + offset - _length + 1;
        if (size % BlockSize != 0)
        {
            size = (1 + size / BlockSize) * BlockSize;
        }

        EnsureCapacity(_length + size);

        // Read characters
        try
        {
            while (_input != null && size > 0)
            {
                int readSize = _input.Read(_buffer, _length, size);
                if (readSize > 0)
                {
                    _length += readSize;
                    size -= readSize;
                }
                else
                {
                    _input.Close();
                    _input = null;
                }
            }
        }
        catch (IOException)
        {
            _input = null;

            throw;
        }
    }

    private void EnsureCapacity(int size)
    {
        if (_buffer.Length >= size)
        {
            return;
        }

        if (size % BlockSize != 0)
        {
            size = (1 + size / BlockSize) * BlockSize;
        }

        Array.Resize(ref _buffer, size);
    }
}
