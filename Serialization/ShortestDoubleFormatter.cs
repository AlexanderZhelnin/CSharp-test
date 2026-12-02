using System.Numerics;

namespace apiTest.Serialization;

/// <summary>
/// Formats finite <see cref="double" /> values as UTF-8 text using the shortest representation that round-trips.
/// </summary>
/// <remarks>
/// Digits are produced by the Ryu algorithm (Ulf Adams, PLDI 2018). The layout of the text matches
/// <c>double.ToString("R", CultureInfo.InvariantCulture)</c>: fixed-point notation for decimal exponents in [-4, 16]
/// and <c>E+XX</c>/<c>E-XX</c> scientific notation otherwise.
/// </remarks>
internal static class ShortestDoubleFormatter
{
    /// <summary>The maximum number of bytes written for a single value.</summary>
    public const int MaxLength = 24;

    private const int MantissaBits = 52;
    private const int ExponentBits = 11;
    private const int ExponentBias = 1023;
    private const int Pow5InvBitCount = 125;
    private const int Pow5BitCount = 125;
    private const int MaxSignificantDigits = 17;
    private const int MaxFixedScale = 17;
    private const int MinFixedScale = -3;

    private static readonly Multiplier[] Pow5InvSplit = CreatePow5InvSplit(342);
    private static readonly Multiplier[] Pow5Split = CreatePow5Split(326);

    private static ReadOnlySpan<byte> DigitPairs =>
        "00010203040506070809101112131415161718192021222324252627282930313233343536373839404142434445464748495051525354555657585960616263646566676869707172737475767778798081828384858687888990919293949596979899"u8;

    /// <summary>
    /// Writes the shortest round-trippable representation of a value.
    /// </summary>
    /// <param name="value">The finite value to format.</param>
    /// <param name="destination">The span that receives the UTF-8 text; at least <see cref="MaxLength" /> bytes long.</param>
    /// <returns>The number of bytes written to <paramref name="destination" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value" /> is NaN or infinity.</exception>
    public static int Format(double value, Span<byte> destination)
    {
        var bits = BitConverter.DoubleToUInt64Bits(value);
        var ieeeMantissa = bits & ((1UL << MantissaBits) - 1);
        var ieeeExponent = (uint)(bits >> MantissaBits) & ((1U << ExponentBits) - 1);
        if (ieeeExponent == (1U << ExponentBits) - 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Only finite values can be formatted.");
        }

        var position = 0;
        if ((long)bits < 0)
        {
            destination[position++] = (byte)'-';
        }

        if (ieeeExponent == 0 && ieeeMantissa == 0)
        {
            destination[position++] = (byte)'0';
            return position;
        }

        var (significand, exponent) = ToDecimal(ieeeMantissa, ieeeExponent);
        return position + WriteDecimal(significand, exponent, destination[position..]);
    }

    private static (ulong Significand, int Exponent) ToDecimal(ulong ieeeMantissa, uint ieeeExponent)
    {
        int e2;
        ulong m2;
        if (ieeeExponent == 0)
        {
            e2 = 1 - ExponentBias - MantissaBits - 2;
            m2 = ieeeMantissa;
        }
        else
        {
            e2 = (int)ieeeExponent - ExponentBias - MantissaBits - 2;
            m2 = (1UL << MantissaBits) | ieeeMantissa;
        }

        var acceptBounds = (m2 & 1) == 0;
        var mv = 4 * m2;
        var mmShift = ieeeMantissa != 0 || ieeeExponent <= 1 ? 1U : 0U;

        ulong vr, vp, vm;
        int e10;
        var vmIsTrailingZeros = false;
        var vrIsTrailingZeros = false;
        if (e2 >= 0)
        {
            var q = Log10Pow2(e2) - (e2 > 3 ? 1 : 0);
            e10 = q;
            var k = Pow5InvBitCount + Pow5Bits(q) - 1;
            var i = -e2 + q + k;
            (vr, vp, vm) = MulShiftAll64(m2, Pow5InvSplit[q], i, mmShift);
            if (q <= 21)
            {
                if (mv % 5 == 0)
                {
                    vrIsTrailingZeros = IsMultipleOfPowerOf5(mv, q);
                }
                else if (acceptBounds)
                {
                    vmIsTrailingZeros = IsMultipleOfPowerOf5(mv - 1 - mmShift, q);
                }
                else if (IsMultipleOfPowerOf5(mv + 2, q))
                {
                    vp--;
                }
            }
        }
        else
        {
            var q = Log10Pow5(-e2) - (-e2 > 1 ? 1 : 0);
            e10 = q + e2;
            var i = -e2 - q;
            var k = Pow5Bits(i) - Pow5BitCount;
            var j = q - k;
            (vr, vp, vm) = MulShiftAll64(m2, Pow5Split[i], j, mmShift);
            if (q <= 1)
            {
                vrIsTrailingZeros = true;
                if (acceptBounds)
                {
                    vmIsTrailingZeros = mmShift == 1;
                }
                else
                {
                    vp--;
                }
            }
            else if (q < 63)
            {
                vrIsTrailingZeros = (mv & ((1UL << q) - 1)) == 0;
            }
        }

        var removed = 0;
        ulong significand;
        if (vmIsTrailingZeros || vrIsTrailingZeros)
        {
            significand = RemoveDigitsGeneral(ref vr, ref vp, ref vm, ref removed, acceptBounds, vmIsTrailingZeros, vrIsTrailingZeros);
        }
        else
        {
            significand = RemoveDigitsCommon(ref vr, ref vp, ref vm, ref removed);
        }

        var exponent = e10 + removed;
        while (significand % 10 == 0)
        {
            significand /= 10;
            exponent++;
        }

        return (significand, exponent);
    }

