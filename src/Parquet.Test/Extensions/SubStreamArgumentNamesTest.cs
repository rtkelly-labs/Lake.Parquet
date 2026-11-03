using System;
using System.IO;
using Parquet.Extensions;
using Parquet.Extensions.Streaming;
using Xunit;

namespace Parquet.Test.Extensions;

/// <summary>A substream's argument exceptions name the argument that is out of range.</summary>
public class SubStreamArgumentNamesTest {

    static string? ParamName(Func<object> f) => Assert.Throws<ArgumentOutOfRangeException>(f).ParamName;

    [Fact]
    public void Span_substream_read_names_offset_or_count() {
        Memory<byte> source = new byte[10];
        Stream s = source.Sub(2, 6);
        byte[] buffer = new byte[10];
        Assert.Equal("count", ParamName(() => s.Read(buffer, 9, 2)));
        Assert.Equal("offset", ParamName(() => s.Read(buffer, -1, 1)));
    }

    [Fact]
    public void Stream_substream_read_names_offset_or_count() {
        Stream s = new MemoryStream(new byte[10]).Sub(3, 4);
        byte[] buffer = new byte[10];
        Assert.Equal("count", ParamName(() => s.Read(buffer, 9, 2)));
        Assert.Equal("offset", ParamName(() => s.Read(buffer, -1, 1)));
    }

    [Fact]
    public void Stream_substream_names_start_or_length() {
        Assert.Equal("start", ParamName(() => new ReadStreamSubStream(new MemoryStream(), -1, 1)));
        Assert.Equal("length", ParamName(() => new ReadStreamSubStream(new MemoryStream(), 0, -1)));
    }
}
