- CalibrateLine locks the calibrate end with Ortho and ShowCalibrateLine paints that segment, both in ScalePresets.cs. review.
- GeometryLength.Walk still stops at the last stored point, so the closing side of a four-corner box is painted and is not a hit, insert, or snap edge. review.
- TryLiveDragRect and GuideBoxMatches still require five box points. review.
- ReadSection drops the fifth corner of a stored box, and DeleteSection still matches that stored point. review.

## Packet

- A box stores four corners and closed. It does not store a duplicate first point.
- Files: src/Workbench.Editor/SheetView.Box.cs, src/Workbench.Data/GeometryStore.ReadSection.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
