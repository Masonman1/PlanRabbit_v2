Success: Replace the current adaptive quantizer with nearest-color mapping into a fixed 256-color VGA-style palette. Keep 200 DPI, PackBits, and the existing TIFF write path. No dual path.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.TiffEncode.cs, src/Workbench.Data/Ingest.WriteTiff.Palette.cs
Deviation: none
Notes for next session:
- ChoosePhotometric is the only quantizer construction. It is a PaletteQuantizer over a fixed 256-color VGA palette, MaxColors 256, Dither null, ColorMatchingMode Coarse.
- SavePaletteTiff passes quantizer.Options into CreatePixelSpecificQuantizer, so the quantize step uses that dither setting.
- E1.01 at 8400x6000 logged ingest-timing quantize 481 ms page=0. The TIFF is 8-bit palette PackBits at 200 DPI and the first 16 colormap entries match the standard VGA colors. The previous Wu band on this page was 1.5–3 s.
