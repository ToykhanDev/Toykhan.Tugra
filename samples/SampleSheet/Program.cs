using Toykhan.Tugra.Samples;

// Writes a sheet of sample codes to try with phone cameras: sample-sheet.html, which has the codes as SVG, and each of them as PNG. The texts
// are invented; they are those of a bookshop.
//
//   dotnet run --project samples/SampleSheet -- <folder>
if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: SampleSheet <folder>");
    return 2;
}

Sheet.Write(args[0]);
Console.WriteLine($"Wrote sample-sheet.html and the PNG files to {Path.GetFullPath(args[0])}");
return 0;
