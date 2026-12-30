# Changelog

All notable changes to this project are recorded in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). Before 1.0 the API may change between minor versions.

## [Unreleased]

## [0.1.0] - 2026-12-30

The first version.

### Added

- QR codes (Model 2), versions 1 to 40 and the four error correction levels, from a text (UTF-8, without ECI) or from bytes, in numeric,
  alphanumeric and byte segments.
- Code 128 barcodes of ASCII text, with the code sets chosen for the fewest symbols.
- EAN-13 barcodes, with the check digit added or verified and the places of the digits.
- SVG and PNG output, with the same bytes on every system.
- No dependencies; `net8.0` and `net10.0`.
