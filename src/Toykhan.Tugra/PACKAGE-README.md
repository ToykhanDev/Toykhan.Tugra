# Tugra

Tugra is a .NET library that encodes QR codes, Code 128 and EAN-13 barcodes, and writes them as SVG or PNG. It has no dependencies.
It targets `net8.0` and `net10.0`.

All types are in the namespace `Toykhan.Tugra`. In the example, `folder` is a folder to write to.

<!-- sample: package-readme -->
```csharp
var code = QrCode.Encode("Harbour Street Bookshop, order 1024");

File.WriteAllBytes(Path.Combine(folder, "order.png"), code.ToPng());
```

`ToSvg` gives the same code as SVG text. `Code128.Encode` and `Ean13.Encode` make the barcodes, with the same two forms.

A text is written as UTF-8, without an ECI header. A pale foreground is accepted without an error, so choose a dark foreground on a light
background, and try the codes with the readers that your users have.

See the [documentation](https://github.com/ToykhanDev/Toykhan.Tugra#readme) and the
[changelog](https://github.com/ToykhanDev/Toykhan.Tugra/blob/main/CHANGELOG.md). MIT license.
