using apiTest.Arena;
using apiTest.Serialization;
using drawer.Models;
using RyuDotNet;
using System.Buffers;
using System.Collections.Concurrent;


//using RyuCsharp;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;

namespace apiTest;


/** Запись double в строку с алгоритмом Ryu */
public class MemoryDoubleConverter : JsonConverter<Memory<double>>
{
    private const int StackallocThreshold = 1024;

    public override void Write(Utf8JsonWriter writer, Memory<double> value, JsonSerializerOptions options)
    {
        var sp = value.Span;

        var maxLength = 2 + (sp.Length * (ShortestDoubleFormatter.MaxLength + 1));
        byte[]? rented = null;
        var buffer = maxLength <= StackallocThreshold
            ? stackalloc byte[StackallocThreshold]
            : (rented = ArrayPool<byte>.Shared.Rent(maxLength));
        try
        {
            var position = 0;
            buffer[position++] = (byte)'[';

            for (var i = 0; i < sp.Length; i++)
            {
                position += ShortestDoubleFormatter.Format(sp[i], buffer[position..]);
                buffer[position++] = (byte)',';
            }

            if (sp.Length > 0) position--;

            buffer[position++] = (byte)']';
            writer.WriteRawValue(buffer[..position], skipInputValidation: true);
        }
        finally
        {
            if (rented is not null)
                ArrayPool<byte>.Shared.Return(rented);
        }
    }

    public override Memory<double> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotImplementedException();
    }
}

public class ObrazResultBlazingConverter : JsonConverter<ObrazResultBlazing>
{
    private const int StackallocThreshold = 1024;
    private static readonly JsonEncodedText PropName_name = JsonEncodedText.Encode("name");
    private static readonly JsonEncodedText PropName_coords = JsonEncodedText.Encode("coords");

    public unsafe override void Write(Utf8JsonWriter writer, ObrazResultBlazing value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        writer.WriteString(PropName_name, value.Name);
        writer.WritePropertyName(PropName_coords);

        var sp = value.Coords.Span;

        var maxLength = 2 + (sp.Length * (ShortestDoubleFormatter.MaxLength + 1));

        Span<byte> buffer = stackalloc byte[StackallocThreshold];

        //byte[]? rented = null;        
        //var buffer = maxLength <= StackallocThreshold
        //    ? stackalloc byte[StackallocThreshold]
        //    : (rented = ArrayPool<byte>.Shared.Rent(maxLength));
        //try
        //{
            var position = 0;
            buffer[position++] = (byte)'[';

            for (var i = 0; i < sp.Length; i++)
            {
                position += ShortestDoubleFormatter.Format(sp[i], buffer[position..]);
                buffer[position++] = (byte)',';
            }

            if (sp.Length > 0) position--;

            buffer[position++] = (byte)']';
            writer.WriteRawValue(buffer[..position], skipInputValidation: true);
        //}
        //finally
        //{
        //    if (rented is not null)
        //        ArrayPool<byte>.Shared.Return(rented);
        //}


        writer.WriteEndObject();
    }

    public override ObrazResultBlazing Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotImplementedException();
    }


    private static int FormatNumber(double value, Span<byte> destination) => double.IsFinite(value)
        ? ShortestDoubleFormatter.Format(value, destination)
        : throw new JsonException("Coordinates must be finite numbers.");
}


//public class JsonEncodedTextConverter : JsonConverter<JsonEncodedText>
//{
//    public override JsonEncodedText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
//    {
//        var s = reader.GetString();
//        return JsonEncodedText.Encode(s ?? "");
        
//    }

//    public override void Write(Utf8JsonWriter writer, JsonEncodedText value, JsonSerializerOptions options)
//    {
//        throw new NotImplementedException();
//    }
//}

/** Упрощённая запись double в строку */
// public class MemoryDoubleConverter : JsonConverter<Memory<double>>
// {
//    public override void Write(Utf8JsonWriter writer, Memory<double> value, JsonSerializerOptions options)
//    {
//        Span<char> charSpan = stackalloc char[128];
//        var sp = value.Span;
//        for (var i = 0; i < sp.Length; i++)
//        {
//            var c = sp[i];
//            var celoe = (int)c;
//            var drobnoe = (int)((c - celoe) * 10000);

//            if (!celoe.TryFormat(charSpan, out var charsCWritten))
//                continue;

//            charSpan[charsCWritten++] = '.';

//            if (!drobnoe.TryFormat(charSpan[charsCWritten..], out var charsDWritten))
//                continue;

//            writer.WriteRawValue(charSpan[..(charsCWritten + charsDWritten)], true);
//        }
//    }

//    public override Memory<double> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
//    {
//        throw new NotImplementedException();
//    }
// }