    private static ulong RemoveDigitsCommon(ref ulong vr, ref ulong vp, ref ulong vm, ref int removed)
    {
        var roundUp = false;
        var vpDiv100 = vp / 100;
        var vmDiv100 = vm / 100;
        if (vpDiv100 > vmDiv100)
        {
            var vrDiv100 = vr / 100;
            roundUp = vr - (100 * vrDiv100) >= 50;
            (vr, vp, vm) = (vrDiv100, vpDiv100, vmDiv100);
            removed += 2;
        }

        while (vp / 10 > vm / 10)
        {
            var vrDiv10 = vr / 10;
            roundUp = vr - (10 * vrDiv10) >= 5;
            (vr, vp, vm) = (vrDiv10, vp / 10, vm / 10);
            removed++;
        }

        return vr + (vr == vm || roundUp ? 1UL : 0UL);
    }

    private static ulong RemoveDigitsGeneral(
        ref ulong vr, ref ulong vp, ref ulong vm, ref int removed, bool acceptBounds, bool vmIsTrailingZeros, bool vrIsTrailingZeros)
    {
        ulong lastRemovedDigit = 0;
        while (vp / 10 > vm / 10)
        {
            vmIsTrailingZeros &= vm % 10 == 0;
            vrIsTrailingZeros &= lastRemovedDigit == 0;
            lastRemovedDigit = vr % 10;
            (vr, vp, vm) = (vr / 10, vp / 10, vm / 10);
            removed++;
        }

        if (vmIsTrailingZeros)
        {
            while (vm % 10 == 0)
            {
                vrIsTrailingZeros &= lastRemovedDigit == 0;
                lastRemovedDigit = vr % 10;
                (vr, vp, vm) = (vr / 10, vp / 10, vm / 10);
                removed++;
            }
        }

        if (vrIsTrailingZeros && lastRemovedDigit == 5 && vr % 2 == 0)
        {
            lastRemovedDigit = 4;
        }

        var roundUp = (vr == vm && (!acceptBounds || !vmIsTrailingZeros)) || lastRemovedDigit >= 5;
        return vr + (roundUp ? 1UL : 0UL);
    }

    private static int WriteDecimal(ulong significand, int exponent, Span<byte> destination)
    {
        Span<byte> buffer = stackalloc byte[MaxSignificantDigits];
        ReadOnlySpan<byte> digits = buffer[WriteDigits(significand, buffer)..];
        var scale = digits.Length + exponent;
        if (scale > MaxFixedScale || scale < MinFixedScale)
        {
            return WriteScientific(digits, scale - 1, destination);
        }

        var position = 0;
        if (scale <= 0)
        {
            destination[position++] = (byte)'0';
            destination[position++] = (byte)'.';
            destination.Slice(position, -scale).Fill((byte)'0');
            position += -scale;
            digits.CopyTo(destination[position..]);
            return position + digits.Length;
        }

        if (scale >= digits.Length)
        {
            digits.CopyTo(destination);
            destination.Slice(digits.Length, scale - digits.Length).Fill((byte)'0');
            return scale;
        }

        digits[..scale].CopyTo(destination);
        destination[scale] = (byte)'.';
        digits[scale..].CopyTo(destination[(scale + 1)..]);
        return digits.Length + 1;
    }

