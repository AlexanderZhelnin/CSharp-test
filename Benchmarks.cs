using apiTest.Arena;
using BenchmarkDotNet.Attributes;
using drawer;
using drawer.Models;
using Microsoft.VSDiagnostics;
using System.Linq;
using System.Numerics;

namespace bench;

[CPUUsageDiagnoser]
[MemoryDiagnoser]
public class Benchmarks
{
    DrawProperties pr = new() { Left = Init.r.Left, Top = Init.r.Top, Scale = 0.37037037037037035, Mashtab = 100, LeftTop = new Vector<double>([Init.r.Left, Init.r.Top, Init.r.Left, Init.r.Top]) };
    Rect rect = new() { Left = 1200, Bottom = 50, Right = 4000, Top = 2850 };


    [GlobalSetup]
    public void Setup()
    {
        Init.tt();
    }

    [Benchmark]
    public void MapBlazing()
    {

        //var vadd = new Vector<double>([0, 0, 0, 0]);
        var pr1 = new DrawProperties1
        {
            Mashtab = pr.Mashtab,
            Scale = pr.Scale,
            ScaleVector = new Vector<double>([pr.Scale, -pr.Scale, pr.Scale, -pr.Scale]),
            LeftTop = pr.LeftTop// + vadd
        };

        var dA = ArenaAllocator<double>.Get();
        var oA = ArenaAllocator<ObrazResultBlazing>.Get();
        var lA = ArenaAllocator<LayerResultBlazing>.Get();

        try
        {
            _ = Init.ls.BuildBlazing(
                dA,
                oA,
                lA, ref pr1, ref rect);
        }
        finally
        {
            dA.Dispose();
            oA.Dispose();
            lA.Dispose();
        }

    }

}