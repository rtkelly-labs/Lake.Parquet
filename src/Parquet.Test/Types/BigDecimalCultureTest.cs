using System.Globalization;
using System.Numerics;
using Parquet.Data;
using Xunit;

namespace Parquet.Test.Types;

/// <summary>A big decimal's text is the same in every culture: an ASCII minus sign, whatever its scale.</summary>
public class BigDecimalCultureTest {

    [Theory]
    [InlineData(-123, 0, "-123")]
    [InlineData(-123, 2, "-1.23")]
    [InlineData(123, 0, "123")]
    public void ToString_ignores_the_current_culture(long unscaled, int scale, string expected) {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "−";   // as sv-SE and others have under ICU
        CultureInfo saved = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = culture;
        try {
            Assert.Equal(expected, new BigDecimal(new BigInteger(unscaled), 38, scale).ToString());
        } finally {
            CultureInfo.CurrentCulture = saved;
        }
    }
}