    private static int WriteDigits(ulong value, Span<byte> buffer)
    {
        const uint EightDigits = 100_000_000;
        var position = buffer.Length;
        if (value >= EightDigits)
        {
            var high = value / EightDigits;
            var low = (uint)(value - (high * EightDigits));
            for (var i = 0; i < 4; i++)
            {
                (low, var pair) = Math.DivRem(low, 100U);
                position = WritePair(pair, buffer, position);
            }

            value = high;
        }

        var remaining = (uint)value;
        while (remaining >= 100)
        {
            (remaining, var pair) = Math.DivRem(remaining, 100U);
            position = WritePair(pair, buffer, position);
        }

        if (remaining >= 10)
        {
            return WritePair(remaining, buffer, position);
        }

        buffer[--position] = (byte)('0' + remaining);
        return position;
    }

    private static int WritePair(uint pair, Span<byte> buffer, int position)
    {
        var index = (int)pair * 2;
        buffer[position - 2] = DigitPairs[index];
        buffer[position - 1] = DigitPairs[index + 1];
        return position - 2;
    }

    private static int WriteScientific(ReadOnlySpan<byte> digits, int exponent, Span<byte> destination)
    {
        var position = 0;
        destination[position++] = digits[0];
        if (digits.Length > 1)
        {
            destination[position++] = (byte)'.';
            digits[1..].CopyTo(destination[position..]);
            position += digits.Length - 1;
        }

        destination[position++] = (byte)'E';
        destination[position++] = exponent < 0 ? (byte)'-' : (byte)'+';
        var absolute = Math.Abs(exponent);
        if (absolute >= 100)
        {
            destination[position++] = (byte)('0' + (absolute / 100));
            absolute %= 100;
        }

        destination[position++] = (byte)('0' + (absolute / 10));
        destination[position++] = (byte)('0' + (absolute % 10));
        return position;
    }

    private static (ulong Vr, ulong Vp, ulong Vm) MulShiftAll64(ulong m, Multiplier multiplier, int shift, uint mmShift) =>
        (MulShift64(4 * m, multiplier, shift),
         MulShift64((4 * m) + 2, multiplier, shift),
         MulShift64((4 * m) - 1 - mmShift, multiplier, shift));

    private static ulong MulShift64(ulong m, Multiplier multiplier, int shift)
    {
        var high1 = Math.BigMul(m, multiplier.High, out var low1);
        var high0 = Math.BigMul(m, multiplier.Low, out _);
        var sum = high0 + low1;
        if (sum < high0)
        {
            high1++;
        }

        var distance = shift - 64;
        return (high1 << (64 - distance)) | (sum >> distance);
    }

    private static bool IsMultipleOfPowerOf5(ulong value, int power)
    {
        var count = 0;
        while (value % 5 == 0)
        {
            value /= 5;
            count++;
        }

        return count >= power;
    }

    private static int Pow5Bits(int e) => (int)(((uint)e * 1217359) >> 19) + 1;

    private static int Log10Pow2(int e) => (int)(((uint)e * 78913) >> 18);

    private static int Log10Pow5(int e) => (int)(((uint)e * 732923) >> 20);

    private static Multiplier[] CreatePow5InvSplit(int size)
    {
        var table = new Multiplier[size];
        for (var i = 0; i < size; i++)
        {
            var pow = BigInteger.Pow(5, i);
            var shift = (int)pow.GetBitLength() - 1 + Pow5InvBitCount;
            table[i] = Multiplier.From((BigInteger.One << shift) / pow + 1);
        }

        return table;
    }

    private static Multiplier[] CreatePow5Split(int size)
    {
        var table = new Multiplier[size];
        for (var i = 0; i < size; i++)
        {
            var pow = BigInteger.Pow(5, i);
            var shift = (int)pow.GetBitLength() - Pow5BitCount;
            table[i] = Multiplier.From(shift >= 0 ? pow >> shift : pow << -shift);
        }

        return table;
    }

    private readonly record struct Multiplier(ulong Low, ulong High)
    {
        public static Multiplier From(BigInteger value) =>
            new((ulong)(value & ulong.MaxValue), (ulong)(value >> 64));
    }
}
