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
/// buffer indices are transient. At EOF or after an I/O failure, retained text remains available until
/// the last unread character is consumed. Exhaustion and disposal release storage and reset both indices
/// without changing the source coordinates.
/// </summary>
internal class ReaderBuffer
{
    public const int BlockSize = 1024;
    private const int MaxEagerCapacity = 32 * BlockSize;
    private char[] _buffer = new char[BlockSize * 4];
    private int _pos = 0;
    private int _length = 0;
    private TextReader? _input;
    private bool _isBuffering;
    private int _line = 1;
    private int _column = 1;

    public ReaderBuffer(TextReader input)
    {
        _input = input;
    }

    /// <summary>Discards retained text and ignores errors closing the detached reader.</summary>
    /// <exception cref="InvalidOperationException">Called from a read or end-of-input close callback.</exception>
    public void Dispose()
    {
        ThrowIfBuffering();
        TextReader? input = _input;
        _input = null;
        ClearBuffer();
        try
        {
            input?.Close();
        }
        catch (Exception)
        {
            // Explicit disposal is best effort.
        }
    }

    private void ClearBuffer()
    {
        _buffer = Array.Empty<char>();
        _pos = 0;
        _length = 0;
    }

    private void ThrowIfBuffering()
    {
        if (_isBuffering)
        {
            throw new InvalidOperationException("Cannot modify the buffer while reading input.");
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
    /// <exception cref="ArgumentOutOfRangeException">The range lies outside the retained text.</exception>
    public string Substring(int index, int length)
    {
        if (index < 0 || index > _length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (length < 0 || length > _length - index)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        return new string(_buffer, index, length);
    }

    public override string ToString() => new string(_buffer, 0, _length);

    /// <summary>Inspects a character without advancing the logical input position.</summary>
    /// <param name="offset">Distance from the next unread character. Negative values address retained text.</param>
    /// <returns>The character code, or -1 at or beyond the end of input.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset precedes the retained text.</exception>
    /// <exception cref="InvalidOperationException">A reader callback requested more input.</exception>
    /// <exception cref="IOException">Reading or closing the input failed.</exception>
    public int Peek(int offset)
    {
        // A wide index keeps extreme offsets out of the hot path without overflowing.
        long index = (long)_pos + offset;
        if ((ulong)index < (ulong)_length)
        {
            return _buffer[(int)index];
        }

        return PeekUnbuffered(offset);
    }

    private int PeekUnbuffered(int offset)
    {
        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        EnsureBuffered(offset);

        return offset < _length - _pos ? _buffer[_pos + offset] : -1;
    }

    /// <summary>Consumes up to the requested character count and updates the source position.</summary>
    /// <param name="offset">Maximum character count. Zero probes for input without consuming it.</param>
    /// <returns>The consumed text, or <see langword="null"/> when no input remains.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative.</exception>
    /// <exception cref="InvalidOperationException">Called from a read or end-of-input close callback.</exception>
    /// <exception cref="IOException">Reading or closing the input failed.</exception>
    public string? Read(int offset)
    {
        ThrowIfBuffering();
        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        if (offset >= _length - _pos - 1)
        {
            EnsureBuffered(offset);
        }

        if (_pos == _length)
        {
            return null;
        }

        int count = Math.Min(_length - _pos, offset);
        UpdateLineColumnNumbers(count);
        string result = new string(_buffer, _pos, count);
        _pos += count;
        if (_input is null && _pos == _length)
        {
            ClearBuffer();
        }

        return result;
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
        // Probe one character past the requested offset, including at exact block boundaries.
        if (_input is null)
        {
            return;
        }

        ThrowIfBuffering();
        if (_pos > BlockSize)
        {
            _length -= _pos - 16;
            Array.Copy(
                _buffer,
                _pos - 16,
                _buffer,
                0,
                _length);
            _pos = 16;
        }

        long needed = (long)offset + 2 - (_length - _pos);
        long target = _length + RoundToBlock(needed);
        _isBuffering = true;
        try
        {
            while (_length < target)
            {
                EnsureCapacity(target);
                int count = (int)Math.Min(target - _length, _buffer.Length - _length);
                int read = _input.Read(_buffer, _length, count);
                if (read <= 0)
                {
                    TextReader input = _input;
                    DetachInput();
                    input.Close();

                    return;
                }

                _length += read;
            }
        }
        catch (IOException)
        {
            DetachInput();

            throw;
        }
        finally
        {
            _isBuffering = false;
        }
    }

    private void DetachInput()
    {
        _input = null;
        if (_pos == _length)
        {
            ClearBuffer();
        }
    }

    private static long RoundToBlock(long size) => ((size + BlockSize - 1) / BlockSize) * BlockSize;

    private void EnsureCapacity(long target)
    {
        if (_buffer.Length >= target || (target > MaxEagerCapacity && _length < _buffer.Length))
        {
            return;
        }

        // Accommodate normal look-ahead (including SystemRE) in one resize. For extreme requests,
        // grow only as input arrives, so a short reader never needs an offset-sized allocation.
        long limit = Math.Max(MaxEagerCapacity, 2L * _buffer.Length);
        long size = Math.Min(RoundToBlock(target), limit);
        Array.Resize(ref _buffer, checked((int)size));
    }
}
