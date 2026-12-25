namespace Toykhan.Tugra.Tests;

public class GaloisFieldTests
{
    [Fact]
    public void Exp_and_Log_are_inverse_for_every_nonzero_byte()
    {
        for (var value = 1; value <= 255; value++)
        {
            var log = GaloisField.Log((byte)value);

            Assert.InRange(log, 0, 254);
            Assert.Equal(value, GaloisField.Exp(log));
        }

        for (var power = 0; power < 255; power++)
        {
            Assert.Equal(power, GaloisField.Log(GaloisField.Exp(power)));
        }
    }

    [Fact]
    public void Exp_wraps_at_255()
    {
        Assert.Equal(1, GaloisField.Exp(0));
        Assert.Equal(1, GaloisField.Exp(255));
        Assert.Equal(2, GaloisField.Exp(256));
        for (var power = 0; power < 255; power++)
        {
            Assert.Equal(GaloisField.Exp(power), GaloisField.Exp(power + 255));
            Assert.Equal(GaloisField.Exp(power), GaloisField.Exp(power + (3 * 255)));
        }
    }

    [Fact]
    public void Multiply_is_commutative_and_has_no_zero_divisors()
    {
        for (var a = 0; a <= 255; a++)
        {
            for (var b = 0; b <= 255; b++)
            {
                var product = GaloisField.Multiply((byte)a, (byte)b);

                Assert.Equal(product, GaloisField.Multiply((byte)b, (byte)a));
                Assert.Equal(a == 0 || b == 0, product == 0);
            }
        }
    }

    [Fact]
    public void Multiply_agrees_with_shift_and_add_modulo_the_field_polynomial()
    {
        for (var a = 0; a <= 255; a++)
        {
            for (var b = 0; b <= 255; b++)
            {
                Assert.Equal(ShiftAndAdd(a, b), GaloisField.Multiply((byte)a, (byte)b));
            }
        }
    }

    [Fact]
    public void Exp_matches_the_published_log_table()
    {
        byte[] published = [1, 2, 4, 8, 16, 32, 64, 128, 29, 58, 116, 232, 205, 135, 19, 38];

        Assert.Equal(published, Enumerable.Range(0, published.Length).Select(GaloisField.Exp));
    }

    [Fact]
    public void Log_matches_the_published_antilog_table()
    {
        int[] published = [0, 1, 25, 2, 50, 26, 198, 3, 223, 51, 238, 27, 104, 199, 75, 4];

        Assert.Equal(published, Enumerable.Range(1, published.Length).Select(value => GaloisField.Log((byte)value)));
    }

    [Fact]
    public void Log_of_zero_is_rejected()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => GaloisField.Log(0));

        Assert.Equal("value", error.ParamName);
    }

    [Fact]
    public void A_negative_power_is_rejected()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => GaloisField.Exp(-1));

        Assert.Equal("power", error.ParamName);
    }

    // The product of two polynomials over GF(2), reduced by x^8 + x^4 + x^3 + x^2 + 1 as it goes. It uses no table, so it checks the tables.
    private static byte ShiftAndAdd(int a, int b)
    {
        var product = 0;
        for (; b != 0; b >>= 1)
        {
            if ((b & 1) != 0)
            {
                product ^= a;
            }

            a <<= 1;
            if (a > 0xFF)
            {
                a ^= 0x11D;
            }
        }

        return (byte)product;
    }
}
