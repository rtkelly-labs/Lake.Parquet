using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Parquet.Meta;
using Parquet.Meta.Proto;
using Xunit;

namespace Parquet.Test;

/// <summary>Thrift headers cut off by the end of the stream (docs/changes/0102-thrift-varint-end-of-stream.md).</summary>
public class ThriftEndOfStreamTest {

    /// <summary>Runs on a background thread of its own, so that a hang fails the test instead of the run.</summary>
    static Exception? RunWithTimeout(Action action) {
        Exception? error = null;
        var thread = new Thread(() => {
            try {
                action();
            } catch(Exception e) {
                error = e;
            }
        }) { IsBackground = true };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "no result after 10s: the reader loops at the end of the stream");
        return error;
    }

    [Fact]
    public void Footer_cut_off_in_an_unknown_struct_fails() {
        // a one-byte footer, 0xAC: field 10 of FileMetaData (unknown), a struct, which is skipped; the stream ends there
        byte[] file = [.. "PAR1"u8, 0xAC, 1, 0, 0, 0, .. "PAR1"u8];
        Exception? error = RunWithTimeout(() => {
            using var ms = new MemoryStream(file, false);
            ParquetReader.CreateAsync(ms).GetAwaiter().GetResult();
        });
        Assert.IsAssignableFrom<IOException>(error);
    }

    [Fact]
    public void List_header_at_end_of_stream_fails() {
        // field 2 of FileMetaData (schema), a list, whose header is cut off
        Exception? error = RunWithTimeout(() => FileMetaData.Read(new ThriftCompactProtocolReader(new MemoryStream([0x29]))));
        Assert.IsType<EndOfStreamException>(error);
    }

    // field 10 of FileMetaData (unknown), a list or map that claims 2^31 - 1 elements and has none
    [Theory]
    [InlineData(0xF1)] // booleans
    [InlineData(0xF3)] // bytes
    [InlineData(0xFD)] // UUIDs
    public void An_unknown_list_longer_than_the_stream_fails(byte header) {
        Exception? error = RunWithTimeout(() => FileMetaData.Read(new ThriftCompactProtocolReader(
            new MemoryStream([0xA9, header, 0xFF, 0xFF, 0xFF, 0xFF, 0x07]))));
        Assert.IsAssignableFrom<IOException>(error);
    }

    [Fact]
    public void An_unknown_map_without_its_type_byte_fails() {
        Exception? error = RunWithTimeout(() => FileMetaData.Read(new ThriftCompactProtocolReader(new MemoryStream([0xAB, 0x01]))));
        Assert.IsType<EndOfStreamException>(error);
    }

    [Theory]
    [InlineData(0xAC, 0x1C)] // structs in structs
    [InlineData(0xA9, 0x19)] // lists in lists
    public void An_unknown_field_that_nests_too_deeply_fails(byte first, byte nested) {
        byte[] footer = new byte[200_000];
        Array.Fill(footer, nested);
        footer[0] = first;
        // without the limit this overflows the stack, which ends the process
        Exception? error = RunWithTimeout(() => FileMetaData.Read(new ThriftCompactProtocolReader(new MemoryStream(footer))));
        Assert.IsType<ThriftProtocolException>(error);
    }

    [Theory]
    [InlineData(0x29, 0xFC)] // schema, a list of 2^31 - 1 structs
    [InlineData(0x68)]       // created_by, a string of 2^31 - 1 bytes
    public void A_length_longer_than_the_stream_allocates_nothing(params int[] header) {
        byte[] footer = [.. Array.ConvertAll(header, b => (byte)b), 0xFF, 0xFF, 0xFF, 0xFF, 0x07];
        long allocated = 0;
        Exception? error = RunWithTimeout(() => {
            long before = GC.GetAllocatedBytesForCurrentThread();
            try {
                FileMetaData.Read(new ThriftCompactProtocolReader(new MemoryStream(footer)));
            } finally {
                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            }
        });
        Assert.IsAssignableFrom<IOException>(error);
        Assert.InRange(allocated, 0, 1 << 20);
    }
}
