using System;
using Parquet.Data;
using Parquet.Meta;
using Xunit;

namespace Parquet.Test.Writer;

/// <summary>Statistics that cannot be encoded name the bound that could not be.</summary>
public class StatisticsEncodeFailureTest {

    sealed class Unencodable {
        public override string ToString() => "unencodable";
    }

    [Fact]
    public void An_unencodable_max_is_named() {
        var stats = new DataColumnStatistics(null, null, 1, new Unencodable());
        ArgumentException e = Assert.Throws<ArgumentException>(() => stats.ToThriftStatistics(new SchemaElement { Type = Meta.Type.INT32 }));
        Assert.Equal("could not encode unencodable", e.Message);
    }

    [Fact]
    public void An_unencodable_min_is_named() {
        var stats = new DataColumnStatistics(null, null, new Unencodable(), 1);
        ArgumentException e = Assert.Throws<ArgumentException>(() => stats.ToThriftStatistics(new SchemaElement { Type = Meta.Type.INT32 }));
        Assert.Equal("could not encode unencodable", e.Message);
    }
}
