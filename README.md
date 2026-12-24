# Tugra

[![ci](https://github.com/ToykhanDev/Toykhan.Tugra/actions/workflows/ci.yml/badge.svg)](https://github.com/ToykhanDev/Toykhan.Tugra/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Toykhan.Tugra.svg)](https://www.nuget.org/packages/Toykhan.Tugra)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/ToykhanDev/Toykhan.Tugra/blob/main/LICENSE)

Tugra is a .NET library that encodes QR codes, Code 128 and EAN-13 barcodes, and writes them as SVG or PNG.

*Tugra* is the calligraphic signature of an Ottoman sultan.

## What it does

- QR codes (Model 2), versions 1 to 40, all four error correction levels.
- Code 128 barcodes of ASCII text, and EAN-13 barcodes.
- SVG and PNG output, and a model of the code for drawing it yourself.
- No dependencies: only .NET itself. It targets `net8.0` and `net10.0`.

Before 1.0 the API may change between minor versions.

## Install

```bash
dotnet add package Toykhan.Tugra
```

All types are in the namespace `Toykhan.Tugra`: add `using Toykhan.Tugra;` to the file. In the examples, `folder` is a folder to write to.

## QR codes as SVG and PNG

<!-- sample: readme-qr -->
```csharp
var code = QrCode.Encode("https://example.com/orders/1042");

File.WriteAllText(Path.Combine(folder, "order.svg"), code.ToSvg());
File.WriteAllBytes(Path.Combine(folder, "order.png"), code.ToPng());
```

A text is written as UTF-8, and the smallest version that holds it is chosen. The error correction level is Medium unless set, and it is
used as given. The library writes no ECI header: readers have to take the bytes of a text as UTF-8, as common ones do. Bytes can be
encoded as they are with `QrCode.Encode(bytes)`.

The options set the level, the range of versions, the size, the colors and the quiet zone:

<!-- sample: readme-qr-options -->
```csharp
var options = new QrOptions { ErrorCorrection = QrErrorCorrection.High };
var code = QrCode.Encode("Harbour Street Bookshop, shelf B-12", options);

// For print: a module of 0.5 mm.
var print = new SvgOptions { ModuleSize = 0.5, Unit = SvgUnit.Millimetre };
File.WriteAllText(Path.Combine(folder, "shelf.svg"), code.ToSvg(print));

// For a screen: 8 pixels a module, in dark blue.
var screen = new PngOptions { ModulePixels = 8, Foreground = new CodeColor(0, 40, 90) };
using var stream = File.Create(Path.Combine(folder, "shelf.png"));
code.WritePng(stream, screen);
```

In SVG, `ModuleSize` and `Unit` give the image a physical size; without them it takes the size of the place where it is shown. In PNG, a
module is a whole number of pixels, 10 unless set. The quiet zone, which is included in both forms, is 4 modules around a QR code.
`WriteSvg` and `WritePng` write to a stream and leave it open.

## Code 128

<!-- sample: readme-code128 -->
```csharp
var barcode = Code128.Encode("ORDER-1042 B-12");

var png = barcode.ToPng(new PngOptions { ModulePixels = 3 });
File.WriteAllBytes(Path.Combine(folder, "order-code128.png"), png);

var svg = barcode.ToSvg(new SvgOptions { ModuleSize = 0.33, BarHeight = 60 });
File.WriteAllText(Path.Combine(folder, "order-code128.svg"), svg);
```

The code sets A, B and C are chosen so that the barcode has as few symbols as possible, and the check symbol is added. The bars of a
Code 128 barcode are 15 percent of the whole width, at least 50 modules, unless `BarHeight` is set.

## EAN-13

<!-- sample: readme-ean13 -->
```csharp
// Twelve digits: the thirteenth, the check digit, is added. With thirteen digits it is verified.
var barcode = Ean13.Encode("200000001042");

File.WriteAllBytes(Path.Combine(folder, "book.png"), barcode.ToPng());
File.WriteAllText(Path.Combine(folder, "number.txt"), barcode.Text);
```

The bars of an EAN-13 barcode are 69 modules high unless `BarHeight` is set. The written forms have the bars only: the digits for a person to read are not drawn, as that takes a font. All
bars are alike; the guard bars are not longer.

## Drawing the codes yourself

The codes are public models, without quiet zones. `QrCode.IsDark(x, y)` tells the modules of a square of `Size` modules. A barcode has
`Widths`, `ModuleCount`, `QuietZoneLeft` and `QuietZoneRight`; an EAN-13 barcode also has `Digits`, with the place of each digit.

<!-- sample: readme-drawing -->
```csharp
// A QR code is a square of modules; the quiet zone around it is yours to leave.
var code = QrCode.Encode("Order 1042");
var rows = Enumerable.Range(0, code.Size)
    .Select(y => string.Concat(Enumerable.Range(0, code.Size).Select(x => code.IsDark(x, y) ? '#' : '.')));
File.WriteAllLines(Path.Combine(folder, "modules.txt"), rows);

// A barcode is a run of widths, in modules: bar, space, bar and so on.
var barcode = Ean13.Encode("200000001042");
var bars = new List<string>();
var position = 0;
for (var i = 0; i < barcode.Widths.Count; i++)
{
    if (i % 2 == 0)
    {
        bars.Add($"{position} {barcode.Widths[i]}");
    }

    position += barcode.Widths[i];
}

File.WriteAllLines(Path.Combine(folder, "bars.txt"), bars);

// EAN-13 also says where each digit goes: the left edge of a cell of 7 modules under the bars.
File.WriteAllLines(Path.Combine(folder, "digits.txt"), barcode.Digits.Select(d => $"{d.Digit} {d.Module}"));
```

## Colors and limits

- A foreground that is transparent, or that is the color of the background, is refused. A transparent background is allowed: the PNG
  records it, and the SVG has no background rectangle.
- A pale foreground is accepted without an error, but a camera may not read it. For a code that has to be read, use a dark foreground on a
  light background, and keep the quiet zone.
- A QR code holds at most 7,089 digits, 4,296 characters of the alphanumeric mode or 2,953 other bytes (version 40, level Low); fewer at
  the other levels.
- A Code 128 text has at most 65,535 characters, ASCII 0 to 127.
- No side of a PNG image may be above 16384 pixels.
- There is no ECI: a QR code does not say which encoding its bytes have. A text is UTF-8.

Try the codes with the readers that your users have before you print them.

## Errors

A null text or stream is an `ArgumentNullException`. An option out of its range is an `ArgumentOutOfRangeException`. Everything else that
cannot be encoded or written is an `ArgumentException`; its message says why, what the limit is and, where there is one, the position.
A code is never cut short.

<!-- sample: readme-errors -->
```csharp
try
{
    QrCode.Encode(new string('A', 5000));
}
catch (ArgumentException error)
{
    // Nothing is cut short: the message says why, and what the limit is.
    File.WriteAllText(Path.Combine(folder, "error.txt"), error.Message);
}
```

## Same input, same bytes

With one version of the library, the same input and options give the same modules, the same SVG text and the same PNG bytes on every
system. The compression of the PNG is the library's own, and no number is written by the culture of the machine. Another version may
write other bytes; the changelog says so.

## Not in scope

Version 0.1 does not read or decode codes. It has no Micro QR, rMQR, structured append, FNC1 or GS1 QR codes, Kanji mode or choice of ECI;
no Data Matrix, PDF417, EAN-8, UPC, ITF, GS1-128 or the two and five digit add-ons of EAN-13; no logos, rounded modules or gradients; no
PDF, JPEG or bitmap objects; and no page layout.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md), [SECURITY.md](SECURITY.md) and the [changelog](CHANGELOG.md).

## License

[MIT](LICENSE).
