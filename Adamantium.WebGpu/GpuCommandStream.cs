using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Adamantium.WebGpu;

/// <summary>The calls written for the page and not yet made. They are made when a queue is submitted to, when an answer
/// is asked for, and by <see cref="Gpu.Flush"/>. A call that fails while it is written leaves nothing behind.</summary>
internal sealed class GpuCommandStream
{
    private const int MostBytesInside = 1 << 16;

    private readonly Stack<int> _freeIds = new();
    private unsafe int* _words;
    private int _capacity;
    private int _written;
    private int _length;
    private int _lastId;

    public GpuCommandStream()
    {
        Reserve(1 << 14);
    }

    /// <summary>A number for an object the page is about to make.</summary>
    public int TakeId() => _freeIds.TryPop(out var id) ? id : ++_lastId;

    /// <summary>Starts a call on <paramref name="target"/>; its arguments follow, up to <see cref="End()"/>.</summary>
    public void Begin(GpuCommand command, GpuObject target)
    {
        // The first word is how long the call is, written at its end.
        _length = _written;
        Write(0);
        Write((int)command);
        Write(target);
    }

    /// <summary>Writes a call whose arguments take <paramref name="words"/> words, and gives where they go.</summary>
    public unsafe int* WriteWhole(GpuCommand command, GpuObject target, int words)
    {
        var id = target.Id;
        _length = _written;
        var place = Take(words + 3);
        place[0] = words + 3;
        place[1] = (int)command;
        place[2] = id;
        _written = _length;
        return place + 3;
    }

    /// <summary>Ends the call begun last.</summary>
    public unsafe void End()
    {
        _words[_written] = _length - _written;
        _written = _length;
    }

    /// <summary>Ends a call with bytes; many of them stay with the caller, so the page takes them now.</summary>
    public void End(int bytes)
    {
        End();
        if (bytes > MostBytesInside) Flush();
    }

    /// <summary>Makes the page forget <paramref name="target"/>.</summary>
    public void Release(GpuObject target)
    {
        var id = target.Id;
        Begin(GpuCommand.Release, target);
        End();
        if (id > 0) _freeIds.Push(id);
    }

    /// <summary>Has the page make the calls written so far.</summary>
    public unsafe void Flush()
    {
        if (_written == 0) return;

        var length = _written;
        _written = _length = 0;
        GpuPage.Execute((int)_words, length);
    }

    /// <summary>Makes the call begun last, alone in the stream, which the page answers later.</summary>
    public async Task CallAsync() => await MakeOnlyCall();

    /// <summary>Makes the call begun last, alone in the stream; the page answers with an object or null.</summary>
    public async Task<T> CallAsync<T>(Func<GpuCommandStream, int, T> wrap) where T : GpuObject
    {
        var id = await MakeOnlyCall();
        return id == 0 ? null : wrap(this, id);
    }

    /// <summary>A number the page reads from <paramref name="target"/>.</summary>
    public double ReadNumber(GpuObject target, string name) => GpuPage.GetNumber(Reach(target), name);

    /// <summary>A true or false the page reads from <paramref name="target"/>.</summary>
    public bool ReadBoolean(GpuObject target, string name) => GpuPage.GetBoolean(Reach(target), name);

    /// <summary>A text the page reads from <paramref name="target"/>.</summary>
    public string ReadText(GpuObject target, string name) => GpuPage.GetText(Reach(target), name);

    /// <summary>Which value of an enumeration the page reads from <paramref name="target"/>, or below 0.</summary>
    public int ReadEnum(GpuObject target, string name, string type) => GpuPage.GetEnum(Reach(target), name, type);

    /// <summary>Which value of an enumeration a method of <paramref name="target"/> gives.</summary>
    public int CallEnum(GpuObject target, string name, string type) => GpuPage.CallEnum(Reach(target), name, type);

    /// <summary>The names <paramref name="target"/> is a set of.</summary>
    public IReadOnlySet<string> ReadNames(GpuObject target) => new HashSet<string>(GpuPage.GetNames(Reach(target)));

    /// <summary>The name of the page's type of an object.</summary>
    public string ReadTypeName(int id) => GpuPage.GetTypeName(id);

    /// <summary>The objects of a list <paramref name="target"/> has.</summary>
    public IReadOnlyList<T> ReadObjects<T>(GpuObject target, string name, Func<GpuCommandStream, int, T> wrap) =>
        Array.ConvertAll(GpuPage.GetObjects(Reach(target), name), id => wrap(this, id));

    /// <summary>The number of <paramref name="target"/>, once the page has made the calls that may change it.</summary>
    public int Reach(GpuObject target)
    {
        var id = target.Id;
        Flush();
        return id;
    }

    /// <summary>Writes whether a value follows, and gives it back.</summary>
    public bool WritePresence(bool isPresent)
    {
        Write(isPresent);
        return isPresent;
    }

    /// <summary>Writes how many <paramref name="items"/> follow, none for null, and gives it back.</summary>
    public int WriteCount<T>(IReadOnlyCollection<T> items)
    {
        var count = items?.Count ?? 0;
        Write(count);
        return count;
    }

    public unsafe void Write(int value) => *Take(1) = value;

    public void Write(uint value) => Write((int)value);

    public void Write(bool value) => Write(value ? 1 : 0);

    public void Write(float value) => Write(BitConverter.SingleToInt32Bits(value));

    public unsafe void Write(ulong value) => *(ulong*)Take(2) = value;

    public unsafe void Write(double value) => *(double*)Take(2) = value;

    public void Write(GpuObject value) => Write(value?.Id ?? 0);

    /// <summary>Writes an object there must be.</summary>
    public void WriteNeeded(GpuObject value, [CallerArgumentExpression(nameof(value))] string name = null)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        Write(value.Id);
    }

    public unsafe void Write(string value)
    {
        if (value == null)
        {
            Write(-1);
            return;
        }

        var length = Encoding.UTF8.GetByteCount(value);
        Write(length);
        Encoding.UTF8.GetBytes(value, new Span<byte>(Take(WordsOf(length)), length));
    }

    public unsafe void Write(ReadOnlySpan<uint> values)
    {
        Write(values.Length);
        values.CopyTo(new Span<uint>(Take(values.Length), values.Length));
    }

    /// <summary>Writes the bytes, or where they are when they are many; <see cref="End(int)"/> follows.</summary>
    public unsafe void Write(byte* bytes, int length)
    {
        Write(length);
        if (length > MostBytesInside)
        {
            Write((int)bytes);
            return;
        }

        Write(0);
        new ReadOnlySpan<byte>(bytes, length).CopyTo(new Span<byte>(Take(WordsOf(length)), length));
    }

    private static int WordsOf(int bytes) => (bytes + 3) / 4;

    private unsafe Task<int> MakeOnlyCall()
    {
        End();
        var length = _written;
        _written = _length = 0;
        return GpuPage.ExecuteAsync((int)_words, length);
    }

    private unsafe int* Take(int words)
    {
        if (_length + words > _capacity) Reserve(Math.Max(_length + words, _capacity * 2));

        var place = _words + _length;
        _length += words;
        return place;
    }

    private unsafe void Reserve(int capacity)
    {
        _words = (int*)NativeMemory.Realloc(_words, (nuint)capacity * sizeof(int));
        _capacity = capacity;
    }
}
