using apiTest.Arena;
using drawer.Models;
using System.Runtime;

//using Newtonsoft.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace drawer;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Legend[]))]
//[JsonSerializable(typeof(IEnumerable<LayerResultBlazing>))]
// [JsonSerializable(typeof(int))]
public partial class LegendTypeJsonContext : JsonSerializerContext { }


[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Legend[]))]
[JsonSerializable(typeof(IEnumerable<LayerResultBlazing>))]
[JsonSerializable(typeof(IEnumerable<LayerResult>))]
[JsonSerializable(typeof(Memory<LayerResultBlazing>))]
[JsonSerializable(typeof(Memory<ObrazResultBlazing>))]
public partial class ResultsTypeJsonContext : JsonSerializerContext { }


public static class Init
{
    public static Legend[] ls;

    public static Rect r;
    public static double cx;
    public static double cy;

    static Init()
    {
        Console.WriteLine("Init");
        var json = File.ReadAllText("primitives.json");

        ls = JsonSerializer.Deserialize(json, LegendTypeJsonContext.Default.LegendArray)!;

        r = new Rect { Left = 1200, Bottom = 50, Right = 4000, Top = 2850 };
        cx = (r.Right + r.Left) / 2;
        cy = (r.Bottom + r.Top) / 2;


        // Выделяем память по Arena
        var mas = new List<dynamic>();
        for (var i = 0; i < 100; i++)
        {
            var a = new { dA = ArenaAllocator<double>.Get(), oA = ArenaAllocator<ObrazResultBlazing>.Get(), lA = ArenaAllocator<LayerResultBlazing>.Get() };

            a.dA.Alloc(131072);
            a.oA.Alloc(16384);
            a.lA.Alloc(256);
            mas.Add(a);
        }

        foreach (var a in mas)
        {
            a.dA.Dispose();
            a.oA.Dispose();
            a.lA.Dispose();
        }
    }

    public static void tt() { }

}
